using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace WindowWheel
{
    internal static class Native
    {
        internal const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
        internal const int WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000, WS_EX_NOACTIVATE = 0x8000000;
        internal const int WM_GETICON = 0x7f;
        internal delegate bool EnumProc(IntPtr window, IntPtr param);
        [DllImport("user32.dll")] internal static extern bool EnumWindows(EnumProc callback, IntPtr param);
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern bool IsWindowEnabled(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern bool IsHungAppWindow(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);
        [DllImport("user32.dll")] internal static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] internal static extern IntPtr GetLastActivePopup(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] internal static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int max);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] internal static extern int GetClassName(IntPtr hwnd, StringBuilder text, int max);
        [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern bool ShowWindowAsync(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] internal static extern IntPtr MonitorFromPoint(Point point, uint mode);
        [DllImport("shcore.dll")] internal static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        internal static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);
        [DllImport("user32.dll", EntryPoint="GetClassLongPtrW")] static extern IntPtr GetClassLong64(IntPtr hwnd, int index);
        [DllImport("user32.dll", EntryPoint="GetClassLongW")] static extern IntPtr GetClassLong32(IntPtr hwnd, int index);
        internal static IntPtr ClassIcon(IntPtr hwnd, int index)
        { return IntPtr.Size == 8 ? GetClassLong64(hwnd, index) : GetClassLong32(hwnd, index); }
        [DllImport("user32.dll")] internal static extern IntPtr CopyIcon(IntPtr icon);
        [DllImport("user32.dll")] internal static extern bool DestroyIcon(IntPtr icon);
        [DllImport("dwmapi.dll")] internal static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);
        [DllImport("dwmapi.dll")] internal static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr source, out IntPtr thumb);
        [DllImport("dwmapi.dll")] internal static extern int DwmUnregisterThumbnail(IntPtr thumb);
        [DllImport("dwmapi.dll")] internal static extern int DwmQueryThumbnailSourceSize(IntPtr thumb, out Size size);
        [DllImport("dwmapi.dll")] internal static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref ThumbnailProps props);
        [StructLayout(LayoutKind.Sequential)]
        internal struct ThumbnailProps
        {
            internal uint Flags;
            internal int Left, Top, Right, Bottom;
            internal int SourceLeft, SourceTop, SourceRight, SourceBottom;
            internal byte Opacity;
            internal int Visible, ClientOnly;
        }
    }

    internal sealed class WindowEntry : IDisposable
    {
        internal readonly string Title;
        internal readonly IntPtr Handle;
        internal readonly uint Pid;
        internal readonly bool Minimized;
        internal readonly AppShortcut Shortcut;
        private Bitmap image;
        internal WindowEntry(IntPtr handle, uint pid, string title, bool minimized)
        { Handle = handle; Pid = pid; Title = title; Minimized = minimized; }

        internal WindowEntry(AppShortcut shortcut) : this(IntPtr.Zero, 0, shortcut.Name, false)
        { Shortcut = shortcut; }

        // Shared by window mode and shortcut activation. Only consider user-facing
        // windows, never tray message hosts, tooltips or another desktop.
        internal static string TaskTitle(IntPtr h, StringBuilder text)
        {
            if (!Native.IsWindowVisible(h) || h == Native.GetShellWindow()) return null;
            int style = Native.GetWindowLong(h, Native.GWL_EXSTYLE);
            bool app = (style & Native.WS_EX_APPWINDOW) != 0;
            if ((style & Native.WS_EX_TOOLWINDOW) != 0 ||
                (!app && ((style & Native.WS_EX_NOACTIVATE) != 0 || Native.GetWindow(h, 4) != IntPtr.Zero))) return null;
            int cloaked;
            if (Native.DwmGetWindowAttribute(h, 14, out cloaked, sizeof(int)) == 0 && cloaked != 0) return null;
            Native.GetClassName(h, text, text.Capacity);
            string type = text.ToString();
            if (type == "Progman" || type == "WorkerW" || type == "Shell_TrayWnd" ||
                type == "Shell_SecondaryTrayWnd" || type == "Windows.UI.Core.CoreWindow") return null;
            while (Native.GetWindowText(h, text, text.Capacity) == text.Capacity-1 && text.Capacity < 32768)
                text.EnsureCapacity(Math.Min(32768,text.Capacity*2));
            string title = text.ToString().Trim();
            if (title.Length == 0 && !app) return null;
            return title.Length == 0 ? type : title;
        }

        internal static List<WindowEntry> Collect(uint excludePid)
        {
            var result = new List<WindowEntry>();
            var text = new StringBuilder(1024);
            Native.EnumWindows(delegate(IntPtr h, IntPtr unused) {
                uint pid;
                if (Native.GetWindowThreadProcessId(h, out pid) == 0 || pid == excludePid) return true;
                string title = TaskTitle(h, text);
                if (title != null) result.Add(new WindowEntry(h, pid, title, Native.IsIconic(h)));
                return true;
            }, IntPtr.Zero);
            return result;
        }

        internal bool Exists()
        {
            uint pid;
            return Native.GetWindowThreadProcessId(Handle, out pid) != 0 && pid == Pid && Native.IsWindowVisible(Handle);
        }

        internal bool Activate()
        {
            if (!Exists()) return false;
            IntPtr target = Handle;
            if (Native.IsIconic(Handle)) Native.ShowWindowAsync(Handle, 9); // SW_RESTORE
            if (!Native.IsWindowEnabled(Handle))
            {
                IntPtr popup = Native.GetLastActivePopup(Handle);
                if (Native.IsWindowVisible(popup)) target = popup;
            }
            return Native.SetForegroundWindow(target) || Native.GetForegroundWindow() == target;
        }

        internal Bitmap Image
        {
            get
            {
                if (image == null) image = Shortcut == null ? ReadIcon() ?? SystemIcons.Application.ToBitmap() : Shortcut.ReadIcon();
                return image;
            }
        }

        private bool? lightIcon;
        private bool darkIcon;
        internal bool NeedsBackdrop(bool darkSurface)
        {
            if (!lightIcon.HasValue)
            {
                Bitmap bitmap = Image;
                int step = Math.Max(1, Math.Max(bitmap.Width,bitmap.Height)/32);
                int white = 0, dark = 0, visible = 0;
                for (int y=0; y<bitmap.Height; y+=step)
                for (int x=0; x<bitmap.Width; x+=step)
                {
                    Color color = bitmap.GetPixel(x,y);
                    visible += color.A;
                    if (color.R >= 200 && color.G >= 200 && color.B >= 200) white += color.A;
                    if (color.R <= 95 && color.G <= 95 && color.B <= 105) dark += color.A;
                }
                lightIcon = visible > 0 && white >= .72 * visible;
                darkIcon = visible > 0 && dark >= .72 * visible;
            }
            return darkSurface ? darkIcon : lightIcon.Value;
        }

        private Bitmap ReadIcon()
        {
            if (!Exists()) return null;
            IntPtr raw = IntPtr.Zero;
            if (!Native.IsHungAppWindow(Handle))
            {
                // Never let a hung window stall the entire wheel.
                foreach (int kind in new[] { 1, 2, 0 })
                {
                    if (Native.SendMessageTimeout(Handle, Native.WM_GETICON, (IntPtr)kind, IntPtr.Zero,
                        0x23, 20, out raw) == IntPtr.Zero) { raw = IntPtr.Zero; break; }
                    if (raw != IntPtr.Zero) break;
                }
            }
            if (raw == IntPtr.Zero) raw = Native.ClassIcon(Handle, -14);
            if (raw == IntPtr.Zero) raw = Native.ClassIcon(Handle, -34);
            IntPtr copy = raw == IntPtr.Zero ? IntPtr.Zero : Native.CopyIcon(raw);
            if (copy == IntPtr.Zero) return null;
            try { using (Icon icon = Icon.FromHandle(copy)) return icon.ToBitmap(); }
            catch (ArgumentException) { return null; }
            catch (ExternalException) { return null; }
            finally { Native.DestroyIcon(copy); }
        }

        public void Dispose() { if (image != null) { image.Dispose(); image = null; } }
    }

    // DWM draws directly into the wheel window. No screenshots or files are produced.
    internal sealed class Preview : IDisposable
    {
        private IntPtr thumbnail;
        internal bool Available { get { return thumbnail != IntPtr.Zero; } }

        internal void Set(IntPtr destination, WindowEntry entry, Rectangle bounds)
        {
            Dispose();
            if (entry == null || entry.Shortcut != null || !entry.Exists() ||
                Native.DwmRegisterThumbnail(destination, entry.Handle, out thumbnail) != 0)
            { thumbnail = IntPtr.Zero; return; }
            Size size;
            if (Native.DwmQueryThumbnailSourceSize(thumbnail, out size) != 0 || size.Width < 1 || size.Height < 1)
            { Dispose(); return; }
            double scale = Math.Min((double)bounds.Width / size.Width, (double)bounds.Height / size.Height);
            int w = Math.Max(1, (int)Math.Round(size.Width * scale)), h = Math.Max(1, (int)Math.Round(size.Height * scale));
            int x = bounds.Left + (bounds.Width - w) / 2, y = bounds.Top + (bounds.Height - h) / 2;
            var props = new Native.ThumbnailProps { Flags = 1 | 8, Left = x, Top = y, Right = x+w, Bottom = y+h, Visible = 1 };
            if (Native.DwmUpdateThumbnailProperties(thumbnail, ref props) != 0) Dispose();
        }
        public void Dispose()
        {
            if (thumbnail != IntPtr.Zero) { Native.DwmUnregisterThumbnail(thumbnail); thumbnail = IntPtr.Zero; }
        }
    }
}
