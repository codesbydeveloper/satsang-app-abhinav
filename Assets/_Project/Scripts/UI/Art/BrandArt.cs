using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The startup brand look (navy + orange + the Spark), applied by class name like the rest of the design system
    /// (Decorations):
    ///   .brand-background   → deep navy vertical gradient (#0B1733 → #14254A → #0B1733), fills its parent
    ///   .brand-glow         → very soft radial glow behind a large logo (orange-gold → transparent, no edge)
    ///   .brand-fill-orange  → orange gradient fill, left to right (#F47B20 → #FF9A3C): the Sign Up card
    ///   .brand-fill-navy    → the navy gradient as an element's own fill (the header card of Sign Up / Login)
    /// Gradients are tiny textures made once and stretched (cheap: no per-frame work, rounded corners are kept).
    /// </summary>
    public static class BrandArt
    {
        public const string BackgroundClass = "brand-background";
        public const string GlowClass = "brand-glow";
        public const string OrangeFillClass = "brand-fill-orange";
        public const string NavyFillClass = "brand-fill-navy";

        static Texture2D navyGradient, orangeGradient, orangeGlow;

        public static Texture2D NavyGradient => navyGradient != null ? navyGradient
            : navyGradient = Gradient(1, 128, t => Color.Lerp(AnimationConfig.NavyDeep, AnimationConfig.Navy, 1f - Mathf.Abs(2f * t - 1f)));

        public static Texture2D OrangeGradient => orangeGradient != null ? orangeGradient
            : orangeGradient = Gradient(64, 1, t => Color.Lerp(AnimationConfig.BrandOrange, AnimationConfig.OrangeLight, t));

        /// <summary>Soft radial glow, never a solid disc (<see cref="AnimationConfig.LogoHaloAlpha"/>).</summary>
        public static Texture2D OrangeGlow => orangeGlow != null ? orangeGlow : orangeGlow = Radial(128, AnimationConfig.OrangeGlow);

        public static void Apply(VisualElement root)
        {
            root.Query(className: BackgroundClass).ForEach(e => Fill(e, NavyGradient));
            root.Query(className: GlowClass).ForEach(e => Fill(e, OrangeGlow));
            root.Query(className: OrangeFillClass).ForEach(e => Fill(e, OrangeGradient));
            root.Query(className: NavyFillClass).ForEach(e => Fill(e, NavyGradient));
        }

        static void Fill(VisualElement e, Texture2D texture)
        {
            e.style.backgroundImage = new StyleBackground(texture);
            if (e.ClassListContains(BackgroundClass) || e.ClassListContains(GlowClass)) e.pickingMode = PickingMode.Ignore;
        }

        /// <summary>A w×h gradient; <paramref name="colorAt"/> gets 0 at the left / top and 1 at the right / bottom.</summary>
        internal static Texture2D Gradient(int w, int h, System.Func<float, Color> colorAt)
        {
            var tex = NewTexture(w, h);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // Texture rows start at the bottom; UI "top" is the last row.
                float t = w > 1 ? x / (float)(w - 1) : 1f - y / (float)(h - 1);
                tex.SetPixel(x, y, colorAt(t));
            }
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D Radial(int size, Color color)
        {
            var tex = NewTexture(size, size);
            float half = (size - 1) / 2f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Clamp01(new Vector2(x - half, y - half).magnitude / half);
                float a = AnimationConfig.LogoHaloAlpha(d);
                tex.SetPixel(x, y, new Color(color.r, color.g, color.b, color.a * a));
            }
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D NewTexture(int w, int h) => new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave,
        };
    }
}
