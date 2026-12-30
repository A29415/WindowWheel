using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("窗口轮盘")]
[assembly: AssemblyProduct("WindowWheel")]
[assembly: AssemblyVersion("1.7.1.0")]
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
                var openItem = menu.Items.Add("打开轮盘", null, delegate { wheel.BeginInvoke(open); });
                Action<WheelSettings, Action> configure = (value, persist) => {
                    wheel.Configure(value, persist);
                    hook.Binding = value.Hotkeys;
                    openItem.Text = "打开轮盘    " + value.Hotkeys.OpenLabel;
                    tray.Text = "窗口轮盘   " + value.Hotkeys.OpenLabel;
                };
                SettingsForm settings = null;
                Action openSettings = delegate {
                    wheel.Cancel();
                    if (settings == null || settings.IsDisposed)
                    {
                        settings = new SettingsForm(icon, wheel.Settings, wheel.CurrentWindows());
                        settings.RecordingChanged += active => hook.Recording = active;
                        settings.FormClosed += delegate { hook.Recording = false; };
                        settings.Apply += next => configure(next, () => next.Save(WheelSettings.FilePath));
                    }
                    settings.ShowFromTray();
                };
                // Let the popup release its capture and finish closing first.
                menu.Items.Add("设置…", null, delegate { wheel.BeginInvoke(openSettings); });
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add("退出窗口轮盘", null, delegate { wheel.Cancel(); Application.ExitThread(); });
                tray.Icon = icon;
                tray.ContextMenuStrip = menu;
                tray.MouseDoubleClick += delegate(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) open(); };
                wheel.Report += message => tray.ShowBalloonTip(2500, "窗口轮盘", message, ToolTipIcon.Warning);
                timer.Tick += delegate { if (signal.WaitOne(0)) open(); };
                timer.Start();
                tray.Visible = true;
                WheelSettings loaded = null;
                try
                {
                    loaded = WheelSettings.Load(WheelSettings.FilePath);
                    configure(loaded, null);
                    tray.ShowBalloonTip(2500, "窗口轮盘已启动", "按 " + loaded.Hotkeys.OpenLabel +
                        " 打开轮盘，点击中心图标可临时切换内容。", ToolTipIcon.Info);
                }
                catch (Exception)
                {
                    configure(loaded == null ? new WheelSettings() :
                        new WheelSettings(loaded.Rings, loaded.UseShortcuts, loaded.Shortcuts, theme: loaded.Theme), null);
                    tray.ShowBalloonTip(4500, loaded == null ? "无法读取轮盘设置" : "快捷键不可用",
                        "已暂时使用 Ctrl + 鼠标右键。请从托盘打开「设置」检查并重新保存。", ToolTipIcon.Warning);
                }
                try { Application.Run(); }
                finally { tray.Visible = false; if (settings != null && !settings.IsDisposed) settings.Dispose(); }
            }
        }
    }
}
