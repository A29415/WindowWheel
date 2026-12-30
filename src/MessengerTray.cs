using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Automation;
using Client = WindowWheel.MessengerWindows.Client;

namespace WindowWheel
{
    internal static class MessengerTray
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct IconId
        {
            internal int Size;
            internal IntPtr Window;
            internal uint Id;
            internal Guid Guid;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect { internal int Left, Top, Right, Bottom; }

        [DllImport("shell32.dll")]
        private static extern int Shell_NotifyIconGetRect(ref IconId icon, out Rect rect);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);

        private static string ClassName(IntPtr window)
        {
            var text = new StringBuilder(128);
            Native.GetClassName(window, text, text.Capacity);
            return text.ToString();
        }

        private static bool BelongsTo(IntPtr window, uint owner)
        {
            uint pid;
            return Native.GetWindowThreadProcessId(window, out pid) != 0 && pid == owner;
        }

        private static readonly string[] WeChatNames = { "微信", "Weixin", "WeChat" };
        private static readonly string[] QqNames = { "QQ", "腾讯QQ", "QQNT" };

        internal static bool IsIconName(Client app, string name)
        {
            if (String.IsNullOrEmpty(name) || (app != Client.QQ && app != Client.WeChat)) return false;
            foreach (string client in app == Client.QQ ? QqNames : WeChatNames)
            {
                if (!name.StartsWith(client, StringComparison.OrdinalIgnoreCase)) continue;
                string suffix = name.Substring(client.Length).TrimStart(' ');
                if (suffix.Length == 0 || "（([:：\r\n".IndexOf(suffix[0]) >= 0) return true;
            }
            return false;
        }

        internal static bool TryInvoke(Client app, uint owner)
        {
            // UI Automation runs outside the wheel's STA. Bound the wait if
            // Explorer is busy and do not invoke a stale icon after a timeout.
            var clock = Stopwatch.StartNew();
            var work = Task.Factory.StartNew(() => InvokeIcon(app, owner, clock));
            try { return work.Wait(900) && work.Result; }
            catch (AggregateException) { return false; } // Explorer or its automation provider disappeared.
        }

        private static bool InvokeIcon(Client app, uint owner, Stopwatch clock)
        {
            IntPtr tray = IntPtr.Zero;
            Native.EnumWindows(delegate(IntPtr h, IntPtr unused) {
                if (!BelongsTo(h, owner)) return true;
                string type = ClassName(h);
                bool match = app == Client.QQ ? type == "Electron_NotifyIconHostWindow" :
                    type.StartsWith("Qt", StringComparison.Ordinal) &&
                    type.EndsWith("TrayIconMessageWindowClass", StringComparison.Ordinal);
                if (!match) return true;
                if (tray != IntPtr.Zero) { tray = IntPtr.Zero; return false; }
                tray = h;
                return true;
            }, IntPtr.Zero);
            if (tray == IntPtr.Zero) return false;

            uint shell;
            if (Native.GetWindowThreadProcessId(Native.GetShellWindow(), out shell) == 0) return false;
            IntPtr bar = FindWindow("Shell_TrayWnd", null);
            if (!BelongsTo(bar, shell)) return false;
            IntPtr area = FindWindowEx(bar, IntPtr.Zero, "TrayNotifyWnd", null);
            if (area == IntPtr.Zero) area = bar;

            // Invoke the registered taskbar button without moving the pointer or
            // injecting a click at screen coordinates. Never select the overflow arrow.
            // Qt uses icon zero. Electron allocates small IDs dynamically, so
            // check a bounded range on this process's notification host only.
            var id = new IconId { Size = Marshal.SizeOf(typeof(IconId)), Window = tray };
            uint limit = app == Client.QQ ? 32u : 1u;
            for (; id.Id < limit && clock.ElapsedMilliseconds < 800; id.Id++)
            {
                Rect rect;
                if (Shell_NotifyIconGetRect(ref id, out rect) != 0 || rect.Left >= rect.Right || rect.Top >= rect.Bottom)
                    continue;
                var icon = FindButton(app, area, shell, rect);
                if (icon == null) icon = FindButton(app, FindWindow("NotifyIconOverflowWindow", null), shell, rect);
                if (icon == null) icon = FindButton(app, FindWindow("TopLevelWindowForOverflowXamlIsland", null), shell, rect);
                object pattern;
                if (icon == null || !icon.TryGetCurrentPattern(InvokePattern.Pattern, out pattern)) continue;
                Rect current;
                if (!BelongsTo(tray, owner) || Shell_NotifyIconGetRect(ref id, out current) != 0 ||
                    !current.Equals(rect) || clock.ElapsedMilliseconds > 800) return false;
                ((InvokePattern)pattern).Invoke();
                return true;
            }
            return false;
        }

        // Query Explorer directly. A full-screen app can obscure the taskbar,
        // in which case hit-testing the desktop would target the wrong window.
        private static AutomationElement FindButton(Client app, IntPtr area, uint shell, Rect rect)
        {
            if (area == IntPtr.Zero || !BelongsTo(area, shell)) return null;
            var root = AutomationElement.FromHandle(area);
            var buttons = root.FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
            foreach (AutomationElement button in buttons)
            {
                var bounds = button.Current.BoundingRectangle;
                if (bounds.Contains((rect.Left + rect.Right) / 2, (rect.Top + rect.Bottom) / 2) &&
                    button.Current.ProcessId == shell && IsIconName(app, button.Current.Name)) return button;
            }
            return null;
        }
    }
}
