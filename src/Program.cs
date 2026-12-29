using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("窗口轮盘")]
[assembly: AssemblyProduct("WindowWheel")]
[assembly: AssemblyVersion("1.2.2.0")]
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
                tray.ShowBalloonTip(2500, "窗口轮盘已启动", "按 Ctrl + 鼠标右键打开轮盘，左键切换，Esc 取消。", ToolTipIcon.Info);
                try { Application.Run(); }
                finally { tray.Visible = false; }
            }
        }
    }
}
