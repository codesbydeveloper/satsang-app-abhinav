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
    /// Previous Shangars (chunk 2.5B; redesign 5 Dec 2026 after the contract mockup docs/dressup-mockup-thakorji-gallery.png):
    /// the playing profile's saved looks, newest first, as rows on one cream panel. Each row: the look drawn from its
    /// layers (thumbnails) in a round frame, the name given at Save (the server's; the device copy only as a fallback; else "{Idol} Shangar"), the
    /// date and time, a green Download (the look rendered at the full canvas size as PNG and saved to the phone's
    /// gallery; works offline when the pictures are on the device) and a red Delete (confirm; online only). Footer:
    /// "Every Shangar is a memory of your love." with a lotus.
    /// Phone screenshots (5 Dec 2026): the back arrow and the title share one row, the title on one line (font shrunk to
    /// fit, line height 1.1); in each row the name takes at most two tight lines and the date + time one line
    /// ("2 Dec 2026, 17:22"); the buttons keep their size (<see cref="TightLines"/>).
    /// </summary>
    public sealed class ShangarGalleryScreen : AppScreen
    {
        readonly long profileId;
        VisualElement list, topBar;
        TightLines title;
        Label count, empty, offline;
        bool working;

        public ShangarGalleryScreen(long profileId) { this.profileId = profileId; }

        protected override string UxmlPath => "Screens/ShangarGallery";

        protected override ScreenLook Look => ScreenLook.Default;

        /// <summary>The mockup's warm cream page (redesign, 5 Dec 2026), not the festive night sky.</summary>
        public override bool FestiveBackground => false;

        protected override VisualElement BackArrowHost => topBar;

        bool Offline => App.DressUp == null || App.DressUp.IsOffline(profileId);

        protected override void OnCreate()
        {
            Root.AddToClassList("dressup-screen");
            topBar = Q<VisualElement>("top-bar");
            list = Q<VisualElement>("list");
            count = Q<Label>("count");
            empty = Q<Label>("empty");
            offline = Q<Label>("offline");
            title = new TightLines("gallery__title", "gallery__title-line", 1, DressUpDesign.TitleLineHeight, DressUpDesign.GalleryTitleMinScale);
            Q<VisualElement>("title-slot").Add(title);
            Q<VisualElement>("footer-lotus").Add(new DressUpOrnament());
            Q<VisualElement>("footer-ornament").Add(new DressUpOrnament());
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
            title.Text = Loc.Get("dressup.gallery_title");
            SetText(count, "dressup.gallery_count", SparksText.Number(shangars.Count), SparksText.Number(DressUpRules.MaxShangars(state)));
            empty.style.display = shangars.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            offline.style.display = Offline ? DisplayStyle.Flex : DisplayStyle.None;
            list.Clear();
            list.style.display = shangars.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            var catalog = App.DressUp?.Catalog;
            for (int i = 0; i < shangars.Count; i++)
            {
                var s = shangars[i];
                var row = Row(s, DressUpRules.Idol(catalog, s.idol));
                if (i == shangars.Count - 1) row.AddToClassList("shangar-row--last");
                list.Add(row);
            }
            Decorations.Apply(list);   // art slots and text fitting for the new rows
        }

        VisualElement Row(Shangar s, DressUpIdol idol)
        {
            var row = new VisualElement { name = "shangar-" + s.id.ToString(CultureInfo.InvariantCulture) };
            row.AddToClassList("shangar-row");

            var pic = new VisualElement();
            pic.AddToClassList("shangar-row__pic");
            if (idol != null && App.DressUpImages != null)
            {
                var preview = new ShangarPreview(App.DressUpImages, thumbnails: true, maxHeight: 0);
                pic.Add(preview);
                preview.Show(idol, s.items);
            }
            row.Add(pic);

            var text = new VisualElement();
            text.AddToClassList("shangar-row__text");
            // The name: at most two tight lines, then "…".
            var name = new TightLines("shangar-row__title", "shangar-row__title-line", DressUpDesign.RowNameLines, DressUpDesign.RowNameLineHeight);
            var given = ShangarNames.Shown(s, App.DressUp?.ShangarName(profileId, s.id));   // the server's name, else the device copy
            if (given != null) name.Text = given;   // the user's own words, no translation
            else if (idol != null) name.Text = Loc.Get("dressup.idol_title", DressUpRules.Text(idol.name, Loc.Language));
            else name.Text = Loc.Get("dressup.title");
            text.Add(name);
            // "2 Dec 2026, 17:22" (local time) on one line, shrunk a little if needed.
            var date = new TightLines("shangar-row__date", "shangar-row__date-line", 1, DressUpDesign.RowNameLineHeight, DressUpDesign.RowDateMinScale)
                { Text = SparksText.ShortDate(s.createdAt) };
            text.Add(date);
            row.Add(text);

            var download = IconButton("download", DressUpGlyph.Kind.Download, "dressup.download");
            download.SetEnabled(idol != null);
            download.clicked += () => Download(s, idol, download);
            row.Add(download);

            var delete = IconButton("delete", DressUpGlyph.Kind.Trash, "dressup.delete");
            delete.AddToClassList("shangar-row__button--delete");
            delete.clicked += () => Delete(s);
            row.Add(delete);
            return row;
        }

        /// <summary>An outlined square icon button; its text is only the accessible name (the tooltip).</summary>
        static Button IconButton(string name, DressUpGlyph.Kind kind, string labelKey)
        {
            var button = new Button { name = name, tooltip = Loc.Get(labelKey) };
            button.AddToClassList("shangar-row__button");
            var icon = new DressUpGlyph(kind);
            icon.AddToClassList("shangar-row__icon");
            button.Add(icon);
            return button;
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
