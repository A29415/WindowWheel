using System.Drawing;
using System.Drawing.Drawing2D;

namespace WindowWheel
{
    // The live hub and the ICO generator share the same 100-unit artwork.
    internal static class WheelLogo
    {
        internal static void Draw(Graphics g, Rectangle bounds)
        {
            GraphicsState state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TranslateTransform(bounds.Left,bounds.Top);
                g.ScaleTransform(bounds.Width/100f,bounds.Height/100f);
                using (var blue = new LinearGradientBrush(new Point(0,0),new Point(80,100),
                    Color.FromArgb(30,152,255),Color.FromArgb(14,51,156)))
                using (var ring = new Pen(Color.White,14))
                using (var selected = new Pen(Color.FromArgb(106,245,255),21))
                {
                    g.FillEllipse(blue,1,1,98,98);
                    for (int i=0;i<6;i++)
                        g.DrawArc(i==5 ? selected : ring,18,18,64,64,i*60-7,48);
                    g.FillEllipse(Brushes.White,39,39,22,22);
                }
            }
            finally { g.Restore(state); }
        }
    }
}
