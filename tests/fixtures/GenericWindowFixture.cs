using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using WindowWheel;

// A previously unknown executable, with no QQ/WeChat names or window classes.
internal static class GenericWindowFixture
{
    internal static int Run(string test, string dir)
    {
        bool linked = test == "link" || test == "args";
        string file = linked ? Path.Combine(dir, test + ".lnk") : Application.ExecutablePath;
        var item = new AppShortcut(file, "用户自定义名称");
        bool hasWindow = test == "window" || test == "link" || test == "min" || test == "args" || test == "multiple";
        bool realTray = test == "notify" || test == "ambiguous";
        int invoked = 0, dismissed = 0;
        string warning = null;
        IntPtr handle = IntPtr.Zero, second = IntPtr.Zero;
        Action resume = null, finish = null;
        using (var ready = new ManualResetEvent(false))
        {
            var thread = new Thread(delegate() {
                using (var form = new Form { Text = "Generic fixture", Size = new Size(330, 245), Opacity = 0 })
                using (var extra = new Form { Text = "Another window", Opacity = 0 })
                using (var icon = new NotifyIcon { Text = "Fixture Player", Icon = SystemIcons.Application })
                using (var otherIcon = new NotifyIcon { Text = "Second icon", Icon = SystemIcons.Information })
                {
                    handle = form.Handle;
                    finish = () => form.BeginInvoke(new Action(Application.ExitThread));
                    resume = () => form.Invoke(new Action(form.Show));
                    icon.Click += delegate { Interlocked.Increment(ref invoked); form.Show(); };
                    otherIcon.Click += delegate { Interlocked.Increment(ref invoked); };
                    if (realTray) icon.Visible = true;
                    if (test == "ambiguous") otherIcon.Visible = true;
                    if (hasWindow) form.Show();
                    if (test == "min") form.WindowState = FormWindowState.Minimized;
                    if (test == "multiple")
                    {
                        extra.Show();
                        extra.WindowState = FormWindowState.Minimized;
                        second = extra.Handle;
                    }
                    ready.Set();
                    Application.Run();
                    icon.Visible = false;
                    otherIcon.Visible = false;
                }
            });
            thread.IsBackground = true;
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            if (!ready.WaitOne(3000)) return 2;
            try
            {
                if (test == "min" && !Native.IsIconic(handle)) return 3;
                if (realTray) Thread.Sleep(500);
                TrayActivation.Invoker tray = (client, owners, target) => {
                    uint pid;
                    Native.GetWindowThreadProcessId(handle, out pid);
                    if (client != ShortcutActivation.Client.Other || !owners.Contains(pid) || ++invoked > 1 ||
                        dismissed != 1 || test == "blocked") return TrayActivation.Outcome.Unavailable;
                    if (test != "timeout") resume();
                    return TrayActivation.Outcome.Invoked;
                };
                bool fallback = test == "fallback" || test == "args";
                bool success = item.Launch(() => dismissed++, s => warning = s,
                    realTray || test == "fallback" ? null : tray);
                string marker = Path.Combine(dir, "started.txt");
                if (fallback)
                {
                    for (int i = 0; i < 100 && !File.Exists(marker); i++) Thread.Sleep(20);
                    string expected = test == "args" ? "workspace with spaces" : "started";
                    return success && dismissed == 1 && invoked == 0 && File.Exists(marker) &&
                        File.ReadAllText(marker) == expected ? 0 : 4;
                }
                if (File.Exists(marker)) return 5;
                if (test == "ambiguous")
                    return !success && invoked == 0 && warning != null && !Native.IsWindowVisible(handle) ? 0 : 8;
                if (test == "multiple" && !Native.IsIconic(second)) return 9;
                if (test == "blocked" || test == "timeout")
                    return !success && invoked == 1 && warning != null && !Native.IsWindowVisible(handle) ? 0 : 6;
                Console.WriteLine("generic {0}: visible={1}, minimized={2}, tray={3}, dismissed={4}",
                    test, Native.IsWindowVisible(handle), Native.IsIconic(handle), invoked, dismissed);
                return success && Native.IsWindowVisible(handle) && !Native.IsIconic(handle) &&
                    invoked == (hasWindow ? 0 : 1) && dismissed == (hasWindow ? 0 : 1) ? 0 : 7;
            }
            finally { finish(); thread.Join(1500); }
        }
    }
}
