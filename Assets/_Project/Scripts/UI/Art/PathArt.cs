using System;
using SatsangSpark.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The path cards (client references of 16 Nov 2026: "SANATAN CARD" and "SATSANG CARD"), built in UI Toolkit, no
    /// reference image as a background. Applied by class name from Decorations, like the rest of the design system:
    ///   .path-card--sanatan / .path-card--satsang → the card's gradient fill (orange glow → navy / deep purple)
    ///   .path-icon.path-icon--sanatan / --satsang → a <see cref="PathIcon"/> (lotus halo + Om / Tilak Chandlo)
    ///   .path-card__waves                         → <see cref="PathCardWaves"/>, two soft glowing lines along the bottom
    /// UXML (one card; the same markup on every screen with path cards):
    ///   &lt;ui:Button name="choice-sanatan" class="choice-card path-card path-card--sanatan"&gt; waves, icon, divider,
    ///   .choice-card__text (title, line 2, line 3), .choice-card__radio (the tick, last child).
    /// </summary>
    public static class PathArt
    {
        public const string CardClass = "path-card";
        public const string IconSlotClass = "path-icon";
        public const string WavesClass = "path-card__waves";

        public static string CardModifier(string path) => CardClass + "--" + path;
        public static string IconModifier(string path) => IconSlotClass + "--" + path;

        // Card fills, left → right (the icon side glows).
        public static readonly Color SanatanLeft = new Color32(0x8A, 0x2E, 0x0A, 0xFF);
        public static readonly Color SanatanMid = new Color32(0x22, 0x1C, 0x4E, 0xFF);
        public static readonly Color SanatanRight = new Color32(0x12, 0x18, 0x42, 0xFF);
        public static readonly Color SatsangLeft = new Color32(0x55, 0x16, 0x7A, 0xFF);
        public static readonly Color SatsangRight = new Color32(0x26, 0x0C, 0x50, 0xFF);

        public static readonly Color Gold = new Color32(0xFF, 0xC2, 0x3A, 0xFF);
        public static readonly Color GoldDeep = new Color32(0xC0, 0x5A, 0x0C, 0xFF);
        public static readonly Color GoldLight = new Color32(0xFF, 0xEA, 0xA8, 0xFF);
        public static readonly Color Orange = new Color32(0xFF, 0x7A, 0x1A, 0xFF);
        public static readonly Color ChandloRed = new Color32(0xE2, 0x22, 0x2B, 0xFF);
        public static readonly Color ChandloDeep = new Color32(0x8E, 0x10, 0x16, 0xFF);

        static Texture2D sanatanFill, satsangFill;

        public static Texture2D SanatanFill => sanatanFill != null ? sanatanFill
            : sanatanFill = BrandArt.Gradient(64, 1, t => t < 0.45f
                ? Color.Lerp(SanatanLeft, SanatanMid, t / 0.45f)
                : Color.Lerp(SanatanMid, SanatanRight, (t - 0.45f) / 0.55f));

        public static Texture2D SatsangFill => satsangFill != null ? satsangFill
            : satsangFill = BrandArt.Gradient(64, 1, t => Color.Lerp(SatsangLeft, SatsangRight, Mathf.SmoothStep(0f, 1f, t)));

        public static Texture2D FillFor(string path) => path == UserSettings.Satsang ? SatsangFill : SanatanFill;

        /// <summary>The path a card or icon slot is for, from its modifier class (null if none).</summary>
        public static string PathOf(VisualElement e, string baseClass)
        {
            if (e.ClassListContains(baseClass + "--" + UserSettings.Sanatan)) return UserSettings.Sanatan;
            if (e.ClassListContains(baseClass + "--" + UserSettings.Satsang)) return UserSettings.Satsang;
            return null;
        }

        public static void Apply(VisualElement root)
        {
            root.Query(className: CardClass).ForEach(card =>
            {
                var path = PathOf(card, CardClass);
                if (path != null) card.style.backgroundImage = new StyleBackground(FillFor(path));
            });
            root.Query(className: IconSlotClass).ForEach(slot =>
            {
                if (slot is PathIcon || slot.Q<PathIcon>() != null) return;
                var path = PathOf(slot, IconSlotClass);
                if (path == null) return;
                slot.pickingMode = PickingMode.Ignore;
                slot.Add(new PathIcon(path) { style = { position = Position.Absolute, left = 0f, top = 0f, right = 0f, bottom = 0f } });
            });
            root.Query(className: WavesClass).ForEach(e =>
            {
                if (e.Q<PathCardWaves>() != null) return;
                e.pickingMode = PickingMode.Ignore;
                var card = e.GetFirstAncestorOfType<Button>();
                var path = card != null ? PathOf(card, CardClass) : null;
                e.Add(new PathCardWaves(path ?? UserSettings.Sanatan) { style = { position = Position.Absolute, left = 0f, top = 0f, right = 0f, bottom = 0f } });
            });
        }
    }

    /// <summary>
    /// The icon of a path, reusable anywhere (cards, Settings, Home): a soft round glow, two rings of lotus petals and
    /// a round medallion, with the path's symbol in front: Sanatan = <see cref="OmIcon"/> (ૐ), Satsang =
    /// <see cref="TilakChandloIcon"/>. Scales with its size (square: the smaller side).
    /// </summary>
    public sealed class PathIcon : VisualElement
    {
        public const string ClassName = "path-icon__art";

        public string Path { get; }

        public PathIcon(string path)
        {
            Path = path == UserSettings.Satsang ? UserSettings.Satsang : UserSettings.Sanatan;
            AddToClassList(ClassName);
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            VisualElement symbol = Path == UserSettings.Satsang ? new TilakChandloIcon() : new OmIcon();
            symbol.style.position = Position.Absolute;
            symbol.style.left = 0f;
            symbol.style.top = 0f;
            symbol.style.right = 0f;
            symbol.style.bottom = 0f;
            Add(symbol);
        }

        bool Satsang => Path == UserSettings.Satsang;

        void Draw(MeshGenerationContext mgc)
        {
            var r = contentRect;
            float s = Mathf.Min(r.width, r.height);
            if (float.IsNaN(s) || s < 8f) return;
            var c = r.center;
            var p = mgc.painter2D;
            Color petal = Satsang ? PathArt.Gold : PathArt.Orange;
            Color disc = Satsang ? new Color32(0x3A, 0x10, 0x5E, 0xFF) : new Color32(0x9A, 0x36, 0x0C, 0xFF);

            // Soft glow (no hard edge): stacked faint discs.
            for (int i = 0; i < 6; i++)
                Disc(p, c, s * 0.5f * (1f - i * 0.07f), WithAlpha(petal, 0.05f));

            // Back ring of petals (between the front ones), then the front ring.
            Petals(p, c, 8, 22.5f, s * 0.47f, s * 0.20f, WithAlpha(petal, 0.18f), WithAlpha(PathArt.Gold, 0.35f), s * 0.008f);
            Petals(p, c, 8, 0f, s * 0.42f, s * 0.20f, WithAlpha(petal, 0.32f), WithAlpha(PathArt.Gold, 0.65f), s * 0.010f);

            // Medallion behind the symbol.
            Disc(p, c, s * 0.29f, disc);
            p.strokeColor = WithAlpha(PathArt.Gold, 0.8f);
            p.lineWidth = Mathf.Max(1f, s * 0.014f);
            p.BeginPath();
            p.Arc(c, s * 0.29f, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Stroke();
        }

        static void Petals(Painter2D p, Vector2 c, int count, float offsetDeg, float outer, float inner, Color fill, Color stroke, float width)
        {
            for (int i = 0; i < count; i++)
            {
                float a = (offsetDeg + i * 360f / count - 90f) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Vector2 side = new Vector2(-dir.y, dir.x);
                Vector2 tip = c + dir * outer;
                Vector2 baseL = c + dir * inner + side * inner * 0.42f;
                Vector2 baseR = c + dir * inner - side * inner * 0.42f;
                Vector2 ctrlL = c + dir * (inner + (outer - inner) * 0.55f) + side * inner * 0.62f;
                Vector2 ctrlR = c + dir * (inner + (outer - inner) * 0.55f) - side * inner * 0.62f;
                p.BeginPath();
                p.MoveTo(baseL);
                p.QuadraticCurveTo(ctrlL, tip);
                p.QuadraticCurveTo(ctrlR, baseR);
                p.ClosePath();
                p.fillColor = fill;
                p.Fill();
                p.strokeColor = stroke;
                p.lineWidth = Mathf.Max(0.75f, width);
                p.Stroke();
            }
        }

        internal static void Disc(Painter2D p, Vector2 c, float radius, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            p.Arc(c, radius, Angle.Degrees(0f), Angle.Degrees(360f));
            p.ClosePath();
            p.Fill();
        }

        internal static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, c.a * a);
    }

    /// <summary>
    /// The Om symbol ૐ (U+0AD0) in Noto Sans Gujarati Bold, gold with an orange glow (USS .om-icon). The font size
    /// follows the element's size, so it fits any icon slot.
    /// </summary>
    public sealed class OmIcon : VisualElement
    {
        public const string ClassName = "om-icon";
        public const string GlyphClass = "om-icon__glyph";
        public const string Glyph = "ૐ";   // ૐ
        public const float FontShare = 0.46f;   // font size as a share of the icon's size

        public Label GlyphLabel { get; }

        public OmIcon()
        {
            AddToClassList(ClassName);
            pickingMode = PickingMode.Ignore;
            GlyphLabel = new Label(Glyph) { pickingMode = PickingMode.Ignore };
            GlyphLabel.AddToClassList(GlyphClass);
            Add(GlyphLabel);
            RegisterCallback<GeometryChangedEvent>(_ =>
            {
                float s = Mathf.Min(contentRect.width, contentRect.height);
                if (!float.IsNaN(s) && s > 0f) GlyphLabel.style.fontSize = Mathf.Round(s * FontShare);
            });
        }
    }

    /// <summary>
    /// Tilak Chandlo (the Swaminarayan tilak), drawn with Painter2D: a gold U (flat tops, round bottom) with a darker
    /// edge and a light shine, and the round red chandlo between its arms. Same look at any size.
    /// </summary>
    public sealed class TilakChandloIcon : VisualElement
    {
        public const string ClassName = "tilak-chandlo-icon";

        public TilakChandloIcon()
        {
            AddToClassList(ClassName);
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>The U's geometry inside a square of side <paramref name="s"/> centred on <paramref name="c"/>.</summary>
        public static (float left, float right, float top, float bottomOfArms, float stroke) Shape(Vector2 c, float s)
        {
            float w = s * 0.34f;          // outer width of the U
            float h = s * 0.42f;          // full height of the U
            float t = w * 0.24f;          // arm thickness
            float top = c.y - h * 0.55f;
            float left = c.x - w / 2f + t / 2f;    // arm centre lines
            float right = c.x + w / 2f - t / 2f;
            float bottomOfArms = top + h - (right - left) / 2f - t / 2f;
            return (left, right, top, bottomOfArms, t);
        }

        void Draw(MeshGenerationContext mgc)
        {
            var r = contentRect;
            float s = Mathf.Min(r.width, r.height);
            if (float.IsNaN(s) || s < 8f) return;
            var c = r.center;
            var p = mgc.painter2D;
            var (left, right, top, arms, t) = Shape(c, s);
            float k = (right - left) / 2f * 1.333f;   // cubic handles: a round bottom

            void U()
            {
                p.BeginPath();
                p.MoveTo(new Vector2(left, top));
                p.LineTo(new Vector2(left, arms));
                p.BezierCurveTo(new Vector2(left, arms + k), new Vector2(right, arms + k), new Vector2(right, arms));
                p.LineTo(new Vector2(right, top));
            }

            p.lineCap = LineCap.Butt;
            p.lineJoin = LineJoin.Round;
            U(); p.strokeColor = PathArt.GoldDeep; p.lineWidth = t + Mathf.Max(1.5f, s * 0.022f); p.Stroke();
            U(); p.strokeColor = PathArt.Gold; p.lineWidth = t; p.Stroke();
            U(); p.strokeColor = PathIcon.WithAlpha(PathArt.GoldLight, 0.75f); p.lineWidth = t * 0.28f; p.Stroke();

            // The chandlo: a red dot between the arms, a little below the middle, with a soft shine.
            float inner = (right - left) - t;
            float radius = inner * 0.36f;
            var dot = new Vector2(c.x, top + (arms - top) * 0.62f);
            PathIcon.Disc(p, dot, radius + Mathf.Max(1f, s * 0.012f), PathArt.ChandloDeep);
            PathIcon.Disc(p, dot, radius, PathArt.ChandloRed);
            PathIcon.Disc(p, dot + new Vector2(-radius * 0.35f, -radius * 0.38f), radius * 0.32f, new Color(1f, 1f, 1f, 0.55f));
        }
    }

    /// <summary>Two soft glowing lines along the bottom of a path card (like the references), drawn inside its corners.</summary>
    public sealed class PathCardWaves : VisualElement
    {
        readonly Color color;

        public PathCardWaves(string path)
        {
            pickingMode = PickingMode.Ignore;
            color = path == UserSettings.Satsang ? new Color32(0xC0, 0x4C, 0xF0, 0xFF) : PathArt.Orange;
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext mgc)
        {
            var r = contentRect;
            if (float.IsNaN(r.width) || r.width < 40f || r.height < 40f) return;
            var p = mgc.painter2D;
            float inset = 18f;   // stays inside the rounded corners
            void Wave(float y0, float y1, float dip, float rise, Color col, float width)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(r.xMin + inset, r.yMin + r.height * y0));
                p.BezierCurveTo(new Vector2(r.xMin + r.width * 0.35f, r.yMin + r.height * dip),
                                new Vector2(r.xMin + r.width * 0.65f, r.yMin + r.height * rise),
                                new Vector2(r.xMax - inset, r.yMin + r.height * y1));
                p.strokeColor = col;
                p.lineWidth = width;
                p.Stroke();
            }
            p.lineCap = LineCap.Round;
            Wave(0.80f, 0.68f, 0.98f, 0.60f, PathIcon.WithAlpha(color, 0.18f), 6f);   // glow
            Wave(0.80f, 0.68f, 0.98f, 0.60f, PathIcon.WithAlpha(PathArt.Gold, 0.55f), 1.5f);
            Wave(0.88f, 0.78f, 1.02f, 0.72f, PathIcon.WithAlpha(color, 0.35f), 1.2f);
        }
    }

    /// <summary>
    /// The texts of a path, the same everywhere the path cards appear (Path screen, Sign Up step 3, Explore setup,
    /// Add child, Edit child): title, line 2 (the tradition), line 3 (what is inside).
    /// </summary>
    public static class PathTexts
    {
        public static string TitleKey(string path) => "mode." + path;
        public static string Line2Key(string path) => "mode." + path + "_line2";
        public static string Line3Key(string path) => "mode." + path + "_line3";

        /// <summary>
        /// NEEDS CLIENT REVIEW (16 Nov 2026): the Gujarati path texts were given in the brief, not yet confirmed by
        /// the client. Remove a key from this list once the client has approved its gu.json text.
        /// </summary>
        public static readonly string[] NeedsClientReview =
        {
            "mode.sanatan", "mode.sanatan_line2", "mode.sanatan_line3",
            "mode.satsang", "mode.satsang_line2", "mode.satsang_line3",
        };
    }
}
