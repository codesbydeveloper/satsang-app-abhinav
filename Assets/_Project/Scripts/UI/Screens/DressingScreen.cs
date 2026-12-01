using System;
using System.Collections.Generic;
using System.Globalization;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Dressing one idol (chunk 2.5B). The big preview stacks the base and one item per category in the server's layer
    /// order (<see cref="ShangarPreview"/>). Category tabs (names in the app language: Gujarati from the catalogue), then
    /// the category's items: an owned / free item → tap to wear, tap again to take it off; a locked item shows its price →
    /// "Buy X for N Sparks?" → POST …/buy with a transactionId (the same id again after a network error, so the server
    /// charges once) → the balance updates and the item is worn. Not enough Sparks: the balance and how to earn them (the
    /// Daily Spin). Save Shangar → POST …/shangars. Offline: owned items still work from the device's pictures; buying and
    /// saving wait for the internet. Only the profile playing here can buy or save (403 PROFILE_NOT_ACTIVE otherwise).
    /// </summary>
    public sealed class DressingScreen : AppScreen
    {
        readonly long profileId;
        readonly string idolKey;
        ShangarPreview preview;
        VisualElement tabs, grid;
        Label title, sparksBalance, offline, missing, empty;
        Button saveButton;
        string category;
        Dictionary<string, long> look = new Dictionary<string, long>();
        bool busy;

        public DressingScreen(long profileId, string idolKey)
        {
            this.profileId = profileId;
            this.idolKey = idolKey;
        }

        protected override string UxmlPath => "Screens/Dressing";

        protected override ScreenLook Look => ScreenLook.Navy;

        public override bool FestiveBackground => true;

        DressUpIdol Idol => DressUpRules.Idol(App.DressUp?.Catalog, idolKey);
        DressUpState State => App.DressUp?.CachedState(profileId);
        bool Offline => App.DressUp == null || App.DressUp.IsOffline(profileId) || App.DressUp.CatalogOffline;

        protected override void OnCreate()
        {
            title = Q<Label>("title");
            sparksBalance = Q<Label>("sparks-balance");
            offline = Q<Label>("offline");
            missing = Q<Label>("missing");
            empty = Q<Label>("empty");
            tabs = Q<VisualElement>("tabs");
            grid = Q<VisualElement>("item-grid");
            if (App.DressUpImages != null)
            {
                preview = new ShangarPreview(App.DressUpImages, thumbnails: false, maxHeight: AnimationConfig.DressUpPreviewMaxHeight);
                preview.Updated += () => { if (!IsDestroyed) missing.style.display = preview.Missing ? DisplayStyle.Flex : DisplayStyle.None; };
                Q<VisualElement>("preview-slot").Add(preview);
            }
            saveButton = OnClick("save-button", Save);
            OnClick("previous-button", () => App.Screens.Push(new ShangarGalleryScreen(profileId)));
            look = App.DressUp?.Look(profileId, idolKey) ?? new Dictionary<string, long>();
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
        }

        protected override void OnShow()
        {
            Render();
            if (App.DressUp != null) _ = App.DressUp.RefreshState(profileId);   // owned items may have changed
            _ = App.RefreshSparks();
            PrefetchOwned();
        }

        void OnStateChanged(long id)
        {
            if (id == profileId && !IsDestroyed) Render();
        }

        void OnSparksChanged(long id)
        {
            if (id == profileId && !IsDestroyed) ShowSparks();
        }

        void Render()
        {
            if (IsDestroyed) return;
            var idol = Idol;
            if (idol == null)
            {
                SetText(title, "dressup.title");
                tabs.Clear();
                grid.Clear();
                empty.style.display = DisplayStyle.Flex;
                saveButton.SetEnabled(false);
                return;
            }
            SetText(title, "dressup.idol_title", DressUpRules.Text(idol.name, Loc.Language));
            var categories = DressUpRules.Categories(idol);
            if (category == null || categories.TrueForAll(c => c.key != category)) category = categories.Count > 0 ? categories[0].key : null;
            look = DressUpRules.SaveItems(idol, look);   // only this idol's categories, items it still has
            preview?.Show(idol, look);
            BuildTabs(categories);
            BuildGrid(idol);
            ShowSparks();
            offline.style.display = Offline ? DisplayStyle.Flex : DisplayStyle.None;
            saveButton.SetEnabled(DressUpRules.CanSave(idol, look, Offline, busy));
        }

        void ShowSparks()
        {
            var profile = App.Settings.ActiveProfile;
            var known = SparksText.Known(profile == null ? null : App.Sparks?.Cached(profile.id), profile);
            sparksBalance.text = SparksText.Balance(known);
        }

        int? Balance
        {
            get
            {
                var profile = App.Settings.ActiveProfile;
                var known = SparksText.Known(profile == null ? null : App.Sparks?.Cached(profile.id), profile);
                return known?.balance ?? State?.sparks;
            }
        }

        void BuildTabs(List<DressUpCategory> categories)
        {
            tabs.Clear();
            foreach (var c in categories)
            {
                var tab = new Button { name = "tab-" + c.key, text = DressUpRules.Text(c.name, Loc.Language) };   // server text
                tab.AddToClassList("dressup-tab");
                tab.EnableInClassList("dressup-tab--selected", c.key == category);
                tab.EnableInClassList("dressup-tab--worn", look.ContainsKey(c.key));
                var key = c.key;
                tab.clicked += () =>
                {
                    if (category == key) return;
                    category = key;
                    Render();
                };
                tabs.Add(tab);
            }
        }

        void BuildGrid(DressUpIdol idol)
        {
            grid.Clear();
            var c = DressUpRules.Categories(idol).Find(x => x.key == category);
            var items = DressUpRules.Items(c);
            empty.style.display = items.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            foreach (var item in items) grid.Add(Tile(idol, c.key, item));
        }

        Button Tile(DressUpIdol idol, string categoryKey, DressUpItem item)
        {
            var state = DressUpRules.StateOf(item, State, look, categoryKey);
            var tile = new Button { name = "item-" + item.id.ToString(CultureInfo.InvariantCulture) };
            tile.AddToClassList("dressup-item");
            tile.AddToClassList("dressup-item--" + state.ToString().ToLowerInvariant());
            var name = DressUpRules.Text(item.name, Loc.Language);
            tile.tooltip = name;

            var pic = new VisualElement { pickingMode = PickingMode.Ignore };
            pic.AddToClassList("dressup-item__pic");
            if (App.DressUpImages != null)
            {
                var thumb = new ShangarPreview(App.DressUpImages, thumbnails: true, maxHeight: 0);
                thumb.AddToClassList("dressup-item__thumb");
                pic.Add(thumb);
                thumb.Show(idol, new Dictionary<string, long> { [categoryKey] = item.id });   // on the faint base: where it sits
            }
            var check = new ArtElement("check", 0);
            check.AddToClassList("dressup-item__check");
            pic.Add(check);
            if (state == DressUpItemState.Locked)
            {
                var lockIcon = new ArtElement("lock", 0);
                lockIcon.AddToClassList("dressup-item__lock");
                pic.Add(lockIcon);
            }
            tile.Add(pic);

            var label = new Label(name) { pickingMode = PickingMode.Ignore };   // server text
            label.AddToClassList("dressup-item__name");
            tile.Add(label);

            var tag = new VisualElement { pickingMode = PickingMode.Ignore };
            tag.AddToClassList("chip");
            tag.AddToClassList("dressup-item__tag");
            var tagText = new Label { pickingMode = PickingMode.Ignore };
            tagText.AddToClassList("chip__text");
            if (state == DressUpItemState.Locked)
            {
                tag.AddToClassList("chip--sparks");
                var spark = new ArtElement("spark", 0);
                spark.AddToClassList("chip__icon");
                tag.Add(spark);
                tagText.text = SparksText.Number(item.price);   // a number, no translation
            }
            else SetText(tagText, DressUpRules.IsFree(item) ? "dressup.free" : "dressup.owned");
            tag.Add(tagText);
            tile.Add(tag);

            tile.clicked += () => Tap(categoryKey, item);
            return tile;
        }

        void Wear(string categoryKey, long itemId, bool toggle)
        {
            look = toggle ? DressUpRules.Toggle(look, categoryKey, itemId) : new Dictionary<string, long>(look) { [categoryKey] = itemId };
            App.DressUp?.KeepLook(profileId, idolKey, look);
            Render();
        }

        async void Tap(string categoryKey, DressUpItem item)
        {
            if (busy || App.DressUp == null) return;
            if (DressUpRules.Owns(State, item))
            {
                Wear(categoryKey, item.id, toggle: true);
                return;
            }
            if (Offline)
            {
                App.Shell.Toast(Loc.Get("dressup.connect"));
                return;
            }
            var name = DressUpRules.Text(item.name, Loc.Language);
            if (DressUpRules.NotEnough(Balance, item))
            {
                NotEnough(name, item);
                return;
            }
            bool yes = await App.Shell.Confirm(Loc.Get("dressup.buy_title"), Loc.Get("dressup.buy_message", name, SparksText.Number(item.price)),
                Loc.Get("dressup.buy_ok"), Loc.Get("common.cancel"));
            if (!yes || IsDestroyed || busy) return;
            busy = true;
            Render();
            var loading = App.Shell.Loading();
            try
            {
                await App.DressUp.Buy(profileId, item);   // a retry after a network error sends the same transactionId
                if (IsDestroyed) return;
                App.PlaySound(SoundEffect.Reward);
                App.Shell.Toast(Loc.Get("dressup.bought", name));
                Wear(categoryKey, item.id, toggle: false);
                if (preview != null) Motion.Celebrate(preview);
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"DressUp: purchase refused ({e.Status} {e.Code})");
                if (IsDestroyed) return;
                switch (e.Code)
                {
                    case "INSUFFICIENT_SPARKS":
                        _ = App.RefreshSparks();
                        NotEnough(name, item);
                        break;
                    case "ALREADY_OWNED":   // bought on another device, or the first try went through
                        App.Shell.Toast(Loc.Get("dressup.already_owned"));
                        await App.DressUp.RefreshState(profileId);
                        if (!IsDestroyed && DressUpRules.Owns(State, item)) Wear(categoryKey, item.id, toggle: false);
                        break;
                    case "PROFILE_NOT_ACTIVE":
                        _ = App.RefreshProfiles();   // who is playing changed elsewhere
                        App.Shell.Toast(Loc.Get("home.not_active"));
                        break;
                    default:
                        App.Shell.Toast(Loc.Get(DressUpRules.ErrorKey(e)));
                        break;
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                App.Shell.Toast(Loc.Get("common.error"));
            }
            finally
            {
                loading.Dispose();
                busy = false;
                _ = App.RefreshSparks();
                if (!IsDestroyed) Render();
            }
        }

        /// <summary>The balance and how to earn Sparks; "Earn Sparks" opens the Daily Spin.</summary>
        async void NotEnough(string name, DressUpItem item)
        {
            var have = Balance;
            bool earn = await App.Shell.Confirm(Loc.Get("dressup.not_enough_title"),
                Loc.Get("dressup.not_enough", name, SparksText.Number(item.price), have.HasValue ? SparksText.Number(have.Value) : "–"),
                Loc.Get("dressup.earn"), Loc.Get("dressup.close"));
            if (earn && !IsDestroyed) App.Screens.Push(new DailySpinScreen(profileId));
        }

        async void Save()
        {
            var idol = Idol;
            if (App.DressUp == null || !DressUpRules.CanSave(idol, look, Offline, busy))
            {
                if (Offline) App.Shell.Toast(Loc.Get("dressup.connect"));
                return;
            }
            busy = true;
            saveButton.SetEnabled(false);
            var spinner = BusyButton.Show(saveButton);
            try
            {
                await App.DressUp.Save(profileId, idol.key, DressUpRules.SaveItems(idol, look));
                if (IsDestroyed) return;
                App.PlaySound(SoundEffect.Reward);
                App.Shell.Toast(Loc.Get("dressup.saved"));
                if (preview != null) Motion.Celebrate(preview);
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"DressUp: save refused ({e.Status} {e.Code})");
                if (e.Code == "PROFILE_NOT_ACTIVE") _ = App.RefreshProfiles();
                if (!IsDestroyed) App.Shell.Toast(Loc.Get(DressUpRules.ErrorKey(e), DressUpRules.MaxShangars(State)));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                App.Shell.Toast(Loc.Get("common.error"));
            }
            finally
            {
                spinner.Dispose();
                busy = false;
                if (!IsDestroyed) Render();
            }
        }

        /// <summary>Online: the owned items' big pictures of this idol are fetched now, so they work offline later.</summary>
        async void PrefetchOwned()
        {
            var idol = Idol;
            var images = App.DressUpImages;
            if (idol == null || images == null || Offline) return;
            foreach (var c in DressUpRules.Categories(idol))
            foreach (var item in DressUpRules.Items(c))
            {
                if (IsDestroyed) return;
                if (!DressUpRules.Owns(State, item) || item.image == null) continue;
                var layer = DressUpRules.Layers(idol, new Dictionary<string, long> { [c.key] = item.id });
                if (layer.Count == 0) continue;
                var last = layer[layer.Count - 1];
                if (!await images.Ensure(last.Url, DressUpRules.FileName(last, idol.key), last.Size)) return;   // offline: stop
            }
            var b = DressUpRules.Layers(idol, null);
            if (b.Count > 0) await images.Ensure(b[0].Url, DressUpRules.FileName(b[0], idol.key));
        }
    }
}
