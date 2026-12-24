using System;
using System.Collections.Generic;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// The Learn tab (bottom bar on Home and Explore Home) on the client's purple background (21 Dec 2026). Part 1
    /// (23 Dec 2026): "Sanatan PDFs" from GET /learn/sanatan-pdfs (public, Explore mode too): one card per PDF with its
    /// cover (or the default cover), title, short description and page count; loading, empty and error + Try again. Titles
    /// and descriptions follow the content language (Gujarati when written, else English); the rest the app language. A
    /// tap opens <see cref="PdfReaderScreen"/> in an Android player, else the PDF's URL (<see cref="OpenOutside"/>).
    /// Polish (24 Dec 2026): each card shows its reading state (<see cref="ReadingProgress"/>: page count / Continue +
    /// bar / Finished); the last list loaded is saved on the device, so offline it still shows (with the Offline note)
    /// and the cached PDFs open; a PDF that is not cached says it needs the internet the first time.
    /// Sabhas come later below (the empty "sabhas-slot"). No Sparks for reading (waiting for the client).
    /// </summary>
    public sealed class LearnScreen : AppScreen
    {
        public const string CardClass = "learn-pdf";
        public const string CardTitleClass = "learn-pdf__title";
        public const string CardDescriptionClass = "learn-pdf__description";
        public const string CardPagesClass = "learn-pdf__pages";
        public const string CoverClass = "learn-cover";
        public const string DefaultCoverClass = "learn-cover--default";
        public const string PictureCoverClass = "learn-cover--picture";
        public const string CardProgressClass = "learn-pdf__progress";
        public const string CardProgressTextClass = "learn-pdf__progress-text";
        public const string CardFinishedClass = "learn-pdf__progress--finished";
        public const string CardBarClass = "learn-pdf__bar";
        public const string CardBarFillClass = "learn-pdf__bar-fill";
        public const string CardTickClass = "learn-pdf__tick";

        /// <summary>The phone has a connection (tests replace it). A cached PDF opens without one.</summary>
        public static Func<bool> Online = () => Application.internetReachability != NetworkReachability.NotReachable;

        VisualElement loading, error, empty, list, offlineNote;
        List<SanatanPdf> pdfs;   // null until a list arrived
        bool busy, failed;
        int request;             // only the newest request's answer counts

        protected override string UxmlPath => "Screens/Learn";

        protected override ScreenLook Look => ScreenLook.Navy;

        public override string TabPage => TabBackground.Learn;

        protected override void OnCreate()
        {
            loading = Q<VisualElement>("loading");
            error = Q<VisualElement>("error");
            empty = Q<VisualElement>("empty");
            list = Q<VisualElement>("pdf-list");
            offlineNote = Q<VisualElement>("offline-note");
            OnClick("retry-button", Load);
            pdfs = App?.Learn?.LastOrSaved;   // the list saved on the device shows at once (offline too)
            Rebuild();
        }

        protected override void OnShow() => Load();

        protected override void RefreshLanguage() => Rebuild();

        /// <summary>Explore (no account): the Explore profile's language; else the playing profile's content language.</summary>
        string ContentLanguage =>
            App.Settings.ActiveProfile == null && App.Explore?.Current != null
                ? App.Explore.Current.language ?? Loc.Language
                : App.Settings.ContentLanguage;

        async void Load()
        {
            if (App?.Learn == null) { Rebuild(); return; }
            int mine = ++request;
            busy = true;
            failed = false;
            Rebuild();
            try
            {
                var answer = await App.Learn.Load();
                if (IsDestroyed || mine != request) return;
                pdfs = answer;
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"Learn: list failed ({e.Status} {e.Code})");
                if (!IsDestroyed && mine == request) Failed();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (!IsDestroyed && mine == request) Failed();
            }
            finally
            {
                if (!IsDestroyed && mine == request)
                {
                    busy = false;
                    Rebuild();
                }
            }
        }

        /// <summary>The list could not load: the last one loaded (this session, else saved on the device) stays, with the Offline note.</summary>
        void Failed()
        {
            failed = true;
            pdfs = pdfs ?? App.Learn.Saved();
        }

        void Rebuild()
        {
            if (IsDestroyed || list == null) return;
            var state = LearnRules.State(busy || App?.Learn == null, failed, pdfs);
            Show(loading, state == LearnListState.Loading);
            Show(error, state == LearnListState.Error);
            Show(empty, state == LearnListState.Empty);
            Show(offlineNote, !busy && LearnRules.ShowsOfflineNote(failed, pdfs));
            list.Clear();
            if (state != LearnListState.Ready) return;
            var language = ContentLanguage;
            var positions = App?.Learn?.Positions;
            foreach (var pdf in pdfs)
            {
                var item = pdf;
                var file = LearnRules.FileFor(item, language);
                var card = Card(item, language, positions?.ProgressOf(file, file?.pageCount ?? 0) ?? ReadingProgress.None);
                card.clicked += () => Open(item);
                list.Add(card);
                ShowCover(card.Q(className: CoverClass), item);
            }
        }

        /// <summary>
        /// One PDF's card (no tap action, no picture yet): the default cover, the title in <paramref name="language"/>
        /// (wraps: long Gujarati titles), the description when there is one, and "N pages" when the server knows it.
        /// </summary>
        public static Button Card(SanatanPdf pdf, string language) => Card(pdf, language, ReadingProgress.None);

        /// <summary>
        /// The card with its reading state (24 Dec 2026): not opened = "N pages"; opened = "Continue: page X of Y" and a
        /// thin bar (<see cref="CardBarFillClass"/>, width in %); last page reached = "Finished" with a drawn tick (the
        /// fonts have no ✓ glyph).
        /// </summary>
        public static Button Card(SanatanPdf pdf, string language, ReadingProgress progress)
        {
            var card = new Button { name = "pdf-" + pdf.id };
            card.AddToClassList(CardClass);
            var cover = new VisualElement { pickingMode = PickingMode.Ignore };
            cover.AddToClassList(CoverClass);
            cover.AddToClassList(DefaultCoverClass);
            var logo = new ArtElement("logo", 0) { pickingMode = PickingMode.Ignore };
            logo.AddToClassList("learn-cover__logo");
            cover.Add(logo);
            cover.Add(Text(Loc.Get("learn.pdf_label"), "learn-cover__label"));
            card.Add(cover);

            var text = new VisualElement { pickingMode = PickingMode.Ignore };
            text.AddToClassList("learn-pdf__text");
            var title = LearnRules.Title(pdf, language);
            text.Add(Text(title, CardTitleClass));
            var description = LearnRules.Description(pdf, language);
            if (description != null) text.Add(Text(description, CardDescriptionClass));
            int pageCount = LearnRules.PageCount(pdf, language);   // of the file that opens (Gujarati or English)
            var pagesKey = LearnRules.PagesKey(pageCount);
            var reading = LearnRules.ProgressText(progress);
            if (reading == null)
            {
                if (pagesKey != null) text.Add(Text(Loc.Get(pagesKey, pageCount), CardPagesClass));
            }
            else text.Add(ProgressLine(progress, reading));
            card.Add(text);
            card.tooltip = title;
            return card;
        }

        static VisualElement ProgressLine(ReadingProgress progress, string reading)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.AddToClassList(CardProgressClass);
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("learn-pdf__progress-row");
            row.Add(Text(reading, CardProgressTextClass));
            if (progress.State == ReadingState.Finished)
            {
                box.AddToClassList(CardFinishedClass);
                var tick = new ArtElement("check", 0) { pickingMode = PickingMode.Ignore };
                tick.AddToClassList(CardTickClass);
                row.Add(tick);
            }
            box.Add(row);
            if (progress.ShowsBar)
            {
                var bar = new VisualElement { pickingMode = PickingMode.Ignore };
                bar.AddToClassList(CardBarClass);
                var fill = new VisualElement { pickingMode = PickingMode.Ignore };
                fill.AddToClassList(CardBarFillClass);
                fill.style.width = Length.Percent(LearnRules.BarPercent(progress));
                bar.Add(fill);
                box.Add(bar);
            }
            return box;
        }

        static Label Text(string value, string className)
        {
            var label = new Label(value) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(className);
            label.AddToClassList("text-fit--off");   // wraps at spaces instead of shrinking
            return label;
        }

        /// <summary>The cover picture (downloaded once, kept by id + version); the default cover stays when there is none or offline.</summary>
        async void ShowCover(VisualElement cover, SanatanPdf pdf)
        {
            var name = LearnRules.CoverFileName(pdf);
            if (cover == null || name == null || App?.LearnCovers == null) return;
            Texture2D picture;
            try { picture = await App.LearnCovers.Get(pdf.cover.url, name, LearnConfig.CoverMaxPixels); }
            catch (Exception e)
            {
                Debug.LogWarning("Learn: cover failed (" + e.GetType().Name + ")");
                return;
            }
            if (IsDestroyed || picture == null || cover.panel == null) return;
            cover.style.backgroundImage = new StyleBackground(picture);
            cover.RemoveFromClassList(DefaultCoverClass);
            cover.AddToClassList(PictureCoverClass);
        }

        void Open(SanatanPdf pdf)
        {
            if (App.Screens.Current != this) return;   // a double tap opens one reader
            var language = ContentLanguage;
            var file = LearnRules.FileFor(pdf, language);   // Gujarati file when there is one, else English
            if (file == null) return;
            var problem = OpenProblem(App.Learn.Pdfs, file, LearnRules.OpenModeHere, Online());
            if (problem != null)
            {
                App.Shell.Toast(Loc.Get(problem));   // not on the device yet: it needs the internet the first time
                return;
            }
            if (OpenOutside(file, LearnRules.OpenModeHere)) return;
            App.Screens.Push(new PdfReaderScreen(file, LearnRules.Title(pdf, language)));
        }

        /// <summary>
        /// Why this file cannot open now (a text key), or null: a PDF cached on the device opens in our reader without
        /// the internet; one that is not cached (or the system viewer) needs it.
        /// </summary>
        public static string OpenProblem(PdfLibrary library, PdfFile file, PdfOpenMode mode, bool online) =>
            LearnRules.OpenProblem(mode, library != null && library.IsCached(file), online);

        /// <summary>Opens a URL outside the app (tests replace it).</summary>
        public static Action<string> UrlOpener = Application.OpenURL;

        /// <summary>
        /// The Editor and platforms without our reader (<see cref="PdfOpenMode.External"/>): the PDF's URL opens in the
        /// system's browser / viewer, so the list can be tested there. True when it did; false = show our reader.
        /// </summary>
        public static bool OpenOutside(PdfFile pdf, PdfOpenMode mode)
        {
            if (mode != PdfOpenMode.External || pdf == null || string.IsNullOrWhiteSpace(pdf.url)) return false;
            UrlOpener?.Invoke(pdf.url);
            return true;
        }

        static void Show(VisualElement e, bool show)
        {
            if (e != null) e.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
