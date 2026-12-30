using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WindowWheel
{
    // A normal HWND keeps DWM thumbnails working. Its binary region ends on
    // the opaque part of this click-through, per-pixel alpha background.
    internal sealed class WheelFrame : NativeWindow, IDisposable
    {
        private WheelTheme renderedTheme;
        private int diameter;
        private float renderedScale;
        private const int WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20, WS_EX_TOPMOST = 8;

        [StructLayout(LayoutKind.Sequential, Pack=1)]
        private struct Blend { public byte Operation, Flags, Alpha, Format; }
        [DllImport("user32.dll", SetLastError=true)]
        private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr screen, ref Point dest,
            ref Size size, IntPtr memory, ref Point source, int key, ref Blend blend, int flags);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after,
            int x, int y, int width, int height, int flags);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window,int command);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);

        internal static int Margin(WheelLayout layout) { return (int)Math.Ceiling(28*layout.Scale); }

        internal static Bitmap Render(WheelLayout layout, bool shortcuts = false)
        {
            WheelTheme theme = WheelTheme.For(shortcuts);
            int d=layout.Diameter, p=Margin(layout);
            float scale=layout.Scale;
            var image=new Bitmap(d+2*p,d+2*p,PixelFormat.Format32bppPArgb);
            using (var g=Graphics.FromImage(image))
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                // Two soft penumbras, one close to the edge and one below it.
                for (int i=18;i>0;--i)
                {
                    float spread=i*scale, y=6*scale;
                    using (var soft=new SolidBrush(Color.FromArgb(1+(18-i)/3,13,32,63)))
                        g.FillEllipse(soft,p-spread,p-spread+y,d+spread*2,d+spread*2);
                }
                for (int i=5;i>0;--i)
                {
                    float spread=i*scale;
                    using (var tight=new SolidBrush(Color.FromArgb(3+(5-i)*2,7,26,56)))
                        g.FillEllipse(tight,p-spread,p-spread+scale,d+spread*2,d+spread*2);
                }
                using (var fill=new SolidBrush(theme.Rim)) g.FillEllipse(fill,p,p,d,d);
                using (var edge=new Pen(shortcuts ? theme.Rim : Color.FromArgb(128,109,165,242),Math.Max(1,scale)))
                    g.DrawEllipse(edge,p+.5f,p+.5f,d-1f,d-1f);
            }
            return image;
        }

        internal void Place(WheelForm wheel, WheelLayout layout)
        {
            if (layout==null || !wheel.Visible || wheel.IsDisposed) return;
            try { PositionBehind(wheel,layout); }
            catch (Win32Exception)
            {
                // Low-color remote sessions can reject layered windows. The
                // foreground wheel still works without the decorative shadow.
                Hide();
                diameter=0;
            }
        }

        private void PositionBehind(WheelForm wheel, WheelLayout layout)
        {
            if (Handle==IntPtr.Zero)
                CreateHandle(new CreateParams {
                    Style=unchecked((int)0x80000000),
                    ExStyle=WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOPMOST |
                        Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW
                });
            int pad=Margin(layout);
            var location=new Point(wheel.Left-pad,wheel.Top-pad);
            WheelTheme theme = WheelTheme.For(wheel.ShowingShortcuts);
            if (diameter!=layout.Diameter || renderedScale!=layout.Scale || renderedTheme!=theme)
            {
                using (var image=Render(layout, wheel.ShowingShortcuts))
                {
                    IntPtr bitmap=image.GetHbitmap(Color.FromArgb(0));
                    IntPtr memory=CreateCompatibleDC(IntPtr.Zero);
                    IntPtr old=SelectObject(memory,bitmap);
                    try
                    {
                        var source=Point.Empty;
                        var size=image.Size;
                        var blend=new Blend { Alpha=255,Format=1 };
                        if (!UpdateLayeredWindow(Handle,IntPtr.Zero,ref location,ref size,memory,ref source,0,ref blend,2))
                            throw new Win32Exception(Marshal.GetLastWin32Error());
                        diameter=layout.Diameter;
                        renderedScale=layout.Scale;
                        renderedTheme=theme;
                    }
                    finally
                    {
                        SelectObject(memory,old);
                        DeleteObject(bitmap);
                        DeleteDC(memory);
                    }
                }
            }
            if (!SetWindowPos(Handle,wheel.Handle,location.X,location.Y,0,0,0x51)) Hide(); // no size, no activate, show
        }
        internal void Hide() { if (Handle!=IntPtr.Zero) ShowWindow(Handle,0); }
        public void Dispose() { if (Handle!=IntPtr.Zero) DestroyHandle(); }
    }
}
