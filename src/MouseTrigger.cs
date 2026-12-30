using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace WindowWheel
{
    internal sealed class Chord
    {
        internal const int RightDown = 0x204, RightUp = 0x205, RightDoubleClick = 0x206;
        private int suppressed;

        internal static Keys Button(int message, int xButton)
        {
            switch (message)
            {
                case RightDown: case RightUp: return Keys.RButton;
                case 0x207: case 0x208: return Keys.MButton;
                case 0x20b: case 0x20c:
                    return xButton == 1 ? Keys.XButton1 : xButton == 2 ? Keys.XButton2 : Keys.None;
                default: return Keys.None;
            }
        }

        internal static bool IsDown(int message)
        {
            return message == RightDown || message == 0x207 || message == 0x20b;
        }

        internal bool Consume(int message, Keys button, Keys held, WheelHotkeys binding, out bool open)
        {
            open = false;
            if (button == Keys.None) return false;
            int bit = 1 << (int)button;
            if (IsDown(message))
            {
                open = button == binding.OpenKey && held == binding.Modifiers;
                if (open) suppressed |= bit;
                else suppressed &= ~bit;
                return open;
            }
            // Match the release to the intercepted button even after a settings change.
            if ((suppressed & bit) == 0) return false;
            suppressed &= ~bit;
            return true;
        }
    }

    // Keep the low-level hook independent of window enumeration, painting and DWM.
    internal sealed class MouseTrigger : IDisposable
    {
        private delegate IntPtr MouseProc(int code, IntPtr message, IntPtr data);
        [DllImport("user32.dll", SetLastError=true)] static extern IntPtr SetWindowsHookEx(int type, MouseProc callback, IntPtr module, uint threadId);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern bool PostThreadMessage(uint id, int message, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool PeekMessage(out MSG msg, IntPtr hwnd, uint first, uint last, uint flags);
        [StructLayout(LayoutKind.Sequential)]
        private struct MSG { internal IntPtr Window; internal uint Message; internal IntPtr W, L; internal uint Time; internal Point Point; internal uint Private; }

        internal const int OpenMessage = 0x8000 + 127;
        internal const int PressMessage = OpenMessage + 1;
        internal const int DismissMessage = OpenMessage + 2;
        private readonly MouseProc callback;
        private readonly IntPtr target;
        private readonly Thread thread;
        private readonly Chord chord = new Chord();
        internal volatile WheelHotkeys Binding = new WheelHotkeys();
        internal volatile bool Recording;
        private readonly ManualResetEvent ready = new ManualResetEvent(false);
        private uint threadId;
        private int error;

        internal MouseTrigger(IntPtr target)
        {
            this.target = target;
            callback = Hook;
            thread = new Thread(Run) { IsBackground = true, Name = "WindowWheel.Mouse" };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            ready.WaitOne();
            ready.Dispose();
            if (error != 0) throw new Win32Exception(error);
        }

        private void Run()
        {
            threadId = GetCurrentThreadId();
            MSG msg;
            PeekMessage(out msg, IntPtr.Zero, 0, 0, 0);
            IntPtr hook = SetWindowsHookEx(14, callback, GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero) error = Marshal.GetLastWin32Error();
            ready.Set();
            if (hook == IntPtr.Zero) return;
            try { Application.Run(); }
            finally { UnhookWindowsHookEx(hook); }
        }

        private IntPtr Hook(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                int message = w.ToInt32();
                Keys button = Chord.Button(message, message == 0x20b || message == 0x20c ? Marshal.ReadInt32(l, 8) >> 16 : 0);
                WheelHotkeys binding = Binding;
                Keys held = Keys.None;
                if (!Recording && button == binding.OpenKey && Chord.IsDown(message) &&
                    !WheelHotkeys.IsDown(Keys.LWin) && !WheelHotkeys.IsDown(Keys.RWin))
                    held = WheelHotkeys.HeldModifiers();
                bool open;
                if (chord.Consume(message, button, held, binding, out open))
                {
                    if (open) PostMessage(target, Native.IsWindowVisible(target) ? PressMessage : OpenMessage,
                        (IntPtr)Marshal.ReadInt32(l), (IntPtr)Marshal.ReadInt32(l, 4));
                    return (IntPtr)1;
                }
                // Outside clicks may go to another process without activating it.
                // Let the UI thread test the circle, and keep ordinary clicks intact.
                bool checkPosition=message==0x201 || message==Chord.RightDown;
                if ((checkPosition || DismissesWheel(message)) && Native.IsWindowVisible(target))
                    PostMessage(target,checkPosition ? PressMessage : DismissMessage,
                        (IntPtr)Marshal.ReadInt32(l),(IntPtr)Marshal.ReadInt32(l,4));
            }
            return CallNextHookEx(IntPtr.Zero, code, w, l);
        }

        internal static bool DismissesWheel(int message)
        {
            return message == 0x207 || message == 0x20b || message == 0x20a || message == 0x20e;
        }

        public void Dispose()
        {
            if (!thread.IsAlive) return;
            PostThreadMessage(threadId, 0x12, IntPtr.Zero, IntPtr.Zero);
            thread.Join(1000);
        }
    }
}
