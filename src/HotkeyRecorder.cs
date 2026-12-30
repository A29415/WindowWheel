using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WindowWheel
{
    // A registered combination may never reach a focused control as WM_KEYDOWN.
    // Intercept candidates only while the user is editing this field, so testing
    // a shortcut does not execute it in WindowWheel or another application.
    internal sealed class HotkeyRecorder : Control
    {
        private delegate IntPtr KeyboardProc(int code, IntPtr message, IntPtr data);
        [DllImport("user32.dll")] private static extern IntPtr SetWindowsHookEx(int type, KeyboardProc callback, IntPtr module, uint thread);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);
        private const int Candidate = 0x8000 + 431;
        private const int LowLevelKeyboard = 13;
        private readonly KeyboardProc callback;
        private readonly WheelHotkeys original;
        private IntPtr hook;
        private Keys pending;
        private WheelHotkeys candidate;
        internal WheelHotkeys Value { get; private set; }
        internal string Error { get; private set; }
        internal bool Recording { get { return hook != IntPtr.Zero; } }
        internal bool CanSave { get { return !Recording && Error == null; } }
        internal event Action Changed;

        internal HotkeyRecorder(WheelHotkeys initial)
        {
            original = Value = initial;
            callback = Filter;
            Text = initial.OpenLabel;
            AccessibleName = "打开轮盘快捷键";
            AccessibleRole = AccessibleRole.Text;
            Cursor = Cursors.Hand;
            TabStop = true;
            DoubleBuffered = true;
            SetStyle(ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
            ImeMode = ImeMode.Disable;
        }

        private void UpdateField(string text, string error = null)
        {
            Text = text;
            Error = error;
            Invalidate();
            if (Changed != null) Changed();
        }

        internal void BeginRecording()
        {
            if (Recording || !Focus()) return;
            hook = SetWindowsHookEx(LowLevelKeyboard, callback, GetModuleHandle(null), 0);
            if (!Recording) { UpdateField(Value.OpenLabel, "无法开始录入，请重试。"); return; }
            ShowModifiers(WheelHotkeys.HeldModifiers());
        }

        private void ShowModifiers(Keys modifiers)
        {
            UpdateField(modifiers == Keys.None ? "请按下组合键" : WheelHotkeys.Label(modifiers) + " + …");
        }

        private void Stop()
        {
            if (Recording) UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero;
            pending = Keys.None;
            candidate = null;
        }

        internal void CancelRecording()
        {
            if (!Recording) return;
            Stop();
            UpdateField(Value.OpenLabel);
        }

        internal void ResetBinding()
        {
            Stop();
            Value = new WheelHotkeys();
            UpdateField(Value.OpenLabel);
        }

        internal void Reject(string reason)
        {
            UpdateField(Text, reason);
        }

        private IntPtr Filter(int code, IntPtr message, IntPtr data)
        {
            if (code >= 0 && Recording && Focused && Native.GetForegroundWindow() == TopLevelControl.Handle)
            {
                Keys key = (Keys)Marshal.ReadInt32(data);
                bool up = message == (IntPtr)0x101 || message == (IntPtr)0x105;
                if (key != Keys.LWin && key != Keys.RWin && !WheelHotkeys.IsDown(Keys.LWin) &&
                    !WheelHotkeys.IsDown(Keys.RWin) && QueueKey(key, up, WheelHotkeys.HeldModifiers()))
                    return (IntPtr)1;
            }
            return CallNextHookEx(IntPtr.Zero, code, message, data);
        }

        // Keep registration probes and painting out of the low-level callback.
        internal bool QueueKey(Keys key, bool up, Keys held)
        {
            if (!Recording) return false;
            Keys mod = WheelHotkeys.ModifierFor(key);
            if (mod != Keys.None)
            {
                // The physical state reported by Windows precedes this event.
                PostMessage(Handle, Candidate, (IntPtr)(up ? held & ~mod : held | mod), IntPtr.Zero);
                return false;
            }
            if (up)
            {
                if (key != pending) return false;
                PostMessage(Handle, Candidate, (IntPtr)key, (IntPtr)1);
            }
            else if (pending == Keys.None)
            {
                if (held == Keys.None && key != Keys.Escape) return false;
                pending = key;
                PostMessage(Handle, Candidate, (IntPtr)(held | key), IntPtr.Zero);
            }
            return true;
        }

        private void PreviewBinding(Keys modifiers, Keys key)
        {
            candidate = null;
            if (modifiers == Keys.None)
            {
                UpdateField("请按下组合键", "请先按住 Ctrl、Alt 或 Shift。");
                return;
            }
            string label = WheelHotkeys.Label(modifiers) + " + " + WheelHotkeys.Label(key);
            if (key == Keys.F12 || (key == Keys.F4 && modifiers == Keys.Alt))
                UpdateField(label, "系统保留组合，请更换。");
            else if (!WheelHotkeys.OpenKeys.Contains(key))
                UpdateField(label, "请选择字母、数字、空格、F1–F11 或鼠标键。");
            else
            {
                var next = new WheelHotkeys(modifiers, key);
                string conflict = next.CheckConflict(Handle, original);
                if (conflict == null) candidate = next;
                UpdateField(label, conflict);
            }
        }

        private void Complete()
        {
            pending = Keys.None;
            if (candidate == null) return;
            Value = candidate;
            Stop();
            UpdateField(Value.OpenLabel);
        }

        private void Input(Keys data, bool up)
        {
            if (!Recording || !Focused) return;
            Keys key = data & Keys.KeyCode;
            if (key == Keys.Escape) CancelRecording();
            else if (up) Complete();
            else if (key != Keys.None) PreviewBinding(data & Keys.Modifiers, key);
            else if (pending == Keys.None && (data != Keys.None || Error == null)) ShowModifiers(data);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Candidate)
            {
                Input((Keys)m.WParam.ToInt32(), m.LParam != IntPtr.Zero);
                return;
            }
            if (m.Msg == 0x7b) return; // no context menu during right-button input
            Keys button = Chord.Button(m.Msg, (int)(m.WParam.ToInt64() >> 16) & 0xffff);
            if (button != Keys.None)
            {
                if (Recording && Chord.IsDown(m.Msg) && pending == Keys.None)
                {
                    RecordMouse(button, WheelHotkeys.HeldModifiers());
                }
                return;
            }
            base.WndProc(ref m);
        }

        internal void RecordMouse(Keys button, Keys held)
        {
            if (!Recording || pending != Keys.None) return;
            PreviewBinding(held, button);
            Complete();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (!Recording && (keyData == Keys.Space || keyData == Keys.Enter)) { BeginRecording(); return true; }
            if (!Recording) return base.ProcessCmdKey(ref msg, keyData);
            if (keyData == Keys.Escape) CancelRecording();
            else if (WheelHotkeys.ModifierFor(keyData & Keys.KeyCode) == Keys.None && pending == Keys.None)
            {
                PreviewBinding(keyData & Keys.Modifiers, keyData & Keys.KeyCode);
                Complete();
            }
            return true;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) BeginRecording();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            if (Recording && Error != null)
            {
                Stop();
                UpdateField(Text, Error);
            }
            else CancelRecording();
            base.OnLostFocus(e);
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            Stop();
            base.OnHandleDestroyed(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var blue = Color.FromArgb(23,98,207);
            var state = Error != null ? Color.FromArgb(187,40,58) : blue;
            var area = ClientRectangle;
            e.Graphics.Clear(Error != null ? Color.FromArgb(255,246,246) :
                Recording ? Color.FromArgb(233,242,255) : Color.FromArgb(249,251,255));
            ControlPaint.DrawBorder(e.Graphics, area, Recording || Error != null || Focused ? state :
                Color.FromArgb(183,202,228), ButtonBorderStyle.Solid);
            area.Inflate(-Height / 4, 0);
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(e.Graphics, Recording ? "录入中" : "录入", Font, area, state, flags | TextFormatFlags.Right);
            area.Width -= 2 * Height;
            TextRenderer.DrawText(e.Graphics, Text, Font, area, Error == null ? ForeColor : state, flags | TextFormatFlags.EndEllipsis);
        }
    }
}
