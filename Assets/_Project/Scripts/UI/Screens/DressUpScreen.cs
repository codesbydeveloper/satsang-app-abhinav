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
    /// </summary>
    public sealed class DressUpScreen : AppScreen
    {
        VisualElement idolGrid, loading, error, topBar;
        Label offline, errorText, sparksBalance;

        protected override string UxmlPath => "Screens/DressUp";

        protected override ScreenLook Look => ScreenLook.Default;

        /// <summary>The mockup's warm cream page, not the festive night sky (redesign, 5 Dec 2026).</summary>
        public override bool FestiveBackground => false;

        protected override VisualElement BackArrowHost => topBar;

        long ProfileId => App.Settings.ActiveProfile?.id ?? 0;

        protected override void OnCreate()
        {
            Root.AddToClassList("dressup-screen");
            topBar = Q<VisualElement>("top-bar");
            idolGrid = Q<VisualElement>("idol-grid");
            loading = Q<VisualElement>("loading");
            error = Q<VisualElement>("error");
            errorText = Q<Label>("error-text");
            offline = Q<Label>("offline");
            sparksBalance = Q<Label>("sparks-balance");
            Q<VisualElement>("title-ornament").Add(new DressUpOrnament());
            Q<VisualElement>("future-icon").Add(Glyph(DressUpGlyph.Kind.Megaphone));
            Q<VisualElement>("previous-icon").Add(Glyph(DressUpGlyph.Kind.History));
            Q<VisualElement>("previous-chevron").Add(Glyph(DressUpGlyph.Kind.ChevronRight));
            Q<VisualElement>("soon-backgrounds-icon").Add(Glyph(DressUpGlyph.Kind.Backgrounds));
            OnClick("retry-button", Load);
            OnClick("previous-button", () => App.Screens.Push(new ShangarGalleryScreen(ProfileId)));
            foreach (var soon in new[] { "soon-backgrounds", "soon-shorts", "soon-abhishek", "soon-dhyan" })
                OnClick(soon, () => App.Shell.Toast(Loc.Get("home.coming_soon_toast")));
            if (App.DressUp != null)
            {
                App.DressUp.CatalogChanged += Render;
                App.DressUp.StateChanged += OnStateChanged;
            }
            if (App.Sparks != null) App.Sparks.Changed += OnSparksChanged;
            Loc.LanguageChanged += Render;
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

        /// <summary>One idol card (mockup): picture | title, text, ornament, "Open &gt;". The whole card opens the idol.</summary>
        Button Card(DressUpIdol idol)
        {
            var card = new Button { name = "idol-" + idol.key };
            card.AddToClassList("dressup-card");
            card.AddToClassList(DressUpDesign.ThemeClass(idol.key));

            var pic = new VisualElement { pickingMode = PickingMode.Ignore };
            pic.AddToClassList("dressup-card__pic");
            var picture = DressUpArt.Picture(DressUpDesign.CardImage(idol.key));
            if (picture != null) pic.style.backgroundImage = new StyleBackground(picture);   // the client's card picture
            else if (App.DressUpImages != null)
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

            var key = idol.key;
            card.clicked += () => App.Screens.Push(new DressingScreen(ProfileId, key));
            return card;
        }
    }
}
