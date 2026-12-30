using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace WindowWheel
{
    internal static class WheelPainter
    {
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

        internal static void DrawIcon(Graphics g, WindowEntry entry, Rectangle rect, bool selected, bool dark = false)
        {
            if (!selected && entry.NeedsBackdrop(dark))
            {
                int inset = Math.Max(2, rect.Width/12);
                int d = rect.Width/2;
                using (var path = new GraphicsPath())
                using (var brush = new SolidBrush(dark ? Color.FromArgb(235,233,255) : Color.FromArgb(49,67,93)))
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

        private static void DrawPager(Graphics g, WheelLayout layout, Font font, int hover, WheelTheme theme)
        {
            int r=(int)layout.Radius;
            foreach (int direction in new[] {-1,1})
            {
                Rectangle b=layout.PageButton(direction);
                bool hot=direction==hover;
                using (var background=new SolidBrush(hot ? theme.ActiveBottom : theme.Button))
                    g.FillEllipse(background,b);
                float x=b.Left+b.Width*.5f, y=b.Top+b.Height*.5f, t=b.Height*.14f;
                using (var pen = new Pen(hot ? Color.White : theme.Accent,Math.Max(1.5f,1.9f*layout.Scale)))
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
                new Rectangle(r-half,next.Top,half*2,next.Height),theme.Muted);
        }

        private static GraphicsPath Rounded(float x, float y, float w, float h, float radius)
        {
            var path = new GraphicsPath();
            float d = 2 * radius;
            path.AddArc(x,y,d,d,180,90);
            path.AddArc(x+w-d,y,d,d,270,90);
            path.AddArc(x+w-d,y+h-d,d,d,0,90);
            path.AddArc(x,y+h-d,d,d,90,90);
            path.CloseFigure();
            return path;
        }

        internal static void DrawSwitch(Graphics g, Rectangle rect, WheelTheme theme, bool hot)
        {
            GraphicsState state = g.Save();
            g.TranslateTransform(rect.Left, rect.Top);
            g.ScaleTransform(rect.Width / 100f, rect.Height / 100f);
            if (hot)
                using (var halo = new SolidBrush(theme.Button)) g.FillEllipse(halo, -14,-14,128,128);
            if (theme.Dark)
            {
                using (var tiles = new SolidBrush(theme.Accent))
                for (int i = 0; i < 4; i++)
                    using (var tile = Rounded(4 + (i%2)*50, 4 + (i/2)*50, 40, 40, 8))
                        g.FillPath(tiles, tile);
            }
            else
            {
                using (var back = Rounded(24, 8, 72, 58, 7))
                using (var front = Rounded(4, 28, 72, 58, 7))
                using (var outline = new Pen(theme.Accent, 8))
                using (var gap = new Pen(theme.HubTop, 16))
                using (var paper = new SolidBrush(theme.HubTop))
                {
                    g.DrawPath(outline, back);
                    g.FillPath(paper, front);
                    g.DrawPath(gap, front);
                    g.DrawPath(outline, front);
                }
            }
            using (var fill = new SolidBrush(theme.Badge))
            using (var pen = new Pen(Color.White, 4))
            {
                const float x = 94, y = 83;
                g.FillEllipse(fill, x-24,y-24,48,48);
                g.DrawEllipse(pen, x-24,y-24,48,48);
                pen.StartCap = pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                g.DrawLine(pen, x-13,y,x+13,y);
                foreach (int sign in new[] { -1, 1 })
                    g.DrawLines(pen, new[] { new PointF(x+sign*6, y-7), new PointF(x+sign*13, y),
                        new PointF(x+sign*6, y+7) });
            }
            g.Restore(state);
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
            var theme = WheelTheme.For(shortcuts);
            g.Clear(theme.Rim);
            using (var lineBrush=new SolidBrush(theme.Gap))
                g.FillEllipse(lineBrush,Circle(layout,r-4.3f*s));
            using (var normal = new LinearGradientBrush(Circle(layout,r),theme.Top,theme.Bottom,90f))
            using (var center = new LinearGradientBrush(Circle(layout,h),theme.HubTop,theme.HubBottom,90f))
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
                            using (var active=new LinearGradientBrush(bounds,theme.ActiveTop,theme.ActiveBottom,65f))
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
                    DrawIcon(g,items[i],iconBounds,hot,shortcuts);
                    if (hot) clipped = !fits || g.MeasureString(items[i].Title,label).Width > w;
                    if (fits)
                        Caption(g,items[i].Title,label,new Rectangle(x-w/2,labelTop,w,line),hot ? Color.White : theme.Text);
                }
                using (var border = new SolidBrush(theme.Top)) g.FillEllipse(border, Circle(layout,layout.Hub + 2*s));
                g.FillEllipse(center, Circle(layout,layout.Hub));
                using (var rim = new Pen(theme.HubEdge,Math.Max(1f,s)))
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
                else if (highlighted) DrawIcon(g,entry,layout.CenterIcon,false,shortcuts);
                else DrawSwitch(g,layout.CenterIcon,theme,hoverSwitch);
                string switchHint = shortcuts ? "点击切换到窗口" : "点击切换到快捷方式";
                string empty = shortcuts ? "请在设置中添加快捷方式" : "没有可切换的窗口";
                string title = highlighted ? entry.Title : (layout.Total == 0 ? empty :
                    (shortcuts ? "自定义快捷方式" : "已打开的窗口"));
                string hint = highlighted ? (shortcuts ? "左键打开" : entry.Minimized ? "左键恢复窗口" : "左键切换") :
                    switchHint;
                bool wrap = highlighted && g.MeasureString(title,heading).Width > h*1.74f;
                int titleWidth = (int)(h * (wrap ? 1.62f : 1.76f));
                int titleY = r + (int)(h * (highlighted && layout.Pages==1 ? .13f : .01f));
                int titleH = (int)(h*(wrap ? .37f : .25f));
                using (var reduced = LabelFont(13*s,true))
                    Caption(g,title,wrap ? reduced : heading,new Rectangle(r-titleWidth/2,titleY,titleWidth,titleH),theme.Text,wrap);
                if (layout.Pages > 1)
                    DrawPager(g,layout,small,hoverPage,theme);
                else
                    Caption(g,hint,small,new Rectangle(r-h*3/4,titleY+titleH+(int)(h*.025f),h*3/2,(int)(h*.2f)),
                        highlighted ? theme.Muted : theme.Accent);
            }
            return clipped;
        }
    }
}
