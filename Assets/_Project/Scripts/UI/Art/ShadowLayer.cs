using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Soft warm shadow (or gold selection glow) around its parent. USS has no box-shadow, so this child sits behind
    /// the parent's content, extends past its edges and draws a few soft rings *outside* the parent's rounded
    /// rectangle only (it never covers the parent). Static mesh: redrawn only when the size changes.
    /// </summary>
    public sealed class ShadowLayer : VisualElement
    {
        public const string ClassName = "shadow-layer";
        public const string GlowClassName = "shadow-layer--glow";
        const int Rings = 7;

        readonly Color color;
        readonly float blur, offsetY;

        public enum Kind { Card, Glow, PrimaryButton, SecondaryButton, BrandGlow, IconHalo }

        public static ShadowLayer Create(Kind kind)
        {
            switch (kind)
            {
                case Kind.Glow: return new ShadowLayer(AnimationConfig.Glow, AnimationConfig.GlowBlur, 0f, true);
                case Kind.BrandGlow: return new ShadowLayer(AnimationConfig.BrandGlow, AnimationConfig.GlowBlur, 0f, true);   // orange, on navy
                case Kind.IconHalo: return new ShadowLayer(AnimationConfig.IconHalo, AnimationConfig.IconGlowSpread, 0f, true);
                case Kind.PrimaryButton:
                    return new ShadowLayer(AnimationConfig.PrimaryButtonShadow, AnimationConfig.ButtonShadowBlur, AnimationConfig.ButtonShadowOffsetY, false);
                case Kind.SecondaryButton:
                    return new ShadowLayer(AnimationConfig.SecondaryButtonShadow, AnimationConfig.ButtonShadowBlur, AnimationConfig.ButtonShadowOffsetY, false);
                default: return new ShadowLayer(AnimationConfig.Shadow, AnimationConfig.ShadowBlur, AnimationConfig.ShadowOffsetY, false);
            }
        }

        ShadowLayer(Color color, float blur, float offsetY, bool glow)
        {
            this.color = color;
            this.blur = blur;
            this.offsetY = offsetY;
            AddToClassList(ClassName);
            if (glow) AddToClassList(GlowClassName);
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            float extra = blur + Mathf.Abs(offsetY);
            style.left = -extra;
            style.top = -extra;
            style.right = -extra;
            style.bottom = -extra;
            generateVisualContent += Draw;
        }

        /// <summary>Adds a shadow (once per shadow/glow) as the first child of <paramref name="host"/>.</summary>
        public static void Attach(VisualElement host, Kind kind = Kind.Card)
        {
            bool glow = kind == Kind.Glow || kind == Kind.BrandGlow || kind == Kind.IconHalo;
            foreach (var child in host.Children())
                if (child is ShadowLayer existing && existing.ClassListContains(GlowClassName) == glow) return;
            host.Insert(0, Create(kind));
        }

        void Draw(MeshGenerationContext mgc)
        {
            var host = parent;
            if (host == null) return;
            float extra = blur + Mathf.Abs(offsetY);
            var outer = contentRect;
            var card = new Rect(extra, extra, outer.width - 2 * extra, outer.height - 2 * extra);
            if (card.width <= 0 || card.height <= 0) return;
            float radius = Mathf.Min(host.resolvedStyle.borderTopLeftRadius, Mathf.Min(card.width, card.height) / 2f);

            var p = mgc.painter2D;
            for (int i = Rings; i >= 1; i--)
            {
                float k = i / (float)Rings;                 // 1 = outermost ring
                float grow = blur * Mathf.Pow(k, 1.4f);
                var ring = new Rect(card.x - grow, card.y - grow + offsetY * k, card.width + 2 * grow, card.height + 2 * grow);
                var c = color;
                c.a = color.a * 1.7f / Rings;                // rings overlap: dense near the edge, fading outwards
                p.fillColor = c;
                p.BeginPath();
                RoundedRect(p, ring, radius + grow);
                RoundedRect(p, card, radius);                // hole: never paint over the card itself
                p.Fill(FillRule.OddEven);
            }
        }

        static void RoundedRect(Painter2D p, Rect r, float radius)
        {
            radius = Mathf.Clamp(radius, 0f, Mathf.Min(r.width, r.height) / 2f);
            Angle A(float deg) => new Angle(deg, AngleUnit.Degree);
            p.MoveTo(new Vector2(r.xMin + radius, r.yMin));
            p.LineTo(new Vector2(r.xMax - radius, r.yMin));
            p.Arc(new Vector2(r.xMax - radius, r.yMin + radius), radius, A(270), A(360));
            p.LineTo(new Vector2(r.xMax, r.yMax - radius));
            p.Arc(new Vector2(r.xMax - radius, r.yMax - radius), radius, A(0), A(90));
            p.LineTo(new Vector2(r.xMin + radius, r.yMax));
            p.Arc(new Vector2(r.xMin + radius, r.yMax - radius), radius, A(90), A(180));
            p.LineTo(new Vector2(r.xMin, r.yMin + radius));
            p.Arc(new Vector2(r.xMin + radius, r.yMin + radius), radius, A(180), A(270));
            p.ClosePath();
        }
    }
}
