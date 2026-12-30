using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using WindowWheel;

// A test-only Electron-style window. Its frame can be shown by SW_SHOW,
// but the client doesn't handle its Close action until the tray has resumed it.
internal static class QqWindowFixture
{
    private delegate IntPtr WindowProc(IntPtr window, uint message, IntPtr w, IntPtr l);
    private static readonly WindowProc Handler = ProcessMessage;
    private static bool resumed, closed;
    private const string ClassName = "Chrome_WidgetWin_1";

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WindowClass
    {
        internal uint style;
        internal WindowProc procedure;
        internal int extra, windowExtra;
        internal IntPtr instance, icon, cursor, background, menu;
        internal string name;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern ushort RegisterClass(ref WindowClass cls);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowEx(int ex, string cls, string title, uint style,
        int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr module, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr DefWindowProc(IntPtr h, uint message, IntPtr w, IntPtr l);

    private static IntPtr ProcessMessage(IntPtr h, uint message, IntPtr w, IntPtr l)
    {
        if (message == 0x10) // WM_CLOSE
        {
            if (!resumed) return IntPtr.Zero;
            closed = true;
        }
        return DefWindowProc(h, message, w, l);
    }

    internal static int Run(string path, bool missingIcon)
    {
        IntPtr window = IntPtr.Zero;
        using (var ready = new ManualResetEvent(false))
        {
            var ui = new Thread(delegate() {
                var cls = new WindowClass { name = ClassName, procedure = Handler,
                    instance = Marshal.GetHINSTANCE(typeof(QqWindowFixture).Module) };
                if (RegisterClass(ref cls) != 0)
                    window = CreateWindowEx(0, ClassName, "QQ", 0x00cf0000, -10000, -10000, 950, 610,
                        IntPtr.Zero, IntPtr.Zero, cls.instance, IntPtr.Zero);
                ready.Set();
                Application.Run();
            });
            ui.IsBackground = true;
            ui.SetApartmentState(ApartmentState.STA);
            ui.Start();
            if (!ready.WaitOne(3000) || window == IntPtr.Zero) return 2;
            bool dismissed = false;
            string warning = null;
            int calls = 0;
            bool ok = new AppShortcut(path).Launch(() => dismissed = true, s => warning = s, (client, owners, target) => {
                uint pid;
                Native.GetWindowThreadProcessId(window, out pid);
                if (client != ShortcutActivation.Client.QQ || !dismissed || !owners.Contains(pid) || ++calls > 1 || missingIcon)
                    return TrayActivation.Outcome.Unavailable;
                resumed = true;
                return Native.ShowWindowAsync(window, 5) ? TrayActivation.Outcome.Invoked : TrayActivation.Outcome.Unavailable;
            });
            bool visible = Native.IsWindowVisible(window);
            if (missingIcon) return !ok && !visible && calls == 1 && warning != null ? 0 : 1;
            IntPtr result;
            Native.SendMessageTimeout(window, 0x10, IntPtr.Zero, IntPtr.Zero, 2, 500, out result);
            Console.WriteLine("QQ visible={0} trayInvocations={1} closeHandled={2}", visible, calls, closed);
            return ok && visible && calls == 1 && closed ? 0 : 1;
        }
    }
}
