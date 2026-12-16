using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The Daily Spin's result box (client, 16 Dec 2026, to match the wheel's art): the fills and drawn pieces of
    /// DailySpin.uxml "result". A glossy purple → navy panel, a soft gold glow around its border, a glow behind the
    /// title, a gold pill, and a small sparkle burst behind everything (<see cref="SpinWinBurst"/>). Colours from
    /// <see cref="AnimationConfig"/>, sizes from DailySpin.uss. Nothing here takes a tap.
    /// </summary>
    public static class SpinWin
    {
        /// <summary>How far the glow and the burst reach past the panel (dp; DailySpin.uss: keep in step), and the panel's corner.</summary>
        public const float GlowReach = 24f, BurstReach = 52f, PanelRadius = 28f;

        static Texture2D panelFill, pillFill;

        static Texture2D PanelFill => panelFill != null ? panelFill : panelFill = BrandArt.Gradient(1, 64, PanelAt);

        static Texture2D PillFill => pillFill != null ? pillFill
            : pillFill = BrandArt.Gradient(1, 32, t => Color.Lerp(AnimationConfig.SpinWinPillTop, AnimationConfig.SpinWinPillBottom, t));

        /// <summary>The panel's colour from top (0) to bottom (1): bright purple, deep purple, navy.</summary>
        public static Color PanelAt(float t) => t < 0.5f
            ? Color.Lerp(AnimationConfig.SpinWinTop, AnimationConfig.SpinWinMiddle, t * 2f)
            : Color.Lerp(AnimationConfig.SpinWinMiddle, AnimationConfig.SpinWinBottom, (t - 0.5f) * 2f);

        /// <summary>Fills the box of DailySpin.uxml; returns its burst (played with each win).</summary>
        public static SpinWinBurst Dress(VisualElement result)
        {
            result.Q("result-panel").style.backgroundImage = new StyleBackground(PanelFill);
            result.Q("result-pill").style.backgroundImage = new StyleBackground(PillFill);
            result.Q("result-title-glow").style.backgroundImage = new StyleBackground(BrandArt.OrangeGlow);
            result.Q("result-glow").Add(new SpinWinGlow());
            var burst = new SpinWinBurst();
            result.Q("result-burst").Add(burst);
            return burst;
        }

        internal static void Fill(VisualElement e)
        {
            e.pickingMode = PickingMode.Ignore;
            e.style.position = Position.Absolute;
            e.style.left = 0;
            e.style.top = 0;
            e.style.right = 0;
            e.style.bottom = 0;
        }
    }

    /// <summary>The soft gold light around the panel's border: wider and fainter outlines of the same rounded shape.</summary>
    public sealed class SpinWinGlow : VisualElement
    {
        const int Steps = 8;

        public SpinWinGlow()
        {
            SpinWin.Fill(this);
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext mgc)
        {
            const float reach = SpinWin.GlowReach;
            var r = contentRect;
            float w = r.width - 2f * reach, h = r.height - 2f * reach;
            if (float.IsNaN(w) || float.IsNaN(h) || w <= 0f || h <= 0f) return;
            float corner = Mathf.Min(SpinWin.PanelRadius, Mathf.Min(w, h) / 2f);
            var p = mgc.painter2D;
            var gold = AnimationConfig.CongratsGlow;
            for (int i = Steps; i >= 1; i--)   // every line is centred on the border: together they fade outwards
            {
                p.strokeColor = new Color(gold.r, gold.g, gold.b, 0.12f);
                p.lineWidth = 2f * reach * i / Steps;
                RoundedRect(p, reach, reach, w, h, corner);
                p.Stroke();
            }
        }

        static void RoundedRect(Painter2D p, float x, float y, float w, float h, float c)
        {
            float right = x + w, bottom = y + h;
            p.BeginPath();
            p.MoveTo(new Vector2(x + w / 2f, y));   // starts in the middle of a side: closing never leaves a zero-length edge
            p.ArcTo(new Vector2(right, y), new Vector2(right, bottom), c);
            p.ArcTo(new Vector2(right, bottom), new Vector2(x, bottom), c);
            p.ArcTo(new Vector2(x, bottom), new Vector2(x, y), c);
            p.ArcTo(new Vector2(x, y), new Vector2(right, y), c);
            p.ClosePath();
        }
    }

    /// <summary>
    /// A ring of small four-point sparkles and dots around the panel. <see cref="Play"/>: they fly out from behind it and
    /// stay, a little fainter (scale and opacity only; drawn again only on a resize). Reduce motion: they just appear.
    /// </summary>
    public sealed class SpinWinBurst : VisualElement
    {
        public const int Count = 16;

        /// <summary>The burst's opacity once it rests behind the box.</summary>
        public const float RestOpacity = 0.85f;

        public SpinWinBurst()
        {
            SpinWin.Fill(this);
            generateVisualContent += Draw;
        }

        public void Play()
        {
            if (AnimationConfig.ReduceMotion)
            {
                style.scale = StyleKeyword.Null;
                style.opacity = RestOpacity;
                return;
            }
            Motion.Tween(this, "burst", AnimationConfig.SpinWinBurst, t =>
            {
                float s = Mathf.Lerp(0.5f, 1f, t);
                style.scale = new Scale(new Vector2(s, s));
                style.opacity = Mathf.Lerp(1f, RestOpacity, t);
            });
        }

        /// <summary>
        /// Sparkle <paramref name="i"/>'s centre in a box <paramref name="width"/> × <paramref name="height"/> (the burst's
        /// own size): on the edge of the panel inside it, pushed out by a part of the reach, so it always shows beside the
        /// panel and never past the box.
        /// </summary>
        public static Vector2 PointAt(int i, float width, float height)
        {
            float angle = (i + 0.5f) / Count * Mathf.PI * 2f;
            var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float halfW = Mathf.Max(0f, width / 2f - SpinWin.BurstReach), halfH = Mathf.Max(0f, height / 2f - SpinWin.BurstReach);
            float toEdge = Mathf.Min(
                Mathf.Abs(dir.x) > 1e-4f ? halfW / Mathf.Abs(dir.x) : float.MaxValue,
                Mathf.Abs(dir.y) > 1e-4f ? halfH / Mathf.Abs(dir.y) : float.MaxValue);
            float outwards = SpinWin.BurstReach * (i % 2 == 0 ? 0.62f : 0.36f);
            return new Vector2(width / 2f, height / 2f) + dir * (toEdge + outwards);
        }

        /// <summary>The sparkle's half length (dp): large and small in turn.</summary>
        public static float SizeAt(int i) => i % 2 == 0 ? 11f : 7f;

        void Draw(MeshGenerationContext mgc)
        {
            var r = contentRect;
            if (float.IsNaN(r.width) || float.IsNaN(r.height) || r.width <= 0f || r.height <= 0f) return;
            var p = mgc.painter2D;
            for (int i = 0; i < Count; i++)
            {
                var c = PointAt(i, r.width, r.height);
                float size = SizeAt(i), waist = size * 0.22f;
                p.fillColor = i % 2 == 0 ? AnimationConfig.SpinGoldLight : AnimationConfig.CongratsGold;
                p.BeginPath();
                for (int k = 0; k < 8; k++)   // four long points, four short ones between them
                {
                    float a = k * Mathf.PI / 4f, d = k % 2 == 0 ? size : waist;
                    var v = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                    if (k == 0) p.MoveTo(v);
                    else p.LineTo(v);
                }
                p.ClosePath();
                p.Fill();
            }
        }
    }
}
