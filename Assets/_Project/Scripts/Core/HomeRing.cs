using System;
using System.Collections.Generic;

namespace SatsangSpark.Core
{
    /// <summary>
    /// The game-style Home scene (client mockup + client art, 2 Dec 2026; fix the same day: the icons sit ON the gold ring
    /// drawn in home_bg). Pure geometry (no Unity types, EditMode tests). Everything is measured in the client's pictures
    /// and scaled together with the background:
    ///  * home_bg (2160 × 3840) as wide as the column (max 520 dp), bottom-anchored so the Mandir's base
    ///    (<see cref="MandirBaseV"/>) sits on the bottom bar's top edge: the Mandir is always whole above the bar.
    ///  * the ring ellipse measured in home_bg (<see cref="RingCenterX"/> …); each icon at its <see cref="Spot"/> on it
    ///    (Daily Spin top-left, Daily Challenge top-right, Quizzes left, News right, Invite lower-left, Puzzles
    ///    lower-right, Donate bottom-centre), <see cref="IconShare"/> of the scene width.
    ///  * Featured Today in the centre of the ring, up to <see cref="CardRingShare"/> of the ring's width, never touching
    ///    an icon or a status pill.
    ///  * the logo (<see cref="LogoShare"/> of the width) and the greeting centred between the top bar and the ring.
    /// When that does not fit the screen (18:9 and shorter, or the column is very wide) the whole scene (background, ring,
    /// icons, card, logo) shrinks evenly by <see cref="Scene.Scale"/>; the sides beside a narrower picture are filled with
    /// its own edge colours (HomeBackground). Below <see cref="MinScale"/> it keeps that size and the screen scrolls.
    /// The top bar, the greeting text and the bottom bar keep their dp sizes (they are UI, not the picture).
    /// </summary>
    public static class HomeRing
    {
        // ---- home_bg (2160 × 3840), measured ----

        /// <summary>home_bg's width / height.</summary>
        public const float ImageAspect = 2160f / 3840f;

        /// <summary>The gold ring's ellipse: centre and radii as shares of the picture's width (X) / height (Y).</summary>
        public const float RingCenterX = 1072f / 2160f, RingCenterY = 1500f / 3840f, RingRadiusX = 820f / 2160f, RingRadiusY = 731f / 3840f;

        /// <summary>The Mandir: its flag starts at <see cref="MandirTopV"/>, its lowest step ends at <see cref="MandirBaseV"/> of the height.</summary>
        public const float MandirTopV = 0.60f, MandirBaseV = 0.912f;

        /// <summary>The seven places on the ring (the four dots, the side ornaments and the bottom ornament of home_bg).</summary>
        public enum Spot { TopLeft, TopRight, Left, Right, LowerLeft, LowerRight, Bottom }

        public static readonly Spot[] Spots = { Spot.TopLeft, Spot.TopRight, Spot.Left, Spot.Right, Spot.LowerLeft, Spot.LowerRight, Spot.Bottom };

        /// <summary>The spot's angle on the ellipse in degrees (0 = right, 90 = bottom: screen y grows downwards).</summary>
        public static float AngleOf(Spot spot)
        {
            switch (spot)
            {
                case Spot.TopLeft: return -128f;
                case Spot.TopRight: return -52f;
                case Spot.Left: return 180f;
                case Spot.Right: return 0f;
                case Spot.LowerLeft: return 128f;
                case Spot.LowerRight: return 52f;
                default: return 90f;
            }
        }

        // ---- Ring icons (icon_*.png, 1254 × 1254: a round badge with its label pill below) ----

        /// <summary>Icon size as a share of the scene width (client: 24–28 % of the screen width).</summary>
        public const float IconShare = 0.26f;

        /// <summary>The visible part of an icon picture (shares of its size): x 7–93 %, y 6–92 % (transparent margins around).</summary>
        public const float IconVisibleLeft = 0.07f, IconVisibleTop = 0.06f, IconVisibleBottom = 0.92f;

        /// <summary>Where the status pill ("Free Spin Ready!", "Soon") starts: directly under the label in the picture.</summary>
        public const float StatusTop = 0.90f;

        /// <summary>The smallest distance between an icon and the screen edge (dp); icons are pulled in, never cut off.</summary>
        public const float EdgeMargin = 2f;

        /// <summary>Space kept between the card and any icon / status pill (dp).</summary>
        public const float Gap = 6f;

        // ---- Featured Today (home_middle_frame, 1448 × 1086, the gold frame at x 33–1414, y 192–966) ----

        public const float CardAspect = (1414f - 33f) / (966f - 192f);

        /// <summary>Where the frame sits in the picture (shares of its width / height): the picture is larger than the card.</summary>
        public const float FrameLeft = 33f / 1448f, FrameTop = 192f / 1086f, FrameWidth = (1414f - 33f) / 1448f, FrameHeight = (966f - 192f) / 1086f;

        /// <summary>The card is at most this share of the ring's width (client: about 60 %).</summary>
        public const float CardRingShare = 0.60f;

        // ---- Logo (home_logo_dark_bg, 1774 × 887; visible y 52–796) ----

        public const float LogoShare = 0.70f, LogoAspect = 1774f / 887f, LogoTrimTop = 52f / 887f, LogoTrimBottom = (887f - 796f) / 887f;

        /// <summary>Space between the top bar, the logo, the greeting and the ring (dp).</summary>
        public const float HeroGap = 8f;

        /// <summary>The scene never shrinks below this; a screen that still is too short scrolls.</summary>
        public const float MinScale = 0.70f;

        /// <summary>The picture is never narrower than this (dp): below it the status pills would reach the next icon.</summary>
        public const float MinImageWidth = 272f;

        /// <summary>The smallest scale for this column: <see cref="MinScale"/>, more on very narrow phones (<see cref="MinImageWidth"/>).</summary>
        public static float MinScaleFor(float column) => column <= 0 ? 1f : Math.Min(1f, Math.Max(MinScale, MinImageWidth / column));

        /// <summary>
        /// The status pills shrink with the scene (font, padding and height × this), so on a smaller scene they still fit
        /// between an icon's label and the next icon: 1 for a picture 412 dp wide or more, never below 0.7.
        /// </summary>
        public static float StatusScaleFor(float imageWidth) => Math.Max(0.7f, Math.Min(1f, imageWidth / 412f));

        public struct Box
        {
            public float X, Y, Width, Height;
            public Box(float x, float y, float w, float h) { X = x; Y = y; Width = w; Height = h; }
            public float Right => X + Width;
            public float Bottom => Y + Height;
            public float CenterX => X + Width / 2f;
            public float CenterY => Y + Height / 2f;
            public bool IsEmpty => Width <= 0 || Height <= 0;

            public bool Overlaps(Box o, float gap) =>
                !IsEmpty && !o.IsEmpty && X < o.Right + gap && o.X < Right + gap && Y < o.Bottom + gap && o.Y < Bottom + gap;

            public override string ToString() => $"({X:0.#}, {Y:0.#}, {Width:0.#} × {Height:0.#})";
        }

        /// <summary>What the screen measured (dp, in the scroll content's coordinates).</summary>
        public sealed class Input
        {
            /// <summary>The visible area (the scroll viewport = the screen inside the safe area).</summary>
            public float Width, Height;
            /// <summary>The column width the scene may use (Theme --content-max-width).</summary>
            public float MaxWidth = DefaultMaxWidth;
            public const float DefaultMaxWidth = 520f;
            /// <summary>From the bottom bar's top edge to the screen's bottom.</summary>
            public float BarClear;
            /// <summary>The bottom of the top bar (and of the parent-area / offline lines under it).</summary>
            public float TopBottom;
            /// <summary>The greeting row's height (0 when hidden).</summary>
            public float GreetingHeight;
            /// <summary>The status pills' height at full size (× <see cref="StatusScaleFor"/>).</summary>
            public float StatusHeight = 22f;
            /// <summary>Per <see cref="Spot"/> (index = (int)Spot): is an icon there, and how wide its status pill is at full size (0 = none).</summary>
            public bool[] Shown = { true, true, true, true, true, true, true };
            public float[] StatusWidth = new float[7];
        }

        public sealed class Scene
        {
            /// <summary>1 = the full column width; smaller when the screen is too short (everything shrinks evenly).</summary>
            public float Scale;
            /// <summary>home_bg's rectangle (never stretched).</summary>
            public Box Image;
            public float IconSize;
            /// <summary>The status pills' size factor (<see cref="StatusScaleFor"/>).</summary>
            public float StatusScale = 1f;
            /// <summary>Per <see cref="Spot"/>: the icon's box (empty when not shown) and its status pill (empty when none).</summary>
            public Box[] Icons = new Box[7], Status = new Box[7];
            /// <summary>Featured Today (the visible gold frame).</summary>
            public Box Card;
            /// <summary>The logo picture (with its transparent margins) and the greeting row's top.</summary>
            public Box Logo;
            public float GreetingTop;
            /// <summary>The bottom of the logo + greeting block.</summary>
            public float HeroBottom;
            /// <summary>The scroll content's height: the visible height, more only below <see cref="MinScale"/>.</summary>
            public float ContentHeight;
            /// <summary>False only when even <see cref="MinScale"/> needs scrolling.</summary>
            public bool Fits;

            public float MandirTop => Image.Y + Image.Height * MandirTopV;
            public float MandirBase => Image.Y + Image.Height * MandirBaseV;
            /// <summary>The top of the highest visible icon.</summary>
            public float RingTop;
        }

        /// <summary>The largest scale (≤ 1) at which everything fits on one screen; <see cref="MinScale"/> + scrolling otherwise.</summary>
        public static Scene For(Input input)
        {
            if (input == null || input.Width <= 0 || input.Height <= 0) return new Scene { Scale = 0, ContentHeight = 0 };
            var full = Build(input, 1f);
            if (full.Fits) return full;
            float lo = MinScaleFor(Math.Min(input.Width, input.MaxWidth > 0 ? input.MaxWidth : input.Width)), hi = 1f;
            if (!Build(input, lo).Fits) return Build(input, lo, scroll: true);
            for (int i = 0; i < 20; i++)
            {
                float mid = (lo + hi) / 2f;
                if (Build(input, mid).Fits) lo = mid; else hi = mid;
            }
            return Build(input, lo);
        }

        /// <summary>The scene at one scale. <paramref name="scroll"/>: move the ring down below the logo and let it scroll.</summary>
        public static Scene Build(Input input, float scale, bool scroll = false)
        {
            float w = input.Width, h = input.Height;
            float column = input.MaxWidth > 0 ? Math.Min(w, input.MaxWidth) : w;
            float iw = column * scale, ih = iw / ImageAspect;
            var scene = new Scene { Scale = scale, IconSize = IconShare * iw };
            float imageY = h - input.BarClear - MandirBaseV * ih;   // the Mandir's base on the bar's top edge
            scene.Image = new Box((w - iw) / 2f, imageY, iw, ih);
            PlaceIcons(scene, input);

            // Logo + greeting between the top bar and the ring.
            float logoW = LogoShare * iw, logoH = logoW / LogoAspect;
            float logoVisible = logoH * (1f - LogoTrimTop - LogoTrimBottom);
            float heroH = logoVisible + (input.GreetingHeight > 0 ? HeroGap / 2f + input.GreetingHeight : 0f);
            float bandTop = input.TopBottom + HeroGap;
            float bandBottom = scene.RingTop - HeroGap;
            float shift = 0f;
            if (scroll && bandBottom - bandTop < heroH)
            {
                shift = heroH - (bandBottom - bandTop);   // the whole picture moves down; the content gets taller
                MoveDown(scene, shift);
                bandBottom += shift;
            }
            float heroTop = bandTop + Math.Max(0f, (bandBottom - bandTop - heroH) / 2f);
            scene.Logo = new Box((w - logoW) / 2f, heroTop - LogoTrimTop * logoH, logoW, logoH);
            scene.GreetingTop = heroTop + logoVisible + HeroGap / 2f;
            scene.HeroBottom = heroTop + heroH;
            scene.ContentHeight = h + shift;

            PlaceCard(scene, input);
            scene.Fits = bandBottom - bandTop >= heroH - 0.01f && scene.Card.Width > 0;
            return scene;
        }

        static void MoveDown(Scene scene, float dy)
        {
            scene.Image.Y += dy;
            scene.RingTop += dy;
            for (int i = 0; i < 7; i++)
            {
                if (!scene.Icons[i].IsEmpty) scene.Icons[i].Y += dy;
                if (!scene.Status[i].IsEmpty) scene.Status[i].Y += dy;
            }
        }

        /// <summary>A spot's point on the ring (dp), before it is pulled inside the screen.</summary>
        public static void PointOf(Box image, Spot spot, out float x, out float y)
        {
            double a = AngleOf(spot) * Math.PI / 180.0;
            x = image.X + (float)(RingCenterX + RingRadiusX * Math.Cos(a)) * image.Width;
            y = image.Y + (float)(RingCenterY + RingRadiusY * Math.Sin(a)) * image.Height;
        }

        static void PlaceIcons(Scene scene, Input input)
        {
            float s = scene.IconSize;
            float pill = StatusScaleFor(scene.Image.Width);
            scene.StatusScale = pill;
            float half = s / 2f, visibleHalf = s * (0.5f - IconVisibleLeft);
            float minX = Math.Max(0f, scene.Image.X) + visibleHalf + EdgeMargin;
            float maxX = Math.Min(input.Width, scene.Image.Right) - visibleHalf - EdgeMargin;
            scene.RingTop = float.MaxValue;
            foreach (var spot in Spots)
            {
                int i = (int)spot;
                if (input.Shown != null && i < input.Shown.Length && !input.Shown[i])
                {
                    scene.Icons[i] = scene.Status[i] = default;
                    continue;
                }
                PointOf(scene.Image, spot, out float cx, out float cy);
                if (maxX >= minX) cx = Math.Max(minX, Math.Min(maxX, cx));   // the side icons are pulled in, never cut off
                scene.Icons[i] = new Box(cx - half, cy - half, s, s);
                scene.RingTop = Math.Min(scene.RingTop, cy - half + IconVisibleTop * s);
                float sw = (input.StatusWidth != null && i < input.StatusWidth.Length ? input.StatusWidth[i] : 0f) * pill;
                scene.Status[i] = sw > 0 ? new Box(cx - sw / 2f, cy - half + StatusTop * s, sw, input.StatusHeight * pill) : default;
            }
            if (scene.RingTop == float.MaxValue) scene.RingTop = scene.Image.Y + (RingCenterY - RingRadiusY) * scene.Image.Height;
        }

        /// <summary>The visible part of an icon (its transparent margins left out).</summary>
        public static Box Visible(Box icon) => icon.IsEmpty ? icon : new Box(
            icon.X + IconVisibleLeft * icon.Width, icon.Y + IconVisibleTop * icon.Height,
            icon.Width * (1f - 2f * IconVisibleLeft), icon.Height * (IconVisibleBottom - IconVisibleTop));

        /// <summary>
        /// Featured Today: the widest card (fixed aspect, at most <see cref="CardRingShare"/> of the ring) that keeps
        /// <see cref="Gap"/> from every icon and status pill; centred in the ring, moved up or down only as needed.
        /// </summary>
        static void PlaceCard(Scene scene, Input input)
        {
            float cx = scene.Image.X + RingCenterX * scene.Image.Width;
            float cy = scene.Image.Y + RingCenterY * scene.Image.Height;
            var obstacles = new List<Box>();
            for (int i = 0; i < 7; i++)
            {
                if (!scene.Icons[i].IsEmpty) obstacles.Add(Visible(scene.Icons[i]));
                if (!scene.Status[i].IsEmpty) obstacles.Add(scene.Status[i]);
            }
            float lo = 0f, hi = CardRingShare * 2f * RingRadiusX * scene.Image.Width;
            Box best = default;
            if (TryCard(cx, cy, hi, obstacles, out var widest)) { scene.Card = widest; return; }
            for (int k = 0; k < 24; k++)
            {
                float mid = (lo + hi) / 2f;
                if (TryCard(cx, cy, mid, obstacles, out var card)) { lo = mid; best = card; }
                else hi = mid;
            }
            scene.Card = best;
        }

        static bool TryCard(float cx, float cy, float width, List<Box> obstacles, out Box card)
        {
            float height = width / CardAspect, left = cx - width / 2f;
            float top = float.MinValue, bottom = float.MaxValue;
            foreach (var o in obstacles)
            {
                if (o.Right + Gap <= left || o.X - Gap >= left + width) continue;   // not above / below the card
                if (o.CenterY < cy) top = Math.Max(top, o.Bottom + Gap);
                else bottom = Math.Min(bottom, o.Y - Gap);
            }
            card = default;
            if (bottom - top < height) return false;
            float y = cy - height / 2f;
            y = Math.Max(top, Math.Min(bottom - height, y));
            card = new Box(left, y, width, height);
            foreach (var o in obstacles)
                if (card.Overlaps(o, Gap - 0.01f)) return false;
            return true;
        }

        /// <summary>The round badge of an icon (without the label pill's corners): centre and radius.</summary>
        public const float BadgeRadius = 0.40f;

        static float CircleToBox(float cx, float cy, Box b)
        {
            float dx = Math.Max(Math.Max(b.X - cx, 0f), cx - b.Right);
            float dy = Math.Max(Math.Max(b.Y - cy, 0f), cy - b.Bottom);
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>
        /// For tests: anything that touches. Icons (round badges) must keep apart; every status pill must stay off the
        /// other icons; no icon or pill may touch the card; the ring starts below the logo + greeting; the scene never
        /// shrinks below <see cref="MinScale"/>.
        /// </summary>
        public static List<string> Overlaps(Scene scene)
        {
            var problems = new List<string>();
            float r = BadgeRadius * scene.IconSize;
            for (int i = 0; i < 7; i++)
            {
                var icon = scene.Icons[i];
                if (icon.IsEmpty) continue;
                if (Visible(icon).Overlaps(scene.Card, Gap - 0.01f)) problems.Add($"icon {(Spot)i} and the card");
                if (Visible(icon).Y < scene.HeroBottom - 0.01f) problems.Add($"icon {(Spot)i} above the greeting");
                if (!scene.Status[i].IsEmpty && scene.Status[i].Overlaps(scene.Card, Gap - 0.01f)) problems.Add($"status {(Spot)i} and the card");
                for (int j = 0; j < 7; j++)
                {
                    var other = scene.Icons[j];
                    if (j == i || other.IsEmpty) continue;
                    if (j > i)
                    {
                        float dx = icon.CenterX - other.CenterX, dy = icon.CenterY - other.CenterY;
                        if (Math.Sqrt(dx * dx + dy * dy) < 2f * r - 0.01f) problems.Add($"icons {(Spot)i} and {(Spot)j}");
                    }
                    if (!scene.Status[i].IsEmpty && CircleToBox(other.CenterX, other.CenterY, scene.Status[i]) < r - 0.01f)
                        problems.Add($"status {(Spot)i} and icon {(Spot)j}");
                }
            }
            if (scene.Scale < MinScale - 0.001f || scene.Image.Width < MinImageWidth - 0.5f && scene.Scale < 0.999f) problems.Add("scale below MinScale");
            return problems;
        }
    }
}