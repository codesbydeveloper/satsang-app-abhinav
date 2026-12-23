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

        VisualElement loading, error, empty, list;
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
            OnClick("retry-button", Load);
            pdfs = App?.Learn?.Last;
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
                if (!IsDestroyed && mine == request) failed = true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (!IsDestroyed && mine == request) failed = true;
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

        void Rebuild()
        {
            if (IsDestroyed || list == null) return;
            var state = LearnRules.State(busy || App?.Learn == null, failed, pdfs);
            Show(loading, state == LearnListState.Loading);
            Show(error, state == LearnListState.Error);
            Show(empty, state == LearnListState.Empty);
            list.Clear();
            if (state != LearnListState.Ready) return;
            var language = ContentLanguage;
            foreach (var pdf in pdfs)
            {
                var item = pdf;
                var card = Card(item, language);
                card.clicked += () => Open(item);
                list.Add(card);
                ShowCover(card.Q(className: CoverClass), item);
            }
        }

        /// <summary>
        /// One PDF's card (no tap action, no picture yet): the default cover, the title in <paramref name="language"/>
        /// (wraps: long Gujarati titles), the description when there is one, and "N pages" when the server knows it.
        /// </summary>
        public static Button Card(SanatanPdf pdf, string language)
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
            if (pagesKey != null) text.Add(Text(Loc.Get(pagesKey, pageCount), CardPagesClass));
            card.Add(text);
            card.tooltip = title;
            return card;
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
            if (OpenOutside(file, LearnRules.OpenModeHere)) return;
            App.Screens.Push(new PdfReaderScreen(file, LearnRules.Title(pdf, language)));
        }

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
