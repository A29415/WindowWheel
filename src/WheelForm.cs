using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WindowWheel
{
    internal sealed class WheelForm : Form, IMessageFilter
    {
        private readonly Preview preview = new Preview();
        private readonly WheelFrame frame = new WheelFrame();
        private readonly Timer hover = new Timer { Interval = 400 };
        private readonly TitleTip tip = new TitleTip();
        private Point pointer;
        private bool titleClipped;
        private readonly uint pid;
        private List<WindowEntry> entries;
        private WheelLayout layout;
        private int selected = -1, pressed = -1, pressedPage, hoverPage;
        private Point origin;
        private Rectangle workArea;
        private uint dpi;
        private bool closing;
        private Keys heldModifiers, heldOpenKey;
        private bool pressedSwitch, hoverSwitch;
        private int hotkeyId;
        [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hwnd, int id, int modifiers, Keys key);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        internal event Action<string> Report;
        internal WheelSettings Settings { get; private set; }
        internal bool ShowingShortcuts { get; private set; }
        internal List<WindowEntry> CurrentWindows() { return WindowEntry.Collect(pid); }

        internal WheelForm(Icon icon)
        {
            Settings = new WheelSettings();
            using (Process p = Process.GetCurrentProcess()) pid = (uint)p.Id;
            Icon = icon;
            Cursor = Cursors.Arrow;
            FormBorderStyle = FormBorderStyle.None;
            Text = "窗口轮盘";
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            TopMost = true;
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint, true);
            hover.Tick += delegate {
                hover.Stop();
                if (Visible && layout != null && selected >= 0 && titleClipped && layout.Hit(pointer) == selected)
                    tip.Present(this, entries[selected].Title, PointToScreen(pointer), workArea, dpi);
            };
            Application.AddMessageFilter(this);
        }

        // Consume our own shortcut messages before TranslateMessage generates
        // WM_CHAR (e.g. Tab or Space), which would otherwise dismiss the popup.
        bool IMessageFilter.PreFilterMessage(ref Message message)
        {
            return layout != null && IsHandleCreated && message.HWnd == Handle && ConsumeKey(message);
        }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_TOOLWINDOW; return cp; }
        }

        internal void Configure(WheelSettings next, Action persist = null)
        {
            WheelHotkeys keys = next.Hotkeys;
            bool changed = keys.OpenKey != Settings.Hotkeys.OpenKey || keys.Modifiers != Settings.Hotkeys.Modifiers;
            // Register before saving. Another application may already own the combination.
            int pending = 0;
            if (changed && !keys.IsMouse)
            {
                pending = hotkeyId == 1 ? 2 : 1;
                if (!RegisterHotKey(Handle, pending, keys.RegistrationFlags, keys.OpenKey))
                    throw new InvalidOperationException("无法使用 " + keys.OpenLabel + "，可能已被占用。请更换打开轮盘的快捷键。");
            }
            try { if (persist != null) persist(); }
            catch
            {
                if (pending != 0) UnregisterHotKey(Handle, pending);
                throw;
            }
            if (changed)
            {
                if (hotkeyId != 0) UnregisterHotKey(Handle, hotkeyId);
                hotkeyId = pending;
            }
            Cancel();
            Settings = next;
        }

        private void StopTrackingKeys()
        {
            heldModifiers = heldOpenKey = Keys.None;
            Application.Idle -= CheckOpeningKeys;
        }

        private void CheckOpeningKeys(object sender, EventArgs e)
        {
            // A quick key-up may have gone to the previously focused window.
            Application.Idle -= CheckOpeningKeys;
            heldModifiers &= WheelHotkeys.HeldModifiers();
            if (heldOpenKey != Keys.None && !WheelHotkeys.IsDown(heldOpenKey)) heldOpenKey = Keys.None;
        }

        private bool ConsumeKey(Message message)
        {
            if (layout == null) return false;
            bool up = message.Msg == 0x101 || message.Msg == 0x105;
            if (!up && message.Msg != 0x100 && message.Msg != 0x104) return false;
            Keys key = (Keys)message.WParam.ToInt32();
            Keys modifier = WheelHotkeys.ModifierFor(key);
            if ((heldModifiers & modifier) != 0)
            {
                if (up) heldModifiers &= ~modifier;
                return true;
            }
            if (key == Keys.None) return false;
            if (key == heldOpenKey)
            {
                if (up) heldOpenKey = Keys.None;
                return true;
            }
            if (key != Settings.Hotkeys.SwitchKey) return false;
            // WM_KEYDOWN bit 30 distinguishes the first press from auto-repeat.
            if (!up && !Capture && (message.LParam.ToInt64() & 0x40000000) == 0) SwitchContent();
            return true;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x312) // WM_HOTKEY
            {
                if (hotkeyId != 0 && m.WParam == (IntPtr)hotkeyId && layout == null)
                    OpenAt(Cursor.Position, true);
                return;
            }
            if (ConsumeKey(m)) return;
            // Consume both halves of a right click, including the second press
            // of a double click, before WinForms takes capture or opens a menu.
            if (layout != null && (m.Msg == Chord.RightDown || m.Msg == Chord.RightDoubleClick ||
                m.Msg == Chord.RightUp || m.Msg == 0x7b))
            {
                if (m.Msg == Chord.RightDown || m.Msg == Chord.RightDoubleClick)
                {
                    long xy=m.LParam.ToInt64();
                    if (!layout.Contains(new Point((short)xy,(short)(xy>>16)))) Cancel();
                }
                return;
            }
            // Releasing the opening gesture must leave the wheel alone.
            if (layout != null && (m.Msg == MouseTrigger.DismissMessage ||
                m.Msg == 0x100 || m.Msg == 0x104 || m.Msg == 0x102 || m.Msg == 0x10d ||
                MouseTrigger.DismissesWheel(m.Msg)))
            {
                Cancel();
                return;
            }
            // A borderless popup has no system menu. Treat close as dismissal so
            // the mouse hook can keep posting to the same native window.
            if (m.Msg == 0x10 || (m.Msg == 0x112 && (m.WParam.ToInt64() & 0xfff0) == 0xf060))
            {
                Cancel();
                return;
            }
            if (m.Msg == MouseTrigger.OpenMessage || m.Msg == MouseTrigger.PressMessage)
            {
                // Two fast presses may both be queued before Show().
                // Only the first one should enumerate windows and place the wheel.
                Point where=new Point(m.WParam.ToInt32(),m.LParam.ToInt32());
                if (layout != null)
                {
                    if (!layout.Contains(PointToClient(where))) Cancel();
                }
                else if (m.Msg == MouseTrigger.OpenMessage)
                {
                    OpenAt(where, true);
                }
                return;
            }
            base.WndProc(ref m);
        }

        internal void OpenAt(Point point, bool fromShortcut = false)
        {
            Open(point, Settings.Entries(pid, Settings.UseShortcuts), fromShortcut);
        }

        internal void Open(Point point, List<WindowEntry> windows, bool fromShortcut = false)
        {
            StopTrackingKeys();
            ShowingShortcuts = Settings.UseShortcuts;
            if (fromShortcut)
            {
                heldModifiers = Settings.Hotkeys.Modifiers;
                if (!Settings.Hotkeys.IsMouse) heldOpenKey = Settings.Hotkeys.OpenKey;
            }
            ClearPage();
            origin = point;
            workArea = Screen.FromPoint(point).WorkingArea;
            uint y;
            if (Native.GetDpiForMonitor(Native.MonitorFromPoint(point, 2), 0, out dpi, out y) != 0) dpi = 96;
            entries = windows;
            SetPage(0);
            if (!Visible) Show();
            frame.Place(this,layout);
            Native.SetForegroundWindow(Handle);
            Activate();
            if (fromShortcut) Application.Idle += CheckOpeningKeys;
            if (layout != null && layout.Contains(PointToClient(Cursor.Position))) Cursor.Current = Cursors.Arrow;
        }

        private void SwitchContent()
        {
            // Only this invocation changes. Re-enumerate windows on every return.
            bool next = !ShowingShortcuts;
            var replacement = Settings.Entries(pid, next);
            ClearPage();
            ShowingShortcuts = next;
            entries = replacement;
            SetPage(0);
            frame.Place(this, layout);
            TrackPointer(PointToClient(Cursor.Position));
        }

        private void SetPage(int page)
        {
            ResetTip();
            preview.Dispose();
            pressed = selected = -1;
            pressedPage = hoverPage = 0;
            pressedSwitch = hoverSwitch = false;
            layout = new WheelLayout(entries.Count, page, origin, workArea, dpi, Settings.Rings);
            if (Bounds != layout.Bounds || Region == null)
            {
                Bounds = layout.Bounds;
                using (var path = new GraphicsPath())
                {
                    int inset = Math.Max(2, (int)Math.Round(2*layout.Scale));
                    path.AddEllipse(inset, inset, layout.Diameter-2*inset, layout.Diameter-2*inset);
                    Region = new Region(path);
                }
            }
            Invalidate();
        }

        private void ResetTip()
        {
            hover.Stop();
            tip.Hide();
            titleClipped = false;
        }

        private void Highlight(int index, int pageStep = 0, bool onSwitch = false)
        {
            if (index == selected && hoverPage == pageStep && hoverSwitch == onSwitch) return;
            hoverPage = pageStep;
            hoverSwitch = onSwitch;
            ResetTip();
            selected = index;
            preview.Set(Handle, index < 0 ? null : entries[index], WheelPainter.PreviewBounds(layout));
            if (index >= 0) hover.Start();
            Invalidate();
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            if (layout != null && Visible) frame.Place(this,layout);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (layout != null)
                titleClipped = WheelPainter.Draw(e.Graphics, layout, entries, selected, preview.Available, hoverPage,
                    ShowingShortcuts, hoverSwitch);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (layout == null) return;
            if (layout.Contains(e.Location)) Cursor.Current = Cursors.Arrow;
            TrackPointer(e.Location);
        }

        private void TrackPointer(Point point)
        {
            pointer = point;
            Highlight(layout.Hit(point), layout.PageStep(point), layout.HitSwitch(point));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (layout != null) Highlight(-1);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (layout == null) return;
            if (!layout.Contains(e.Location) || e.Button != MouseButtons.Left) { Cancel(); return; }
            pressedPage = layout.PageStep(e.Location);
            pressedSwitch = layout.HitSwitch(e.Location);
            pressed = layout.Hit(e.Location);
            if (!pressedSwitch && pressedPage == 0 && pressed < 0) Cancel();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (layout == null) return;
            int hit = layout.Hit(e.Location);
            if (e.Button == MouseButtons.Left && pressedSwitch && layout.HitSwitch(e.Location))
                SwitchContent();
            else if (e.Button == MouseButtons.Left && pressedPage != 0 && layout.PageStep(e.Location) == pressedPage)
            {
                SetPage(layout.Page + pressedPage);
                pointer = e.Location;
                Highlight(-1, layout.PageStep(pointer));
            }
            else if (e.Button == MouseButtons.Left && hit >= 0 && pressed == hit)
                Finish(entries[hit]);
            else Cancel();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (ConsumeKey(msg)) return true;
            if (layout != null) { Cancel(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }
        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            Cancel();
        }
        internal void Cancel() { Finish(null); }

        private void HideWheel()
        {
            frame.Hide();
            Hide();
        }

        private void Finish(WindowEntry target)
        {
            if (closing || layout == null) return;
            StopTrackingKeys();
            closing = true;
            AppShortcut shortcut = target == null ? null : target.Shortcut;
            string warning = null;
            bool success;
            try
            {
                ResetTip();
                Capture = false;
                preview.Dispose();
                // Foreground permission belongs to the clicked window until we hide it.
                success = shortcut != null ? shortcut.Launch(HideWheel, message => warning = message) :
                    target == null || target.Activate();
                if (Visible) HideWheel();
                ClearPage();
            }
            finally { closing = false; }
            if (!success && warning == null)
                warning = shortcut != null ? "无法打开「" + shortcut.Name + "」。请在设置中检查快捷方式是否有效。"
                    : "目标窗口已关闭，或 Windows 未允许将它切到前台。";
            if (warning != null && Report != null) Report(warning);
        }

        private void ClearPage()
        {
            preview.Dispose();
            layout = null;
            if (entries != null)
            {
                foreach (var item in entries) item.Dispose();
                entries = null;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Application.RemoveMessageFilter(this);
                if (hotkeyId != 0 && IsHandleCreated) UnregisterHotKey(Handle, hotkeyId);
                hotkeyId = 0;
                StopTrackingKeys();
                hover.Dispose();
                tip.Dispose();
                frame.Dispose();
                ClearPage();
            }
            base.Dispose(disposing);
        }
    }
}
