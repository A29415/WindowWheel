using System;
using System.Drawing;
using System.Windows.Forms;

namespace WindowWheel
{
    // A non-activating tooltip can extend beyond the wheel and wrap long UNC paths.
    internal sealed class TitleTip : Form
    {
        private Font label;
        private int padding;

        internal TitleTip()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = SystemColors.Info;
            ForeColor = SystemColors.InfoText;
            DoubleBuffered = true;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | 0x20; // WS_EX_TRANSPARENT
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x84) { m.Result = (IntPtr)(-1); return; } // HTTRANSPARENT
            base.WndProc(ref m);
        }

        internal void Present(Form owner, string title, Point anchor, Rectangle work, uint dpi)
        {
            float scale = dpi/96f;
            padding = (int)Math.Ceiling(6*scale);
            if (label != null) label.Dispose();
            label = new Font(SystemFonts.MessageBoxFont.FontFamily, 13*scale, GraphicsUnit.Pixel);
            Text = title;
            int limit = Math.Min((int)(480*scale), work.Width - 2*padding - 8);
            int maxHeight = work.Height - 2*padding - 8;
            Size content;
            using (var g = owner.CreateGraphics())
            {
                content = Size.Ceiling(g.MeasureString(title,label,limit));
                if (content.Height > maxHeight)
                {
                    limit = work.Width - 2*padding - 8;
                    content = Size.Ceiling(g.MeasureString(title,label,limit));
                }
            }
            int width = Math.Min(work.Width, Math.Min(content.Width+4,limit)+2*padding);
            int height = Math.Min(work.Height, content.Height + 2*padding);
            int left = Math.Max(work.Left, Math.Min(anchor.X + padding, work.Right-width));
            int top = anchor.Y + (int)(22*scale);
            if (top+height > work.Bottom) top = anchor.Y-height-padding;
            Bounds = new Rectangle(left, Math.Max(work.Top,top),width,height);
            Show(owner);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.DrawRectangle(SystemPens.ControlDark,0,0,Width-1,Height-1);
            var box = Rectangle.Inflate(ClientRectangle,-padding,-padding);
            e.Graphics.DrawString(Text,label,SystemBrushes.InfoText,box);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && label!=null) { label.Dispose(); label=null; }
            base.Dispose(disposing);
        }
    }
}
