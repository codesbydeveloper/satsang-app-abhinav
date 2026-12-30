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
    /// tap opens <see cref="PdfReaderScreen"/> on phones and tablets, in the Unity Editor the PDF's URL (<see cref="OpenOutside"/>).
    /// Polish (24 Dec 2026): each card shows its reading state (<see cref="ReadingProgress"/>: page count / Continue +
    /// bar / Finished); the last list loaded is saved on the device, so offline it still shows (with the Offline note)
    /// and the cached PDFs open; a PDF that is not cached says it needs the internet the first time.
    /// Sabhas (part 2, 24 Dec 2026; from the server since 26 Dec 2026, GET /learn/sabhas through <see cref="ISabhaSource"/>):
    /// the section below the PDFs, one card per Sabha in the server's order ("Sabha 3", title and short description in the
    /// content language, "N parts", a "Quiz" badge when it has a quiz, In progress / Finished on this device); loading,
    /// empty and error + Try again of its own; the last list is saved on the device and shown offline with its own
    /// Offline note. A tap opens <see cref="SabhaDetailScreen"/>.
    /// Part 3 (29 Dec 2026): the cards show the server's progress when it has one, else this device's
    /// (<see cref="LearnProgressService"/>; the last copy offline).
    /// Titles follow the content language: a change of it (Settings) redraws the page.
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
        public const string SabhaCardClass = "learn-sabha";
        public const string SabhaNumberClass = "learn-sabha__number";
        public const string SabhaQuizClass = "learn-sabha__quiz";
        public const string SabhaProgressClass = "learn-sabha__progress";
        public const string SabhaFinishedClass = "learn-sabha__progress--finished";
        public const string SabhaTitleClass = "learn-sabha__title";
        public const string SabhaDescriptionClass = "learn-sabha__description";
        public const string SabhaPartsClass = "learn-sabha__parts";

        /// <summary>The phone has a connection (tests replace it). A cached PDF opens without one.</summary>
        public static Func<bool> Online = () => Application.internetReachability != NetworkReachability.NotReachable;

        VisualElement loading, error, empty, list, offlineNote;
        List<SanatanPdf> pdfs;   // null until a list arrived
        bool busy, failed;
        int request;             // only the newest request's answer counts
        VisualElement sabhaLoading, sabhaError, sabhaEmpty, sabhaList, sabhaOfflineNote;
        List<Sabha> sabhas;      // null until a list arrived
        bool sabhaBusy, sabhaFailed;
        int sabhaRequest;
        long sabhaViewer;        // whose list `sabhas` is (SabhaService.Viewer)
        string drawnLanguage;    // "en" / "gu": the language the cards were drawn in (titles and the files a tap opens)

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
            sabhaLoading = Q<VisualElement>("sabhas-loading");
            sabhaError = Q<VisualElement>("sabhas-error");
            sabhaEmpty = Q<VisualElement>("sabhas-empty");
            sabhaList = Q<VisualElement>("sabha-list");
            sabhaOfflineNote = Q<VisualElement>("sabhas-offline-note");
            OnClick("sabhas-retry", LoadSabhas);
            pdfs = App?.Learn?.LastOrSaved;   // the list saved on the device shows at once (offline too)
            sabhas = App?.Sabhas?.LastOrSaved;
            sabhaViewer = App?.Sabhas?.Viewer ?? 0;
            if (App?.Settings != null) App.Settings.ContentLanguageChanged += RefreshLanguage;
            if (App != null) App.ProfilesRefreshed += CheckLanguage;   // GET /me can change the content language (no event)
            Rebuild();
            RebuildSabhas();
        }

        protected override void OnDestroy()
        {
            if (App?.Settings != null) App.Settings.ContentLanguageChanged -= RefreshLanguage;
            if (App != null) App.ProfilesRefreshed -= CheckLanguage;
        }

        /// <summary>Redraws both lists when the content language is no longer the one they were drawn in.</summary>
        void CheckLanguage()
        {
            if (IsDestroyed || !SabhaRules.NeedsRedraw(drawnLanguage, ContentLanguage)) return;
            RefreshLanguage();
        }

        protected override void OnShow()
        {
            Load();
            LoadSabhas();
            LoadProgress();
        }

        /// <summary>GET /me/learn-progress: the cards' Continue / Finished (never in Explore).</summary>
        async void LoadProgress()
        {
            if (App?.LearnProgress == null || !await App.LearnProgress.Load() || IsDestroyed) return;
            Rebuild();
            RebuildSabhas();
        }

        protected override void RefreshLanguage()
        {
            Rebuild();
            RebuildSabhas();
        }

        string ContentLanguage => ContentLanguageFor(App);

        /// <summary>Explore (no account): the Explore profile's language; else the playing profile's content language.</summary>
        public static string ContentLanguageFor(AppServices app) =>
            app.Settings.ActiveProfile == null && app.Explore?.Current != null
                ? app.Explore.Current.language ?? Loc.Language
                : app.Settings.ContentLanguage;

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
            var language = SabhaRules.DrawLanguage(ContentLanguage);
            drawnLanguage = language;
            var positions = App?.Learn?.Positions;
            foreach (var pdf in pdfs)
            {
                var item = pdf;
                var file = LearnRules.FileFor(item, language);
                var local = positions?.ProgressOf(file, file?.pageCount ?? 0) ?? ReadingProgress.None;
                var card = Card(item, language, App?.LearnProgress?.PdfState(file, local) ?? local);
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
            CheckLanguage();
            var language = SabhaRules.DrawLanguage(ContentLanguage);   // the language of the card's title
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
        /// The Unity Editor only, it has no page renderer (<see cref="PdfOpenMode.External"/>): the PDF's URL opens in the
        /// system's browser / viewer, so the list can be tested there. True when it did; false = show our reader.
        /// </summary>
        public static bool OpenOutside(PdfFile pdf, PdfOpenMode mode)
        {
            if (mode != PdfOpenMode.External || pdf == null || string.IsNullOrWhiteSpace(pdf.url)) return false;
            UrlOpener?.Invoke(pdf.url);
            return true;
        }

        // ---- Sabhas (part 2) ----

        async void LoadSabhas()
        {
            if (App?.Sabhas == null) { RebuildSabhas(); return; }
            int mine = ++sabhaRequest;
            if (sabhaViewer != App.Sabhas.Viewer)   // another profile plays now: never the last one's Sabhas
            {
                sabhaViewer = App.Sabhas.Viewer;
                sabhas = App.Sabhas.LastOrSaved;
            }
            sabhaBusy = true;
            sabhaFailed = false;
            RebuildSabhas();
            try
            {
                var answer = await App.Sabhas.Load();
                if (IsDestroyed || mine != sabhaRequest) return;
                sabhas = answer;
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"Learn: Sabhas failed ({e.Status} {e.Code})");
                if (!IsDestroyed && mine == sabhaRequest) SabhasFailed();
            }
            catch (Exception e)
            {
                Debug.LogWarning("Learn: Sabhas failed (" + e.GetType().Name + ")");
                if (!IsDestroyed && mine == sabhaRequest) SabhasFailed();
            }
            finally
            {
                if (!IsDestroyed && mine == sabhaRequest)
                {
                    sabhaBusy = false;
                    RebuildSabhas();
                }
            }
        }

        /// <summary>The list could not load: the last one (this session, else saved on the device) stays, with the Offline note.</summary>
        void SabhasFailed()
        {
            sabhaFailed = true;
            sabhas = sabhas ?? App.Sabhas.Saved();
        }

        void RebuildSabhas()
        {
            if (IsDestroyed || sabhaList == null) return;
            var state = SabhaRules.State(sabhaBusy || App?.Sabhas == null, sabhaFailed, sabhas);
            Show(sabhaLoading, state == LearnListState.Loading);
            Show(sabhaError, state == LearnListState.Error);
            Show(sabhaEmpty, state == LearnListState.Empty);
            Show(sabhaOfflineNote, !sabhaBusy && SabhaRules.ShowsOfflineNote(sabhaFailed, sabhas));
            sabhaList.Clear();
            if (state != LearnListState.Ready) return;
            var language = SabhaRules.DrawLanguage(ContentLanguage);
            drawnLanguage = language;
            long profileId = App.Settings.ActiveProfile?.id ?? 0;   // Explore: 0
            foreach (var sabha in sabhas)
            {
                var item = sabha;
                var local = App.Sabhas.Progress?.Get(profileId, item.id) ?? SabhaProgress.NotOpened;
                var card = SabhaCard(item, language, App.LearnProgress?.SabhaState(item.id, local) ?? local);
                card.clicked += () => OpenSabha(item);
                sabhaList.Add(card);
            }
        }

        /// <summary>
        /// One Sabha's card (no tap action): the "Sabha 3" pill, a "Quiz" badge when it has a quiz, the progress chip
        /// (In progress / Finished; nothing while not opened), the title and description in <paramref name="language"/>
        /// (both wrap) and "N parts".
        /// </summary>
        public static Button SabhaCard(Sabha sabha, string language, SabhaProgress progress)
        {
            var card = new Button { name = "sabha-" + sabha.id };
            card.AddToClassList(SabhaCardClass);
            var badges = new VisualElement { pickingMode = PickingMode.Ignore };
            badges.AddToClassList("learn-sabha__badges");
            var number = SabhaRules.NumberText(sabha);
            if (number != null) badges.Add(Text(number, SabhaNumberClass));
            if (SabhaRules.ShowsQuizBadge(sabha)) badges.Add(Text(Loc.Get("learn.sabha_quiz_badge"), SabhaQuizClass));
            var progressKey = SabhaRules.ProgressKey(progress);
            if (progressKey != null)
            {
                var chip = Text(Loc.Get(progressKey), SabhaProgressClass);
                chip.EnableInClassList(SabhaFinishedClass, progress == SabhaProgress.Finished);
                badges.Add(chip);
            }
            card.Add(badges);
            var title = SabhaRules.Title(sabha, language);
            card.Add(Text(title, SabhaTitleClass));
            var description = SabhaRules.Description(sabha, language);
            if (description != null) card.Add(Text(description, SabhaDescriptionClass));
            var parts = SabhaRules.PartsText(sabha, language);
            if (parts != null) card.Add(Text(parts, SabhaPartsClass));
            card.tooltip = title;
            return card;
        }

        void OpenSabha(Sabha sabha)
        {
            if (App.Screens.Current != this) return;   // a double tap opens one Sabha
            App.Screens.Push(new SabhaDetailScreen(sabha));
        }

        static void Show(VisualElement e, bool show)
        {
            if (e != null) e.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
