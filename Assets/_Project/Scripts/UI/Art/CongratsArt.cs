using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The drawn decorations of the Congratulations page (client reference "CONGRATS REFERENCE PAGE", 18 Nov 2026), all in
    /// UI Toolkit (Painter2D), never the reference image. Each one is drawn on an element from the UXML by class
    /// (<see cref="Apply"/>) and only when its size changes; the screen animates opacity only (<see cref="CongratsMotion"/>).
    ///   .congrats__stage-art   → golden halo ring, an orbit swoosh around the mascot, the glowing platform under its feet
    ///   .congrats__sparkle     → a four-point gold sparkle (twinkles)
    ///   .congrats__rays--left / --right → three short orange lines on each side of the name
    ///   .congrats__lotus       → the small gold lotus on top of the bubble
    ///   .congrats__divider     → the lotus divider under the subtitle (tapered gold lines + lotus)
    /// </summary>
    public static class CongratsArt
    {
        public const string StageClass = "congrats__stage-art";
        public const string SparkleClass = "congrats__sparkle";
        public const string RaysLeftClass = "congrats__rays--left";
        public const string RaysRightClass = "congrats__rays--right";
        public const string LotusClass = "congrats__lotus";
        public const string DividerClass = "congrats__divider";

        public static void Apply(VisualElement root)
        {
            Hook(root, StageClass, DrawStage);
            Hook(root, SparkleClass, DrawSparkle);
            Hook(root, RaysLeftClass, (mgc, r) => DrawRays(mgc, r, left: true));
            Hook(root, RaysRightClass, (mgc, r) => DrawRays(mgc, r, left: false));
            Hook(root, LotusClass, DrawLotusMark);
            Hook(root, DividerClass, DrawDivider);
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
            p.ClosePath();
            p.Fill();
        }

        /// <summary>A lotus of five petals fanning up from <paramref name="b"/> (bottom centre), <paramref name="s"/> tall.</summary>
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
                p.QuadraticCurveTo(b + dir * len * 0.5f - side * w, b);
                p.ClosePath();
                p.fillColor = i == angles.Length - 1 ? fill : A(fill, 0.85f);
                p.Fill();
                p.strokeColor = edge;
                p.lineWidth = Mathf.Max(0.8f, s * 0.04f);
                p.Stroke();
            }
        }

        // ---- The pieces ----

        static void DrawStage(MeshGenerationContext mgc, Rect r)
        {
            var p = mgc.painter2D;
            float w = r.width, h = r.height;
            var gold = AnimationConfig.CongratsGold;

            // The golden halo ring behind the mascot: a soft wide stroke under a thin bright one.
            var c = new Vector2(r.center.x, r.yMin + h * 0.46f);
            float radius = Mathf.Min(w, h) * 0.45f;
            p.lineCap = LineCap.Round;
            p.BeginPath(); p.Arc(c, radius, Angle.Degrees(0f), Angle.Degrees(360f));
            p.strokeColor = A(AnimationConfig.CongratsGlow, 0.10f); p.lineWidth = 12f; p.Stroke();
            p.BeginPath(); p.Arc(c, radius, Angle.Degrees(0f), Angle.Degrees(360f));
            p.strokeColor = A(gold, 0.45f); p.lineWidth = 1.5f; p.Stroke();

            // The orbit swoosh around the mascot's waist: a flat ellipse, its tail fading, brightest at the front right.
            var oc = new Vector2(r.center.x, r.yMin + h * 0.64f);
            float rx = w * 0.45f, ry = h * 0.10f;
            const int segments = 40;
            const float from = 150f, sweep = 270f;
            for (int i = 0; i < segments; i++)
            {
                float t = (i + 0.5f) / segments;
                float k = t * t * (3f - 2f * t);   // fades in from the tail
                p.BeginPath();
                p.MoveTo(OnEllipse(oc, rx, ry, from + sweep * i / segments));
                p.LineTo(OnEllipse(oc, rx, ry, from + sweep * (i + 1) / segments));
                p.strokeColor = A(AnimationConfig.CongratsGoldLight, 0.85f * k);
                p.lineWidth = 0.8f + 2.4f * k;
                p.Stroke();
            }

            // The glowing platform under the feet: stacked soft ellipses (never a hard disc).
            var pc = new Vector2(r.center.x, r.yMax - h * 0.075f);
            for (int i = 0; i < 6; i++)
            {
                float s = 1f - i * 0.13f;
                FillEllipse(p, pc, w * 0.44f * s, h * 0.085f * s, A(AnimationConfig.CongratsGlow, 0.09f));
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

        static void DrawDivider(MeshGenerationContext mgc, Rect r)
        {
            var p = mgc.painter2D;
            float y = r.center.y + r.height * 0.15f, cx = r.center.x;
            float lotus = r.height * 0.9f, gap = lotus * 0.8f;
            // Tapered lines: thin at the outer ends, thicker towards the lotus, each with a small diamond.
            for (int side = -1; side <= 1; side += 2)
            {
                float outer = cx + side * (r.width / 2f - 2f), inner = cx + side * gap;
                p.fillColor = A(AnimationConfig.CongratsGold, 0.9f);
                p.BeginPath();
                p.MoveTo(new Vector2(outer, y));
                p.LineTo(new Vector2(inner, y - 1.2f));
                p.LineTo(new Vector2(inner, y + 1.2f));
                p.ClosePath();
                p.Fill();
                float d = inner + side * 10f;   // a small diamond on the line, just outside the lotus
                p.BeginPath();
                p.MoveTo(new Vector2(d - 4f, y)); p.LineTo(new Vector2(d, y - 3f));
                p.LineTo(new Vector2(d + 4f, y)); p.LineTo(new Vector2(d, y + 3f));
                p.ClosePath();
                p.Fill();
            }
            Lotus(p, new Vector2(cx, y + lotus * 0.3f), lotus, AnimationConfig.CongratsGold, A(AnimationConfig.CongratsGoldLight, 0.9f));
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
