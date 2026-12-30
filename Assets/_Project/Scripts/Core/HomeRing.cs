using System;
using System.Collections.Generic;

namespace SatsangSpark.Core
{
    /// <summary>
    /// The game-style Home scene (client mockup + client art, 2 Dec 2026; phone fit the same day). Pure geometry (no Unity
    /// types, EditMode tests).
    ///  * home_bg exactly as wide as the screen (<see cref="Fit"/>: never stretched, never wider, so the whole gold ring
    ///    with its side ornaments is on screen), bottom-anchored so the Mandir is whole above the bottom bar; the room
    ///    above it on tall phones is filled with the picture's own top-row sky colours (HomeBackground).
    ///  * the ring icons ON the gold ring, same transform (<see cref="PointOf"/>): Daily Spin top-left, Daily Challenge
    ///    top-right, Quizzes left, News right, Invite lower-left, Puzzles lower-right, Donate bottom-centre (moved up just
    ///    enough to end above the Mandir's flag, <see cref="FlagTopV"/>). Their size follows the screen width
    ///    (<see cref="IconForWidth"/>), so every icon stays <see cref="SideMargin"/> inside the screen.
    ///  * the logo and the greeting above the ring when there is room (tall phones, <see cref="Scene.HeroAbove"/>), else
    ///    inside it; Featured Today in the ring's centre (<see cref="PlaceInside"/>).
    ///  * a screen too short for the full-width picture (tablets, open foldables; 30 Dec 2026) gets a narrower picture,
    ///    centred, so the whole ring fits the height as well and nothing scrolls (HomeBackground continues it at the sides;
    ///    the icons keep a readable size: <see cref="MinIconSize"/>). A screen wider than tall (an open Galaxy Fold turned)
    ///    has the logo and the greeting beside the ring (<see cref="Scene.HeroBeside"/>). Only a phone in landscape still
    ///    scrolls (<see cref="MinPictureWidth"/>).
    ///  * the glowing divider line is its own picture (home_header, <see cref="HeaderFor"/>), always right below the top bar
    ///    (client, 16 Dec 2026). On a short phone the scene makes room for it: the picture moves down a little behind the
    ///    bottom bar (<see cref="MaxDropV"/>), then the two top icons slide down along the ring (<see cref="MaxSlideV"/>).
    ///  * a child's own login has no Invite Friends and no Donate: <see cref="Input.EvenlySpaced"/> then spreads the icons
    ///    that are left evenly around the same ring, in the same order (<see cref="EvenAngle"/>). Every other session keeps
    ///    the fixed places.
    /// Re-measure the constants if the client changes home_bg.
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

        /// <summary>
        /// home_header (2160 × 880, cut from the top of the client's home_bg; docs/client-home-originals/make_home_header.ps1):
        /// its height as a share of home_bg's, and the divider line's top and bottom rows in the same measure.
        /// </summary>
        public const float HeaderShare = 880f / 3840f, LineTopV = 300f / 3840f, LineBottomV = 404f / 3840f;

        /// <summary>The gap between the pills (the lowest thing of the top bar) and the divider line (dp).</summary>
        public const float LineGap = 4f;

        /// <summary>
        /// Upright phones too short for everything: how far the picture may move down (only the foot of the Mandir's steps
        /// goes behind the bottom bar), then how far the top icons may slide down the ring (they still cover its dots).
        /// Shares of the picture's height.
        /// </summary>
        public const float MaxDropV = 0.04f, MaxSlideV = 0.0225f;

        /// <summary>Inside the ring (shares of the picture height): below the top ornament, above the bottom ornament.</summary>
        public const float InsideTopV = 0.215f, InsideBottomV = 0.565f;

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

        /// <summary>The places in their order around the ring, clockwise from the top left.</summary>
        public static readonly Spot[] Clockwise = { Spot.TopLeft, Spot.TopRight, Spot.Right, Spot.LowerRight, Spot.Bottom, Spot.LowerLeft, Spot.Left };

        /// <summary>
        /// The angle of icon <paramref name="index"/> (0 = the first, top left; clockwise) when <paramref name="count"/>
        /// icons share the ring evenly. The first two lie level at the top, so an odd count ends with one at the
        /// bottom-centre. Degrees as in <see cref="AngleOf"/>.
        /// </summary>
        public static float EvenAngle(int index, int count) => count <= 0 ? 0f : -90f + (index - 0.5f) * 360f / count;

        // ---- Ring icons (icon_*.png, 1254 × 1254: a round badge with its label pill below) ----

        /// <summary>Icon size as a share of the screen width (client: 24–28 %), at most this share, never below MinIconShare.</summary>
        public const float IconShare = 0.26f, MinIconShare = 0.18f;

        /// <summary>
        /// A picture narrower than the screen: an icon is at most this share of the picture (phones: 0.21), and no icon gets
        /// smaller than this many dp to make things fit (a 360 dp phone's smallest).
        /// </summary>
        public const float NarrowIconShare = 0.24f, MinIconSize = 64f;

        /// <summary>
        /// Narrow screens (30 Dec 2026): the labels are part of the pictures, so readable labels need large icons. The space
        /// beside a side icon gets smaller with the width (<see cref="SideMarginFor"/>): a 360 dp screen has the icons of a
        /// 412 dp phone. A narrow screen that is also very tall (a Galaxy Fold's cover) first tries icons this share of its
        /// width, moved in a little from the ring.
        /// </summary>
        public const float NarrowWidth = 380f, TallShape = 2.35f, TallNarrowIconShare = 0.265f;

        /// <summary>The narrowest picture (dp): below this the icons could not stay readable, so the scene scrolls instead.</summary>
        public const float MinPictureWidth = 260f;

        /// <summary>The logo and the greeting go beside the ring when there is at least this much room there (dp).</summary>
        public const float MinBesideWidth = 150f;

        /// <summary>The lowest row of home_header's corner ornaments (same measure as <see cref="LineTopV"/>): text beside the ring starts below it.</summary>
        public const float OrnamentBottomV = 796f / 3840f;

        /// <summary>The visible part of an icon picture (shares of its size): x 7–93 %, y 6–92 % (transparent margins around).</summary>
        public const float IconVisibleLeft = 0.07f, IconVisibleTop = 0.06f, IconVisibleBottom = 0.92f;

        /// <summary>Where the status pill ("Free Spin Ready!", "Soon") starts: directly under the label in the picture.</summary>
        public const float StatusTop = 0.90f;

        /// <summary>The smallest distance between an icon and the screen edge (dp, client: 8–12); icons scale / move in, never cut off.</summary>
        public const float SideMargin = 10f;

        /// <summary>… on narrow screens (client, 30 Dec 2026: the ring uses more of the width): 4 dp at 360 dp, <see cref="SideMargin"/> from 412 dp.</summary>
        public const float NarrowSideMargin = 4f;

        public static float SideMarginFor(float width) =>
            NarrowSideMargin + (SideMargin - NarrowSideMargin) * Math.Max(0f, Math.Min(1f, (width - 360f) / 52f));

        /// <summary>The tip of the Mandir's flag pole in home_bg (2300 / 3840, right under the ring's bottom ornament) and the gap Donate keeps above it.</summary>
        public const float FlagTopV = 2300f / 3840f, FlagGap = 4f;

        /// <summary>Space kept between any two things (dp).</summary>
        public const float Gap = 6f;

        /// <summary>The round badge of an icon (radius as a share of its size), for "never touching" checks.</summary>
        public const float BadgeRadius = 0.40f;

        // ---- Featured Today (home_middle_frame, 1448 × 1086, the gold frame at x 33–1414, y 192–966) ----

        public const float CardAspect = (1414f - 33f) / (966f - 192f);

        /// <summary>Where the frame sits in the picture (shares of its width / height): the picture is larger than the card.</summary>
        public const float FrameLeft = 33f / 1448f, FrameTop = 192f / 1086f, FrameWidth = (1414f - 33f) / 1448f, FrameHeight = (966f - 192f) / 1086f;

        /// <summary>The card: at most / at least these shares of the ring's width.</summary>
        public const float CardRingShare = 0.60f, CardMinRingShare = 0.30f;

        /// <summary>
        /// The card always has room for "Featured Today" on one line and the Coming Soon chip (30 Dec 2026): never narrower
        /// than this (dp; the larger one from a 480 dp screen). Where the ring is too low for the picture's own shape it
        /// gets flatter instead, at most <see cref="CardMaxAspect"/>.
        /// </summary>
        public const float CardMinWidth = 116f, CardMinWidthWide = 126f, CardMaxAspect = 2.3f;

        public static float CardMinWidthFor(float width) => width >= 480f ? CardMinWidthWide : CardMinWidth;

        /// <summary>The room for text inside the card's gold border (its picture's border and round corners left out).</summary>
        public static float CardTextWidth(Box card) => Math.Max(0f, card.Width * 0.92f - 8f);
        public static float CardTextHeight(Box card) => Math.Max(0f, card.Height * 0.88f);

        // ---- Logo (home_logo_dark_bg, 1774 × 887; visible y 52–796) ----

        public const float LogoAspect = 1774f / 887f, LogoTrimTop = 52f / 887f, LogoTrimBottom = (887f - 796f) / 887f;

        /// <summary>The logo inside the ring: at most / at least these shares of the column width.</summary>
        public const float LogoMaxShare = 0.42f, LogoMinShare = 0.22f;

        /// <summary>The logo above the ring (when there is room): at most this share of the column.</summary>
        public const float LogoAboveMaxShare = 0.70f;

        /// <summary>Space between the logo, the greeting and the card (dp).</summary>
        public const float HeroGap = 6f;

        /// <summary>
        /// Inside the ring: the clear space between the greeting and Featured Today (30 Dec 2026: they almost touched on an
        /// iPad). A phone short enough to have the greeting inside keeps <see cref="HeroGap"/>, else its Home would scroll.
        /// </summary>
        public static float GreetingCardGap(float width) => width >= 480f ? 12f : HeroGap;

        /// <summary>The status pills' size factor: 1 from a 412 dp column, never below 0.8.</summary>
        public static float StatusScaleFor(float column) => Math.Max(0.8f, Math.Min(1f, column / 412f));

        /// <summary>Short screens (16:9 and shorter) use the compact top bar so the ring's top icons fit below it.</summary>
        public static bool CompactTopBar(float width, float height) => width > 0 && height / width < 1.9f;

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
            public const float DefaultMaxWidth = 520f;
            /// <summary>The column width (Theme --content-max-width): icons, logo and pills are sized from it.</summary>
            public float MaxWidth = DefaultMaxWidth;
            /// <summary>From the bottom bar's top edge to the screen's bottom.</summary>
            public float BarClear;
            /// <summary>Where the scene may start: below the top bar (and the small lines under it) and the divider line (<see cref="LineBlock"/>).</summary>
            public float TopBottom;
            /// <summary>The greeting row's height at <see cref="Scene.GreetingWidth"/> (0 when hidden).</summary>
            public float GreetingHeight;
            /// <summary>The status pills' height at full size (× <see cref="StatusScaleFor"/>).</summary>
            public float StatusHeight = 22f;
            /// <summary>Per <see cref="Spot"/> (index = (int)Spot): is an icon there, and how wide its status pill is at full size (0 = none).</summary>
            public bool[] Shown = { true, true, true, true, true, true, true };
            public float[] StatusWidth = new float[7];
            /// <summary>True (a child's own login): the shown icons share the ring evenly (<see cref="EvenAngle"/>); false: their fixed places.</summary>
            public bool EvenlySpaced;
        }

        /// <summary>
        /// The shown icons' angles on the ring (index = (int)Spot). <paramref name="order"/>: the shown spots clockwise when
        /// they are spread evenly, null for the fixed places.
        /// </summary>
        static float[] AnglesFor(Input input, out List<Spot> order)
        {
            var angles = new float[7];
            foreach (var spot in Spots) angles[(int)spot] = AngleOf(spot);
            order = null;
            if (!input.EvenlySpaced) return angles;
            order = new List<Spot>();
            foreach (var spot in Clockwise)
                if (input.Shown[(int)spot]) order.Add(spot);
            for (int i = 0; i < order.Count; i++) angles[(int)order[i]] = EvenAngle(i, order.Count);
            return angles;
        }

        static float Sin(float degrees) => (float)Math.Sin(degrees * Math.PI / 180.0);

        public sealed class Scene
        {
            /// <summary>home_bg's rectangle: as wide as the screen (narrower and centred when the height needs it), bottom on the scene's bottom (+ <see cref="Drop"/>), never stretched.</summary>
            public Box Image;
            /// <summary>Short phones: how far the picture's bottom is below the scene's, and the top icons slid down the ring (dp; else 0).</summary>
            public float Drop, Slide;
            public float IconSize;
            /// <summary>Per <see cref="Spot"/>: the icon's angle on the ring.</summary>
            public float[] Angles = new float[7];
            /// <summary>The two icons at the top of the ring (one or none when fewer are shown).</summary>
            public Spot[] Top = { Spot.TopLeft, Spot.TopRight };
            /// <summary>Per <see cref="Spot"/>: the icon's box (empty when not shown) and its status pill (empty when none).</summary>
            public Box[] Icons = new Box[7], Status = new Box[7];
            /// <summary>Featured Today (the visible gold frame).</summary>
            public Box Card;
            /// <summary>The logo picture (with its transparent margins).</summary>
            public Box Logo;
            /// <summary>The greeting row (its width is set by the screen; the height is the measured one).</summary>
            public Box Greeting;
            /// <summary>True: the logo and the greeting are above the ring (tall phones); false: inside it.</summary>
            public bool HeroAbove;
            /// <summary>True: they are to the left of the ring (a screen about as wide as tall, or wider).</summary>
            public bool HeroBeside;
            public float GreetingWidth;
            public float StatusScale = 1f;
            /// <summary>The scroll content's height: the visible height; more only on a phone in landscape or with very large text.</summary>
            public float ContentHeight;
            /// <summary>False only when the logo, greeting and card could not all keep their gaps at their smallest.</summary>
            public bool Fits;

            public float MandirTop => Image.Y + Image.Height * MandirTopV;
            public float MandirBase => Image.Y + Image.Height * MandirBaseV;

            /// <summary>The logo without its transparent top / bottom margins.</summary>
            public Box LogoVisible => new Box(Logo.X, Logo.Y + Logo.Height * LogoTrimTop, Logo.Width, Logo.Height * (1f - LogoTrimTop - LogoTrimBottom));
        }

        /// <summary>A spot's point on the ring (dp) for the picture at <paramref name="image"/>.</summary>
        public static void PointOf(Box image, Spot spot, out float x, out float y) => PointOf(image, AngleOf(spot), out x, out y);

        /// <summary>The ring's point at an angle (degrees as in <see cref="AngleOf"/>).</summary>
        public static void PointOf(Box image, float angle, out float x, out float y)
        {
            double a = angle * Math.PI / 180.0;
            x = image.X + (float)(RingCenterX + RingRadiusX * Math.Cos(a)) * image.Width;
            y = image.Y + (float)(RingCenterY + RingRadiusY * Math.Sin(a)) * image.Height;
        }

        /// <summary>How far the top of the ring's top icons is below their centre, as a share of the icon size.</summary>
        const float TopReach = 0.5f - IconVisibleTop;

        /// <summary>
        /// home_bg for a phone (fix after the phone test, 2 Dec 2026): exactly as wide as the screen (never stretched,
        /// never wider: the whole gold ring with its side ornaments stays on screen), bottom edge on the scene's bottom
        /// (the Mandir whole above the bar). A taller screen leaves room above the picture, filled with the picture's own
        /// top-row sky colours (HomeBackground); a shorter one crops the plain sky at the top.
        /// </summary>
        public static Box Fit(float width, float contentHeight)
        {
            if (width <= 0 || contentHeight <= 0) return default;
            float ih = width / ImageAspect;
            return new Box(0f, contentHeight - ih, width, ih);
        }

        /// <summary>The same for a picture <paramref name="pictureWidth"/> wide, centred on the screen.</summary>
        public static Box Fit(float width, float contentHeight, float pictureWidth)
        {
            if (width <= 0 || contentHeight <= 0 || pictureWidth <= 0) return default;
            float ih = pictureWidth / ImageAspect;
            return new Box((width - pictureWidth) / 2f, contentHeight - ih, pictureWidth, ih);
        }

        /// <summary>The room the divider line takes below the top bar: the gap and the line itself.</summary>
        public static float LineBlock(float width) => LineGap + (LineBottomV - LineTopV) * width / ImageAspect;

        /// <summary>
        /// home_header for a top bar that ends at <paramref name="barBottom"/>: as wide as the screen, its divider line
        /// <see cref="LineGap"/> below the bar. The room above is filled with its own top-row colours (HomeBackground).
        /// </summary>
        public static Box HeaderFor(float width, float barBottom)
        {
            if (width <= 0) return default;
            float ih = width / ImageAspect;
            return new Box(0f, barBottom + LineGap - LineTopV * ih, width, HeaderShare * ih);
        }

        /// <summary>
        /// Icon size: <see cref="IconShare"/> of the column, but never so large that a side icon (on the ring's side
        /// ornament) comes closer than <see cref="SideMarginFor"/> to the screen edge: the icons scale with the screen width.
        /// </summary>
        public static float IconForWidth(float width, float column)
        {
            float left = (RingCenterX - RingRadiusX) * width, right = width - (RingCenterX + RingRadiusX) * width;
            float bySides = (Math.Min(left, right) - SideMarginFor(width)) / (0.5f - IconVisibleLeft);
            return Math.Max(0f, Math.Min(IconShare * column, bySides));
        }

        /// <summary>The icon size on a centred picture narrower than the screen (<see cref="NarrowIconShare"/>, same side margin).</summary>
        static float IconForPicture(float width, float column, float picture)
        {
            float beside = (width - picture) / 2f + Math.Min(RingCenterX - RingRadiusX, 1f - RingCenterX - RingRadiusX) * picture;
            float bySides = (beside - SideMarginFor(width)) / (0.5f - IconVisibleLeft);
            return Math.Max(0f, Math.Min(Math.Min(IconShare * column, bySides), NarrowIconShare * picture));
        }

        /// <summary>
        /// The scene for a screen: the picture as wide as the screen when everything fits its height, else the widest centred
        /// picture that does. Only when even <see cref="MinPictureWidth"/> is too tall does the full-width scene scroll.
        /// </summary>
        public static Scene For(Input input)
        {
            if (input == null || input.Width <= 0 || input.Height <= 0) return new Scene();
            Scene scene;
            if (input.Width < NarrowWidth && input.Height >= TallShape * input.Width)
            {
                scene = Build(input, input.Width, mayScroll: false, icon: TallNarrowIconShare * input.Width);
                if (scene != null && scene.HeroAbove && scene.Drop <= 0f && scene.Logo.Width >= 0.3f * input.Width
                    && Overlaps(scene, input.TopBottom).Count == 0) return scene;
            }
            scene = Build(input, input.Width, mayScroll: false);
            if (scene != null) return scene;
            for (float picture = input.Width * 0.98f; picture >= MinPictureWidth; picture *= 0.98f)
            {
                scene = Build(input, picture, mayScroll: false);
                if (scene != null && Overlaps(scene, input.TopBottom).Count == 0) return scene;
            }
            return Build(input, input.Width, mayScroll: true);
        }

        /// <summary>
        /// One try with a picture this wide (and icons of <paramref name="icon"/> dp to start with, 0 = the usual size); null
        /// when it does not fit on one screen (never null with <paramref name="mayScroll"/>).
        /// </summary>
        static Scene Build(Input input, float picture, bool mayScroll, float icon = 0f)
        {
            var scene = new Scene();
            float w = input.Width, column = input.MaxWidth > 0 ? Math.Min(w, input.MaxWidth) : w;
            bool full = picture >= w;
            float least = Math.Min(MinIconShare * column, Math.Max(MinIconSize, MinIconShare * picture));
            float s = Math.Max(least, icon > 0f ? icon : full ? IconForWidth(w, column) : IconForPicture(w, column, picture));

            // The top icons' visible top stays below the top bar. A short upright phone first lets the picture move down a
            // little, then the top icons slide down the ring: no scrolling at 360 × 640. What is still missing: a narrower
            // picture (For), or a taller scene that scrolls, picture and icons together.
            float ih = picture / ImageAspect;
            scene.Angles = AnglesFor(input, out var order);
            if (order != null) scene.Top = order.GetRange(0, Math.Min(2, order.Count)).ToArray();
            float topAngle = scene.Top.Length > 0 ? scene.Angles[(int)scene.Top[0]] : AngleOf(Spot.TopLeft);
            float needed = input.TopBottom + Gap + TopReach * s + ih * (1f - RingCenterY + RingRadiusY * Sin(-topAngle));
            scene.StatusScale = StatusScaleFor(Math.Min(column, picture));
            float missing = Math.Max(0f, needed - input.Height);
            float maxDrop = full && input.Height >= 1.5f * w ? MaxDropV * ih : 0f;
            if (missing > 0f && maxDrop > 0f)
            {
                scene.Drop = Math.Min(missing, maxDrop);
                missing -= scene.Drop;
                scene.Slide = Math.Min(missing, SlideRoom(input, scene.Angles, order, s, ih, scene.StatusScale));
                missing -= scene.Slide;
            }
            if (missing > 0.01f && !mayScroll) return null;
            float contentHeight = input.Height + missing;
            scene.ContentHeight = contentHeight;
            scene.Image = Fit(w, contentHeight + scene.Drop, picture);
            // Inside the ring there is room for Featured Today (and, when there is no room above, the logo and the
            // greeting); if not, the icons get a little smaller (never below MinIconShare).
            for (float size = s; ; size = Math.Max(least, size * 0.97f))
            {
                scene.IconSize = size;
                Arrange(scene, input, column);
                if (scene.Fits || size <= least) break;
            }
            // Still no room (a short screen with a large font): never overlap; the picture moves down (first behind the bar
            // as far as it may, then the scene gets taller and scrolls), so the logo and the greeting fit above the ring.
            if (!scene.Fits)
            {
                scene.IconSize = s;
                float dropped = scene.Drop;
                float most = mayScroll ? input.Height * 2f : maxDrop - dropped + 7.9f;   // without scrolling: as far as the picture may drop
                for (float grow = 8f; !scene.Fits && grow <= most; grow += 8f)
                {
                    scene.Drop = Math.Max(dropped, Math.Min(dropped + grow, maxDrop));
                    scene.ContentHeight = mayScroll ? contentHeight + grow - (scene.Drop - dropped) : contentHeight;
                    scene.Image = Fit(w, scene.ContentHeight + scene.Drop, picture);
                    Arrange(scene, input, column);
                }
                if (!scene.Fits && !mayScroll) return null;
            }
            return scene;
        }

        /// <summary>How far the top icons may slide down the ring: at most <see cref="MaxSlideV"/>, their status pills never on the side icons.</summary>
        static float SlideRoom(Input input, float[] angles, List<Spot> order, float s, float ih, float statusScale)
        {
            float room = MaxSlideV * ih;
            var pairs = new[] { (Top: Spot.TopLeft, Side: Spot.Left), (Top: Spot.TopRight, Side: Spot.Right) };
            if (order != null)
            {
                if (order.Count < 3) return room;   // nothing below the top icons at the sides
                pairs = new[] { (Top: order[0], Side: order[order.Count - 1]), (Top: order[1], Side: order[2]) };
            }
            foreach (var pair in pairs)
            {
                float apart = RingRadiusY * ih * (Sin(angles[(int)pair.Side]) - Sin(angles[(int)pair.Top]));   // side icon below top icon
                if (!input.Shown[(int)pair.Top] || !input.Shown[(int)pair.Side] || !(input.StatusWidth[(int)pair.Top] > 0f)) continue;
                float pillBottom = (StatusTop - 0.5f) * s + input.StatusHeight * statusScale;   // below the top icon's centre
                room = Math.Min(room, apart - BadgeRadius * s - pillBottom - 1f);
            }
            return Math.Max(0f, room);
        }

        /// <summary>A top icon's place after sliding <paramref name="slide"/> dp down along the ring.</summary>
        static void SlideDown(Box image, float slide, ref float x, ref float y)
        {
            float cx = image.X + RingCenterX * image.Width, cy = image.Y + RingCenterY * image.Height;
            y += slide;
            double v = (y - cy) / (RingRadiusY * image.Height);
            float reach = RingRadiusX * image.Width * (float)Math.Sqrt(Math.Max(0.0, 1.0 - v * v));
            x = x < cx ? cx - reach : cx + reach;
        }

        static void Arrange(Scene scene, Input input, float column)
        {
            PlaceIcons(scene, input);
            scene.HeroBeside = false;
            float inner = Math.Min(column, scene.Image.Width);   // a narrower picture: smaller things on it
            bool above = PlaceAbove(scene, input, column, LogoMinShare * inner);
            bool beside = !above && PlaceBeside(scene, input, column);
            PlaceInside(scene, input, inner, withHero: !above && !beside);
        }

        /// <summary>
        /// A screen wider than tall with a narrower picture (an open foldable turned sideways): the logo with the greeting under it to
        /// the left of the ring, below the header's corner ornament and above the bottom bar.
        /// </summary>
        static bool PlaceBeside(Scene scene, Input input, float column)
        {
            if (scene.Image.Width >= input.Width || input.Width <= input.Height) return false;
            float right = input.Width;
            foreach (var o in Obstacles(scene)) right = Math.Min(right, o.X);
            float room = right - Gap - SideMargin;
            if (room < MinBesideWidth) return false;
            const float visibleShare = 1f - LogoTrimTop - LogoTrimBottom;
            float logoW = Math.Min(room, LogoMaxShare * column), logoH = logoW / LogoAspect, logoVisible = logoH * visibleShare;
            float gh = Math.Max(0f, input.GreetingHeight), heroH = logoVisible + (gh > 0 ? HeroGap + gh : 0f);
            float floor = input.Height - input.BarClear - HeroGap;
            float ornament = input.TopBottom + (OrnamentBottomV - LineBottomV) * input.Width / ImageAspect;
            float top = Math.Max(input.TopBottom + HeroGap, Math.Min(ornament, floor - heroH));
            if (top + heroH > floor + 0.01f) return false;
            scene.Logo = new Box(SideMargin + (room - logoW) / 2f, top - LogoTrimTop * logoH, logoW, logoH);
            scene.GreetingWidth = room;
            scene.Greeting = new Box(SideMargin, top + logoVisible + HeroGap, room, gh);
            scene.HeroAbove = false;
            scene.HeroBeside = true;
            return true;
        }

        /// <summary>The space above the top icons for the logo + greeting (from the top bar down to the top icons).</summary>
        static bool PlaceAbove(Scene scene, Input input, float column, float leastLogo)
        {
            float ringTop = float.MaxValue;
            foreach (var spot in scene.Top)
                if (!scene.Icons[(int)spot].IsEmpty) ringTop = Math.Min(ringTop, Visible(scene.Icons[(int)spot]).Y);
            if (ringTop == float.MaxValue) ringTop = scene.Image.Y + (RingCenterY - RingRadiusY) * scene.Image.Height;
            float bandTop = input.TopBottom + HeroGap, bandBottom = ringTop - HeroGap;
            float gh = Math.Max(0f, input.GreetingHeight);
            float logoRoom = bandBottom - bandTop - (gh > 0 ? gh + HeroGap : 0f);
            const float visibleShare = 1f - LogoTrimTop - LogoTrimBottom;
            float logoW = Math.Min(LogoAboveMaxShare * column, logoRoom / visibleShare * LogoAspect);
            if (logoW < leastLogo) return false;
            float logoH = logoW / LogoAspect, logoVisible = logoH * visibleShare;
            float heroH = logoVisible + (gh > 0 ? HeroGap + gh : 0f);
            float heroTop = bandTop + Math.Max(0f, (bandBottom - bandTop - heroH) / 2f);
            float cx = input.Width / 2f;
            scene.Logo = new Box(cx - logoW / 2f, heroTop - LogoTrimTop * logoH, logoW, logoH);
            scene.GreetingWidth = column - 2f * SideMargin;
            scene.Greeting = new Box(cx - scene.GreetingWidth / 2f, heroTop + logoVisible + HeroGap, scene.GreetingWidth, gh);
            scene.HeroAbove = true;
            return true;
        }

        static void PlaceIcons(Scene scene, Input input)
        {
            float s = scene.IconSize, half = s / 2f, visibleHalf = s * (0.5f - IconVisibleLeft);
            float margin = SideMarginFor(input.Width), minX = visibleHalf + margin, maxX = input.Width - visibleHalf - margin;
            float flagTop = scene.Image.Y + FlagTopV * scene.Image.Height;
            foreach (var spot in Spots)
            {
                int i = (int)spot;
                if (input.Shown != null && i < input.Shown.Length && !input.Shown[i])
                {
                    scene.Icons[i] = scene.Status[i] = default;
                    continue;
                }
                PointOf(scene.Image, scene.Angles[i], out float cx, out float cy);
                if (scene.Slide > 0f && Array.IndexOf(scene.Top, spot) >= 0) SlideDown(scene.Image, scene.Slide, ref cx, ref cy);
                if (maxX >= minX) cx = Math.Max(minX, Math.Min(maxX, cx));   // never closer than the side margin to an edge
                // Donate (evenly spaced: whichever icon is at the bottom-centre) sits on the ring's bottom ornament, right above
                // the Mandir's flag: it moves up so it (and its label) ends above the flag pole's tip with a small gap; the
                // flag and spire stay visible.
                if (IsBottomCentre(scene.Angles[i])) cy = Math.Min(cy, flagTop - FlagGap - (IconVisibleBottom - 0.5f) * s);
                scene.Icons[i] = new Box(cx - half, cy - half, s, s);
                float sw = (input.StatusWidth != null && i < input.StatusWidth.Length ? input.StatusWidth[i] : 0f) * scene.StatusScale;
                scene.Status[i] = sw > 0 ? new Box(cx - sw / 2f, cy - half + StatusTop * s, sw, input.StatusHeight * scene.StatusScale) : default;
            }
        }

        static bool IsBottomCentre(float angle) => Math.Abs(angle - 90f) < 0.5f;

        /// <summary>The visible part of an icon (its transparent margins left out).</summary>
        public static Box Visible(Box icon) => icon.IsEmpty ? icon : new Box(
            icon.X + IconVisibleLeft * icon.Width, icon.Y + IconVisibleTop * icon.Height,
            icon.Width * (1f - 2f * IconVisibleLeft), icon.Height * (IconVisibleBottom - IconVisibleTop));

        static List<Box> Obstacles(Scene scene)
        {
            var list = new List<Box>();
            for (int i = 0; i < 7; i++)
            {
                if (!scene.Icons[i].IsEmpty) list.Add(Visible(scene.Icons[i]));
                if (!scene.Status[i].IsEmpty) list.Add(scene.Status[i]);
            }
            return list;
        }

        static bool Clear(Box b, List<Box> obstacles)
        {
            foreach (var o in obstacles)
                if (b.Overlaps(o, Gap - 0.01f)) return false;
            return true;
        }

        /// <summary>The first y (from <paramref name="from"/> down to <paramref name="to"/>) where a box of this size is clear.</summary>
        static bool FirstClear(float x, float width, float height, float from, float to, List<Box> obstacles, out float y)
        {
            for (y = from; y + height <= to + 0.01f; y += 1f)
                if (Clear(new Box(x, y, width, height), obstacles)) return true;
            return false;
        }

        /// <summary>
        /// Inside the ring: the logo, the greeting and Featured Today stacked, centred on the ring's centre line, each
        /// clear of every icon and status pill. Sizes go down together (logo <see cref="LogoMaxShare"/> →
        /// <see cref="LogoMinShare"/> of the column, card <see cref="CardRingShare"/> → <see cref="CardMinRingShare"/> of the
        /// ring) until everything fits; the logo sits as high as it can (between the two top icons when there is room), the
        /// card as close to the ring's centre as it can.
        /// </summary>
        static void PlaceInside(Scene scene, Input input, float column, bool withHero = true)
        {
            var img = scene.Image;
            float cx = img.X + RingCenterX * img.Width, ringCy = img.Y + RingCenterY * img.Height;
            float top = img.Y + InsideTopV * img.Height, bottom = img.Y + InsideBottomV * img.Height;
            float ring = 2f * RingRadiusX * img.Width;
            float minWidth = CardMinWidthFor(input.Width);
            var obstacles = Obstacles(scene);

            // The greeting is as wide as the room between the side icons (its text wraps inside it).
            float left = 0f, right = input.Width;
            foreach (var spot in Spots)
            {
                var icon = scene.Icons[(int)spot];
                if (icon.IsEmpty || IsBottomCentre(scene.Angles[(int)spot])) continue;
                if (icon.CenterX < cx) left = Math.Max(left, Visible(icon).Right + Gap);
                else right = Math.Min(right, Visible(icon).X - Gap);
            }
            float sideRoom = Math.Max(0f, 2f * Math.Min(cx - left, right - cx));
            if (!withHero)
            {
                // The logo and the greeting are above or beside the ring: only Featured Today goes inside.
                float smallest = Math.Max(minWidth, CardMinRingShare * ring);
                scene.Fits = PlaceCard(cx, ring, smallest, top, bottom, ringCy, obstacles, out scene.Card);
                if (scene.Fits)
                {
                    if (LargerIconsThanBefore(scene.IconSize, input.Width, column)) KeepCardWidth(ref scene.Card, cx, ring, top, bottom, ringCy, obstacles);
                    return;
                }
                scene.Card = new Box(cx - smallest / 2f, ringCy - smallest / CardAspect / 2f, smallest, smallest / CardAspect);
                return;
            }
            scene.HeroAbove = false;
            scene.GreetingWidth = Math.Min(column, Math.Max(sideRoom, column * 0.5f));
            float gh = Math.Max(0f, input.GreetingHeight), gw = scene.GreetingWidth;

            for (float t = 1f; t >= -0.001f; t -= 0.05f)
            {
                float logoW = (LogoMinShare + (LogoMaxShare - LogoMinShare) * t) * column;
                float logoVisible = logoW / LogoAspect * (1f - LogoTrimTop - LogoTrimBottom);
                if (!FirstClear(cx - logoW / 2f, logoW, logoVisible, top, bottom, obstacles, out float logoY)) continue;
                float next = logoY + logoVisible + HeroGap;
                float greetY = next;
                if (gh > 0 && !FirstClear(cx - gw / 2f, gw, gh, next, bottom, obstacles, out greetY)) continue;
                float cardTop = gh > 0 ? greetY + gh + GreetingCardGap(input.Width) : next;
                float minCard = (CardMinRingShare + (CardRingShare - CardMinRingShare) * t * 0.5f) * ring;
                if (!PlaceCard(cx, ring, Math.Max(minWidth, minCard), cardTop, bottom, ringCy, obstacles, out var card)) continue;
                float logoH = logoW / LogoAspect;
                scene.Logo = new Box(cx - logoW / 2f, logoY - LogoTrimTop * logoH, logoW, logoH);
                scene.Greeting = gh > 0 ? new Box(cx - gw / 2f, greetY, gw, gh) : new Box(cx - gw / 2f, next, gw, 0f);
                scene.Card = card;
                scene.Fits = true;
                return;
            }

            // Nothing fits (a very small or very wide area): the smallest sizes, stacked from the top of the inside.
            float lw = LogoMinShare * column, lh = lw / LogoAspect;
            scene.Logo = new Box(cx - lw / 2f, top - LogoTrimTop * lh, lw, lh);
            scene.Greeting = new Box(cx - gw / 2f, top + lh * (1f - LogoTrimTop - LogoTrimBottom) + HeroGap, gw, gh);
            float mw = Math.Max(minWidth, CardMinRingShare * ring);
            scene.Card = new Box(cx - mw / 2f, scene.Greeting.Bottom + HeroGap, mw, mw / CardAspect);
            scene.Fits = false;
        }

        /// <summary>A phone whose icons are larger than they were with the full side margin (30 Dec 2026, <see cref="SideMarginFor"/>).</summary>
        static bool LargerIconsThanBefore(float icon, float width, float column)
        {
            if (width >= 480f) return false;
            float side = Math.Min(RingCenterX - RingRadiusX, 1f - RingCenterX - RingRadiusX) * width;
            return icon > Math.Min(IconShare * column, (side - SideMargin) / (0.5f - IconVisibleLeft)) + 0.01f;
        }

        /// <summary>
        /// The larger icons on narrow phones leave less height for Featured Today; it must not get narrower for that. It keeps
        /// its usual share of the ring's width and only gets a little flatter (at most <see cref="CardMaxAspect"/>).
        /// </summary>
        static void KeepCardWidth(ref Box card, float cx, float ring, float from, float to, float ringCy, List<Box> obstacles)
        {
            for (float cw = CardRingShare * ring; cw > card.Width + 0.01f; cw -= ring * 0.02f)
            {
                float height = Math.Min(cw / CardAspect, card.Height);
                if (cw / height > CardMaxAspect || !BestCardY(cx - cw / 2f, cw, height, from, to, ringCy, obstacles, out float y)) continue;
                card = new Box(cx - cw / 2f, y, cw, height);
                return;
            }
        }

        /// <summary>
        /// Featured Today between <paramref name="from"/> and <paramref name="to"/>: the largest card in the picture's own
        /// shape that is clear of everything, never narrower than <paramref name="least"/>; else that width, flatter.
        /// </summary>
        static bool PlaceCard(float cx, float ring, float least, float from, float to, float ringCy, List<Box> obstacles, out Box card)
        {
            for (float cw = Math.Max(least, CardRingShare * ring); cw >= least - 0.01f; cw -= ring * 0.02f)
                if (TryCard(cw, CardAspect, out card)) return true;
            for (float aspect = CardAspect; aspect <= CardMaxAspect + 0.001f; aspect += 0.1f)
                if (TryCard(least, aspect, out card)) return true;
            card = default;
            return false;

            bool TryCard(float width, float aspect, out Box box)
            {
                float height = width / aspect;
                bool clear = BestCardY(cx - width / 2f, width, height, from, to, ringCy, obstacles, out float y);
                box = clear ? new Box(cx - width / 2f, y, width, height) : default;
                return clear;
            }
        }

        /// <summary>The clear card position closest to the ring's centre (the card centred on it when possible).</summary>
        static bool BestCardY(float x, float width, float height, float from, float to, float ringCy, List<Box> obstacles, out float best)
        {
            best = 0f;
            float ideal = ringCy - height / 2f, bestDistance = float.MaxValue;
            for (float y = from; y + height <= to + 0.01f; y += 1f)
            {
                if (!Clear(new Box(x, y, width, height), obstacles)) continue;
                float d = Math.Abs(y - ideal);
                if (d < bestDistance) { bestDistance = d; best = y; }
            }
            return bestDistance < float.MaxValue;
        }

        /// <summary>For tests: icons closer than <see cref="SideMarginFor"/> to an edge, or pills outside the screen.</summary>
        public static List<string> OutsideScreen(Scene scene, float width)
        {
            var problems = new List<string>();
            float margin = SideMarginFor(width);
            for (int i = 0; i < 7; i++)
            {
                if (scene.Icons[i].IsEmpty) continue;
                var v = Visible(scene.Icons[i]);
                if (v.X < margin - 0.01f || v.Right > width - margin + 0.01f) problems.Add($"icon {(Spot)i} outside the side margin");
                var p = scene.Status[i];
                if (!p.IsEmpty && (p.X < -0.01f || p.Right > width + 0.01f)) problems.Add($"status {(Spot)i} clipped");
            }
            return problems;
        }

        /// <summary>For tests: does Donate (or anything else on the ring's centre line) reach the Mandir's flag?</summary>
        public static bool CoversFlag(Scene scene)
        {
            float flagTop = scene.Image.Y + FlagTopV * scene.Image.Height;
            foreach (var spot in Spots)
                if (IsBottomCentre(scene.Angles[(int)spot]) && !scene.Icons[(int)spot].IsEmpty
                    && Visible(scene.Icons[(int)spot]).Bottom > flagTop - FlagGap + 0.01f) return true;
            return scene.Card.Bottom > flagTop - FlagGap + 0.01f;
        }

        static float CircleToBox(float cx, float cy, Box b)
        {
            float dx = Math.Max(Math.Max(b.X - cx, 0f), cx - b.Right);
            float dy = Math.Max(Math.Max(b.Y - cy, 0f), cy - b.Bottom);
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>
        /// For tests: anything that touches. Icons (round badges) keep apart; a status pill stays off the other icons; the
        /// logo, greeting and card stay off every icon and pill and off each other; the top icons stay below the top bar.
        /// </summary>
        public static List<string> Overlaps(Scene scene, float topBottom = 0f)
        {
            var problems = new List<string>();
            float r = BadgeRadius * scene.IconSize;
            var inside = new List<KeyValuePair<string, Box>>
            {
                new KeyValuePair<string, Box>("logo", scene.LogoVisible),
                new KeyValuePair<string, Box>("greeting", scene.Greeting),
                new KeyValuePair<string, Box>("card", scene.Card),
            };
            for (int a = 0; a < inside.Count; a++)
            for (int b = a + 1; b < inside.Count; b++)
                if (inside[a].Value.Overlaps(inside[b].Value, HeroGap - 0.01f)) problems.Add($"{inside[a].Key} and {inside[b].Key}");
            for (int i = 0; i < 7; i++)
            {
                var icon = scene.Icons[i];
                if (icon.IsEmpty) continue;
                var visible = Visible(icon);
                if (visible.Y < topBottom - 0.01f) problems.Add($"icon {(Spot)i} under the top bar");
                foreach (var e in inside)
                {
                    if (visible.Overlaps(e.Value, Gap - 0.01f)) problems.Add($"icon {(Spot)i} and the {e.Key}");
                    if (scene.Status[i].Overlaps(e.Value, Gap - 0.01f)) problems.Add($"status {(Spot)i} and the {e.Key}");
                }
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
            return problems;
        }
    }
}
