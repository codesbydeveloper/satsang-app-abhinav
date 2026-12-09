using System;
using System.Text;
using SatsangSpark.Core;
using SatsangSpark.Localization;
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
    ///   .path-card__line3                         → <see cref="PathLine3"/>: one line (slightly smaller), else breaks only at "•"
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
                if (path != null) PathCardImage.Attach(card, path);   // the client's picture, else the drawn gradient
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
            root.Query<Label>(className: PathLine3.ClassName).ForEach(PathLine3.Attach);   // before TextFit (Decorations)
        }
    }

    /// <summary>
    /// The client's path card pictures (20 Nov 2026: "Is it possible to use the image I provided for the path cards?"):
    /// Art/client/path_sanatan.png / path_satsang.png (1774 × 887, the text is in the picture), optional Gujarati
    /// copies path_sanatan_gu.png / path_satsang_gu.png used while the app language is Gujarati. When a picture exists
    /// the whole card is the picture's frame (21 Nov 2026: the transparent margin around it is left out, <see cref="MarginX"/>):
    /// full width, height from the frame's aspect ratio (never stretched, no artwork cropped), rounded
    /// corners, and the drawn content (icon, halo, divider, texts, waves) hidden by <see cref="ImageClass"/> (Theme.uss);
    /// the selection (orange border + glow + tick) stays on top. Without a picture the drawn card is the fallback.
    /// The card's texts stay in the tree and are also its <see cref="VisualElement.tooltip"/> (screen readers, tests).
    /// </summary>
    public static class PathCardImage
    {
        public const string ImageClass = "path-card--image";
        public const string ResourceFolder = "Art/client/";
        public const string GujaratiSuffix = "_gu";

        /// <summary>Loads a picture from Resources (tests replace it; null = no such picture).</summary>
        public static Func<string, Texture2D> Load = resource => Resources.Load<Texture2D>(resource);

        public static string Resource(string path, string language) =>
            ResourceFolder + "path_" + path + (language == Loc.Gujarati ? GujaratiSuffix : "");

        /// <summary>The picture for a path in a language: the Gujarati one if it exists, else the English one, else null.</summary>
        public static Texture2D For(string path, string language)
        {
            if (language == Loc.Gujarati)
            {
                var gu = Load(Resource(path, Loc.Gujarati));
                if (gu != null) return gu;
            }
            return Load(Resource(path, Loc.English));
        }

        /// <summary>The card's text for screen readers and tests: "Sanatan, Hinduism, Games • Puzzles • Quizzes &amp; More".</summary>
        public static string AccessibleText(string path) =>
            Loc.Get(PathTexts.TitleKey(path)) + ", " + Loc.Get(PathTexts.Line2Key(path)) + ", " + Loc.Get(PathTexts.Line3Key(path));

        /// <summary>
        /// The client's pictures (21 Nov 2026, all four 1774 × 887, en + gu) draw their own rounded gold frame inside a
        /// fully transparent margin (no glow in it). These are the smallest margins measured over the four pictures
        /// (left 1.30 %, right 1.47 %, top 5.75 %, bottom 6.20 % of the picture), so no frame is ever cut; one set for every
        /// picture, so English and Gujarati cards have exactly the same size. The card shows the frame only: its border
        /// (transparent / orange when selected) hugs the picture's frame instead of a transparent band around it.
        /// Re-measure when the client sends new pictures.
        /// </summary>
        public const float MarginX = 0.013f, MarginTop = 0.0575f, MarginBottom = 0.062f;

        /// <summary>The picture's size as a share of the card's (above 100 %: only the transparent margin falls outside).</summary>
        public static float SizePercentX => 100f / (1f - 2f * MarginX);
        public static float SizePercentY => 100f / (1f - MarginTop - MarginBottom);

        /// <summary>The aspect ratio (width / height) of the frame inside a <paramref name="imageWidth"/> × <paramref name="imageHeight"/> picture.</summary>
        public static float FrameAspect(int imageWidth, int imageHeight) =>
            imageWidth <= 0 || imageHeight <= 0 ? 0f : imageWidth * (1f - 2f * MarginX) / (imageHeight * (1f - MarginTop - MarginBottom));

        /// <summary>
        /// The card's height for its width: the aspect ratio of the picture's frame inside the border (the border has
        /// one width, selected or not, so the picture never changes size when the card is picked). Never stretched.
        /// </summary>
        public static float Height(float width, float border, int imageWidth, int imageHeight)
        {
            float aspect = FrameAspect(imageWidth, imageHeight);
            return aspect <= 0f || width <= 2f * border ? 0f : Mathf.Round((width - 2f * border) / aspect + 2f * border);
        }

        sealed class State
        {
            public string Path;
            public Texture2D Image;
            public Action OnLanguage;
        }

        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<VisualElement, State> States =
            new System.Runtime.CompilerServices.ConditionalWeakTable<VisualElement, State>();

        /// <summary>The picture shown on a card (null: the drawn fallback).</summary>
        public static Texture2D ShownOn(VisualElement card) => States.TryGetValue(card, out var s) ? s.Image : null;

        public static void Attach(VisualElement card, string path)
        {
            if (States.TryGetValue(card, out var existing)) { Refresh(card, existing); return; }
            var state = new State { Path = path };
            States.Add(card, state);
            state.OnLanguage = () => Refresh(card, state);
            card.RegisterCallback<AttachToPanelEvent>(_ => { Loc.LanguageChanged -= state.OnLanguage; Loc.LanguageChanged += state.OnLanguage; state.OnLanguage(); });
            card.RegisterCallback<DetachFromPanelEvent>(_ => Loc.LanguageChanged -= state.OnLanguage);
            if (card.panel != null) Loc.LanguageChanged += state.OnLanguage;
            card.RegisterCallback<GeometryChangedEvent>(_ => FitHeight(card, state));
            Refresh(card, state);
        }

        static void Refresh(VisualElement card, State state)
        {
            state.Image = For(state.Path, Loc.Language);
            card.tooltip = AccessibleText(state.Path);
            if (state.Image != null)
            {
                card.AddToClassList(ImageClass);
                card.style.backgroundImage = new StyleBackground(state.Image);
                // Centred, one scale on both axes (the height comes from the frame's aspect ratio): the frame fills the
                // card exactly, only the transparent margin falls outside; never stretched.
                card.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(Length.Percent(SizePercentX), Length.Percent(SizePercentY)));
                card.style.backgroundPositionX = new StyleBackgroundPosition(new BackgroundPosition(BackgroundPositionKeyword.Center));
                card.style.backgroundPositionY = new StyleBackgroundPosition(new BackgroundPosition(BackgroundPositionKeyword.Center));
                FitHeight(card, state);
            }
            else
            {
                card.RemoveFromClassList(ImageClass);
                card.style.backgroundImage = new StyleBackground(PathArt.FillFor(state.Path));
                card.style.backgroundSize = StyleKeyword.Null;
                card.style.backgroundPositionX = StyleKeyword.Null;
                card.style.backgroundPositionY = StyleKeyword.Null;
                card.style.height = StyleKeyword.Null;   // the drawn card grows with its texts (min-height in USS)
            }
        }

        static void FitHeight(VisualElement card, State state)
        {
            if (state.Image == null) return;
            float width = card.resolvedStyle.width;
            if (float.IsNaN(width) || width <= 0f) return;
            float h = Height(width, card.resolvedStyle.borderLeftWidth, state.Image.width, state.Image.height);
            if (h <= 0f) return;
            var current = card.style.height;
            if (current.keyword == StyleKeyword.Undefined && Mathf.Abs(current.value.value - h) < 0.5f) return;
            card.style.height = h;   // the width comes from the list, not from the height: no layout loop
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

        /// <summary>The halo's radius as a share of the icon's size (&lt; 0.5: it never reaches the box edge).</summary>
        public const float HaloRadius = 0.46f;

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

            // Soft glow (no hard edge): stacked faint discs, a little inside the box so no side is ever cut off
            // (Unity test video, 18 Nov 2026: the halo looked clipped on the left).
            for (int i = 0; i < 6; i++)
                Disc(p, c, s * HaloRadius * (1f - i * 0.07f), WithAlpha(petal, 0.05f));

            // Back ring of petals (between the front ones), then the front ring.
            Petals(p, c, 8, 22.5f, s * 0.45f, s * 0.20f, WithAlpha(petal, 0.18f), WithAlpha(PathArt.Gold, 0.35f), s * 0.008f);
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

    /// <summary>
    /// Line 3 of a path card ("Games • Puzzles • Quizzes &amp; More"; Unity test video, 18 Nov 2026: it wrapped as
    /// "Quizzes / &amp; More"). The items are glued with no-break spaces, so a line can only break right after a "•"
    /// and every item stays whole (English and Gujarati). If the whole line fits at up to
    /// <see cref="MinOneLineScale"/> of its USS size it stays on one line, slightly smaller; otherwise it wraps at the
    /// bullets at its USS size (an item wider than the card shrinks like <see cref="TextFit"/>). Replaces TextFit here.
    /// </summary>
    public static class PathLine3
    {
        public const string ClassName = "path-card__line3";
        public const char Bullet = '•';
        public const char NoBreakSpace = ' ';
        public const float MinOneLineScale = 0.82f;
        const float Tolerance = 1.5f;

        /// <summary>"A B • C • D E" → "A⍽B⍽• C⍽• D⍽E" (⍽ = no-break space): breaks only after a bullet. Idempotent.</summary>
        public static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf(Bullet) < 0) return text;
            var items = text.Split(Bullet);
            var sb = new StringBuilder(text.Length + 4);
            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i].Replace(NoBreakSpace, ' ').Trim();
                while (item.Contains("  ")) item = item.Replace("  ", " ");
                if (i > 0) sb.Append(NoBreakSpace).Append(Bullet).Append(' ');
                sb.Append(item.Replace(' ', NoBreakSpace));
            }
            return sb.ToString();
        }

        /// <summary>The items of a (normalized) line, each with its bullet, as they may stand on a line.</summary>
        public static string[] Pieces(string text) =>
            string.IsNullOrEmpty(text) ? Array.Empty<string>() : text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

        /// <summary>
        /// Font size for the line: <paramref name="baseSize"/> if it fits on one line; a slightly smaller size (not below
        /// <see cref="MinOneLineScale"/>) that keeps it on one line; else the base size (wraps at the bullets), shrunk
        /// only if one item is wider than <paramref name="available"/>. Widths are measured at the base size.
        /// </summary>
        public static float Size(float baseSize, float fullWidth, float widestPiece, float available)
        {
            if (baseSize <= 0 || available <= 0 || fullWidth <= available + Tolerance) return baseSize;
            float oneLine = Mathf.Floor(baseSize * available / fullWidth * 0.98f * 2f) / 2f;   // half-px steps
            if (oneLine >= baseSize * MinOneLineScale) return oneLine;
            return TextFit.TargetSize(baseSize, widestPiece, available);
        }

        sealed class State { public float BaseSize = -1f; }

        public static void Attach(Label label)
        {
            label.AddToClassList(TextFit.OptOutClass);
            var state = new State();
            label.RegisterCallback<GeometryChangedEvent>(_ => Fit(label, state));
            Action onLanguage = () =>
            {
                if (label.style.fontSize.keyword != StyleKeyword.Null) label.style.fontSize = StyleKeyword.Null;
                label.schedule.Execute(() => Fit(label, state)).ExecuteLater(16);
            };
            label.RegisterCallback<AttachToPanelEvent>(_ => Loc.LanguageChanged += onLanguage);
            label.RegisterCallback<DetachFromPanelEvent>(_ => Loc.LanguageChanged -= onLanguage);
            if (label.panel != null) Loc.LanguageChanged += onLanguage;
        }

        static void Fit(Label label, State state)
        {
            if (label.panel == null || string.IsNullOrEmpty(label.text)) return;
            var normalized = Normalize(label.text);
            if (normalized != label.text)
            {
                label.text = normalized;   // a new layout follows (GeometryChanged → Fit again)
                return;
            }
            float available = label.contentRect.width;
            float current = label.resolvedStyle.fontSize;
            if (float.IsNaN(available) || available <= 1f || current <= 0) return;
            if (state.BaseSize < 0 || label.style.fontSize.keyword == StyleKeyword.Null) state.BaseSize = current;   // the USS size
            float toBase = state.BaseSize / current;
            float full = Measure(label, label.text) * toBase;
            float widest = 0f;
            foreach (var piece in Pieces(label.text)) widest = Mathf.Max(widest, Measure(label, piece) * toBase);

            float target = Size(state.BaseSize, full, widest, available);
            if (Mathf.Approximately(target, state.BaseSize))
            {
                if (label.style.fontSize.keyword != StyleKeyword.Null) label.style.fontSize = StyleKeyword.Null;
            }
            else if (!Mathf.Approximately(target, current))
            {
                label.style.fontSize = target;
            }
        }

        static float Measure(Label label, string text) =>
            label.MeasureTextSize(text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
    }

    /// <summary>
    /// Two soft glowing lines along the bottom of a path card (like the references), drawn inside its corners and only
    /// in the bottom <see cref="BandHeight"/> dp, which the card keeps free of text (Theme.uss: its bottom padding is
    /// larger), so the lines never run behind the text (Unity test video, 18 Nov 2026).
    /// </summary>
    public sealed class PathCardWaves : VisualElement
    {
        /// <summary>The lines stay in this band at the bottom of the card (dp); keep it ≤ the card's bottom padding.</summary>
        public const float BandHeight = 26f;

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
            // Heights are dp above the card's bottom edge, all inside the band (the glow's 3 dp half width included).
            void Wave(float y0, float y1, float dip, float rise, Color col, float width)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(r.xMin + inset, r.yMax - y0));
                p.BezierCurveTo(new Vector2(r.xMin + r.width * 0.35f, r.yMax - dip),
                                new Vector2(r.xMin + r.width * 0.65f, r.yMax - rise),
                                new Vector2(r.xMax - inset, r.yMax - y1));
                p.strokeColor = col;
                p.lineWidth = width;
                p.Stroke();
            }
            p.lineCap = LineCap.Round;
            Wave(14f, 19f, 5f, 23f, PathIcon.WithAlpha(color, 0.18f), 6f);   // glow
            Wave(14f, 19f, 5f, 23f, PathIcon.WithAlpha(PathArt.Gold, 0.55f), 1.5f);
            Wave(8f, 12f, 3f, 15f, PathIcon.WithAlpha(color, 0.35f), 1.2f);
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
