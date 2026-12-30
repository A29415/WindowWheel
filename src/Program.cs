using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("窗口轮盘")]
[assembly: AssemblyProduct("WindowWheel")]
[assembly: AssemblyVersion("1.3.1.0")]
[assembly: InternalsVisibleTo("Checks")]

namespace WindowWheel
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool first;
            using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\XiRang.WindowWheel.Open.1", out first))
            {
                if (!first) { signal.Set(); return; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                try { Run(signal); }
                catch (Exception error)
                {
                    MessageBox.Show("窗口轮盘无法启动。\r\n" + error.Message, "窗口轮盘", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private static void Run(EventWaitHandle signal)
        {
            using (Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
            using (var wheel = new WheelForm(icon))
            using (var hook = new MouseTrigger(wheel.Handle))
            using (var tray = new NotifyIcon())
            using (var menu = new ContextMenuStrip())
            using (var timer = new System.Windows.Forms.Timer { Interval = 300 })
            {
                Action open = delegate { wheel.OpenAt(Cursor.Position); };
                menu.Items.Add("打开轮盘    Ctrl + 鼠标右键", null, delegate { wheel.BeginInvoke(open); });
                SettingsForm settings = null;
                menu.Items.Add("设置…", null, delegate {
                    wheel.Cancel();
                    if (settings == null || settings.IsDisposed)
                    {
                        settings = new SettingsForm(icon, wheel.Settings, wheel.CurrentWindows());
                        settings.Apply += next => {
                            next.Save(WheelSettings.FilePath);
                            wheel.Cancel();
                            wheel.Settings = next;
                        };
                        settings.Show();
                    }
                    else
                    {
                        settings.WindowState = FormWindowState.Normal;
                        settings.Activate();
                    }
                });
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add("退出窗口轮盘", null, delegate { wheel.Cancel(); Application.ExitThread(); });
                tray.Icon = icon;
                tray.Text = "窗口轮盘   Ctrl + 鼠标右键";
                tray.ContextMenuStrip = menu;
                tray.MouseDoubleClick += delegate(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) open(); };
                wheel.Report += message => tray.ShowBalloonTip(2500, "窗口轮盘", message, ToolTipIcon.Warning);
                timer.Tick += delegate { if (signal.WaitOne(0)) open(); };
                timer.Start();
                tray.Visible = true;
                try
                {
                    wheel.Settings = WheelSettings.Load(WheelSettings.FilePath);
                    tray.ShowBalloonTip(2500, "窗口轮盘已启动", "按 Ctrl + 鼠标右键打开轮盘，右键单击托盘图标可更改设置。", ToolTipIcon.Info);
                }
                catch (Exception)
                {
                    tray.ShowBalloonTip(4500, "无法读取轮盘设置", "已暂时使用默认设置。请从托盘打开「设置」检查并重新保存。", ToolTipIcon.Warning);
                }
                try { Application.Run(); }
                finally { tray.Visible = false; if (settings != null && !settings.IsDisposed) settings.Dispose(); }
            }
        }
    }
}
