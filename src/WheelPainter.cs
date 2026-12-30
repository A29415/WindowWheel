using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace WindowWheel
{
    internal static class WheelPainter
    {
        private static readonly Color Blue = Color.FromArgb(27, 104, 223);
        private static readonly Color Ink = Color.FromArgb(25, 41, 65);
        private static readonly Color Muted = Color.FromArgb(78, 98, 127);
        private static readonly Color Gap = Color.FromArgb(216, 226, 240);
        private static void Caption(Graphics g, string text, Font font, Rectangle bounds, Color color, bool wrap = false)
        {
            using (var format = new StringFormat())
            using (var brush = new SolidBrush(color))
            {
                format.Trimming = StringTrimming.EllipsisCharacter;
                format.Alignment = StringAlignment.Center;
                format.LineAlignment = StringAlignment.Center;
                format.FormatFlags = wrap ? StringFormatFlags.LineLimit : StringFormatFlags.NoWrap;
                g.DrawString(text, font, brush, bounds, format);
            }
        }

        private static RectangleF Circle(WheelLayout layout, float radius)
        { return new RectangleF(layout.Radius-radius, layout.Radius-radius, 2*radius, 2*radius); }

        internal static GraphicsPath Wedge(WheelLayout layout, WheelLayout.Sector sector)
        {
            float s=layout.Scale, space=Math.Max(.65f,.82f*s);
            var path = new GraphicsPath();
            float inner = sector.Min + (sector.Min == layout.Hub ? 3.5f*s : space);
            float outer = sector.Max - (sector.Max == layout.Radius ? 5.5f*s : space);
            if (sector.Arc == 360)
            {
                path.AddEllipse(Circle(layout, outer));
                path.AddEllipse(Circle(layout, inner));
                return path;
            }
            float start = sector.Angle - sector.Arc/2, end = sector.Angle + sector.Arc/2;
            // Keep gaps constant in pixels on both radii and round the four
            // joins between radial edges and circular arcs.
            float round=layout.DoubleRing ? 7*s : 10*s;
            float a=57.29578f*space/outer, b=57.29578f*space/inner;
            float u=a+57.29578f*round/outer, v=b+57.29578f*round/inner;
            var outside=Circle(layout,outer);
            var inside=Circle(layout,inner);
            path.AddArc(outside, start+u, sector.Arc-2*u);
            PointF c=layout.Polar(outer,end-a);
            path.AddBezier(path.GetLastPoint(),c,c,layout.Polar(outer-round,end-a));
            path.AddLine(path.GetLastPoint(),layout.Polar(inner+round,end-b));
            c=layout.Polar(inner,end-b);
            path.AddBezier(path.GetLastPoint(),c,c,layout.Polar(inner,end-v));
            path.AddArc(inside, end-v, -sector.Arc+2*v);
            c=layout.Polar(inner,start+b);
            path.AddBezier(path.GetLastPoint(),c,c,layout.Polar(inner+round,start+b));
            path.AddLine(path.GetLastPoint(),layout.Polar(outer-round,start+a));
            c=layout.Polar(outer,start+a);
            path.AddBezier(path.GetLastPoint(),c,c,layout.Polar(outer,start+u));
            path.CloseFigure();
            return path;
        }

        internal static Rectangle PreviewBounds(WheelLayout layout)
        {
            int r = (int)layout.Radius, h = (int)layout.Hub;
            int lift = layout.Pages>1 ? (int)(.06*h) : 0;
            return new Rectangle(r - (int)(.64*h), r - (int)(.62*h)-lift, (int)(1.28*h), (int)(.71*h));
        }

        private static Font LabelFont(float size, bool bold)
        {
            return new Font("Microsoft YaHei UI", Math.Max(9, size), bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        }

        // Keep horizontal text inside the curved edges, including diagonal sectors.
        private static int LabelWidth(WheelLayout layout, int index, int x, int top, int height)
        {
            int half = (int)(56*layout.Scale);
            for (; half > 3; --half)
            {
                if (layout.Hit(new Point(x-half, top)) == index && layout.Hit(new Point(x+half, top)) == index &&
                    layout.Hit(new Point(x-half, top+height)) == index && layout.Hit(new Point(x+half, top+height)) == index)
                    break;
            }
            return Math.Max(0, 2 * (half - (int)(5 * layout.Scale)));
        }

        internal static void DrawIcon(Graphics g, WindowEntry entry, Rectangle rect, bool selected)
        {
            if (!selected && entry.NeedsBackdrop)
            {
                int inset = Math.Max(2, rect.Width/12);
                int d = rect.Width/2;
                using (var path = new GraphicsPath())
                using (var brush = new SolidBrush(Color.FromArgb(49,67,93)))
                {
                    path.AddArc(rect.Left,rect.Top,d,d,180,90);
                    path.AddArc(rect.Right-d,rect.Top,d,d,270,90);
                    path.AddArc(rect.Right-d,rect.Bottom-d,d,d,0,90);
                    path.AddArc(rect.Left,rect.Bottom-d,d,d,90,90);
                    path.CloseFigure();
                    g.FillPath(brush,path);
                }
                rect.Inflate(-inset,-inset);
            }
            g.DrawImage(entry.Image,rect);
        }

        private static void DrawPager(Graphics g, WheelLayout layout, Font font, int hover)
        {
            int r=(int)layout.Radius;
            foreach (int direction in new[] {-1,1})
            {
                Rectangle b=layout.PageButton(direction);
                bool hot=direction==hover;
                using (var background=new SolidBrush(hot ? Blue : Color.FromArgb(222,234,252)))
                    g.FillEllipse(background,b);
                float x=b.Left+b.Width*.5f, y=b.Top+b.Height*.5f, t=b.Height*.14f;
                using (var pen = new Pen(hot ? Color.White : Blue,Math.Max(1.5f,1.9f*layout.Scale)))
                {
                    pen.StartCap=pen.EndCap=LineCap.Round;
                    pen.LineJoin=LineJoin.Round;
                    g.DrawLines(pen,new[]{new PointF(x-direction*t*.45f,y-t),
                        new PointF(x+direction*t*.55f,y),new PointF(x-direction*t*.45f,y+t)});
                }
            }
            var next=layout.PageButton(1);
            int half=next.Left-r;
            Caption(g,string.Format("{0} / {1}",layout.Page+1,layout.Pages),font,
                new Rectangle(r-half,next.Top,half*2,next.Height),Muted);
        }

        private static void DrawSwitch(Graphics g, WheelLayout layout, bool hot)
        {
            Rectangle rect = layout.CenterIcon;
            if (hot)
            {
                var halo = rect;
                int pad = (int)Math.Round(layout.Hub * .065);
                halo.Inflate(pad, pad);
                using (var fill = new SolidBrush(Color.FromArgb(216, 233, 255))) g.FillEllipse(fill, halo);
            }
            WheelLogo.Draw(g, rect);
            // A small vector badge keeps the logo recognisable at every DPI.
            float d = rect.Width * .48f, x = rect.Right - d * .77f, y = rect.Bottom - d * .82f;
            using (var fill = new SolidBrush(hot ? Blue : Ink))
            using (var pen = new Pen(Color.White, d * .075f))
            {
                g.FillEllipse(fill, x, y, d, d);
                g.DrawEllipse(pen, x, y, d, d);
                pen.StartCap = pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                foreach (int sign in new[] { -1, 1 })
                {
                    float cx = x + d * .5f, cy = y + d * (.5f - sign * .105f), u = sign * d * .235f;
                    g.DrawLines(pen, new[] { new PointF(cx-u, cy), new PointF(cx+u, cy),
                        new PointF(cx+u*.39f, cy-u*.61f) });
                }
            }
        }

        // Report clipping using the same font and sector bounds as the label.
        internal static bool Draw(Graphics g, WheelLayout layout, IList<WindowEntry> items, int selected, bool live,
            int hoverPage=0, bool shortcuts=false, bool hoverSwitch=false)
        {
            bool clipped = false;
            float s = layout.Scale;
            int r = (int)layout.Radius, h = (int)layout.Hub;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(WheelFrame.Rim);
            using (var lineBrush=new SolidBrush(Gap))
                g.FillEllipse(lineBrush,Circle(layout,r-4.3f*s));
            using (var normal = new LinearGradientBrush(Circle(layout,r),Color.White,Color.FromArgb(244,248,254),90f))
            using (var center = new LinearGradientBrush(Circle(layout,h),Color.White,Color.FromArgb(231,240,253),90f))
            using (var label = LabelFont((layout.DoubleRing ? 13 : 14)*s, false))
            using (var heading = LabelFont(15*s, true))
            using (var small = LabelFont(13*s, false))
            {
                for (int i = layout.First; i < layout.First + layout.Count; ++i)
                {
                    bool hot = i == selected;
                    var sector = layout.GetSector(i);
                    using (var wedge = Wedge(layout, sector))
                    {
                        if (hot)
                        {
                            var bounds=wedge.GetBounds();
                            bounds.Inflate(2,2);
                            using (var active=new LinearGradientBrush(bounds,Color.FromArgb(46,136,246),Color.FromArgb(16,79,194),65f))
                                g.FillPath(active,wedge);
                        }
                        else g.FillPath(normal,wedge);
                    }
                    var mid = layout.Polar((sector.Min+sector.Max)/2, sector.Angle);
                    int x = (int)Math.Round(mid.X), y = (int)Math.Round(mid.Y);
                    int icon = (int)Math.Round((layout.DoubleRing ? 34 : 40)*s);
                    int line = label.Height + 2;
                    int top = y - (icon+line+(int)(5*s))/2;
                    int labelTop = top+icon+(int)(5*s);
                    int w = LabelWidth(layout,i,x,labelTop,line);
                    bool fits = w >= 2.2*label.Size;
                    var iconBounds = new Rectangle(x-icon/2, fits ? top : y-icon/2, icon, icon);
                    DrawIcon(g,items[i],iconBounds,hot);
                    if (hot) clipped = !fits || g.MeasureString(items[i].Title,label).Width > w;
                    if (fits)
                        Caption(g,items[i].Title,label,new Rectangle(x-w/2,labelTop,w,line),hot ? Color.White : Ink);
                }
                g.FillEllipse(Brushes.White, Circle(layout,layout.Hub + 2*s));
                g.FillEllipse(center, Circle(layout,layout.Hub));
                using (var rim = new Pen(Color.FromArgb(213,226,244),Math.Max(1f,s)))
                    g.DrawEllipse(rim, Circle(layout,layout.Hub));

                bool highlighted = selected >= 0;
                WindowEntry entry = highlighted ? items[selected] : null;
                if (live)
                {
                    Rectangle preview=PreviewBounds(layout);
                    preview.Inflate((int)Math.Ceiling(s),(int)Math.Ceiling(s));
                    using (var frame=new SolidBrush(Color.FromArgb(213,225,240)))
                        g.FillRectangle(frame,preview);
                }
                else if (highlighted) DrawIcon(g,entry,layout.CenterIcon,false);
                else DrawSwitch(g,layout,hoverSwitch);
                string switchHint = shortcuts ? "点击图标切到窗口" : "点击图标切到快捷方式";
                string empty = shortcuts ? "请在设置中添加快捷方式" : "没有可切换的窗口";
                string title = highlighted ? entry.Title : (layout.Total == 0 ? empty :
                    layout.Total + (shortcuts ? " 个快捷方式" : " 个窗口"));
                if (hoverSwitch && layout.Pages > 1) title = switchHint;
                string hint = highlighted ? (shortcuts ? "左键打开" : entry.Minimized ? "左键恢复窗口" : "左键切换") :
                    switchHint;
                bool wrap = highlighted && g.MeasureString(title,heading).Width > h*1.74f;
                int titleWidth = (int)(h * (wrap ? 1.62f : 1.76f));
                int titleY = r + (int)(h * (highlighted && layout.Pages==1 ? .13f : .01f));
                int titleH = (int)(h*(wrap ? .37f : .25f));
                using (var reduced = LabelFont(13*s,true))
                    Caption(g,title,wrap ? reduced : heading,new Rectangle(r-titleWidth/2,titleY,titleWidth,titleH),Ink,wrap);
                if (layout.Pages > 1)
                    DrawPager(g,layout,small,hoverPage);
                else
                        Caption(g,hint,small,new Rectangle(r-h*3/4,titleY+titleH+(int)(h*.025f),h*3/2,(int)(h*.2f)),
                            hoverSwitch ? Blue : Muted);
            }
            return clipped;
        }
    }
}
