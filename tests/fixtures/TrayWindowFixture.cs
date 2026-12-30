using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using WindowWheel;

// Compiled as Weixin.exe or WeChat.exe in an isolated directory. A second launch can only
// write a marker beside the fixture, never start an installed client.
internal static class TrayWindowFixture
{
    [STAThread]
    static int Main(string[] args)
    {
        string dir = AppDomain.CurrentDomain.BaseDirectory;
        string marker = Path.Combine(dir, "started.txt");
        if (args.Length == 0)
        {
            File.WriteAllText(marker, "started");
            return 0;
        }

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

        string path = args[0] == "link" ? Path.Combine(dir, "Sample.lnk") : Application.ExecutablePath;
        var shortcut = new AppShortcut(path, "renamed shortcut");
        bool launched = false;
        string warning = null;
        Action beforeStart = () => launched = true;
        if (args[0] == "missing")
        {
            // The client is running but has no suitable window.
            bool ok = shortcut.Launch(beforeStart, message => warning = message);
            return !ok && !launched && !String.IsNullOrEmpty(warning) && !File.Exists(marker) ? 0 : 1;
        }

        IntPtr hwnd = IntPtr.Zero;
        using (var ready = new ManualResetEvent(false))
        {
            var thread = new Thread(delegate() {
                using (var form = new Form { Text = "微信", Size = new Size(920, 680), Opacity = 0 })
                {
                    hwnd = form.Handle;
                    ready.Set();
                    Application.Run();
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            if (!ready.WaitOne(3000) || Native.IsWindowVisible(hwnd)) return 2;
            bool success = shortcut.Launch(beforeStart);
            return success && Native.IsWindowVisible(hwnd) && !launched && !File.Exists(marker) ? 0 : 1;
        }
    }
}
