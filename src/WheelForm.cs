using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WindowWheel
{
    internal sealed class WheelForm : Form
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
        private bool openingControlHeld;
        internal event Action<string> Report;
        internal WheelSettings Settings = new WheelSettings();
        internal List<WindowEntry> CurrentWindows() { return WindowEntry.Collect(pid); }

        internal WheelForm(Icon icon)
        {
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
        }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_TOOLWINDOW; return cp; }
        }

        private void StopTrackingControl()
        {
            openingControlHeld = false;
            Application.Idle -= CheckOpeningControl;
        }

        private void CheckOpeningControl(object sender, EventArgs e)
        {
            // A fast release may have gone to the previously focused window.
            // Let queued Ctrl messages drain before checking the physical state.
            Application.Idle -= CheckOpeningControl;
            if ((Native.GetAsyncKeyState((int)Keys.ControlKey) & 0x8000) == 0)
                openingControlHeld = false;
        }

        private bool ConsumeOpeningControl(int message, IntPtr key)
        {
            if (!openingControlHeld || (key != (IntPtr)Keys.ControlKey &&
                key != (IntPtr)Keys.LControlKey && key != (IntPtr)Keys.RControlKey)) return false;
            if (message == 0x101 || message == 0x105) // WM_KEYUP / WM_SYSKEYUP
            {
                StopTrackingControl();
                return true;
            }
            return message == 0x100 || message == 0x104; // including every auto-repeat
        }

        protected override void WndProc(ref Message m)
        {
            if (ConsumeOpeningControl(m.Msg,m.WParam)) return;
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
            // Key-up (notably the opening Ctrl release) must leave the wheel alone.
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
                // Two fast Ctrl+right presses may both be queued before Show().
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
            if (Settings.UseShortcuts && Settings.Shortcuts.Count == 0)
            {
                if (Report != null) Report("请右键单击托盘图标，打开「设置」添加快捷方式。");
                return;
            }
            Open(point, Settings.Entries(pid), fromShortcut);
        }

        internal void Open(Point point, List<WindowEntry> windows, bool fromShortcut = false)
        {
            StopTrackingControl();
            openingControlHeld = fromShortcut;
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
            if (openingControlHeld) Application.Idle += CheckOpeningControl;
            if (layout != null && layout.Contains(PointToClient(Cursor.Position))) Cursor.Current = Cursors.Arrow;
        }

        private void SetPage(int page)
        {
            ResetTip();
            preview.Dispose();
            pressed = selected = -1;
            pressedPage = hoverPage = 0;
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

        private void Highlight(int index, int pageStep = 0)
        {
            if (index == selected && hoverPage == pageStep) return;
            hoverPage = pageStep;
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
                titleClipped = WheelPainter.Draw(e.Graphics, layout, entries, selected, preview.Available, hoverPage);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (layout == null) return;
            if (layout.Contains(e.Location)) Cursor.Current = Cursors.Arrow;
            pointer = e.Location;
            Highlight(layout.Hit(e.Location), layout.PageStep(e.Location));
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
            pressed = layout.Hit(e.Location);
            if (pressedPage == 0 && pressed < 0) Cancel();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (layout == null) return;
            int hit = layout.Hit(e.Location);
            if (e.Button == MouseButtons.Left && pressedPage != 0 && layout.PageStep(e.Location) == pressedPage)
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
            if (ConsumeOpeningControl(msg.Msg,msg.WParam)) return true;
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
            StopTrackingControl();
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
            if (disposing) { StopTrackingControl(); hover.Dispose(); tip.Dispose(); frame.Dispose(); ClearPage(); }
            base.Dispose(disposing);
        }
    }
}
