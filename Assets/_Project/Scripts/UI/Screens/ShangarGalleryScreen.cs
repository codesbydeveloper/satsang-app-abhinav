using System;
using System.Globalization;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Previous Shangars (chunk 2.5B): the playing profile's saved looks, newest first. Each card: the look drawn from its
    /// layers (thumbnails), the idol, the save date, Download (the look rendered at the full canvas size as PNG and saved
    /// to the phone's gallery; works offline when the pictures are on the device) and Delete (confirm; online only).
    /// </summary>
    public sealed class ShangarGalleryScreen : AppScreen
    {
        readonly long profileId;
        VisualElement list;
        Label count, empty, offline;
        bool working;

        public ShangarGalleryScreen(long profileId) { this.profileId = profileId; }

        protected override string UxmlPath => "Screens/ShangarGallery";

        protected override ScreenLook Look => ScreenLook.Navy;

        public override bool FestiveBackground => true;

        bool Offline => App.DressUp == null || App.DressUp.IsOffline(profileId);

        protected override void OnCreate()
        {
            list = Q<VisualElement>("list");
            count = Q<Label>("count");
            empty = Q<Label>("empty");
            offline = Q<Label>("offline");
            if (App.DressUp != null)
            {
                App.DressUp.StateChanged += OnStateChanged;
                App.DressUp.CatalogChanged += Render;
            }
            Loc.LanguageChanged += Render;
        }

        protected override void OnDestroy()
        {
            if (App.DressUp != null)
            {
                App.DressUp.StateChanged -= OnStateChanged;
                App.DressUp.CatalogChanged -= Render;
            }
            Loc.LanguageChanged -= Render;
        }

        protected override void OnShow()
        {
            Render();
            if (App.DressUp != null) _ = App.DressUp.RefreshState(profileId);
        }

        void OnStateChanged(long id)
        {
            if (id == profileId && !IsDestroyed) Render();
        }

        void Render()
        {
            if (IsDestroyed) return;
            var state = App.DressUp?.CachedState(profileId);
            var shangars = DressUpRules.Gallery(state);
            SetText(count, "dressup.gallery_count", SparksText.Number(shangars.Count), SparksText.Number(DressUpRules.MaxShangars(state)));
            empty.style.display = shangars.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            offline.style.display = Offline ? DisplayStyle.Flex : DisplayStyle.None;
            list.Clear();
            var catalog = App.DressUp?.Catalog;
            foreach (var s in shangars) list.Add(Card(s, DressUpRules.Idol(catalog, s.idol)));
        }

        VisualElement Card(Shangar s, DressUpIdol idol)
        {
            var card = new VisualElement { name = "shangar-" + s.id.ToString(CultureInfo.InvariantCulture) };
            card.AddToClassList("card");
            card.AddToClassList("shangar-card");

            var pic = new VisualElement();
            pic.AddToClassList("shangar-card__pic");
            if (idol != null && App.DressUpImages != null)
            {
                var preview = new ShangarPreview(App.DressUpImages, thumbnails: true, maxHeight: 0);
                pic.Add(preview);
                preview.Show(idol, s.items);
            }
            card.Add(pic);

            var text = new VisualElement();
            text.AddToClassList("shangar-card__text");
            var title = new Label();
            title.AddToClassList("shangar-card__title");
            if (idol != null) SetText(title, "dressup.idol_title", DressUpRules.Text(idol.name, Loc.Language));
            else SetText(title, "dressup.title");
            text.Add(title);
            var date = new Label();
            date.AddToClassList("shangar-card__date");
            SetText(date, "dressup.saved_on", SparksText.Date(s.createdAt));
            text.Add(date);

            var download = new Button { name = "download" };
            download.AddToClassList("btn");
            download.AddToClassList("shangar-card__download");
            SetText(download, "dressup.download");
            download.SetEnabled(idol != null);
            download.clicked += () => Download(s, idol, download);
            text.Add(download);

            var delete = new Button { name = "delete" };
            delete.AddToClassList("btn");
            delete.AddToClassList("btn--text");
            delete.AddToClassList("btn--danger-text");
            SetText(delete, "dressup.delete");
            delete.clicked += () => Delete(s);
            text.Add(delete);

            card.Add(text);
            Decorations.Apply(card);
            return card;
        }

        async void Download(Shangar s, DressUpIdol idol, Button button)
        {
            if (working || idol == null || App.DressUpImages == null) return;
            working = true;
            var spinner = BusyButton.Show(button);
            try
            {
                var result = await ShangarRenderer.Render(App.DressUpImages, idol, s.items);   // full canvas size
                if (IsDestroyed) return;
                if (result.MissingLayer) { App.Shell.Toast(Loc.Get("dressup.download_offline")); return; }
                // Android 10+ / iOS: the gallery; Android 8–9 (or a failed gallery save): the share sheet, no permission.
                var saved = PhotoGallery.Save(result.Png, DressUpRules.ExportFileName(s.id), Loc.Get("dressup.share_title"));
                var message = GalleryRules.MessageKey(saved);
                if (message != null) App.Shell.Toast(Loc.Get(message));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (!IsDestroyed) App.Shell.Toast(Loc.Get("dressup.download_failed"));
            }
            finally
            {
                spinner.Dispose();
                working = false;
            }
        }

        async void Delete(Shangar s)
        {
            if (working || App.DressUp == null) return;
            if (Offline)
            {
                App.Shell.Toast(Loc.Get("dressup.connect"));
                return;
            }
            bool yes = await App.Shell.Confirm(Loc.Get("dressup.delete_title"), Loc.Get("dressup.delete_message"),
                Loc.Get("dressup.delete"), Loc.Get("common.cancel"));
            if (!yes || IsDestroyed) return;
            working = true;
            var loading = App.Shell.Loading();
            try
            {
                await App.DressUp.Delete(profileId, s.id);
                if (!IsDestroyed) App.Shell.Toast(Loc.Get("dressup.deleted"));
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"DressUp: delete refused ({e.Status} {e.Code})");
                if (e.Code == "PROFILE_NOT_ACTIVE") _ = App.RefreshProfiles();
                if (!IsDestroyed) App.Shell.Toast(Loc.Get(DressUpRules.ErrorKey(e)));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                App.Shell.Toast(Loc.Get("common.error"));
            }
            finally
            {
                loading.Dispose();
                working = false;
                if (!IsDestroyed) Render();
            }
        }
    }
}
