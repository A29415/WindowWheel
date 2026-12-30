using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WindowWheel
{
    // Opening is the only configurable gesture. Switching is always a center click.
    internal sealed class WheelHotkeys
    {
        internal static readonly Keys[] ModifiersList = {
            Keys.Control, Keys.Alt, Keys.Shift, Keys.Control | Keys.Shift,
            Keys.Control | Keys.Alt, Keys.Alt | Keys.Shift, Keys.Control | Keys.Alt | Keys.Shift
        };
        internal static readonly Keys[] MouseKeys = { Keys.RButton, Keys.MButton, Keys.XButton1, Keys.XButton2 };
        private static readonly Keys[] Keyboard = new[] { Keys.Space }
            .Concat(Range(Keys.F1, 11)).Concat(Range(Keys.A, 26)).Concat(Range(Keys.D0, 10)).ToArray();
        internal static readonly Keys[] OpenKeys = MouseKeys.Concat(Keyboard).ToArray();

        internal readonly Keys Modifiers, OpenKey;
        internal readonly bool IsMouse;

        internal WheelHotkeys(Keys modifiers = Keys.Control, Keys open = Keys.RButton)
        {
            if (!ModifiersList.Contains(modifiers) || !OpenKeys.Contains(open))
                throw new ArgumentException("不支持的快捷键组合。");
            Modifiers = modifiers;
            OpenKey = open;
            IsMouse = MouseKeys.Contains(open);
        }

        private static IEnumerable<Keys> Range(Keys first, int count)
        {
            return Enumerable.Range((int)first, count).Select(i => (Keys)i);
        }

        internal static string Label(Keys key)
        {
            switch (key)
            {
                case Keys.RButton: return "鼠标右键";
                case Keys.MButton: return "鼠标中键";
                case Keys.XButton1: return "鼠标侧键 1";
                case Keys.XButton2: return "鼠标侧键 2";
                case Keys.None: return "";
                case Keys.Space: return "空格";
            }
            if (key >= Keys.D0 && key <= Keys.D9) return ((int)key - (int)Keys.D0).ToString();
            if ((key & Keys.Modifiers) == 0) return key.ToString();
            var names = new List<string>();
            if ((key & Keys.Control) != 0) names.Add("Ctrl");
            if ((key & Keys.Alt) != 0) names.Add("Alt");
            if ((key & Keys.Shift) != 0) names.Add("Shift");
            return String.Join(" + ", names);
        }

        internal string OpenLabel { get { return Label(Modifiers) + " + " + Label(OpenKey); } }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hwnd, int id, int modifiers, Keys key);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr hwnd, int id);

        internal bool SameAs(WheelHotkeys other)
        {
            return Modifiers == other.Modifiers && OpenKey == other.OpenKey;
        }

        internal string Register(IntPtr hwnd, int id)
        {
            if (RegisterHotKey(hwnd, id, RegistrationFlags, OpenKey)) return null;
            return Marshal.GetLastWin32Error() == 1409 ? "组合键已被占用，请换一个。" : "Windows 无法注册此组合，请更换。";
        }

        internal string CheckConflict(IntPtr recorder, WheelHotkeys current)
        {
            if (IsMouse || SameAs(current)) return null;
            const int probe = 10;
            string error = Register(recorder, probe);
            if (error == null) UnregisterHotKey(recorder, probe);
            return error;
        }
        internal int RegistrationFlags
        {
            get
            {
                return 0x4000 /* MOD_NOREPEAT */ | ((Modifiers & Keys.Alt) != 0 ? 1 : 0) |
                    ((Modifiers & Keys.Control) != 0 ? 2 : 0) | ((Modifiers & Keys.Shift) != 0 ? 4 : 0);
            }
        }

        internal static Keys ModifierFor(Keys key)
        {
            switch (key)
            {
                case Keys.ControlKey: case Keys.LControlKey: case Keys.RControlKey: return Keys.Control;
                case Keys.ShiftKey: case Keys.LShiftKey: case Keys.RShiftKey: return Keys.Shift;
                case Keys.Menu: case Keys.LMenu: case Keys.RMenu: return Keys.Alt;
                default: return Keys.None;
            }
        }

        internal static bool IsDown(Keys key) { return (Native.GetAsyncKeyState((int)key) & 0x8000) != 0; }

        internal static Keys HeldModifiers()
        {
            Keys keys = Keys.None;
            if (IsDown(Keys.ControlKey)) keys |= Keys.Control;
            if (IsDown(Keys.ShiftKey)) keys |= Keys.Shift;
            if (IsDown(Keys.Menu)) keys |= Keys.Alt;
            return keys;
        }
    }
}
