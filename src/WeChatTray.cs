using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace WindowWheel
{
    internal static class WeChatTray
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

        internal static bool IsIconName(string name)
        {
            if (String.IsNullOrEmpty(name)) return false;
            foreach (string client in new[] { "微信", "Weixin", "WeChat" })
            {
                if (!name.StartsWith(client, StringComparison.OrdinalIgnoreCase)) continue;
                string suffix = name.Substring(client.Length).TrimStart(' ');
                if (suffix.Length == 0 || "（([:：\r\n".IndexOf(suffix[0]) >= 0) return true;
            }
            return false;
        }

        internal static bool TryInvoke(uint owner)
        {
            // UI Automation runs outside the wheel's STA. Bound the wait if
            // Explorer is busy and do not invoke a stale icon after a timeout.
            var clock = Stopwatch.StartNew();
            var work = Task.Factory.StartNew(() => InvokeIcon(owner, clock));
            try { return work.Wait(900) && work.Result; }
            catch (AggregateException) { return false; } // Explorer or its automation provider disappeared.
        }

        private static bool InvokeIcon(uint owner, Stopwatch clock)
        {
            IntPtr tray = IntPtr.Zero;
            Native.EnumWindows(delegate(IntPtr h, IntPtr unused) {
                if (!BelongsTo(h, owner)) return true;
                string type = ClassName(h);
                if (!type.StartsWith("Qt", StringComparison.Ordinal) ||
                    !type.EndsWith("TrayIconMessageWindowClass", StringComparison.Ordinal)) return true;
                if (tray != IntPtr.Zero) { tray = IntPtr.Zero; return false; }
                tray = h;
                return true;
            }, IntPtr.Zero);
            if (tray == IntPtr.Zero) return false;

            // Qt creates a dedicated window for each icon, with icon ID zero.
            var id = new IconId { Size = Marshal.SizeOf(typeof(IconId)), Window = tray };
            Rect rect;
            if (Shell_NotifyIconGetRect(ref id, out rect) != 0 || rect.Left >= rect.Right || rect.Top >= rect.Bottom)
                return false;
            uint shell;
            if (Native.GetWindowThreadProcessId(Native.GetShellWindow(), out shell) == 0) return false;
            IntPtr bar = FindWindow("Shell_TrayWnd", null);
            if (!BelongsTo(bar, shell)) return false;
            IntPtr area = FindWindowEx(bar, IntPtr.Zero, "TrayNotifyWnd", null);
            if (area == IntPtr.Zero) area = bar;

            // Invoke the registered taskbar button without moving the pointer or
            // injecting a click at screen coordinates. Never select the overflow arrow.
            var icon = FindButton(area, shell, rect);
            if (icon == null) icon = FindButton(FindWindow("NotifyIconOverflowWindow", null), shell, rect);
            if (icon == null) icon = FindButton(FindWindow("TopLevelWindowForOverflowXamlIsland", null), shell, rect);
            object pattern;
            if (icon == null || !icon.TryGetCurrentPattern(InvokePattern.Pattern, out pattern))
                return false;
            Rect current;
            if (!BelongsTo(tray, owner) || Shell_NotifyIconGetRect(ref id, out current) != 0 ||
                !current.Equals(rect) || clock.ElapsedMilliseconds > 800) return false;
            ((InvokePattern)pattern).Invoke();
            return true;
        }

        // Query Explorer directly. A full-screen app can obscure the taskbar,
        // in which case hit-testing the desktop would target the wrong window.
        private static AutomationElement FindButton(IntPtr area, uint shell, Rect rect)
        {
            if (area == IntPtr.Zero || !BelongsTo(area, shell)) return null;
            var root = AutomationElement.FromHandle(area);
            var buttons = root.FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
            foreach (AutomationElement button in buttons)
            {
                var bounds = button.Current.BoundingRectangle;
                if (bounds.Contains((rect.Left + rect.Right) / 2, (rect.Top + rect.Bottom) / 2) &&
                    button.Current.ProcessId == shell && IsIconName(button.Current.Name)) return button;
            }
            return null;
        }
    }
}
