using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Linq;

namespace WindowWheel
{
    internal sealed class AppShortcut
    {
        internal readonly string FilePath, Name;
        internal AppShortcut(string path, string name = null)
        {
            if (String.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path))
                throw new ArgumentException("请选择应用程序或 Windows 快捷方式。");
            string ext = Path.GetExtension(path);
            if (!String.Equals(ext, ".exe", StringComparison.OrdinalIgnoreCase) &&
                !String.Equals(ext, ".lnk", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("仅支持 .exe 程序和 .lnk 快捷方式。");
            FilePath = Path.GetFullPath(path);
            Name = String.IsNullOrWhiteSpace(name) ? Path.GetFileNameWithoutExtension(FilePath) : name.Trim();
        }

        internal bool Launch(Action dismiss = null, Action<string> warning = null, TrayActivation.Invoker openTray = null)
        {
            if (!File.Exists(FilePath)) return false;
            var existing = ShortcutActivation.TryRestore(FilePath, delegate {
                if (dismiss != null) dismiss();
                dismiss = null;
            }, openTray);
            if (existing == ShortcutActivation.Result.Restored) return true;
            if (existing == ShortcutActivation.Result.Background)
            {
                if (warning != null) warning("「" + Name + "」窗口已显示，请在任务栏中切换到它。");
                return true;
            }
            if (existing == ShortcutActivation.Result.Unavailable)
            {
                if (warning != null) warning("「" + Name + "」已在运行，暂时无法唤回主窗口。请查看任务栏或系统托盘。");
                return false;
            }

            // Only use the original shell link when launching. Keep its arguments
            // and working directory, and dismiss the wheel before any shell dialogs.
            if (dismiss != null) dismiss();
            var info = new ProcessStartInfo(FilePath) { UseShellExecute = true };
            if (FilePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                info.WorkingDirectory = Path.GetDirectoryName(FilePath);
            try
            {
                using (Process process = Process.Start(info)) { }
                return true;
            }
            catch (Win32Exception) { return false; }
            catch (InvalidOperationException) { return false; }
            catch (IOException) { return false; }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ShellFileInfo
        {
            internal IntPtr Icon;
            internal int Index;
            internal uint Attributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] internal string DisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] internal string TypeName;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfo(string file, uint attributes, out ShellFileInfo info, uint size, uint flags);

        internal Bitmap ReadIcon()
        {
            ShellFileInfo info;
            SHGetFileInfo(FilePath, 0, out info, (uint)Marshal.SizeOf(typeof(ShellFileInfo)), 0x100); // SHGFI_ICON
            if (info.Icon == IntPtr.Zero) return SystemIcons.Application.ToBitmap();
            try
            {
                using (Icon icon = Icon.FromHandle(info.Icon)) return icon.ToBitmap();
            }
            catch (ArgumentException) { return SystemIcons.Application.ToBitmap(); }
            catch (ExternalException) { return SystemIcons.Application.ToBitmap(); }
            finally { Native.DestroyIcon(info.Icon); }
        }
    }

    internal sealed class WheelSettings
    {
        internal readonly RingOptions Rings;
        internal readonly WheelHotkeys Hotkeys;
        internal readonly WheelTheme Theme;
        internal readonly bool UseShortcuts;
        internal readonly ReadOnlyCollection<AppShortcut> Shortcuts;
        internal static readonly string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WindowWheel", "settings.xml");

        internal WheelSettings(RingOptions rings = null, bool useShortcuts = false, IEnumerable<AppShortcut> shortcuts = null,
            WheelHotkeys hotkeys = null, WheelTheme theme = null)
        {
            Rings = rings ?? new RingOptions();
            Hotkeys = hotkeys ?? new WheelHotkeys();
            Theme = theme ?? WheelTheme.Light;
            UseShortcuts = useShortcuts;
            Shortcuts = new List<AppShortcut>(shortcuts ?? Enumerable.Empty<AppShortcut>()).AsReadOnly();
        }

        internal List<WindowEntry> Entries(uint pid, bool useShortcuts)
        {
            return useShortcuts ? Shortcuts.Select(item => new WindowEntry(item)).ToList() : WindowEntry.Collect(pid);
        }

        private static WheelHotkeys ReadHotkeys(XElement element)
        {
            if (element == null) return new WheelHotkeys();
            // v1.5 also stored a switch key. Only the opening gesture is used now.
            Keys modifiers, open;
            if (Enum.TryParse((string)element.Attribute("modifiers"), out modifiers) &&
                Enum.TryParse((string)element.Attribute("open"), out open))
            {
                try { return new WheelHotkeys(modifiers, open); }
                catch (ArgumentException) { }
            }
            // A malformed shortcut must not discard the user's list or ring sizes.
            return new WheelHotkeys();
        }

        internal static WheelSettings Load(string path)
        {
            if (!File.Exists(path)) return new WheelSettings();
            var options = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using (var reader = XmlReader.Create(path, options))
            {
                XElement root = XElement.Load(reader);
                if (root.Name != "WindowWheel") throw new InvalidDataException("无法识别设置文件。");
                var limits = new RingOptions((int)root.Attribute("inner"), (int)root.Attribute("outer"));
                var shortcuts = root.Elements("Shortcut").Select(item =>
                    new AppShortcut((string)item.Attribute("path"), (string)item.Attribute("name")));
                bool manual = (bool)root.Attribute("useShortcuts");
                string savedTheme = (string)root.Attribute("theme");
                // For older configurations, keep the look of the user's default wheel.
                bool dark = savedTheme == null ? manual : String.Equals(savedTheme, "dark", StringComparison.OrdinalIgnoreCase);
                return new WheelSettings(limits, manual, shortcuts, ReadHotkeys(root.Element("Hotkeys")),
                    dark ? WheelTheme.Dark : WheelTheme.Light);
            }
        }

        internal void Save(string path)
        {
            var root = new XElement("WindowWheel", new XAttribute("inner", Rings.Inner),
                new XAttribute("outer", Rings.Outer), new XAttribute("useShortcuts", UseShortcuts),
                new XAttribute("theme", Theme.IsDark ? "dark" : "light"),
                new XElement("Hotkeys", new XAttribute("modifiers", Hotkeys.Modifiers),
                    new XAttribute("open", Hotkeys.OpenKey)),
                Shortcuts.Select(item => new XElement("Shortcut", new XAttribute("path", item.FilePath),
                    new XAttribute("name", item.Name))));
            // Keep the previous file intact if writing or replacing the new one fails.
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                root.Save(temp);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
