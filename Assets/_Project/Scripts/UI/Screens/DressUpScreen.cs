using System;
using System.Collections.Generic;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Shringar (Dress Up, Milestone 2, chunk 2.5B; contract 6.1; redesign 5 Dec 2026 after the contract mockup
    /// docs/dressup-mockup-select.png), opened from the Home "Dressup" tab for the profile playing on this device. Warm
    /// cream page: "Shringar" with a gold ornament and a subtitle; one big card per idol from the server's catalogue
    /// (Thakorji warm cream / gold, Krishna soft blue: the idol's picture on the left (the client's card_&lt;idol&gt;.png
    /// when present, else the idol's base with the look being dressed), title, short text, ornament, "Open &gt;") →
    /// <see cref="DressingScreen"/>; "More Shringar themes coming in future updates."; Previous Shangars →
    /// <see cref="ShangarGalleryScreen"/>; the future sections (Backgrounds, 10-Second Shorts, Abhishek, Dhyan) as small
    /// locked Coming Soon tiles. Offline: the saved catalogue and pictures; the first opening needs the internet. Closing
    /// Dress Up frees its textures.
    /// Client pictures (14 Dec 2026, <see cref="ShringarPage"/>): the plum background covers the page (fixed, centred),
    /// title and top bar on soft dark bands; each idol with a picture is ONE square picture card (the whole card opens the
    /// idol; an idol without a picture keeps the drawn card); the four future sections are picture tiles (their name and
    /// lock are in the pictures). One screen, no scrolling (client, 16 Dec 2026): the two cards side by side (about 46 % of
    /// the width each), a compact title, all four tiles in one row; a tall phone spreads the free height evenly.
    /// New client art (18 Dec 2026): a new background picture (same file, cover) and the gold "DRESSUP" title picture in
    /// place of the text title + ornament (<see cref="ShringarPage.Title"/>, about 75 % of the width, aspect kept; Gujarati:
    /// its _gu copy when one exists, else the English picture; the text title only when no picture is there).
    /// </summary>
    public sealed class DressUpScreen : AppScreen
    {
        VisualElement idolGrid, loading, error, topBar, titlePicture, titleOrnament;
        Label offline, errorText, sparksBalance, titleText, subtitle;
        float cardSize, tileSize, titleWidth, subtitleWidth, titleAspect = ShringarPage.TitleAspect;

        /// <summary>The first page's look on the client's background (DressUp.uss).</summary>
        public const string ScreenClass = "shringar-screen";

        /// <summary>An idol card that is only the client's picture.</summary>
        public const string PictureCardClass = "shringar-card";

        /// <summary>The subtitle under the title (DressUp.uxml "subtitle").</summary>
        public const string SubtitleKey = "dressup.shringar_subtitle";

        protected override string UxmlPath => "Screens/DressUp";

        protected override ScreenLook Look => ScreenLook.Default;

        /// <summary>The mockup's warm cream page, not the festive night sky (redesign, 5 Dec 2026).</summary>
        public override bool FestiveBackground => false;

        protected override VisualElement BackArrowHost => topBar;

        long ProfileId => App.Settings.ActiveProfile?.id ?? 0;

        protected override void OnCreate()
        {
            Root.AddToClassList("dressup-screen");
            Root.AddToClassList(ScreenClass);
            var background = DressUpArt.Picture(ShringarPage.Background);
            if (background != null) Q<VisualElement>("page-bg").style.backgroundImage = new StyleBackground(background);
            topBar = Q<VisualElement>("top-bar");
            idolGrid = Q<VisualElement>("idol-grid");
            loading = Q<VisualElement>("loading");
            error = Q<VisualElement>("error");
            errorText = Q<Label>("error-text");
            offline = Q<Label>("offline");
            sparksBalance = Q<Label>("sparks-balance");
            Q<VisualElement>("title-ornament").Add(new DressUpOrnament());
            titlePicture = Q<VisualElement>("title-picture");
            titleText = Q<Label>("title-text");
            titleOrnament = Q<VisualElement>("title-ornament");
            subtitle = Q<Label>("subtitle");
            // Its first layout (the text is laid out): the width never depends on the label's own size, so no loop.
            subtitle?.RegisterCallback<GeometryChangedEvent>(_ => SizeSubtitle());
            ShowTitle();
            Q<VisualElement>("future-icon").Add(Glyph(DressUpGlyph.Kind.Megaphone));
            Q<VisualElement>("previous-icon").Add(Glyph(DressUpGlyph.Kind.History));
            Q<VisualElement>("previous-chevron").Add(Glyph(DressUpGlyph.Kind.ChevronRight));
            OnClick("retry-button", Load);
            OnClick("previous-button", () => App.Screens.Push(new ShangarGalleryScreen(ProfileId)));
            foreach (var key in ShringarPage.SoonKeys)
                OnClick(ShringarPage.SoonButton(key), () => App.Shell.Toast(Loc.Get("home.coming_soon_toast")));
            ShowSoonTiles();
            // The cards' square size follows the screen width (rotation, tablets); the grid's width never depends on them.
            Root.RegisterCallback<GeometryChangedEvent>(_ => SizeCards());
            idolGrid.RegisterCallback<GeometryChangedEvent>(_ => SizeCards());
            if (App.DressUp != null)
            {
                App.DressUp.CatalogChanged += Render;
                App.DressUp.StateChanged += OnStateChanged;
            }
            if (App.Sparks != null) App.Sparks.Changed += OnSparksChanged;
            Loc.LanguageChanged += Render;
        }

        /// <summary>
        /// The title picture for the app language: the Gujarati copy when it exists (none yet), else the English one; null
        /// only when no title picture is in the project.
        /// </summary>
        public static UnityEngine.Texture2D TitlePicture(string language)
        {
            foreach (var name in ShringarPage.TitleCandidates(language))
            {
                var picture = DressUpArt.Picture(name);
                if (picture != null) return picture;
            }
            return null;
        }

        /// <summary>
        /// Shows the title picture (aspect from the texture) and hides the text title + ornament; without a picture the
        /// text title stays. Called again when the app language changes (Render).
        /// </summary>
        void ShowTitle()
        {
            if (titlePicture == null) return;
            var picture = TitlePicture(Loc.Language);
            bool has = picture != null;
            titlePicture.style.backgroundImage = has ? new StyleBackground(picture) : new StyleBackground(StyleKeyword.None);
            titlePicture.style.display = has ? DisplayStyle.Flex : DisplayStyle.None;
            titlePicture.tooltip = Loc.Get("dressup.shringar_title");
            if (titleText != null) titleText.style.display = has ? DisplayStyle.None : DisplayStyle.Flex;
            if (titleOrnament != null) titleOrnament.style.display = has ? DisplayStyle.None : DisplayStyle.Flex;
            if (has && picture.height > 0)
            {
                float aspect = picture.width / (float)picture.height;
                if (Math.Abs(aspect - titleAspect) > 0.001f) { titleAspect = aspect; titleWidth = 0f; }
            }
            SizeTitle();
        }

        /// <summary>The title picture's size from the screen size (never from the page it sits in: no layout loop).</summary>
        void SizeTitle()
        {
            if (titlePicture == null || Root == null) return;
            float width = ShringarPage.TitleWidth(Root.layout.width, Root.layout.height, idolGrid?.layout.width ?? 0f, titleAspect);
            if (!(width > 0) || Math.Abs(width - titleWidth) <= ShringarPage.ResizeTolerance) return;
            titleWidth = width;
            titlePicture.style.width = width;
            titlePicture.style.height = ShringarPage.TitleHeight(width, titleAspect);
        }

        void ShowSoonTiles()
        {
            foreach (var key in ShringarPage.SoonKeys) ShowSoonTile(Q<Button>(ShringarPage.SoonButton(key)), key);
        }

        /// <summary>
        /// A future section's tile: the client's picture (name and lock drawn in it), no label or lock of ours; its name as
        /// the tooltip, and as the text only while the picture is missing. A copy of the picture without the drawn name
        /// (<see cref="TileLabel.Plain"/>, requested from the client, 24 Dec 2026) wins: then our own label in the app
        /// language (14 dp, one or two lines) sits in its blank bottom strip.
        /// </summary>
        public static void ShowSoonTile(Button tile, string key) =>
            ShowSoonTile(tile, key, DressUpArt.Picture(ShringarPage.SoonImage(key)), DressUpArt.Picture(TileLabel.Plain(ShringarPage.SoonImage(key))));

        /// <summary>The same with the pictures given (<paramref name="plain"/> = the copy without the drawn name, or null).</summary>
        public static void ShowSoonTile(Button tile, string key, UnityEngine.Texture2D picture, UnityEngine.Texture2D plain)
        {
            if (tile == null) return;
            var name = Loc.Get(ShringarPage.SoonLabelKey(key));
            var shown = plain != null ? plain : picture;
            tile.tooltip = name;
            tile.style.backgroundImage = shown != null ? new StyleBackground(shown) : new StyleBackground(StyleKeyword.None);
            tile.text = shown != null ? "" : name;
            if (plain != null) TileLabels.Show(tile, name, TileLabel.Soon, TileLabels.SoonClass);
            else TileLabels.Remove(tile);
        }

        /// <summary>
        /// An idol card that is only the client's square picture (title and "Open" are in it): no children, the whole card
        /// is the tap area (press effect in USS), <paramref name="size"/> dp square (0 = the USS default).
        /// </summary>
        public static Button PictureCard(string idolKey, string name, UnityEngine.Texture2D picture, float size, Action open)
        {
            var card = new Button { name = "idol-" + idolKey, tooltip = name, text = "" };
            card.AddToClassList(PictureCardClass);
            card.style.backgroundImage = new StyleBackground(picture);
            SetCardSize(card, size);
            if (open != null) card.clicked += open;
            return card;
        }

        static void SetCardSize(VisualElement card, float size)
        {
            if (size <= 0) return;
            card.style.width = size;
            card.style.height = size;
        }

        /// <summary>
        /// The subtitle band's width (<see cref="ShringarPage.SubtitleWidth"/>): from the page column and the text's one-line
        /// width, never from its own size (no layout loop); the font is never changed. The text measured is the one of the
        /// app language (<see cref="SubtitleKey"/>), so a language change is sized at once, whatever order the label gets
        /// its new text in. Called on the page's and the subtitle's GeometryChanged and from Render.
        /// </summary>
        void SizeSubtitle()
        {
            if (subtitle == null || subtitle.panel == null || idolGrid == null) return;
            var text = Loc.Get(SubtitleKey);
            if (string.IsNullOrEmpty(text)) return;
            float oneLine = subtitle.MeasureTextSize(text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
            float width = ShringarPage.SubtitleWidth(idolGrid.layout.width, oneLine);
            if (!(width > 0) || Math.Abs(width - subtitleWidth) <= ShringarPage.ResizeTolerance) return;
            subtitleWidth = width;
            subtitle.style.width = width;
        }

        void SizeCards()
        {
            if (IsDestroyed) return;
            SizeTitle();
            SizeSubtitle();
            float tile = ShringarPage.SoonTileSize(idolGrid.layout.width);
            if (tile > 0 && Math.Abs(tile - tileSize) > ShringarPage.ResizeTolerance)
            {
                tileSize = tile;
                foreach (var key in ShringarPage.SoonKeys) SetCardSize(Q<Button>(ShringarPage.SoonButton(key)), tile);
            }
            float size = ShringarPage.CardSize(Root.layout.width, idolGrid.layout.width);
            if (!(size > 0) || Math.Abs(size - cardSize) <= ShringarPage.ResizeTolerance) return;   // nothing new: no layout loop
            cardSize = size;
            idolGrid.Query<Button>(className: PictureCardClass).ForEach(c => SetCardSize(c, size));
        }

        /// <summary>A drawn symbol filling its slot (size and colour from the slot's USS).</summary>
        internal static DressUpGlyph Glyph(DressUpGlyph.Kind kind)
        {
            var g = new DressUpGlyph(kind);
            g.style.flexGrow = 1;
            return g;
        }

        protected override void OnDestroy()
        {
            if (App.DressUp != null)
            {
                App.DressUp.CatalogChanged -= Render;
                App.DressUp.StateChanged -= OnStateChanged;
            }
            if (App.Sparks != null) App.Sparks.Changed -= OnSparksChanged;
            Loc.LanguageChanged -= Render;
            App.DressUpImages?.ReleaseAll();   // the pictures stay on the device; the textures go
        }

        protected override void OnShow()
        {
            Render();   // the saved catalogue at once
            Load();
        }

        void OnStateChanged(long id)
        {
            if (id == ProfileId && !IsDestroyed) ShowSparks();
        }

        void OnSparksChanged(long id)
        {
            if (id == ProfileId && !IsDestroyed) ShowSparks();
        }

        async void Load()
        {
            var dress = App.DressUp;
            if (dress == null) return;
            error.style.display = DisplayStyle.None;
            if (dress.Catalog == null) loading.style.display = DisplayStyle.Flex;
            _ = App.RefreshSparks();
            if (ProfileId > 0) _ = dress.RefreshState(ProfileId);
            var catalog = await dress.RefreshCatalog();   // never throws
            if (dress.CatalogFetched && catalog != null) App.DressUpImages?.Prune(catalog);   // old versions only after a fresh list
            if (!IsDestroyed) Render();
        }

        void Render()
        {
            if (IsDestroyed) return;
            var dress = App.DressUp;
            var catalog = dress?.Catalog;
            bool has = catalog?.idols != null && catalog.idols.Count > 0;
            loading.style.display = DisplayStyle.None;
            error.style.display = has ? DisplayStyle.None : DisplayStyle.Flex;
            if (!has) SetText(errorText, dress != null && dress.CatalogOffline ? "dressup.offline_empty" : "dressup.load_error");
            offline.style.display = has && dress.CatalogOffline ? DisplayStyle.Flex : DisplayStyle.None;
            ShowSparks();
            ShowSoonTiles();   // tooltips in the app language
            ShowTitle();       // a Gujarati title picture, when there is one
            SizeSubtitle();    // the width for the app language's text (measured from the text, not the label)
            BuildIdols(has ? catalog.idols : new List<DressUpIdol>());
        }

        void ShowSparks()
        {
            var profile = App.Settings.ActiveProfile;
            var known = SparksText.Known(profile == null ? null : App.Sparks?.Cached(profile.id), profile);
            sparksBalance.text = SparksText.Balance(known);   // a number, no translation
        }

        void BuildIdols(List<DressUpIdol> idols)
        {
            idolGrid.Clear();
            foreach (var idol in idols)
            {
                if (idol == null || string.IsNullOrEmpty(idol.key)) continue;
                idolGrid.Add(Card(idol));
            }
            Decorations.Apply(idolGrid);   // text fitting for the new labels
        }

        /// <summary>
        /// One idol card: the client's square picture (14 Dec 2026) when there is one, else the drawn card of the mockup
        /// (picture | title, text, ornament, "Open &gt;"). The whole card opens the idol.
        /// </summary>
        Button Card(DressUpIdol idol)
        {
            var key = idol.key;
            var picture = DressUpArt.Picture(DressUpDesign.CardImage(idol.key));
            if (picture != null)
                return PictureCard(key, Loc.Get("dressup.idol_title", DressUpRules.Text(idol.name, Loc.Language)), picture, cardSize,
                    () => App.Screens.Push(new DressingScreen(ProfileId, key)));

            var card = new Button { name = "idol-" + idol.key };
            card.AddToClassList("dressup-card");
            card.AddToClassList(DressUpDesign.ThemeClass(idol.key));

            var pic = new VisualElement { pickingMode = PickingMode.Ignore };
            pic.AddToClassList("dressup-card__pic");
            if (App.DressUpImages != null)
            {
                var preview = new ShangarPreview(App.DressUpImages, thumbnails: true, maxHeight: 0);
                pic.Add(preview);
                var saved = ProfileId > 0 && App.DressUp != null ? App.DressUp.Look(ProfileId, idol.key) : new Dictionary<string, long>();
                preview.Show(idol, saved);   // the idol's base with the look being dressed
            }
            card.Add(pic);

            var body = new VisualElement { pickingMode = PickingMode.Ignore };
            body.AddToClassList("dressup-card__body");
            // One line when it fits, else two tight lines (Baloo's own line spacing is too tall: CardTitle).
            var title = new CardTitle { Text = Loc.Get("dressup.idol_title", DressUpRules.Text(idol.name, Loc.Language)) };
            body.Add(title);
            var text = new Label { pickingMode = PickingMode.Ignore };
            text.AddToClassList("dressup-card__text");
            SetText(text, DressUpDesign.DescriptionKey(idol.key));
            FullHeightText.Keep(text);   // every line keeps its room: the ornament below never covers the last one
            body.Add(text);
            var ornament = new VisualElement { pickingMode = PickingMode.Ignore };
            ornament.AddToClassList("dressup-card__ornament");
            ornament.Add(new DressUpOrnament());
            body.Add(ornament);
            var open = new VisualElement { pickingMode = PickingMode.Ignore };
            open.AddToClassList("dressup-card__open");
            var openText = new Label { pickingMode = PickingMode.Ignore };
            openText.AddToClassList("dressup-card__open-text");
            SetText(openText, "dressup.open");
            open.Add(openText);
            var chevron = Glyph(DressUpGlyph.Kind.ChevronRight);
            chevron.style.flexGrow = 0;
            chevron.AddToClassList("dressup-card__open-chevron");
            open.Add(chevron);
            body.Add(open);
            card.Add(body);

            card.clicked += () => App.Screens.Push(new DressingScreen(ProfileId, key));
            return card;
        }
    }
}
