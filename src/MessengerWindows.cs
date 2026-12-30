using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading;

namespace WindowWheel
{
    // Tray clients can keep their real main window hidden for hours. Enumerate it
    // separately so ordinary window mode still lists only visible task windows.
    internal static class MessengerWindows
    {
        internal enum Client { Other, WeChat, QQ, WeCom }
        internal enum Result { NotRunning, Restored, Background, Unavailable }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        private class ShellLink { }

        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellLinkW
        {
            [PreserveSig] int GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path,
                int capacity, IntPtr findData, uint flags);
        }

        internal static string Target(string file)
        {
            if (!file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return file;
            // Read the link without invoking Resolve or showing a search prompt.
            object link = null;
            try
            {
                link = new ShellLink();
                ((IPersistFile)link).Load(file, 0);
                var path = new StringBuilder(32768);
                if (((IShellLinkW)link).GetPath(path, path.Capacity, IntPtr.Zero, 0) == 0)
                    return path.ToString();
            }
            catch (COMException) { }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            finally { if (link != null) Marshal.ReleaseComObject(link); }
            return null;
        }

        internal static Client Identify(string path)
        {
            if (String.IsNullOrEmpty(path)) return Client.Other;
            switch (Path.GetFileName(path).ToLowerInvariant())
            {
                case "weixin.exe": case "wechat.exe": return Client.WeChat;
                case "qq.exe": case "qqnt.exe": return Client.QQ;
                case "wxwork.exe": case "wecom.exe": return Client.WeCom;
                default: return Client.Other;
            }
        }

        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref int size);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rect rect);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string caption);

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect { internal int Left, Top, Right, Bottom; }

        private static string ImagePath(int pid)
        {
            IntPtr process = OpenProcess(0x1000, false, pid); // PROCESS_QUERY_LIMITED_INFORMATION
            if (process == IntPtr.Zero) return null;
            try
            {
                var path = new StringBuilder(32768);
                int size = path.Capacity;
                return QueryFullProcessImageName(process, 0, path, ref size) ? path.ToString() : null;
            }
            finally { CloseHandle(process); }
        }

        private static bool SamePath(string a, string b)
        {
            return String.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        internal static Result TryRestore(string file, Action dismiss = null, Func<uint, bool> openTray = null)
        {
            string target = Target(file);
            Client client = Identify(target);
            if (client == Client.Other) return Result.NotRunning;

            var ids = new HashSet<uint>();
            bool inaccessible = false;
            int session;
            using (var current = Process.GetCurrentProcess()) session = current.SessionId;
            foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(target)))
            using (process)
            {
                try
                {
                    if (process.SessionId != session || process.HasExited) continue;
                    string path = ImagePath(process.Id);
                    if (path == null) inaccessible = true;
                    else if (SamePath(path, target)) ids.Add((uint)process.Id);
                }
                catch (InvalidOperationException) { } // Exited while enumerating.
                catch (Win32Exception) { inaccessible = true; }
            }
            if (ids.Count == 0) return inaccessible ? Result.Unavailable : Result.NotRunning;

            IntPtr best = FindMainWindow(client, ids);
            uint owner;
            if (best == IntPtr.Zero || Native.GetWindowThreadProcessId(best, out owner) == 0 ||
                !ids.Contains(owner) || !SamePath(ImagePath((int)owner), target) || Native.IsHungAppWindow(best))
                return Result.Unavailable;
            if (!Native.IsWindowVisible(best) && (client == Client.WeChat || client == Client.QQ))
            {
                var cls = new StringBuilder(128);
                Native.GetClassName(best, cls, cls.Capacity);
                bool needsTray = client == Client.QQ ? cls.ToString() == "Chrome_WidgetWin_1" :
                    cls.ToString() != "WeChatMainWndForPC";
                if (needsTray)
                {
                    // SW_SHOW can expose the frame without resuming the client's controls.
                    if (dismiss != null) dismiss();
                    bool invoked = openTray != null ? openTray(owner) : MessengerTray.TryInvoke(client, owner);
                    return invoked ? FocusFromTray(client, owner, best) : Result.Unavailable;
                }
            }
            return Restore(best);
        }

        private static Result FocusFromTray(Client client, uint owner, IntPtr window)
        {
            var process = new HashSet<uint> { owner };
            for (int i = 0; i <= 40; i++)
            {
                if (i > 0) Thread.Sleep(15);
                // QQ preloads several windows with identical titles. Follow the
                // window the client actually showed rather than forcing one open.
                if (client == Client.QQ && !Native.IsWindowVisible(window) && i % 4 == 0)
                    window = FindMainWindow(client, process);
                if (window == IntPtr.Zero || !Native.IsWindowVisible(window) || Native.IsIconic(window)) continue;
                uint pid;
                if (Native.GetWindowThreadProcessId(window, out pid) == 0 || pid != owner ||
                    Native.IsHungAppWindow(window)) return Result.Unavailable;
                return Focus(window);
            }
            return Result.Unavailable;
        }

        internal static IntPtr FindMainWindow(Client client, HashSet<uint> ids)
        {
            IntPtr best = IntPtr.Zero;
            int highest = 0;
            var buffer = new StringBuilder(256);
            Native.EnumWindows(delegate(IntPtr window, IntPtr unused) {
                uint pid;
                Native.GetWindowThreadProcessId(window, out pid);
                if (!ids.Contains(pid) || Native.GetWindow(window, 4) != IntPtr.Zero) return true;
                int ex = Native.GetWindowLong(window, Native.GWL_EXSTYLE);
                if ((ex & (Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE)) != 0) return true;
                int cloaked;
                if (Native.DwmGetWindowAttribute(window, 14, out cloaked, sizeof(int)) == 0 && cloaked != 0)
                    return true;
                Rect rect;
                if (!GetWindowRect(window, out rect)) return true;
                Native.GetClassName(window, buffer, buffer.Capacity);
                string cls = buffer.ToString();
                Native.GetWindowText(window, buffer, buffer.Capacity);
                string caption = buffer.ToString().Trim();
                int score = Rank(client, cls, caption, rect.Right-rect.Left, rect.Bottom-rect.Top,
                    Native.GetWindowLong(window, Native.GWL_STYLE), Native.IsIconic(window));
                if (score == 0) return true;
                if (Native.IsWindowVisible(window)) score += 100;
                else if (client == Client.QQ && cls == "Chrome_WidgetWin_1")
                {
                    // QQ keeps several preloaded QQ windows. Its tray-hidden main
                    // window also hides the renderer; preloaded views leave it shown.
                    IntPtr view = FindWindowEx(window, IntPtr.Zero, "Chrome_RenderWidgetHostHWND", null);
                    if (view != IntPtr.Zero && (Native.GetWindowLong(view, Native.GWL_STYLE) & 0x10000000) == 0)
                        score += 5;
                }
                if (score > highest) { highest = score; best = window; }
                return true;
            }, IntPtr.Zero);
            return best;
        }

        internal static int Rank(Client client, string cls, string title, int width, int height, int style, bool minimized)
        {
            if (client == Client.WeChat && cls == "WeChatMainWndForPC") return 40;
            if (client == Client.WeCom && cls == "WeWorkWindow") return 40;
            // A small login dialog can have the same title and Qt class as the
            // main window. Iconic windows have a small system-defined rectangle.
            if (cls.IndexOf("Login", StringComparison.OrdinalIgnoreCase) >= 0 ||
                (!minimized && (width < 400 || height < 300))) return 0;
            if (client == Client.WeChat && (title == "微信" || title == "Weixin" || title == "WeChat"))
            {
                if ((style & 0x40000) == 0) return 0; // WS_THICKFRAME
                if (cls.StartsWith("Qt", StringComparison.Ordinal) && cls.EndsWith("QWindowIcon", StringComparison.Ordinal))
                    return 30;
                return 10;
            }
            if (client == Client.QQ && (title == "QQ" || title == "腾讯QQ" || title == "QQNT") &&
                (cls == "Chrome_WidgetWin_1" || cls == "TXGuiFoundation")) return 30;
            return 0;
        }

        private static Result Restore(IntPtr window)
        {
            if (Native.IsIconic(window)) Native.ShowWindowAsync(window, 9); // SW_RESTORE
            else if (!Native.IsWindowVisible(window)) Native.ShowWindowAsync(window, 5); // SW_SHOW
            // Wait briefly for the other UI thread, never block on its message loop.
            for (int i = 0; i < 12 && (!Native.IsWindowVisible(window) || Native.IsIconic(window)); i++)
                Thread.Sleep(8);
            if (!Native.IsWindowVisible(window) || Native.IsIconic(window)) return Result.Unavailable;
            return Focus(window);
        }

        private static Result Focus(IntPtr window)
        {
            if (!Native.IsWindowEnabled(window))
            {
                IntPtr dialog = Native.GetLastActivePopup(window);
                if (dialog == window || !Native.IsWindowVisible(dialog) || !Native.IsWindowEnabled(dialog))
                    return Result.Unavailable;
                window = dialog;
            }
            return Native.GetForegroundWindow() == window || Native.SetForegroundWindow(window)
                ? Result.Restored : Result.Background;
        }
    }
}
