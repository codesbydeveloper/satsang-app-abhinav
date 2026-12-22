using System.Collections.Generic;
using SatsangSpark.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Dress Up redesign (5 Dec 2026, contract mockups docs/dressup-mockup-*.png): the pictures the client may send
    /// (Art/dressup/stage_bg.png, card_&lt;idol&gt;.png, icons/&lt;category&gt;.png; <see cref="DressUpDesign"/>) and
    /// what the app draws until then: the warm temple arch behind the idol, the category icons, the small symbols
    /// (save heart, download, delete, history, chevrons) and the gold lotus ornament. Drawn only when the size changes.
    /// </summary>
    public static class DressUpArt
    {
        public const string PictureClass = "dressup-img";

        /// <summary>The client's picture, or null while it is not in the project.</summary>
        public static Texture2D Picture(string resource) => HomeArt.Load(resource);

        /// <summary>Fills the stage behind the idol: the client's stage_bg.png, else the drawn warm temple arch.</summary>
        public static void ApplyStage(VisualElement stage)
        {
            var picture = Picture(DressUpDesign.StageImage);
            stage.style.backgroundImage = new StyleBackground(picture != null ? picture : StageTexture);
        }

        /// <summary>A category icon: the client's icons/&lt;key&gt;.png when present, else the drawn one.</summary>
        public static VisualElement CategoryIcon(string key)
        {
            var picture = Picture(DressUpDesign.CategoryIcon(key));
            if (picture != null)
            {
                var img = new VisualElement { pickingMode = PickingMode.Ignore };
                img.AddToClassList(PictureClass);
                img.style.backgroundImage = new StyleBackground(picture);
                return img;
            }
            return new DressUpGlyph(DressUpGlyph.KindOf(key));
        }

        static Texture2D stage;

        /// <summary>
        /// The drawn stage (until the client's stage_bg.png arrives): a warm wall, a tall arch with a soft light inside and
        /// a gold edge, two pillars, a floor and a round platform. Made once (192 × 320), shown with "cover".
        /// </summary>
        public static Texture2D StageTexture
        {
            get
            {
                if (stage != null) return stage;
                const int w = 192, h = 320;
                stage = new Texture2D(w, h, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                var pixels = new Color[w * h];
                for (int py = 0; py < h; py++)
                for (int px = 0; px < w; px++)
                {
                    float u = (px + 0.5f) / w, v = 1f - (py + 0.5f) / h;   // v = 0 at the top (texture rows go up)
                    pixels[py * w + px] = StagePixel(u, v, w, h);
                }
                stage.SetPixels(pixels);
                stage.Apply(false, true);
                return stage;
            }
        }

        /// <summary>One pixel of the drawn stage (u, v in 0..1, v down). Public for the tests.</summary>
        public static Color StagePixel(float u, float v, int w, int h)
        {
            const float archHalf = 0.30f, springV = 0.36f, floorV = 0.80f, edge = 0.022f;
            var top = AnimationConfig.DressUpStageTop;
            var bottom = AnimationConfig.DressUpStageBottom;
            Color c = Color.Lerp(top, Color.Lerp(top, bottom, 0.35f), Smooth(0.1f, floorV, v));

            // Pillars beside the arch, lit a little from the middle.
            float pillar = Mathf.Min(Mathf.Abs(u - 0.10f), Mathf.Abs(u - 0.90f));
            if (pillar < 0.045f && v > 0.10f && v < floorV)
                c = Color.Lerp(AnimationConfig.DressUpPillar, AnimationConfig.DressUpGoldLight, 0.35f * (1f - pillar / 0.045f));

            // The arch: a rectangle with a round top (a circle in pixel space, so it stays round).
            float dx = (u - 0.5f) * w, dy = (v - springV) * h, r = archHalf * w;
            float inside = v >= springV ? archHalf - Mathf.Abs(u - 0.5f) : (r - Mathf.Sqrt(dx * dx + dy * dy)) / w;
            if (v < floorV && inside > -edge)
            {
                if (inside < 0f) c = Color.Lerp(AnimationConfig.DressUpGold, AnimationConfig.DressUpGoldLight, 0.45f);   // the gold edge
                else
                {
                    float light = Mathf.Clamp01(new Vector2((u - 0.5f) * 1.6f, v - 0.42f).magnitude / 0.55f);
                    c = Color.Lerp(AnimationConfig.DressUpArchGlow, top, light * light);
                }
            }

            // Floor and the round platform under the idol.
            if (v >= floorV) c = Color.Lerp(Color.Lerp(top, bottom, 0.55f), bottom, (v - floorV) / (1f - floorV));
            float ex = (u - 0.5f) / 0.36f, ey = (v - 0.86f) / 0.05f;
            float e = ex * ex + ey * ey;
            if (e < 1f) c = Color.Lerp(AnimationConfig.DressUpGoldLight, AnimationConfig.DressUpPillar, e);

            // A soft vignette keeps the eye on the idol.
            float vig = new Vector2(u - 0.5f, (v - 0.5f) * 0.8f).magnitude;
            c = Color.Lerp(c, c * 0.86f, Smooth(0.35f, 0.75f, vig));
            c.a = 1f;
            return c;
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        // ---- Painter2D helpers (unit coordinates in a square centred in the element) ----

        internal static Vector2 P(Rect sq, float x, float y) => new Vector2(sq.xMin + sq.width * x, sq.yMin + sq.height * y);

        internal static Rect Square(Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            return new Rect(r.center.x - s / 2f, r.center.y - s / 2f, s, s);
        }

        internal static void Poly(Painter2D p, Rect sq, params float[] xy)
        {
            p.BeginPath();
            p.MoveTo(P(sq, xy[0], xy[1]));
            for (int i = 2; i + 1 < xy.Length; i += 2) p.LineTo(P(sq, xy[i], xy[i + 1]));
            p.ClosePath();
            p.Fill();
        }

        internal static void Line(Painter2D p, Rect sq, params float[] xy)
        {
            p.BeginPath();
            p.MoveTo(P(sq, xy[0], xy[1]));
            for (int i = 2; i + 1 < xy.Length; i += 2) p.LineTo(P(sq, xy[i], xy[i + 1]));
            p.Stroke();
        }

        internal static void Dot(Painter2D p, Vector2 c, float r)
        {
            p.BeginPath();
            p.Arc(c, r, new Angle(0, AngleUnit.Degree), new Angle(360, AngleUnit.Degree));
            p.Fill();
        }

        /// <summary>A circle arc as short lines (degrees, 0 = right, growing clockwise on screen).</summary>
        internal static void ArcLine(Painter2D p, Vector2 c, float r, float fromDeg, float toDeg)
        {
            p.BeginPath();
            int steps = Mathf.Max(6, Mathf.CeilToInt(Mathf.Abs(toDeg - fromDeg) / 8f));
            for (int i = 0; i <= steps; i++)
            {
                float a = Mathf.Deg2Rad * Mathf.Lerp(fromDeg, toDeg, i / (float)steps);
                var pt = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.Stroke();
        }

        /// <summary>A petal from <paramref name="root"/> to <paramref name="tip"/>, <paramref name="width"/> wide at the middle.</summary>
        internal static void Petal(Painter2D p, Vector2 root, Vector2 tip, float width)
        {
            var mid = (root + tip) / 2f;
            var along = (tip - root).normalized;
            var side = new Vector2(-along.y, along.x) * width;
            p.BeginPath();
            p.MoveTo(root);
            p.QuadraticCurveTo(mid + side, tip);
            p.QuadraticCurveTo(mid - side, root);
            p.Fill();
        }

        /// <summary>A small lotus (five petals and a base) filling <paramref name="sq"/>.</summary>
        internal static void Lotus(Painter2D p, Rect sq)
        {
            var root = P(sq, 0.5f, 0.82f);
            float s = sq.width;
            Petal(p, root, P(sq, 0.5f, 0.10f), s * 0.17f);
            Petal(p, root, P(sq, 0.22f, 0.26f), s * 0.13f);
            Petal(p, root, P(sq, 0.78f, 0.26f), s * 0.13f);
            Petal(p, root, P(sq, 0.04f, 0.60f), s * 0.09f);
            Petal(p, root, P(sq, 0.96f, 0.60f), s * 0.09f);
            p.BeginPath();
            p.MoveTo(P(sq, 0.26f, 0.80f));
            p.QuadraticCurveTo(P(sq, 0.5f, 0.98f), P(sq, 0.74f, 0.80f));
            p.ClosePath();
            p.Fill();
        }
    }

    /// <summary>
    /// A drawn symbol of Dress Up (Painter2D): the category icons until the client's icons arrive, and the small action
    /// symbols. The main colour is the element's USS <c>color</c>; gold accents use <see cref="AnimationConfig.DressUpGold"/>.
    /// </summary>
    public sealed class DressUpGlyph : VisualElement
    {
        public enum Kind
        {
            Generic, UpperWear, LowerWear, Shoes, Earrings, Bracelets, Headwear, Accessories, Flute, Backgrounds, Effects,
            Heart, Download, Trash, History, ChevronRight, ChevronDown, ChevronUp, Megaphone, Expand, Close,
        }

        public const string ClassName = "dressup-glyph";

        static readonly Dictionary<string, Kind> byCategory = new Dictionary<string, Kind>
        {
            ["upper_wear"] = Kind.UpperWear, ["lower_wear"] = Kind.LowerWear, ["shoes"] = Kind.Shoes,
            ["earrings"] = Kind.Earrings, ["bracelets"] = Kind.Bracelets, ["headwear"] = Kind.Headwear,
            ["accessories"] = Kind.Accessories, ["flute"] = Kind.Flute, ["backgrounds"] = Kind.Backgrounds,
            ["special_effects"] = Kind.Effects,
        };

        /// <summary>The drawn icon of a category key (a category added later: a generic garment).</summary>
        public static Kind KindOf(string categoryKey) =>
            categoryKey != null && byCategory.TryGetValue(categoryKey, out var k) ? k : Kind.Generic;

        public Kind Shape { get; }

        public DressUpGlyph(Kind kind)
        {
            Shape = kind;
            AddToClassList(ClassName);
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(_ => MarkDirtyRepaint());
        }

        void Draw(MeshGenerationContext mgc)
        {
            var r = contentRect;
            if (r.width <= 0 || r.height <= 0) return;
            var sq = DressUpArt.Square(r);
            float s = sq.width;
            var p = mgc.painter2D;
            var main = resolvedStyle.color;
            var gold = AnimationConfig.DressUpGold;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.fillColor = main;
            p.strokeColor = main;
            p.lineWidth = Mathf.Max(1.5f, s * 0.09f);
            switch (Shape)
            {
                case Kind.UpperWear:
                case Kind.Generic:
                    DressUpArt.Poly(p, sq, 0.36f, 0.14f, 0.5f, 0.22f, 0.64f, 0.14f, 0.84f, 0.26f, 0.93f, 0.50f, 0.79f, 0.55f,
                        0.73f, 0.42f, 0.75f, 0.88f, 0.25f, 0.88f, 0.27f, 0.42f, 0.21f, 0.55f, 0.07f, 0.50f, 0.16f, 0.26f);
                    p.strokeColor = gold;
                    p.lineWidth = Mathf.Max(1f, s * 0.05f);
                    DressUpArt.Line(p, sq, 0.5f, 0.24f, 0.5f, 0.86f);
                    DressUpArt.Line(p, sq, 0.28f, 0.80f, 0.72f, 0.80f);
                    break;
                case Kind.LowerWear:
                    DressUpArt.Poly(p, sq, 0.26f, 0.16f, 0.74f, 0.16f, 0.82f, 0.88f, 0.57f, 0.88f, 0.5f, 0.44f, 0.43f, 0.88f, 0.18f, 0.88f);
                    p.strokeColor = gold;
                    p.lineWidth = Mathf.Max(1f, s * 0.07f);
                    DressUpArt.Line(p, sq, 0.27f, 0.22f, 0.73f, 0.22f);
                    break;
                case Kind.Shoes:
                    Shoe(p, sq, 0f, 0f);
                    Shoe(p, sq, 0.38f, -0.12f);
                    break;
                case Kind.Earrings:
                    foreach (var x in new[] { 0.32f, 0.68f })
                    {
                        p.lineWidth = Mathf.Max(1f, s * 0.04f);
                        p.strokeColor = gold;
                        DressUpArt.Line(p, sq, x, 0.18f, x, 0.42f);
                        p.fillColor = gold;
                        DressUpArt.Dot(p, DressUpArt.P(sq, x, 0.18f), s * 0.06f);
                        p.fillColor = main;
                        DressUpArt.Petal(p, DressUpArt.P(sq, x, 0.40f), DressUpArt.P(sq, x, 0.80f), s * 0.13f);
                        p.fillColor = gold;
                        DressUpArt.Dot(p, DressUpArt.P(sq, x, 0.86f), s * 0.05f);
                    }
                    break;
                case Kind.Bracelets:
                    p.strokeColor = gold;
                    p.lineWidth = Mathf.Max(2f, s * 0.12f);
                    DressUpArt.ArcLine(p, sq.center, s * 0.30f, 0f, 360f);
                    p.fillColor = main;
                    for (int i = 0; i < 6; i++)
                    {
                        float a = Mathf.Deg2Rad * (i * 60f + 30f);
                        DressUpArt.Dot(p, sq.center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * s * 0.30f, s * 0.05f);
                    }
                    break;
                case Kind.Headwear:
                    p.fillColor = gold;
                    DressUpArt.Poly(p, sq, 0.14f, 0.80f, 0.14f, 0.40f, 0.32f, 0.56f, 0.5f, 0.18f, 0.68f, 0.56f, 0.86f, 0.40f, 0.86f, 0.80f);
                    p.fillColor = main;
                    DressUpArt.Poly(p, sq, 0.14f, 0.70f, 0.86f, 0.70f, 0.86f, 0.82f, 0.14f, 0.82f);
                    DressUpArt.Dot(p, DressUpArt.P(sq, 0.5f, 0.52f), s * 0.07f);
                    DressUpArt.Dot(p, DressUpArt.P(sq, 0.5f, 0.16f), s * 0.05f);
                    break;
                case Kind.Accessories:
                    p.strokeColor = gold;
                    p.lineWidth = Mathf.Max(1f, s * 0.05f);
                    var centre = DressUpArt.P(sq, 0.5f, 0.24f);
                    DressUpArt.ArcLine(p, centre, s * 0.36f, 10f, 170f);
                    for (int i = 0; i < 9; i++)
                    {
                        float a = Mathf.Deg2Rad * (10f + i * 20f);
                        p.fillColor = i % 2 == 0 ? main : gold;
                        DressUpArt.Dot(p, centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * s * 0.36f, s * 0.06f);
                    }
                    p.fillColor = main;
                    DressUpArt.Petal(p, DressUpArt.P(sq, 0.5f, 0.62f), DressUpArt.P(sq, 0.5f, 0.88f), s * 0.09f);
                    break;
                case Kind.Flute:
                    p.strokeColor = gold;
                    p.lineWidth = Mathf.Max(2f, s * 0.11f);
                    DressUpArt.Line(p, sq, 0.12f, 0.80f, 0.88f, 0.22f);
                    p.fillColor = main;
                    for (int i = 0; i < 4; i++)
                    {
                        float t = 0.42f + i * 0.11f;
                        DressUpArt.Dot(p, Vector2.Lerp(DressUpArt.P(sq, 0.12f, 0.80f), DressUpArt.P(sq, 0.88f, 0.22f), t), s * 0.025f);
                    }
                    p.strokeColor = main;
                    p.lineWidth = Mathf.Max(1f, s * 0.04f);
                    DressUpArt.Line(p, sq, 0.24f, 0.71f, 0.22f, 0.90f);
                    DressUpArt.Line(p, sq, 0.28f, 0.68f, 0.30f, 0.88f);
                    break;
                case Kind.Backgrounds:
                    p.lineWidth = Mathf.Max(1.5f, s * 0.08f);
                    DressUpArt.ArcLine(p, DressUpArt.P(sq, 0.5f, 0.46f), s * 0.28f, 180f, 360f);
                    DressUpArt.Line(p, sq, 0.22f, 0.46f, 0.22f, 0.86f);
                    DressUpArt.Line(p, sq, 0.78f, 0.46f, 0.78f, 0.86f);
                    DressUpArt.Line(p, sq, 0.12f, 0.86f, 0.88f, 0.86f);
                    break;
                case Kind.Effects:
                    p.fillColor = main;
                    Star(p, DressUpArt.P(sq, 0.44f, 0.54f), s * 0.36f);
                    p.fillColor = gold;
                    Star(p, DressUpArt.P(sq, 0.78f, 0.22f), s * 0.16f);
                    break;
                case Kind.Heart:
                    DressUpArt.Dot(p, DressUpArt.P(sq, 0.32f, 0.38f), s * 0.20f);
                    DressUpArt.Dot(p, DressUpArt.P(sq, 0.68f, 0.38f), s * 0.20f);
                    DressUpArt.Poly(p, sq, 0.13f, 0.44f, 0.87f, 0.44f, 0.5f, 0.88f);
                    break;
                case Kind.Download:
                    DressUpArt.Line(p, sq, 0.5f, 0.14f, 0.5f, 0.62f);
                    DressUpArt.Line(p, sq, 0.30f, 0.44f, 0.5f, 0.64f, 0.70f, 0.44f);
                    DressUpArt.Line(p, sq, 0.16f, 0.66f, 0.16f, 0.84f, 0.84f, 0.84f, 0.84f, 0.66f);
                    break;
                case Kind.Trash:
                    p.lineWidth = Mathf.Max(1.5f, s * 0.08f);
                    DressUpArt.Line(p, sq, 0.16f, 0.26f, 0.84f, 0.26f);
                    DressUpArt.Line(p, sq, 0.38f, 0.25f, 0.41f, 0.14f, 0.59f, 0.14f, 0.62f, 0.25f);
                    DressUpArt.Line(p, sq, 0.25f, 0.33f, 0.30f, 0.88f, 0.70f, 0.88f, 0.75f, 0.33f);
                    DressUpArt.Line(p, sq, 0.43f, 0.42f, 0.44f, 0.78f);
                    DressUpArt.Line(p, sq, 0.57f, 0.42f, 0.56f, 0.78f);
                    break;
                case Kind.History:
                    p.lineWidth = Mathf.Max(1.5f, s * 0.08f);
                    var c = DressUpArt.P(sq, 0.54f, 0.52f);
                    DressUpArt.ArcLine(p, c, s * 0.34f, 200f, 510f);
                    var start = c + new Vector2(Mathf.Cos(Mathf.Deg2Rad * 200f), Mathf.Sin(Mathf.Deg2Rad * 200f)) * s * 0.34f;
                    p.BeginPath();
                    p.MoveTo(start + new Vector2(-s * 0.10f, -s * 0.06f));
                    p.LineTo(start);
                    p.LineTo(start + new Vector2(s * 0.08f, -s * 0.10f));
                    p.Stroke();
                    DressUpArt.Line(p, sq, 0.54f, 0.32f, 0.54f, 0.54f, 0.68f, 0.62f);
                    break;
                case Kind.ChevronRight:
                    DressUpArt.Line(p, sq, 0.38f, 0.20f, 0.66f, 0.5f, 0.38f, 0.80f);
                    break;
                case Kind.ChevronDown:
                    DressUpArt.Line(p, sq, 0.20f, 0.38f, 0.5f, 0.66f, 0.80f, 0.38f);
                    break;
                case Kind.Expand:   // Full view: four corner brackets
                    DressUpArt.Line(p, sq, 0.16f, 0.38f, 0.16f, 0.16f, 0.38f, 0.16f);
                    DressUpArt.Line(p, sq, 0.62f, 0.16f, 0.84f, 0.16f, 0.84f, 0.38f);
                    DressUpArt.Line(p, sq, 0.84f, 0.62f, 0.84f, 0.84f, 0.62f, 0.84f);
                    DressUpArt.Line(p, sq, 0.38f, 0.84f, 0.16f, 0.84f, 0.16f, 0.62f);
                    break;
                case Kind.Close:
                    DressUpArt.Line(p, sq, 0.24f, 0.24f, 0.76f, 0.76f);
                    DressUpArt.Line(p, sq, 0.76f, 0.24f, 0.24f, 0.76f);
                    break;
                case Kind.ChevronUp:
                    DressUpArt.Line(p, sq, 0.20f, 0.62f, 0.5f, 0.34f, 0.80f, 0.62f);
                    break;
                case Kind.Megaphone:
                    DressUpArt.Poly(p, sq, 0.12f, 0.40f, 0.30f, 0.40f, 0.64f, 0.18f, 0.64f, 0.82f, 0.30f, 0.60f, 0.12f, 0.60f);
                    DressUpArt.Poly(p, sq, 0.22f, 0.60f, 0.34f, 0.60f, 0.38f, 0.82f, 0.28f, 0.82f);
                    p.lineWidth = Mathf.Max(1f, s * 0.06f);
                    DressUpArt.Line(p, sq, 0.76f, 0.50f, 0.90f, 0.50f);
                    DressUpArt.Line(p, sq, 0.74f, 0.32f, 0.86f, 0.24f);
                    DressUpArt.Line(p, sq, 0.74f, 0.68f, 0.86f, 0.76f);
                    break;
            }
        }

        static void Shoe(Painter2D p, Rect sq, float ox, float oy)
        {
            p.BeginPath();
            p.MoveTo(DressUpArt.P(sq, 0.06f + ox, 0.80f + oy));
            p.LineTo(DressUpArt.P(sq, 0.10f + ox, 0.60f + oy));
            p.QuadraticCurveTo(DressUpArt.P(sq, 0.26f + ox, 0.68f + oy), DressUpArt.P(sq, 0.46f + ox, 0.68f + oy));
            p.QuadraticCurveTo(DressUpArt.P(sq, 0.60f + ox, 0.66f + oy), DressUpArt.P(sq, 0.56f + ox, 0.56f + oy));   // the curled toe
            p.LineTo(DressUpArt.P(sq, 0.60f + ox, 0.80f + oy));
            p.ClosePath();
            p.Fill();
        }

        static void Star(Painter2D p, Vector2 c, float r)
        {
            p.BeginPath();
            p.MoveTo(c + new Vector2(0, -r));
            p.QuadraticCurveTo(c, c + new Vector2(r, 0));
            p.QuadraticCurveTo(c, c + new Vector2(0, r));
            p.QuadraticCurveTo(c, c + new Vector2(-r, 0));
            p.QuadraticCurveTo(c, c + new Vector2(0, -r));
            p.Fill();
        }
    }

    /// <summary>
    /// The gold ornament under titles, inside the idol cards and in the Previous Shangars footer (mockups): one clean
    /// continuous line on each side, thin and fading out towards its outer end, and a small lotus in the centre. The colour
    /// is the element's USS <c>color</c> (gold; Krishna's card: blue); the lotus is as tall as the element.
    /// Polish (5 Dec 2026, Unity screenshots): the lines were Painter2D strokes 1.5 px wide on a half pixel, which some
    /// GPUs drew as short dashes with gaps. Now each line is one solid mesh strip (<see cref="LineStrip"/>): two quads
    /// with vertex alpha, no stroke, no seams.
    /// Symmetry (5 Dec 2026, phone screenshot: the left side was a long line slanting into the lotus, the right a short
    /// straight one): the lotus (Painter2D paths) is now its own child element, so no painted path ever shares a mesh
    /// with the lines, and both lines come from ONE mirrored function (<see cref="Mirror"/>): the same length, the same
    /// y, horizontal, fading towards the outer ends, centred on the lotus.
    /// </summary>
    public sealed class DressUpOrnament : VisualElement
    {
        public const string ClassName = "dressup-ornament";

        /// <summary>Gap between the lotus and each line, in lotus heights.</summary>
        public const float LotusGap = 0.8f;

        /// <summary>Share of each line (from its outer end) over which it fades in from transparent.</summary>
        public const float FadeShare = 0.55f;

        /// <summary>The lines' height in the element, in element heights (the lotus' middle).</summary>
        public const float LineY = 0.62f;

        /// <summary>Shorter lines than this are not drawn (only the lotus: a narrow element).</summary>
        public const float MinLine = 4f;

        /// <summary>Line thickness: thin, at least 1.5 px.</summary>
        public static float Thickness(float height) => Mathf.Max(1.5f, height * 0.09f);

        static readonly ushort[] StripIndices = { 0, 1, 4, 4, 3, 0, 1, 2, 5, 5, 4, 1 };   // clockwise, as SetupBackground

        /// <summary>One horizontal line: from <see cref="Outer"/> (faded) to <see cref="Inner"/> (next to the lotus) at <see cref="Y"/>.</summary>
        public struct Side
        {
            public float Inner, Outer, Y;
            public float Length => Mathf.Abs(Outer - Inner);
            public override string ToString() => $"{Outer:0.##} → {Inner:0.##} @ {Y:0.##}";
        }

        readonly VisualElement lotus;

        public DressUpOrnament()
        {
            AddToClassList(ClassName);
            pickingMode = PickingMode.Ignore;
            lotus = new VisualElement { pickingMode = PickingMode.Ignore };
            lotus.style.position = Position.Absolute;
            lotus.generateVisualContent += DrawLotus;
            Add(lotus);
            generateVisualContent += DrawLines;
            RegisterCallback<CustomStyleResolvedEvent>(_ => { MarkDirtyRepaint(); lotus.MarkDirtyRepaint(); });
            RegisterCallback<GeometryChangedEvent>(_ => PlaceLotus());
        }

        /// <summary>The lotus: a square as tall as the element, centred (absolute: never moves the layout).</summary>
        void PlaceLotus()
        {
            var r = contentRect;
            if (r.width <= 0 || r.height <= 0) return;
            float s = r.height;
            lotus.style.left = r.center.x - s / 2f;
            lotus.style.top = r.yMin;
            lotus.style.width = s;
            lotus.style.height = s;
        }

        void DrawLotus(MeshGenerationContext mgc)
        {
            var r = lotus.contentRect;
            if (r.width <= 0 || r.height <= 0) return;
            var p = mgc.painter2D;
            p.fillColor = resolvedStyle.color;
            DressUpArt.Lotus(p, new Rect(0f, 0f, r.width, r.height));
        }

        /// <summary>
        /// The two lines of an ornament filling <paramref name="r"/>: <see cref="Mirror"/> of the same values with
        /// sign −1 (left) and +1 (right). False when they would be too short (only the lotus). Public for tests.
        /// </summary>
        public static bool Sides(Rect r, out Side left, out Side right)
        {
            float s = r.height;
            float cx = r.center.x;
            float half = r.width / 2f;
            float gap = s * LotusGap;
            float y = r.yMin + s * LineY;
            left = Mirror(cx, gap, half, y, -1);
            right = Mirror(cx, gap, half, y, +1);
            return half - gap >= MinLine;
        }

        /// <summary>One side, mirrored around <paramref name="cx"/> by <paramref name="sign"/> (−1 left, +1 right).</summary>
        public static Side Mirror(float cx, float gap, float half, float y, int sign) =>
            new Side { Inner = cx + sign * gap, Outer = cx + sign * half, Y = y };

        void DrawLines(MeshGenerationContext mgc)
        {
            var r = contentRect;
            if (r.width <= 0 || r.height <= 0) return;
            if (!Sides(r, out var left, out var right)) return;
            var color = resolvedStyle.color;
            float thick = Thickness(r.height);
            foreach (var side in new[] { left, right }) LineStrip(mgc, side, thick, color);
        }

        /// <summary>The alpha along a line at <paramref name="t"/> (0 = outer end, 1 = next to the lotus). Public for tests.</summary>
        public static float AlphaAt(float t) => Mathf.Clamp01(t / FadeShare);

        /// <summary>
        /// One straight horizontal strip for either side: three columns from the outer end (t 0, transparent) through
        /// t = <see cref="FadeShare"/> to the lotus (t 1), always emitted left to right, vertex alpha only.
        /// </summary>
        static void LineStrip(MeshGenerationContext mgc, Side side, float thick, Color color)
        {
            if (side.Length < 1f) return;
            float[] ts = { 0f, FadeShare, 1f };
            if (side.Outer > side.Inner) ts = new[] { 1f, FadeShare, 0f };   // the right side: same strip, mirrored
            float top = side.Y - thick / 2f, bottom = side.Y + thick / 2f;
            var md = mgc.Allocate(6, StripIndices.Length);
            for (int row = 0; row < 2; row++)
            for (int col = 0; col < 3; col++)
            {
                float t = ts[col];
                md.SetNextVertex(new Vertex
                {
                    position = new Vector3(side.Outer + (side.Inner - side.Outer) * t, row == 0 ? top : bottom, Vertex.nearZ),
                    tint = new Color(color.r, color.g, color.b, color.a * AlphaAt(t)),
                });
            }
            md.SetAllIndices(StripIndices);
        }
    }

    /// <summary>The soft fade at the bottom of the category column while more buttons are below (polish, 5 Dec 2026).</summary>
    public static class RailFade
    {
        static Texture2D texture;

        /// <summary>Cream from transparent (top) to almost opaque (bottom), 1 × 32, made once.</summary>
        public static Texture2D Texture
        {
            get
            {
                if (texture != null) return texture;
                const int h = 32;
                texture = new Texture2D(1, h, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                var c = AnimationConfig.DressUpCream;
                for (int y = 0; y < h; y++)
                {
                    float t = y / (h - 1f);   // texture row 0 = bottom (opaque), the top row transparent
                    texture.SetPixel(0, y, new Color(c.r, c.g, c.b, 0.95f * (1f - t * t)));
                }
                texture.Apply(false, false);   // kept readable: 1 × 32 px, and the tests read its pixels
                return texture;
            }
        }
    }
}
