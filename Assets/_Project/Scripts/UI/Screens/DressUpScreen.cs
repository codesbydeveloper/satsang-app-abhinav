using System.Collections.Generic;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Dress Up (Milestone 2, chunk 2.5B; contract 6.1), opened from the Home "Dress Up" card for the profile playing on
    /// this device. Festive. Choose the idol (Thakorji Shangar / Krishna Shangar, from the server's catalogue, the base
    /// picture as the tile) → <see cref="DressingScreen"/>; "Previous Shangars" → <see cref="ShangarGalleryScreen"/>; the
    /// future sections (Backgrounds, 10-Second Shorts, Abhishek, Dhyan) are greyed "Coming Soon" tiles. Offline: the
    /// saved catalogue and pictures; the first opening needs the internet. Closing Dress Up frees its textures.
    /// </summary>
    public sealed class DressUpScreen : AppScreen
    {
        VisualElement idolGrid, loading, error;
        Label offline, errorText, sparksBalance;

        protected override string UxmlPath => "Screens/DressUp";

        protected override ScreenLook Look => ScreenLook.Navy;

        public override bool FestiveBackground => true;

        long ProfileId => App.Settings.ActiveProfile?.id ?? 0;

        protected override void OnCreate()
        {
            idolGrid = Q<VisualElement>("idol-grid");
            loading = Q<VisualElement>("loading");
            error = Q<VisualElement>("error");
            errorText = Q<Label>("error-text");
            offline = Q<Label>("offline");
            sparksBalance = Q<Label>("sparks-balance");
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
                var tile = new Button { name = "idol-" + idol.key };
                tile.AddToClassList("card");
                tile.AddToClassList("dressup-idol");
                var pic = new VisualElement { pickingMode = PickingMode.Ignore };
                pic.AddToClassList("dressup-idol__pic");
                if (App.DressUpImages != null)
                {
                    var preview = new ShangarPreview(App.DressUpImages, thumbnails: true, maxHeight: 0);
                    pic.Add(preview);
                    var saved = ProfileId > 0 && App.DressUp != null ? App.DressUp.Look(ProfileId, idol.key) : new Dictionary<string, long>();
                    preview.Show(idol, saved);   // the look being dressed (or just the base)
                }
                tile.Add(pic);
                var title = new Label { pickingMode = PickingMode.Ignore };
                title.AddToClassList("dressup-idol__title");
                SetText(title, "dressup.idol_title", DressUpRules.Text(idol.name, Loc.Language));
                tile.Add(title);
                var key = idol.key;
                tile.clicked += () => App.Screens.Push(new DressingScreen(ProfileId, key));
                idolGrid.Add(tile);
            }
            Decorations.Apply(idolGrid);   // card shadows
        }
    }
}
