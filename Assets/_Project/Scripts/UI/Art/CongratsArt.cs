using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The drawn decorations of the Congratulations page (client reference "CONGRATS REFERENCE PAGE", 18 Nov 2026; client
    /// feedback 19 Nov 2026), all in UI Toolkit (Painter2D), never the reference image. Each one is drawn on an element from
    /// the UXML by class (<see cref="Apply"/>) and only when its size changes; the screen animates opacity only
    /// (<see cref="CongratsMotion"/>).
    ///   .congrats__bubble-art  → the speech bubble: a plump oval (superellipse) in cream with a gold border and a soft
    ///                            glow, its small curved tail pointing down at the mascot, one outline (no seam)
    ///   .congrats__stage-art   → golden halo ring (open at the bottom) and the platform glow (never above the platform's top
    ///                            edge): nothing between the feet. No orbit swoosh (removed 19 Nov 2026): it showed
    ///                            through the gaps around the mascot's arms and waist
    ///   .congrats__sparkle     → a four-point gold sparkle (twinkles)
    ///   .congrats__rays--left / --right → three short orange lines on each side of the name
    ///   .congrats__lotus       → the small gold lotus on top of the bubble
    ///   .congrats__divider     → the lotus divider under the subtitle: one short gold line on each side, mirrored,
    ///                            centred on the screen, not on the text above it (<see cref="CentreOnScreen"/>)
    /// </summary>
    public static class CongratsArt
    {
        public const string BubbleClass = "congrats__bubble-art";
        public const string StageClass = "congrats__stage-art";
        public const string SparkleClass = "congrats__sparkle";
        public const string RaysLeftClass = "congrats__rays--left";
        public const string RaysRightClass = "congrats__rays--right";
        public const string LotusClass = "congrats__lotus";
        public const string DividerClass = "congrats__divider";

        public static void Apply(VisualElement root)
        {
            Hook(root, BubbleClass, DrawBubble);
            Hook(root, StageClass, DrawStage);
            Hook(root, SparkleClass, DrawSparkle);
            Hook(root, RaysLeftClass, (mgc, r) => DrawRays(mgc, r, left: true));
            Hook(root, RaysRightClass, (mgc, r) => DrawRays(mgc, r, left: false));
            Hook(root, LotusClass, DrawLotusMark);
            Hook(root, DividerClass, DrawDivider);
            root.Query(className: DividerClass).ForEach(e => e.RegisterCallback<GeometryChangedEvent>(_ => CentreOnScreen(e)));
        }

        static void Hook(VisualElement root, string className, System.Action<MeshGenerationContext, Rect> draw)
        {
            root.Query(className: className).ForEach(e =>
            {
                e.pickingMode = PickingMode.Ignore;
                e.generateVisualContent += mgc =>
                {
                    var r = e.contentRect;
                    if (float.IsNaN(r.width) || float.IsNaN(r.height) || r.width < 4f || r.height < 4f) return;
                    draw(mgc, r);
                };
            });
        }

        // ---- The speech bubble (client, 19 Nov 2026: "a rounded oval, like a cartoon speech bubble") ----

        /// <summary>The bubble's shape: |x/a|^n + |y/b|^n = 1. 2 = an ellipse; 2.6 = a plump oval with room for the text.</summary>
        public const float BubbleExponent = 2.6f;
        /// <summary>The outline sits this far inside the element (half the gold border).</summary>
        public const float BubbleInset = 2f;
        /// <summary>The least padding above and below the text, and the free space kept around the text's corners.</summary>
        public const float BubbleMinPad = 12f, BubbleTextMargin = 4f;
        /// <summary>The text never reaches further than this share of the half width (the horizontal padding sees to it).</summary>
        public const float BubbleMaxReach = 0.94f;
        /// <summary>The tail: its length below the bubble and where it starts / ends / points (share of the half width, right of centre).</summary>
        public const float TailLength = 16f, TailNearX = 0.06f, TailFarX = 0.24f, TailTipX = -0.02f;

        /// <summary>A point on the bubble's outline (centre <paramref name="c"/>, half axes a, b; 0° = right, 90° = bottom).</summary>
        public static Vector2 OnBubble(Vector2 c, float a, float b, float degrees)
        {
            float t = degrees * Mathf.Deg2Rad, cos = Mathf.Cos(t), sin = Mathf.Sin(t), e = 2f / BubbleExponent;
            return new Vector2(c.x + a * Mathf.Sign(cos) * Mathf.Pow(Mathf.Abs(cos), e),
                               c.y + b * Mathf.Sign(sin) * Mathf.Pow(Mathf.Abs(sin), e));
        }

        /// <summary>Whether (x, y), measured from the centre, is inside the bubble with half axes a, b.</summary>
        public static bool InsideBubble(float x, float y, float a, float b) =>
            a > 0f && b > 0f && Mathf.Pow(Mathf.Abs(x) / a, BubbleExponent) + Mathf.Pow(Mathf.Abs(y) / b, BubbleExponent) <= 1.0001f;

        /// <summary>
        /// The padding above and below the text so the oval of a bubble <paramref name="width"/> wide holds the text block
        /// (<paramref name="textHalfWidth"/> × <paramref name="textHalfHeight"/>, from the centre) with its corners inside:
        /// a short name gets a compact oval, a long or Gujarati name a taller one. Never below <see cref="BubbleMinPad"/>.
        /// </summary>
        public static float BubblePadY(float width, float textHalfWidth, float textHalfHeight)
        {
            float a = width / 2f - BubbleInset;
            if (a <= 1f || textHalfHeight <= 0f) return BubbleMinPad;
            float reach = Mathf.Clamp(textHalfWidth + BubbleTextMargin, 0f, a * BubbleMaxReach) / a;
            float q = Mathf.Pow(1f - Mathf.Pow(reach, BubbleExponent), 1f / BubbleExponent);
            float b = (textHalfHeight + BubbleTextMargin) / q;   // the half height that keeps the text's corners inside
            return Mathf.Max(BubbleMinPad, b + BubbleInset - textHalfHeight);
        }

        /// <summary>The angle (between 0° and 90°) of the bottom outline point <paramref name="share"/> of the half width right of centre.</summary>
        static float BottomAngle(float share) => Mathf.Acos(Mathf.Pow(Mathf.Clamp01(share), BubbleExponent / 2f)) * Mathf.Rad2Deg;

        /// <summary>The tail's tip below a bubble drawn in <paramref name="r"/>.</summary>
        public static Vector2 TailTip(Rect r) =>
            new Vector2(r.center.x + (r.width / 2f - BubbleInset) * TailTipX, r.yMax - BubbleInset + TailLength);

        static void BubblePath(Painter2D p, Rect r)
        {
            var c = r.center;
            float a = r.width / 2f - BubbleInset, b = r.height / 2f - BubbleInset;
            float near = BottomAngle(TailNearX), far = BottomAngle(TailFarX);   // near the centre ≈ 88°, further right ≈ 80°
            var start = OnBubble(c, a, b, near);
            var end = OnBubble(c, a, b, far);
            var tip = TailTip(r);
            p.BeginPath();
            p.MoveTo(start);
            for (float t = near + 4f; t < 360f + far; t += 4f) p.LineTo(OnBubble(c, a, b, t));   // all the way round
            p.LineTo(end);
            // The tail: a small curved point down towards the mascot, part of the same outline.
            p.QuadraticCurveTo(new Vector2(end.x - a * 0.03f, end.y + TailLength * 0.6f), tip);
            p.QuadraticCurveTo(new Vector2(start.x + a * 0.02f, start.y + TailLength * 0.35f), start);
            p.ClosePath();
        }

        static void DrawBubble(MeshGenerationContext mgc, Rect r)
        {
            var p = mgc.painter2D;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            // A soft glow around the outline (wide, faint strokes), then the cream fill, then the gold border.
            float[] glowWidth = { 16f, 10f, 5f };
            float[] glowAlpha = { 0.07f, 0.10f, 0.16f };
            for (int i = 0; i < glowWidth.Length; i++)
            {
                BubblePath(p, r);
                p.strokeColor = A(AnimationConfig.CongratsGlow, glowAlpha[i]);
                p.lineWidth = glowWidth[i];
                p.Stroke();
            }
            BubblePath(p, r);
            p.fillColor = AnimationConfig.CongratsBubble;
            p.Fill();
            p.strokeColor = AnimationConfig.CongratsGold;
            p.lineWidth = 2.5f;
            p.Stroke();
        }

        // ---- Shapes ----

        static Color A(Color c, float a) => new Color(c.r, c.g, c.b, c.a * a);

        public static Vector2 OnEllipse(Vector2 c, float rx, float ry, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(c.x + Mathf.Cos(a) * rx, c.y + Mathf.Sin(a) * ry);
        }

        static void FillEllipse(Painter2D p, Vector2 c, float rx, float ry, Color color, int segments = 40)
        {
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(OnEllipse(c, rx, ry, 0f));
            for (int i = 1; i < segments; i++) p.LineTo(OnEllipse(c, rx, ry, i * 360f / segments));
            p.ClosePath();
            p.Fill();
        }

        /// <summary>
        /// An elliptical arc from <paramref name="from"/> to <paramref name="to"/> degrees in short segments, fading in and
        /// out at both ends (no hard end). Butt caps: the translucent segments never overlap into brighter dots.
        /// </summary>
        static void Arc(Painter2D p, Vector2 c, float rx, float ry, float from, float to, Color color, float width)
        {
            const float step = 6f, fade = 28f;
            p.lineCap = LineCap.Butt;
            p.lineWidth = width;
            for (float t = from; t < to - 0.01f; t += step)
            {
                float t2 = Mathf.Min(t + step, to), mid = (t + t2) / 2f;
                float k = Mathf.Clamp01(Mathf.Min(mid - from, to - mid) / fade);
                k = k * k * (3f - 2f * k);
                if (k <= 0.01f) continue;
                p.strokeColor = A(color, k);
                p.BeginPath();
                p.MoveTo(OnEllipse(c, rx, ry, t));
                p.LineTo(OnEllipse(c, rx, ry, t2));
                p.Stroke();
            }
        }

        /// <summary>A four-point sparkle centred on <paramref name="c"/> with tips at <paramref name="r"/>.</summary>
        public static void Sparkle(Painter2D p, Vector2 c, float r, Color color)
        {
            float k = r * 0.14f;   // how full the waist is
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(c + new Vector2(0f, -r));
            p.QuadraticCurveTo(c + new Vector2(k, -k), c + new Vector2(r, 0f));
            p.QuadraticCurveTo(c + new Vector2(k, k), c + new Vector2(0f, r));
            p.QuadraticCurveTo(c + new Vector2(-k, k), c + new Vector2(-r, 0f));
            p.QuadraticCurveTo(c + new Vector2(-k, -k), c + new Vector2(0f, -r));
            // Not closed again: the last curve already ends on the start point (a zero-length closing edge can make a spike).
            p.Fill();
        }

        /// <summary>
        /// A lotus of five petals fanning up from <paramref name="b"/> (bottom centre), <paramref name="s"/> tall, mirrored
        /// around its centre line. Each petal returns to <paramref name="b"/> and is NOT closed again with ClosePath(): that
        /// added a zero-length edge at the base, and Painter2D drew a long thin spike from it (the slanted line on the left
        /// of the divider, 19 Nov 2026). Round joins; <paramref name="edge"/> with alpha 0 = fill only, no outline.
        /// </summary>
        public static void Lotus(Painter2D p, Vector2 b, float s, Color fill, Color edge)
        {
            // Back petals first: outer, then inner, then the middle one in front.
            float[] angles = { -165f, -15f, -128f, -52f, -90f };
            float[] lengths = { 0.55f, 0.55f, 0.82f, 0.82f, 1f };
            float[] widths = { 0.2f, 0.2f, 0.25f, 0.25f, 0.3f };
            for (int i = 0; i < angles.Length; i++)
            {
                float a = angles[i] * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var side = new Vector2(-dir.y, dir.x);
                float len = s * lengths[i], w = s * widths[i];
                var tip = b + dir * len;
                p.BeginPath();
                p.MoveTo(b);
                p.QuadraticCurveTo(b + dir * len * 0.5f + side * w, tip);
                p.QuadraticCurveTo(b + dir * len * 0.5f - side * w, b);   // back at the base: Fill() fills it as it is, no extra closing edge
                p.fillColor = i == angles.Length - 1 ? fill : A(fill, 0.85f);
                p.Fill();
                if (edge.a <= 0f) continue;
                p.strokeColor = edge;
                p.lineJoin = LineJoin.Round;
                p.lineCap = LineCap.Round;
                p.lineWidth = Mathf.Max(0.8f, s * 0.04f);
                p.Stroke();
            }
        }

        // ---- The stage (client, 19 Nov 2026: a much bigger mascot, nothing between its feet) ----

        /// <summary>
        /// The stage at its reference size: a 204 mascot in a 300 × 230 stage, its feet 18 above the bottom, on a 180 × 34
        /// platform 8 above the bottom, sparkles 22 / 28 / 16 / 20 / 14. Everything scales with the stage height
        /// (<see cref="StageLayout.Scale"/> = height / <see cref="StageRef"/>), so the halo ring, platform and
        /// sparkles grow with the mascot.
        /// </summary>
        public const float MascotRef = 204f, StageRef = 230f, StageWidthRef = 300f, MascotBottomRef = 18f,
            PlatformWidthRef = 180f, PlatformHeightRef = 34f, PlatformBottomRef = 8f;
        public static readonly float[] SparkleRef = { 22f, 28f, 16f, 20f, 14f };

        /// <summary>
        /// The mascot picture's transparent padding (the client's "Art/mascot" picture of 21 Nov 2026, 1254 × 1254, measured at alpha &gt; 16):
        /// the figure (raised hand to soles) is <see cref="MascotFigureShare"/> of the picture's height and its soles are
        /// <see cref="MascotFeetShare"/> of it above the picture's bottom edge. The picture element is enlarged and lowered
        /// by these (<see cref="MascotPictureSize"/>, <see cref="MascotPictureBottom"/>), so the figure itself is the
        /// <see cref="MascotRef"/> box with its soles <see cref="MascotBottomRef"/> above the stage bottom, on the
        /// platform, whatever the padding. Re-measure both when the "Art/mascot" picture changes.
        /// </summary>
        public const float MascotFigureShare = 0.956f, MascotFeetShare = 0.028f;

        /// <summary>The picture's side for a figure <paramref name="figure"/> tall.</summary>
        public static float MascotPictureSize(float figure) => figure / MascotFigureShare;

        /// <summary>The picture's bottom margin (above the stage bottom) that puts the soles <paramref name="feet"/> above it.</summary>
        public static float MascotPictureBottom(float figure, float feet) => feet - MascotFeetShare * MascotPictureSize(figure);

        /// <summary>The halo ring is open at the bottom between these angles (0° = right, 90° = straight down): never at the feet.</summary>
        public const float RingGapFrom = 30f, RingGapTo = 150f;
        /// <summary>The platform glow's height never exceeds this share of the platform's: it never rises above the platform's top edge.</summary>
        public const float PlatformGlowMaxRy = 0.95f;

        public struct StageLayout
        {
            public float Scale, Mascot, MascotBottom, RingRadius, PlatformRx, PlatformRy;
            public Vector2 MascotCentre, PlatformCentre;
        }

        /// <summary>Where the stage's pieces are in a stage <paramref name="r"/> (the mascot's box, not its picture).</summary>
        public static StageLayout Stage(Rect r)
        {
            float k = r.height / StageRef;
            var s = new StageLayout { Scale = k, Mascot = MascotRef * k };
            s.MascotBottom = r.yMax - MascotBottomRef * k;
            s.MascotCentre = new Vector2(r.center.x, s.MascotBottom - s.Mascot / 2f);
            s.RingRadius = s.Mascot * 0.54f;
            s.PlatformRx = PlatformWidthRef * k / 2f;
            s.PlatformRy = PlatformHeightRef * k / 2f;
            s.PlatformCentre = new Vector2(r.center.x, r.yMax - PlatformBottomRef * k - s.PlatformRy);
            return s;
        }

        public static bool RingDrawn(float degrees)
        {
            float d = Mathf.Repeat(degrees, 360f);
            return d < RingGapFrom || d > RingGapTo;
        }

        static void DrawStage(MeshGenerationContext mgc, Rect r)
        {
            var p = mgc.painter2D;
            var s = Stage(r);
            float k = s.Scale;

            // The golden halo ring around the mascot (a soft wide stroke under a thin bright one), open at the bottom.
            Arc(p, s.MascotCentre, s.RingRadius, s.RingRadius, RingGapTo, 360f + RingGapFrom, A(AnimationConfig.CongratsGlow, 0.10f), 12f * k);
            Arc(p, s.MascotCentre, s.RingRadius, s.RingRadius, RingGapTo, 360f + RingGapFrom, A(AnimationConfig.CongratsGold, 0.45f), 1.5f * k);

            // No orbit swoosh (removed 19 Nov 2026): even behind the mascot it showed through the transparent gaps
            // around its arms and waist, so it could not be hidden cleanly.

            // The platform glow: soft ellipses wider than the platform but never taller (the opaque platform is drawn on top).
            for (int i = 0; i < 6; i++)
            {
                float f = 1f - i * 0.08f;
                FillEllipse(p, s.PlatformCentre, s.PlatformRx * 1.5f * f, s.PlatformRy * PlatformGlowMaxRy * f, A(AnimationConfig.CongratsGlow, 0.09f));
            }
        }

        static void DrawSparkle(MeshGenerationContext mgc, Rect r)
        {
            var p = mgc.painter2D;
            float s = Mathf.Min(r.width, r.height) / 2f;
            Sparkle(p, r.center, s, AnimationConfig.CongratsGold);
            Sparkle(p, r.center, s * 0.5f, A(AnimationConfig.CongratsGoldLight, 0.9f));
        }

        static void DrawRays(MeshGenerationContext mgc, Rect r, bool left)
        {
            var p = mgc.painter2D;
            p.lineCap = LineCap.Round;
            p.strokeColor = AnimationConfig.CongratsRays;
            p.lineWidth = 2.5f;
            // Three short lines pointing at the name (y as a share of the height: from, to).
            float[] fromY = { 0.18f, 0.5f, 0.82f }, toY = { 0.36f, 0.5f, 0.64f };
            float[] fromX = { 0.2f, 0.05f, 0.2f };
            for (int i = 0; i < 3; i++)
            {
                float x0 = r.xMin + r.width * fromX[i], x1 = r.xMin + r.width * 0.9f;
                if (!left) { x0 = r.xMax - r.width * fromX[i]; x1 = r.xMax - r.width * 0.9f; }
                p.BeginPath();
                p.MoveTo(new Vector2(x0, r.yMin + r.height * fromY[i]));
                p.LineTo(new Vector2(x1, r.yMin + r.height * toY[i]));
                p.Stroke();
            }
        }

        static void DrawLotusMark(MeshGenerationContext mgc, Rect r)
        {
            var p = mgc.painter2D;
            var b = new Vector2(r.center.x, r.yMax - 1f);
            FillEllipse(p, new Vector2(b.x, b.y - r.height * 0.35f), r.width * 0.5f, r.height * 0.5f, A(AnimationConfig.CongratsGlow, 0.18f));
            Lotus(p, b, r.height * 0.95f, AnimationConfig.CongratsGold, A(AnimationConfig.CongratsGoldLight, 0.9f));
        }

        // ---- The lotus divider (client, 19 Nov 2026: ONLY the small gold lotus, centred, with one short straight horizontal
        //      line on each side: equal length, equal gap, same y, drawn by one mirrored function; no diamonds) ----

        /// <summary>Each side's line is exactly this long (dp).</summary>
        public const float DividerLine = 24f;
        /// <summary>The line's stroke width (dp; round caps add half of it at each end).</summary>
        public const float DividerStroke = 1.6f;

        /// <summary>The gap between the lotus's centre and each line (the lotus is 0.9 of the divider's height).</summary>
        public static float DividerGap(float height) => height * 0.9f * 0.75f;

        /// <summary>One side's line: from <paramref name="inner"/> to <paramref name="outer"/> (x); side −1 = left, +1 = right.</summary>
        public static void DividerLineX(float cx, float height, int side, out float inner, out float outer)
        {
            float gap = DividerGap(height);
            inner = cx + side * gap;
            outer = cx + side * (gap + DividerLine);
        }

        /// <summary>
        /// One side's straight horizontal line (both ends on <paramref name="y"/>): the left (−1) is the right (+1)
        /// mirrored around <paramref name="cx"/>. The ONLY lines the divider draws.
        /// </summary>
        public static void DividerSegment(float cx, float y, float height, int side, out Vector2 inner, out Vector2 outer)
        {
            DividerLineX(cx, height, side, out float x0, out float x1);
            inner = new Vector2(x0, y);
            outer = new Vector2(x1, y);
        }

        /// <summary>How far the divider reaches from its centre on each side (line + round cap).</summary>
        public static float DividerHalfExtent(float height) => DividerGap(height) + DividerLine + DividerStroke / 2f;

        /// <summary>
        /// How far (dp, whole pixels) an element must move sideways so its centre sits on the screen's centre: its own
        /// centre without any translate is <paramref name="elementCentreX"/>, the screen's is <paramref name="screenCentreX"/>.
        /// </summary>
        public static float ScreenCentreOffset(float elementCentreX, float screenCentreX) => Mathf.Round(screenCentreX - elementCentreX);

        /// <summary>
        /// Centres the divider on the screen (client, 19 Nov 2026: "centred on the screen, not on the text"): the column
        /// it sits in may not be centred exactly (safe-area or scroll padding), so it is moved sideways by the difference.
        /// Measured from the parent's position plus its own layout, so its own translate never feeds back.
        /// </summary>
        public static void CentreOnScreen(VisualElement e)
        {
            var screen = e.panel?.visualTree;
            if (screen == null || e.parent == null || float.IsNaN(e.layout.width)) return;
            float own = e.parent.worldBound.x + e.layout.center.x;
            float dx = ScreenCentreOffset(own, screen.worldBound.center.x);
            if (Mathf.Abs(dx - e.style.translate.value.x.value) > 0.25f) e.style.translate = new Translate(dx, 0f);
        }

        static void DrawDivider(MeshGenerationContext mgc, Rect r)
        {
            var p = mgc.painter2D;
            // Whole pixels: both sides anti-alias alike.
            float cx = Mathf.Round(r.center.x), y = Mathf.Round(r.center.y + r.height * 0.15f);
            var gold = A(AnimationConfig.CongratsGold, 0.9f);
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.lineWidth = DividerStroke;
            p.strokeColor = gold;
            for (int side = -1; side <= 1; side += 2)
            {
                DividerSegment(cx, y, r.height, side, out Vector2 inner, out Vector2 outer);
                p.BeginPath();
                p.MoveTo(inner);
                p.LineTo(outer);
                p.Stroke();
            }
            // The small gold lotus in the middle: filled petals only (no outline, no closing edge, nothing slanted beside it).
            float lotus = r.height * 0.9f;
            Lotus(p, new Vector2(cx, y + lotus * 0.3f), lotus, AnimationConfig.CongratsGold, Color.clear);
        }
    }


    /// <summary>
    /// Light motion on the Congratulations page: the stage's glow pulses slowly and the sparkles twinkle (opacity only,
    /// 20 times a second, nothing allocated per tick, paused while hidden). Reduce motion: still, nothing changes.
    /// </summary>
    public sealed class CongratsMotion
    {
        readonly VisualElement[] glows;
        readonly VisualElement[] sparkles;
        readonly float[] phase, period;
        readonly IVisualElementScheduledItem item;
        long elapsed;
        bool still;

        public CongratsMotion(VisualElement root, VisualElement[] glows)
        {
            this.glows = glows;
            sparkles = root.Query(className: CongratsArt.SparkleClass).ToList().ToArray();
            phase = new float[sparkles.Length];
            period = new float[sparkles.Length];
            var rng = new System.Random(6);
            for (int i = 0; i < sparkles.Length; i++)
            {
                phase[i] = (float)rng.NextDouble();
                period[i] = Mathf.Lerp(AnimationConfig.CongratsTwinkleMin, AnimationConfig.CongratsTwinkleMax, (float)rng.NextDouble());
            }
            ApplyStill();
            item = root.schedule.Execute(Tick).Every(AnimationConfig.CongratsTick);
            item.Pause();
        }

        public void Start() => item.Resume();

        public void Stop()
        {
            item.Pause();
            ApplyStill();
        }

        void Tick(TimerState state)
        {
            if (AnimationConfig.ReduceMotion)
            {
                if (!still) ApplyStill();
                return;
            }
            still = false;
            elapsed += state.deltaTime;
            for (int i = 0; i < sparkles.Length; i++)
            {
                float t = (elapsed / period[i] + phase[i]) % 1f;
                float k = 0.5f - 0.5f * Mathf.Cos(t * Mathf.PI * 2f);   // 0 → 1 → 0, smooth
                sparkles[i].style.opacity = Mathf.Lerp(0.25f, 1f, k);
            }
            float g = (elapsed % AnimationConfig.CongratsGlowPulse) / (float)AnimationConfig.CongratsGlowPulse;
            float pulse = 0.5f - 0.5f * Mathf.Cos(g * Mathf.PI * 2f);
            for (int i = 0; i < glows.Length; i++) glows[i].style.opacity = Mathf.Lerp(0.7f, 1f, pulse);
        }

        void ApplyStill()
        {
            still = true;
            for (int i = 0; i < sparkles.Length; i++) sparkles[i].style.opacity = 0.85f;
            for (int i = 0; i < glows.Length; i++) glows[i].style.opacity = 0.9f;
        }
    }
}
