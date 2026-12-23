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
    /// Previous Shangars (chunk 2.5B; redesign 5 Dec 2026 after the contract mockup docs/dressup-mockup-thakorji-gallery.png):
    /// the playing profile's saved looks, newest first, as rows on one cream panel. Each row: the look drawn from its
    /// layers (thumbnails) in a round frame, the name given at Save (the server's; the device copy only as a fallback; else "{Idol} Shangar"), the
    /// date and time, a green Download (the look rendered at the full canvas size as PNG and saved to the phone's
    /// gallery; works offline when the pictures are on the device) and a red Delete (confirm; online only). Footer:
    /// "Every Shangar is a memory of your love." with a lotus.
    /// Phone screenshots (5 Dec 2026): the back arrow and the title share one row, the title on one line (font shrunk to
    /// fit, line height 1.1); in each row the name takes at most two tight lines and the date + time one line
    /// ("2 Dec 2026, 17:22"); the buttons keep their size (<see cref="TightLines"/>).
    /// Thakorji Shangar looks (part 3, 24 Dec 2026; GET …/thakorji-shangar/looks): listed with the other saved Shangars
    /// (newest first, one limit), the small picture drawn by the client's compositor from the look's keys (inactive items
    /// too); a tap on the picture or the name wears the look again on the Thakorji screen; Download renders it at the
    /// full stage size; Delete asks first (DELETE …/looks/{id}).
    /// </summary>
    public sealed class ShangarGalleryScreen : AppScreen
    {
        readonly long profileId;
        VisualElement list, topBar;
        TightLines title;
        Label count, empty, offline;
        bool working;
        ThakorjiShangarAtlas atlas;   // the client's compositor for the Thakorji looks' pictures (only when its atlases exist)
        readonly List<Texture2D> lookPictures = new List<Texture2D>();

        /// <summary>The small Thakorji look picture (pixels; the round frame shows it whole, DressUp.uss 64 dp).</summary>
        public const int LookPictureWidth = 99, LookPictureHeight = 176;

        /// <summary>A Thakorji look's row name: "look-{id}" (a server Shangar's is "shangar-{id}").</summary>
        public static string LookRowName(long lookId) => "look-" + lookId.ToString(CultureInfo.InvariantCulture);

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
            if (App.ThakorjiShangar != null) App.ThakorjiShangar.Changed += OnStateChanged;
            Loc.LanguageChanged += Render;
        }

        protected override void OnDestroy()
        {
            if (App.DressUp != null)
            {
                App.DressUp.StateChanged -= OnStateChanged;
                App.DressUp.CatalogChanged -= Render;
            }
            if (App.ThakorjiShangar != null) App.ThakorjiShangar.Changed -= OnStateChanged;
            Loc.LanguageChanged -= Render;
            ReleasePictures();
            atlas?.Dispose();
            atlas = null;
        }

        protected override void OnShow()
        {
            Render();
            if (App.DressUp != null) _ = App.DressUp.RefreshState(profileId);
            LoadLooks();
        }

        async void LoadLooks()
        {
            if (App.ThakorjiShangar == null) return;
            try { await App.ThakorjiShangar.LoadLooks(profileId); }   // Changed → Render
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"DressUp: Shangar looks failed ({e.Status} {e.Code})");
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        void ReleasePictures()
        {
            foreach (var t in lookPictures) UnityObjects.Release(t);
            lookPictures.Clear();
        }

        void OnStateChanged(long id)
        {
            if (id == profileId && !IsDestroyed) Render();
        }

        void Render()
        {
            if (IsDestroyed) return;
            var state = App.DressUp?.CachedState(profileId);
            // Server Shangars (Krishna, server items) and Thakorji looks: one list, newest first, one limit (50).
            var entries = SavedShangarEntry.Merge(DressUpRules.Gallery(state), App.ThakorjiShangar?.Looks(profileId));
            title.Text = Loc.Get("dressup.gallery_title");
            SetText(count, "dressup.gallery_count", SparksText.Number(entries.Count), SparksText.Number(DressUpRules.MaxShangars(state)));
            empty.style.display = entries.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            offline.style.display = Offline ? DisplayStyle.Flex : DisplayStyle.None;
            list.Clear();
            ReleasePictures();
            list.style.display = entries.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            var catalog = App.DressUp?.Catalog;
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                var row = e.Look != null ? LookRow(e.Look, DressUpRules.Idol(catalog, "thakorji")) : Row(e.Shangar, DressUpRules.Idol(catalog, e.Shangar.idol));
                if (i == entries.Count - 1) row.AddToClassList("shangar-row--last");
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

        /// <summary>
        /// A Thakorji look: its picture drawn by the client's compositor from the keys (no positions; inactive items drawn
        /// too), the name (or "Thakorji Shangar"), the date; picture / name → wear again; Download; Delete.
        /// </summary>
        VisualElement LookRow(ThakorjiLook look, DressUpIdol idol)
        {
            var row = new VisualElement { name = LookRowName(look.id) };
            row.AddToClassList("shangar-row");
            var outfit = ThakorjiShangarRules.OutfitOf(look.catalogKeys);

            var pic = new VisualElement { name = "wear", tooltip = Loc.Get("dressup.wear_again") };
            pic.AddToClassList("shangar-row__pic");
            var picture = LookPicture(outfit);
            if (picture != null)
            {
                var drawn = new VisualElement { pickingMode = PickingMode.Ignore };
                drawn.style.width = Length.Percent(100);
                drawn.style.height = Length.Percent(100);
                drawn.style.backgroundImage = new StyleBackground(picture);
                drawn.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                pic.Add(drawn);
            }
            pic.AddManipulator(new Clickable(() => WearAgain(look)));
            row.Add(pic);

            var text = new VisualElement();
            text.AddToClassList("shangar-row__text");
            var name = new TightLines("shangar-row__title", "shangar-row__title-line", DressUpDesign.RowNameLines, DressUpDesign.RowNameLineHeight);
            var given = ShangarNames.Clean(look.name);
            if (given != null) name.Text = given;   // the user's own words, no translation
            else if (idol != null) name.Text = Loc.Get("dressup.idol_title", DressUpRules.Text(idol.name, Loc.Language));
            else name.Text = Loc.Get("dressup.thakorji_shangar");
            text.Add(name);
            text.Add(new TightLines("shangar-row__date", "shangar-row__date-line", 1, DressUpDesign.RowNameLineHeight, DressUpDesign.RowDateMinScale)
                { Text = SparksText.ShortDate(look.createdAt) });
            text.AddManipulator(new Clickable(() => WearAgain(look)));
            row.Add(text);

            var download = IconButton("download", DressUpGlyph.Kind.Download, "dressup.download");
            download.SetEnabled(ThakorjiShangarAtlas.IsAvailable);
            download.clicked += () => DownloadLook(look, download);
            row.Add(download);

            var delete = IconButton("delete", DressUpGlyph.Kind.Trash, "dressup.delete");
            delete.AddToClassList("shangar-row__button--delete");
            delete.clicked += () => DeleteLook(look);
            row.Add(delete);
            return row;
        }

        Texture2D LookPicture(ShangarOutfit outfit)
        {
            if (!ThakorjiShangarAtlas.IsAvailable) return null;
            try
            {
                atlas ??= new ThakorjiShangarAtlas();
                var tex = atlas.RenderPreview(outfit, null, LookPictureWidth, LookPictureHeight, includeScene: true);
                if (tex != null) lookPictures.Add(tex);
                return tex;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return null;
            }
        }

        /// <summary>
        /// Wear again: the keys go to the Thakorji screen (<see cref="ThakorjiShangarService.PendingWear"/>); back to it when
        /// it is the screen below, else it opens.
        /// </summary>
        void WearAgain(ThakorjiLook look)
        {
            if (working || App.ThakorjiShangar == null || look == null) return;
            App.ThakorjiShangar.PendingWear = (profileId, new List<string>(look.catalogKeys ?? new List<string>()));
            if (App.Screens.Previous is DressingScreen dressing && dressing.IsThakorjiOf(profileId)) App.Screens.Back();
            else App.Screens.Push(new DressingScreen(profileId, "thakorji"));
        }

        async void DownloadLook(ThakorjiLook look, Button button)
        {
            if (working || !ThakorjiShangarAtlas.IsAvailable) return;
            working = true;
            var spinner = BusyButton.Show(button);
            try
            {
                atlas ??= new ThakorjiShangarAtlas();
                var outfit = ThakorjiShangarRules.OutfitOf(look.catalogKeys);
                var png = await atlas.RenderExportPngAsync(outfit, includeScene: outfit.Scene >= 0);   // 990 × 1760
                if (IsDestroyed) return;
                var saved = PhotoGallery.Save(png, DressUpDesign.LookFileName("thakorji", DateTime.Now), Loc.Get("dressup.share_title"));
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

        async void DeleteLook(ThakorjiLook look)
        {
            if (working || App.ThakorjiShangar == null) return;
            bool yes = await App.Shell.Confirm(Loc.Get("dressup.delete_title"), Loc.Get("dressup.delete_message"),
                Loc.Get("dressup.delete"), Loc.Get("common.cancel"));
            if (!yes || IsDestroyed || working) return;
            working = true;
            var loading = App.Shell.Loading();
            try
            {
                await App.ThakorjiShangar.DeleteLook(profileId, look.id);   // 404 = already gone
                if (!IsDestroyed) App.Shell.Toast(Loc.Get("dressup.deleted"));
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"DressUp: Shangar look delete refused ({e.Status} {e.Code})");
                if (e.Code == "PROFILE_NOT_ACTIVE") _ = App.RefreshProfiles();
                if (!IsDestroyed) App.Shell.Toast(Loc.Get(ThakorjiShangarRules.ErrorKey(e)));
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
