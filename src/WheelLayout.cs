using System;
using System.Drawing;

namespace WindowWheel
{
    // The renderer and hit testing share these radii and angles, in physical pixels.
    internal sealed class WheelLayout
    {
        internal const int SingleLimit = 8;
        internal const int PageSize = 24;
        internal readonly int Total, Page, Pages, Count, InnerCount, Diameter;
        internal readonly float Scale, Radius, Hub, Split;
        internal readonly Rectangle Bounds;
        internal bool DoubleRing { get { return Count > SingleLimit; } }
        internal int First { get { return Page * PageSize; } }

        internal WheelLayout(int total, int page, Point origin, Rectangle workArea, float dpi)
        {
            Total = total;
            Pages = Math.Max(1, (total + PageSize - 1) / PageSize);
            Page = (page % Pages + Pages) % Pages;
            Count = Math.Min(PageSize, total - First);
            InnerCount = DoubleRing ? Math.Min(8, (int)Math.Round(Count * .4)) : Count;
            int logical = total > SingleLimit ? 656 : 472;
            int limit = Math.Min(workArea.Width, workArea.Height) - 12;
            Diameter = Math.Max(2, Math.Min(limit, (int)Math.Round(logical * dpi / 96))) & ~1;
            Scale = (float)Diameter / logical;
            Radius = Diameter / 2f;
            // Navigation must not move when the last page has only one ring.
            Hub = total > SingleLimit ? Radius * .32f : Radius * .45f;
            Split = DoubleRing ? Radius * .64f : Radius;
            int x = Math.Max(workArea.Left, Math.Min(workArea.Right - Diameter, origin.X - Diameter / 2));
            int y = Math.Max(workArea.Top, Math.Min(workArea.Bottom - Diameter, origin.Y - Diameter / 2));
            Bounds = new Rectangle(x, y, Diameter, Diameter);
        }

        internal bool Contains(Point p)
        {
            double x = p.X - Radius, y = p.Y - Radius;
            return x*x + y*y < Radius*Radius;
        }

        internal Rectangle PageButton(int direction)
        {
            int size = (int)Math.Round(Hub*.31);
            return new Rectangle((int)Math.Round(Radius + direction*Hub*.48) - size/2,
                (int)Math.Round(Radius + Hub*.56) - size/2, size, size);
        }

        internal int PageStep(Point p)
        {
            if (Pages < 2) return 0;
            if (PageButton(-1).Contains(p)) return -1;
            return PageButton(1).Contains(p) ? 1 : 0;
        }

        internal int Hit(Point p)
        {
            double x = p.X - Radius, y = p.Y - Radius;
            double r = Math.Sqrt(x * x + y * y);
            if (Count == 0 || r < Hub || r >= Radius) return -1;
            bool outer = r >= Split;
            int n = outer ? Count - InnerCount : InnerCount;
            double turns = Math.Atan2(x, -y) / (2 * Math.PI);
            int slot = (int)Math.Floor(turns * n + .5);
            return First + (outer ? InnerCount : 0) + (slot + n) % n;
        }

        internal Sector GetSector(int index)
        {
            int slot = index - First;
            bool outer = slot >= InnerCount;
            int n = outer ? Count - InnerCount : InnerCount;
            return new Sector(outer ? Split : Hub, outer ? Radius : Split,
                (slot - (outer ? InnerCount : 0)) * 360f / n - 90, 360f / n);
        }

        internal PointF Polar(float radius, double angle)
        {
            double a = angle * Math.PI / 180;
            return new PointF(Radius + radius * (float)Math.Cos(a), Radius + radius * (float)Math.Sin(a));
        }

        internal struct Sector
        {
            internal readonly float Min, Max, Angle, Arc;
            internal Sector(float min, float max, float angle, float arc)
            { Min = min; Max = max; Angle = angle; Arc = arc; }
        }
    }
}
