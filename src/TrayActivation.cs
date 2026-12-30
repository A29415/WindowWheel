using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Automation;
using Client = WindowWheel.ShortcutActivation.Client;

namespace WindowWheel
{
    internal static class TrayActivation
    {
        internal enum Outcome { Missing, Invoked, Unavailable }
        internal delegate Outcome Invoker(Client app, HashSet<uint> owners, string target);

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

        internal static Outcome Invoke(Client app, HashSet<uint> owners, string target)
        {
            // UI Automation runs outside the wheel's STA. Bound the wait if
            // Explorer is busy and do not invoke a stale icon after a timeout.
            var clock = Stopwatch.StartNew();
            var work = Task.Factory.StartNew(() => InvokeIcon(app, owners, target, clock));
            try { return work.Wait(900) ? work.Result : Outcome.Unavailable; }
            catch (AggregateException) { return Outcome.Unavailable; } // Explorer or its automation provider disappeared.
        }

        // Apps may register their notification icon against a hidden top-level
        // window or a message-only window. Never infer ownership from a tooltip.
        private static List<IntPtr> Hosts(Client app, HashSet<uint> owners)
        {
            var hosts = new List<IntPtr>();
            Native.EnumProc collect = delegate(IntPtr h, IntPtr unused) {
                uint pid;
                if (Native.GetWindowThreadProcessId(h, out pid) == 0 || !owners.Contains(pid)) return true;
                if (app == Client.QQ && ClassName(h) != "Electron_NotifyIconHostWindow") return true;
                if (app == Client.WeChat && !ClassName(h).EndsWith("TrayIconMessageWindowClass", StringComparison.Ordinal))
                    return true;
                hosts.Add(h);
                return true;
            };
            Native.EnumWindows(collect, IntPtr.Zero);
            IntPtr messageOnly = new IntPtr(-3); // HWND_MESSAGE
            IntPtr child = IntPtr.Zero;
            var visited = new HashSet<IntPtr>();
            while ((child = FindWindowEx(messageOnly, child, null, null)) != IntPtr.Zero && visited.Add(child))
                collect(child, IntPtr.Zero);
            return hosts;
        }

        private static IEnumerable<uint> IconIds(Client app)
        {
            yield return 0;
            if (app == Client.WeChat) yield break;
            for (uint id = 1; id < 32; ++id) yield return id;
            // Common resource IDs used by native applications.
            foreach (uint id in new uint[] { 100, 101, 102, 103, 128, 1000, 1001, 1002 })
                yield return id;
        }

        private static Outcome InvokeIcon(Client app, HashSet<uint> owners, string target, Stopwatch clock)
        {
            var hosts = Hosts(app, owners);
            if (hosts.Count == 0) return Outcome.Missing;
            var selected = new IconId();
            var bounds = new Rect();
            // Try each ID across all hosts before moving to the next one. Avoid
            // guessing when an application owns multiple notification icons.
            foreach (uint number in IconIds(app))
            foreach (IntPtr host in hosts)
            {
                if (clock.ElapsedMilliseconds > 500) return Outcome.Unavailable;
                var id = new IconId { Size = Marshal.SizeOf(typeof(IconId)), Window = host, Id = number };
                Rect rect;
                if (Shell_NotifyIconGetRect(ref id, out rect) != 0 || rect.Left >= rect.Right || rect.Top >= rect.Bottom)
                    continue;
                if (selected.Window != IntPtr.Zero) return Outcome.Unavailable;
                selected = id;
                bounds = rect;
            }
            if (selected.Window == IntPtr.Zero) return Outcome.Missing;

            uint shell;
            if (Native.GetWindowThreadProcessId(Native.GetShellWindow(), out shell) == 0) return Outcome.Unavailable;
            IntPtr bar = FindWindow("Shell_TrayWnd", null);
            if (!BelongsTo(bar, shell)) return Outcome.Unavailable;
            IntPtr area = FindWindowEx(bar, IntPtr.Zero, "TrayNotifyWnd", null);
            if (area == IntPtr.Zero) area = bar;

            // Invoke the registered taskbar button without moving the pointer or
            // injecting a click at screen coordinates. Never select the overflow arrow.
            var icon = FindButton(app, area, shell, bounds);
            if (icon == null) icon = FindButton(app, FindWindow("NotifyIconOverflowWindow", null), shell, bounds);
            if (icon == null) icon = FindButton(app, FindWindow("TopLevelWindowForOverflowXamlIsland", null), shell, bounds);
            object pattern;
            if (icon == null || !icon.TryGetCurrentPattern(InvokePattern.Pattern, out pattern)) return Outcome.Unavailable;
            Rect current;
            uint pid;
            if (Native.GetWindowThreadProcessId(selected.Window, out pid) == 0 || !owners.Contains(pid) ||
                !ShortcutActivation.IsTarget(pid, target) || Shell_NotifyIconGetRect(ref selected, out current) != 0 ||
                !current.Equals(bounds) || clock.ElapsedMilliseconds > 800) return Outcome.Unavailable;
            ((InvokePattern)pattern).Invoke();
            return Outcome.Invoked;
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
                if (!bounds.Contains((rect.Left + rect.Right) / 2, (rect.Top + rect.Bottom) / 2) ||
                    button.Current.ProcessId != shell) continue;
                if (app == Client.Other || app == Client.WeCom || IsIconName(app, button.Current.Name)) return button;
            }
            return null;
        }
    }
}
