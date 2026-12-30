using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using WindowWheel;

// Compiled as Weixin.exe or WeChat.exe in an isolated directory. A second launch can only
// write a marker beside the fixture, never start an installed client.
internal static class TrayWindowFixture
{
    [DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);

    [STAThread]
    static int Main(string[] args)
    {
        string dir = AppDomain.CurrentDomain.BaseDirectory;
        string marker = Path.Combine(dir, "started.txt");
        if (args.Length == 0 || args[0] == "--sample")
        {
            File.WriteAllText(marker, args.Length == 0 ? "started" : args[1]);
            return 0;
        }
        if (args[0].StartsWith("generic-"))
            return GenericWindowFixture.Run(args[0].Substring(8), dir);

        if (args[0] == "first")
        {
            // A same-name process in a different installation must not be reused.
            string other = Directory.CreateDirectory(Path.Combine(dir, "other")).FullName;
            string target = Path.Combine(other, Path.GetFileName(Application.ExecutablePath));
            File.Copy(Application.ExecutablePath, target);
            if (!new AppShortcut(target).Launch()) return 1;
            string started = Path.Combine(other, "started.txt");
            for (int i = 0; i < 150 && !File.Exists(started); i++) Thread.Sleep(20);
            return File.Exists(started) ? 0 : 1;
        }

        if (args[0].StartsWith("qq-"))
            return QqWindowFixture.Run(Path.Combine(dir, "QQ.lnk"), args[0] == "qq-missing");
        string path = args[0] == "link" ? Path.Combine(dir, "Sample.lnk") : Application.ExecutablePath;
        var shortcut = new AppShortcut(path, "renamed shortcut");
        bool dismissed = false;
        string warning = null;
        Action beforeStart = () => dismissed = true;
        if (args[0] == "missing")
        {
            // The client is running but has no suitable window.
            bool ok = shortcut.Launch(beforeStart, message => warning = message);
            return !ok && !String.IsNullOrEmpty(warning) && !File.Exists(marker) ? 0 : 1;
        }

        IntPtr hwnd = IntPtr.Zero, button = IntPtr.Zero;
        bool clicked = false;
        Action selectTray = null;
        using (var ready = new ManualResetEvent(false))
        {
            var thread = new Thread(delegate() {
                using (var form = new Form { Text = "微信", Size = new Size(920, 680), Opacity = 0 })
                {
                    // The client suspends input while in the tray. Showing its HWND
                    // alone doesn't re-enable the application's own controls.
                    var action = new Button { Text = "Test", Enabled = false };
                    form.Controls.Add(action);
                    action.Click += delegate { clicked = true; };
                    selectTray = () => form.Invoke(new Action(delegate {
                        action.Enabled = true;
                        form.Show();
                    }));
                    hwnd = form.Handle;
                    button = action.Handle;
                    ready.Set();
                    Application.Run();
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            if (!ready.WaitOne(3000) || Native.IsWindowVisible(hwnd)) return 2;
            int calls = 0;
            TrayActivation.Invoker invoke = (client, owners, target) =>
            {
                uint pid;
                Native.GetWindowThreadProcessId(hwnd, out pid);
                if (client != ShortcutActivation.Client.WeChat || !dismissed || !owners.Contains(pid) ||
                    ++calls != 1 || args[0] == "unavailable") return TrayActivation.Outcome.Unavailable;
                if (args[0] == "delayed")
                    ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(150); selectTray(); });
                else selectTray();
                return TrayActivation.Outcome.Invoked;
            };
            bool success = shortcut.Launch(beforeStart, s => warning = s, invoke);
            if (args[0] == "unavailable")
                return !success && calls == 1 && !Native.IsWindowVisible(hwnd) &&
                    !String.IsNullOrEmpty(warning) && !File.Exists(marker) ? 0 : 1;
            if (args[0] == "visible")
                success = success && shortcut.Launch(beforeStart, null, invoke);
            SendMessage(button, 0x00f5, IntPtr.Zero, IntPtr.Zero); // BM_CLICK
            Console.WriteLine("visible={0} buttonClicked={1} trayInvocations={2}", Native.IsWindowVisible(hwnd), clicked, calls);
            return success && Native.IsWindowVisible(hwnd) && clicked && calls == 1 && !File.Exists(marker) ? 0 : 1;
        }
    }
}
