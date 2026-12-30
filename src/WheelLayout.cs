using System;
using System.Drawing;

namespace WindowWheel
{
    internal sealed class RingOptions
    {
        internal const int MaxInner = 12, MaxOuter = 20;
        internal readonly int Inner, Outer;
        internal int PageSize { get { return Inner + Outer; } }

        internal RingOptions(int inner = 8, int outer = 16)
        {
            if (inner < 1 || inner > MaxInner) throw new ArgumentOutOfRangeException("inner");
            if (outer < 0 || outer > MaxOuter) throw new ArgumentOutOfRangeException("outer");
            Inner = inner;
            Outer = outer;
        }
    }

    // The renderer and hit testing share these radii and angles, in physical pixels.
    internal sealed class WheelLayout
    {
        internal readonly int Total, Page, Pages, First, Count, InnerCount, Diameter;
        internal readonly float Scale, Radius, Hub, Split;
        internal readonly Rectangle Bounds;
        internal bool DoubleRing { get { return Count > InnerCount; } }
        private readonly RectangleF[] cards;
        internal bool UseCards { get { return cards != null; } }
        internal const float CornerRatio = .17f;

        internal WheelLayout(int total, int page, Point origin, Rectangle workArea, float dpi, RingOptions rings = null,
            bool useCards = false)
        {
            if (rings == null) rings = new RingOptions();
            Total = total;
            Pages = Math.Max(1, (total + rings.PageSize - 1) / rings.PageSize);
            Page = (page % Pages + Pages) % Pages;
            First = Page * rings.PageSize;
            Count = Math.Min(rings.PageSize, total - First);
            InnerCount = Math.Min(Count, rings.Inner);
            bool large = total > rings.Inner && rings.Outer > 0;
            int logical = large ? 656 : 472;
            int limit = Math.Min(workArea.Width, workArea.Height) - 12;
            Diameter = Math.Max(2, Math.Min(limit, (int)Math.Round(logical * dpi / 96))) & ~1;
            Scale = (float)Diameter / logical;
            Radius = Diameter / 2f;
            // Navigation must not move when the last page has only one ring.
            Hub = large ? Radius * .32f : Radius * .45f;
            Split = DoubleRing ? Radius * .64f : Radius;
            int x = Math.Max(workArea.Left, Math.Min(workArea.Right - Diameter, origin.X - Diameter / 2));
            int y = Math.Max(workArea.Top, Math.Min(workArea.Bottom - Diameter, origin.Y - Diameter / 2));
            Bounds = new Rectangle(x, y, Diameter, Diameter);
            if (useCards)
            {
                cards = new RectangleF[Count];
                PlaceCards(0, InnerCount, Hub, Split);
                if (DoubleRing) PlaceCards(InnerCount, Count - InnerCount, Split, Radius);
            }
        }

        private void PlaceCards(int firstSlot, int count, float inner, float outer)
        {
            if (count == 0) return;
            float mid = (inner + outer) * .5f;
            // A rounded square fits inside a disk of diameter ~1.274 times
            // its side. Limit this disk by ring thickness and neighbor spacing.
            float space = outer - inner - 13 * Scale;
            if (count > 1)
                space = Math.Min(space, 2 * mid * (float)Math.Sin(Math.PI / count) - 6 * Scale);
            float side = Math.Min(96 * Scale, space / 1.28f);
            for (int i = 0; i < count; ++i)
            {
                PointF center = Polar(mid, i * 360.0 / count - 90);
                cards[firstSlot + i] = new RectangleF(center.X - side/2, center.Y - side/2, side, side);
            }
        }

        internal RectangleF Card(int index) { return cards[index - First]; }

        private int CardAt(Point point)
        {
            for (int slot = 0; slot < cards.Length; slot++)
            {
                RectangleF box = cards[slot];
                if (!box.Contains(point.X, point.Y)) continue;
                float radius = box.Width * CornerRatio;
                float x = Math.Max(0, radius - Math.Min(point.X - box.Left, box.Right - point.X));
                float y = Math.Max(0, radius - Math.Min(point.Y - box.Top, box.Bottom - point.Y));
                if (x*x + y*y <= radius*radius) return First + slot;
            }
            return -1;
        }

        internal bool Contains(Point p)
        {
            double x = p.X - Radius, y = p.Y - Radius;
            return x*x + y*y < Radius*Radius;
        }

        internal Rectangle CenterIcon
        {
            get
            {
                int half = (int)Math.Round(Hub * .245f);
                return new Rectangle((int)Radius - half, (int)Radius - (int)(Hub * .55f), 2 * half, 2 * half);
            }
        }

        internal bool HitSwitch(Point p)
        {
            Rectangle bounds = CenterIcon;
            int margin = (int)Math.Ceiling(Hub * .13f);
            bounds.Inflate(margin, margin);
            return bounds.Contains(p);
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
            if (UseCards) return CardAt(p);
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
