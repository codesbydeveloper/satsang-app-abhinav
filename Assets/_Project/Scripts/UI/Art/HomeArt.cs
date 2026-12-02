using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The client's Home pictures (Resources/Art/home, 2 Dec 2026; HomeIcons) on UI Toolkit elements, plus the two
    /// symbols the app draws itself until the client sends art: the music note (top bar) and News &amp; Updates (ring).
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
    }

    /// <summary>A drawn white symbol (Painter2D), redrawn only when its size changes.</summary>
    public sealed class HomeGlyph : VisualElement
    {
        public enum Kind { Music, News }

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
            p.fillColor = AnimationConfig.OnNavy;
            p.strokeColor = AnimationConfig.OnNavy;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            if (kind == Kind.Music) DrawNote(p, c, s);
            else DrawNews(p, c, s);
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
