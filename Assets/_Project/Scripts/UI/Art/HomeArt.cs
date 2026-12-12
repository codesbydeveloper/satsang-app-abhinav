using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The client's Home pictures (Resources/Art/home, 2 Dec 2026; HomeIcons) on UI Toolkit elements, plus the
    /// symbols the app draws itself until the client sends art: the music note (top bar), the ring fallback (News until 12 Dec 2026), the
    /// rank trophy and the streak flame (top-bar pills) and the greeting's sparkles; and the logo's soft dark glow.
    /// Pictures keep their aspect (Theme-free: <c>.home-img</c> in HomeHub.uss = background-size: contain).
    /// </summary>
    public static class HomeArt
    {
        public const string PictureClass = "home-img";

        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        public static Texture2D Load(string resource)
        {
            if (string.IsNullOrEmpty(resource)) return null;
            if (!cache.TryGetValue(resource, out var texture) || texture == null)
                cache[resource] = texture = Resources.Load<Texture2D>(resource);
            return texture;
        }

        /// <summary>Shows the picture on the element (kept inside it, aspect kept). False when it is missing.</summary>
        public static bool Show(VisualElement el, string resource)
        {
            el.AddToClassList(PictureClass);
            var texture = Load(resource);
            el.style.backgroundImage = texture != null ? new StyleBackground(texture) : new StyleBackground(StyleKeyword.None);
            return texture != null;
        }

        static Texture2D logoShade;

        /// <summary>
        /// The soft dark glow behind the Home logo (so it reads on any part of the background): a radial gradient,
        /// <see cref="AnimationConfig.HomeLogoShade"/> in the middle, fading smoothly to nothing at the edge (no rim).
        /// Stretched over an element wider than tall it becomes an ellipse.
        /// </summary>
        public static Texture2D LogoShade
        {
            get
            {
                if (logoShade != null) return logoShade;
                const int size = 128;
                var c = AnimationConfig.HomeLogoShade;
                logoShade = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                float half = (size - 1) / 2f;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Clamp01(new Vector2(x - half, y - half).magnitude / half);
                    float s = d * d * (3f - 2f * d);
                    logoShade.SetPixel(x, y, new Color(c.r, c.g, c.b, c.a * (1f - s) * (1f - s * 0.5f)));
                }
                logoShade.Apply(false, true);
                return logoShade;
            }
        }
    }

    /// <summary>A drawn white symbol (Painter2D), redrawn only when its size changes.</summary>
    public sealed class HomeGlyph : VisualElement
    {
        public enum Kind { Music, News, Trophy, Flame, Sparkle }

        public const string ClassName = "home-glyph";

        readonly Kind kind;

        public HomeGlyph(Kind kind)
        {
            this.kind = kind;
            AddToClassList(ClassName);
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext mgc)
        {
            var r = contentRect;
            if (r.width <= 0 || r.height <= 0) return;
            var p = mgc.painter2D;
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            var color = kind == Kind.Trophy || kind == Kind.Sparkle ? AnimationConfig.HomeGold
                : kind == Kind.Flame ? AnimationConfig.BrandOrange : AnimationConfig.OnNavy;
            p.fillColor = color;
            p.strokeColor = color;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            switch (kind)
            {
                case Kind.Music: DrawNote(p, c, s); break;
                case Kind.News: DrawNews(p, c, s); break;
                case Kind.Trophy: DrawTrophy(p, c, s); break;
                case Kind.Flame: DrawFlame(p, c, s); break;
                default: DrawSparkle(p, c, s); break;
            }
        }

        /// <summary>A cup with two handles on a short stem and base (Leaderboard rank).</summary>
        static void DrawTrophy(Painter2D p, Vector2 c, float s)
        {
            float w = s * 0.56f, top = c.y - s * 0.38f, cupBottom = c.y + s * 0.06f;
            p.BeginPath();
            p.MoveTo(new Vector2(c.x - w / 2f, top));
            p.LineTo(new Vector2(c.x + w / 2f, top));
            p.BezierCurveTo(new Vector2(c.x + w / 2f, cupBottom), new Vector2(c.x + w * 0.2f, cupBottom + s * 0.06f), new Vector2(c.x, cupBottom + s * 0.06f));
            p.BezierCurveTo(new Vector2(c.x - w * 0.2f, cupBottom + s * 0.06f), new Vector2(c.x - w / 2f, cupBottom), new Vector2(c.x - w / 2f, top));
            p.Fill();
            p.lineWidth = s * 0.07f;
            p.BeginPath();
            p.Arc(new Vector2(c.x - w / 2f, top + s * 0.14f), s * 0.12f, new Angle(90, AngleUnit.Degree), new Angle(270, AngleUnit.Degree));
            p.Stroke();
            p.BeginPath();
            p.Arc(new Vector2(c.x + w / 2f, top + s * 0.14f), s * 0.12f, new Angle(-90, AngleUnit.Degree), new Angle(90, AngleUnit.Degree));
            p.Stroke();
            p.lineWidth = s * 0.09f;
            p.BeginPath();
            p.MoveTo(new Vector2(c.x, cupBottom + s * 0.06f));
            p.LineTo(new Vector2(c.x, c.y + s * 0.26f));
            p.Stroke();
            p.BeginPath();
            p.MoveTo(new Vector2(c.x - s * 0.2f, c.y + s * 0.3f));
            p.LineTo(new Vector2(c.x + s * 0.2f, c.y + s * 0.3f));
            p.LineTo(new Vector2(c.x + s * 0.2f, c.y + s * 0.4f));
            p.LineTo(new Vector2(c.x - s * 0.2f, c.y + s * 0.4f));
            p.Fill();
        }

        /// <summary>A flame (streak): an orange drop pointing up with a gold inner flame.</summary>
        static void DrawFlame(Painter2D p, Vector2 c, float s)
        {
            Flame(p, c + new Vector2(0, s * 0.04f), s * 0.42f, s * 0.86f);
            p.fillColor = AnimationConfig.HomeGold;
            Flame(p, c + new Vector2(0, s * 0.2f), s * 0.22f, s * 0.48f);
        }

        static void Flame(Painter2D p, Vector2 c, float halfWidth, float height)
        {
            var tip = c + new Vector2(0, -height / 2f);
            var bottom = c + new Vector2(0, height / 2f);
            p.BeginPath();
            p.MoveTo(tip);
            p.BezierCurveTo(tip + new Vector2(halfWidth * 0.4f, height * 0.3f), c + new Vector2(halfWidth * 1.15f, 0), c + new Vector2(halfWidth, height * 0.22f));
            p.BezierCurveTo(c + new Vector2(halfWidth * 0.9f, height * 0.48f), bottom + new Vector2(halfWidth * 0.4f, 0), bottom);
            p.BezierCurveTo(bottom - new Vector2(halfWidth * 0.4f, 0), c + new Vector2(-halfWidth * 0.9f, height * 0.48f), c + new Vector2(-halfWidth, height * 0.22f));
            p.BezierCurveTo(c + new Vector2(-halfWidth * 1.15f, 0), tip + new Vector2(-halfWidth * 0.4f, height * 0.3f), tip);
            p.Fill();
        }

        /// <summary>A four-pointed sparkle (the greeting's decoration).</summary>
        static void DrawSparkle(Painter2D p, Vector2 c, float s)
        {
            float r = s * 0.5f, waist = s * 0.1f;
            p.BeginPath();
            p.MoveTo(c + new Vector2(0, -r));
            p.QuadraticCurveTo(c + new Vector2(waist, -waist), c + new Vector2(r, 0));
            p.QuadraticCurveTo(c + new Vector2(waist, waist), c + new Vector2(0, r));
            p.QuadraticCurveTo(c + new Vector2(-waist, waist), c + new Vector2(-r, 0));
            p.QuadraticCurveTo(c + new Vector2(-waist, -waist), c + new Vector2(0, -r));
            p.Fill();
        }

        /// <summary>Two beamed eighth notes.</summary>
        static void DrawNote(Painter2D p, Vector2 c, float s)
        {
            var left = c + new Vector2(-s * 0.2f, s * 0.26f);
            var right = c + new Vector2(s * 0.24f, s * 0.18f);
            float head = s * 0.13f;
            foreach (var h in new[] { left, right })
            {
                p.BeginPath();
                p.Arc(h, head, new Angle(0, AngleUnit.Degree), new Angle(360, AngleUnit.Degree));
                p.Fill();
            }
            p.lineWidth = s * 0.08f;
            var leftTop = left + new Vector2(head * 0.9f, -s * 0.56f);
            var rightTop = right + new Vector2(head * 0.9f, -s * 0.56f);
            p.BeginPath();
            p.MoveTo(left + new Vector2(head * 0.9f, 0));
            p.LineTo(leftTop);
            p.MoveTo(right + new Vector2(head * 0.9f, 0));
            p.LineTo(rightTop);
            p.Stroke();
            p.lineWidth = s * 0.14f;
            p.BeginPath();
            p.MoveTo(leftTop);
            p.LineTo(rightTop);
            p.Stroke();
        }

        /// <summary>A folded newspaper page: outline, a headline bar and text lines.</summary>
        static void DrawNews(Painter2D p, Vector2 c, float s)
        {
            float w = s * 0.72f, h = s * 0.56f;
            var tl = c + new Vector2(-w / 2f, -h / 2f);
            p.lineWidth = s * 0.07f;
            p.BeginPath();
            p.MoveTo(tl);
            p.LineTo(tl + new Vector2(w, 0));
            p.LineTo(tl + new Vector2(w, h));
            p.LineTo(tl + new Vector2(0, h));
            p.LineTo(tl);
            p.Stroke();
            // Headline block on the left, lines on the right and below.
            p.BeginPath();
            p.MoveTo(tl + new Vector2(w * 0.14f, h * 0.2f));
            p.LineTo(tl + new Vector2(w * 0.46f, h * 0.2f));
            p.LineTo(tl + new Vector2(w * 0.46f, h * 0.52f));
            p.LineTo(tl + new Vector2(w * 0.14f, h * 0.52f));
            p.Fill();
            p.lineWidth = s * 0.05f;
            p.BeginPath();
            foreach (var row in new[] { 0.24f, 0.48f })
            {
                p.MoveTo(tl + new Vector2(w * 0.58f, h * row));
                p.LineTo(tl + new Vector2(w * 0.86f, h * row));
            }
            p.MoveTo(tl + new Vector2(w * 0.14f, h * 0.76f));
            p.LineTo(tl + new Vector2(w * 0.86f, h * 0.76f));
            p.Stroke();
        }
    }
}
