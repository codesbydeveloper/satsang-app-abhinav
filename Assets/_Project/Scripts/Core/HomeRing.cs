using System;
using System.Collections.Generic;

namespace SatsangSpark.Core
{
    /// <summary>
    /// The Home ring (client mockup, 2 Dec 2026): round icon buttons on an ellipse around the central "Featured Today"
    /// card. Pure geometry (no Unity types, EditMode tests): the icons are spread at equal distances along the ellipse,
    /// starting at the top; each icon is treated as a circle of <see cref="HitShare"/> × its size (the client's icons
    /// are round badges with a pill below, transparent corners). The icon size shrinks step by step until no two icons
    /// touch and the card still has <see cref="MinCardShare"/> of the width; the card then takes the largest size that
    /// keeps <see cref="Gap"/> from every icon. So the ring scales to every phone (16:9 → 20:9), tablet and landscape
    /// and never overlaps; below <see cref="MinIcon"/> the screen gets a minimum ring height and scrolls instead.
    /// </summary>
    public static class HomeRing
    {
        /// <summary>
        /// The card = the visible gold frame of home_middle_frame (1448 × 1086 with transparent glow margins: the frame is
        /// x 33–1414, y 192–966). The picture is drawn larger than the card by these margins (<see cref="FrameLeft"/> …).
        /// </summary>
        public const float CardAspect = (1414f - 33f) / (966f - 192f);

        /// <summary>Where the frame sits in the picture (shares of its width / height).</summary>
        public const float FrameLeft = 33f / 1448f, FrameTop = 192f / 1086f, FrameWidth = (1414f - 33f) / 1448f, FrameHeight = (966f - 192f) / 1086f;

        /// <summary>Icon size: a share of the smaller side, never larger than <see cref="MaxIcon"/> dp.</summary>
        public const float IconShare = 0.30f, MaxIcon = 132f, MinIcon = 64f;

        /// <summary>Each icon's round hit area as a share of its size (radius = HitShare × size / 2).</summary>
        public const float HitShare = 1.0f;

        /// <summary>Space kept between icons, and between an icon and the card (dp).</summary>
        public const float Gap = 6f;

        /// <summary>The card is at least this share of the ring width (else the icons get smaller) and at most MaxCardShare.</summary>
        public const float MinCardShare = 0.36f, MaxCardShare = 0.62f;

        /// <summary>The smallest ring area the screen keeps (dp); a shorter screen scrolls instead of squeezing.</summary>
        public const float MinHeight = 330f;

        const float ShrinkStep = 0.96f;

        public struct Box
        {
            public float X, Y, Width, Height;
            public Box(float x, float y, float w, float h) { X = x; Y = y; Width = w; Height = h; }
            public float CenterX => X + Width / 2f;
            public float CenterY => Y + Height / 2f;
        }

        public sealed class Layout
        {
            /// <summary>Icon size (dp, square).</summary>
            public float IconSize;
            /// <summary>Icon centres in the ring area (dp, from its top-left).</summary>
            public float[] X, Y;
            /// <summary>The Featured Today card in the ring area.</summary>
            public Box Card;
            /// <summary>False when even the smallest icons could not keep the gaps (the ring area is too small).</summary>
            public bool Fits;
            public int Count => X?.Length ?? 0;
        }

        /// <summary>The ring for <paramref name="count"/> icons in a <paramref name="width"/> × <paramref name="height"/> area.</summary>
        public static Layout For(float width, float height, int count)
        {
            if (width <= 0 || height <= 0 || count <= 0)
                return new Layout { X = new float[0], Y = new float[0], Card = new Box(0, 0, 0, 0), Fits = false };
            float size = Math.Min(MaxIcon, Math.Min(width, height) * IconShare);
            Layout best = null;
            while (true)
            {
                var layout = Place(width, height, count, size);
                if (layout.Fits) return layout;
                best = layout;
                if (size <= MinIcon) break;
                size = Math.Max(MinIcon, size * ShrinkStep);
            }
            return best;
        }

        static Layout Place(float width, float height, int count, float size)
        {
            float rx = Math.Max(0f, width / 2f - size / 2f), ry = Math.Max(0f, height / 2f - size / 2f);
            var points = SpreadOnEllipse(width / 2f, height / 2f, rx, ry, count);
            var layout = new Layout { IconSize = size, X = points.Item1, Y = points.Item2 };
            float hit = HitShare * size / 2f;

            bool iconsApart = true;
            for (int i = 0; i < count && iconsApart; i++)
            for (int j = i + 1; j < count; j++)
            {
                float dx = layout.X[i] - layout.X[j], dy = layout.Y[i] - layout.Y[j];
                if (Math.Sqrt(dx * dx + dy * dy) < 2f * hit + Gap) { iconsApart = false; break; }
            }

            // The largest centred card (fixed aspect) that keeps the gap to every icon: binary search on its width.
            float lo = 0f, hi = Math.Min(width * MaxCardShare, height * CardAspect);
            for (int k = 0; k < 24; k++)
            {
                float mid = (lo + hi) / 2f;
                if (CardClear(layout, width, height, mid, hit)) lo = mid; else hi = mid;
            }
            float cw = lo, ch = cw / CardAspect;
            layout.Card = new Box(width / 2f - cw / 2f, height / 2f - ch / 2f, cw, ch);
            layout.Fits = iconsApart && cw >= width * MinCardShare;
            return layout;
        }

        static bool CardClear(Layout layout, float width, float height, float cardWidth, float hit)
        {
            float ch = cardWidth / CardAspect;
            float left = width / 2f - cardWidth / 2f, top = height / 2f - ch / 2f;
            for (int i = 0; i < layout.Count; i++)
                if (Distance(layout.X[i], layout.Y[i], left, top, cardWidth, ch) < hit + Gap) return false;
            return true;
        }

        /// <summary>How far the ring may reach into the Mandir's flag and pinnacle (dp), so it never looks cut off.</summary>
        public const float MandirOverlap = 28f;

        /// <summary>
        /// The ring's height in the space it has (<paramref name="available"/>): it stops above the Mandir
        /// (<paramref name="mandirFromTop"/> = the Mandir's top measured from the ring's top) when that still leaves a
        /// ring at least <see cref="MinHeight"/> tall and about as tall as it is wide; otherwise (short 16:9 phones) it
        /// uses all the space and lies over the Mandir's upper part.
        /// </summary>
        public static float UsableHeight(float available, float width, float mandirFromTop)
        {
            float wanted = mandirFromTop + MandirOverlap;
            float least = Math.Max(MinHeight, width * 0.9f);
            return wanted >= least && wanted < available ? wanted : available;
        }

        /// <summary>The distance from a point to a rectangle (0 inside it).</summary>
        public static float Distance(float px, float py, float left, float top, float w, float h)
        {
            float dx = Math.Max(Math.Max(left - px, 0f), px - (left + w));
            float dy = Math.Max(Math.Max(top - py, 0f), py - (top + h));
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>
        /// <paramref name="count"/> points at equal distances along the ellipse (not equal angles: on a tall ellipse
        /// equal angles crowd the icons at the sides), the first one at the top.
        /// </summary>
        public static Tuple<float[], float[]> SpreadOnEllipse(float cx, float cy, float rx, float ry, int count)
        {
            const int Samples = 720;
            var length = new double[Samples + 1];
            double total = 0;
            double PointX(int s) => cx + rx * Math.Cos(-Math.PI / 2 + 2 * Math.PI * s / Samples);
            double PointY(int s) => cy + ry * Math.Sin(-Math.PI / 2 + 2 * Math.PI * s / Samples);
            for (int s = 1; s <= Samples; s++)
            {
                double dx = PointX(s) - PointX(s - 1), dy = PointY(s) - PointY(s - 1);
                total += Math.Sqrt(dx * dx + dy * dy);
                length[s] = total;
            }
            var xs = new float[count];
            var ys = new float[count];
            int at = 0;
            for (int i = 0; i < count; i++)
            {
                double want = total * i / count;
                while (at < Samples && length[at + 1] < want) at++;
                double span = length[Math.Min(Samples, at + 1)] - length[at];
                double f = span > 0 ? (want - length[at]) / span : 0;
                xs[i] = (float)(PointX(at) + (PointX(at + 1) - PointX(at)) * f);
                ys[i] = (float)(PointY(at) + (PointY(at + 1) - PointY(at)) * f);
            }
            return Tuple.Create(xs, ys);
        }

        /// <summary>For tests: any two icons closer than their hit circles + gap, or an icon touching the card?</summary>
        public static List<string> Overlaps(Layout layout)
        {
            var problems = new List<string>();
            float hit = HitShare * layout.IconSize / 2f;
            for (int i = 0; i < layout.Count; i++)
            {
                for (int j = i + 1; j < layout.Count; j++)
                {
                    float dx = layout.X[i] - layout.X[j], dy = layout.Y[i] - layout.Y[j];
                    if (Math.Sqrt(dx * dx + dy * dy) < 2f * hit + Gap - 0.01f) problems.Add($"icons {i} and {j}");
                }
                var c = layout.Card;
                if (Distance(layout.X[i], layout.Y[i], c.X, c.Y, c.Width, c.Height) < hit + Gap - 0.01f) problems.Add($"icon {i} and the card");
            }
            return problems;
        }
    }
}
