using System;
using System.Collections.Generic;
using System.Linq;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// The in-app PDF reader (Learn part 1, 23 Dec 2026; opened from <see cref="LearnScreen"/>; Android, and since
    /// 30 Dec 2026 iPhone and iPad: the same screen, only the page renderer differs).
    /// The PDF is downloaded once (progress bar + percent) and kept on the device by id + version
    /// (<see cref="PdfLibrary"/>); a failed download shows an error with Try again. Pages are rendered one at a time by
    /// the system (<see cref="PdfPages"/>: Android's PdfRenderer, Apple's PDFKit) at the pixels they take on screen: swipe left / right or Previous / Next,
    /// "3 / 12", pinch to zoom (double tap = the whole page again; while zoomed one finger moves the page and only the
    /// buttons turn it). The last page read is remembered per PDF on the device and opens next time
    /// (<see cref="ReadingPositions"/>), with the page count and "finished" once the last page was shown (the card's
    /// reading state). A cached file opens without the internet; a first download offline says it needs the internet.
    /// Every page shown is reported to the server (<see cref="LearnProgressService.PdfPage"/>: at most every few seconds and
    /// when the reader closes); it opens on the server's page when there is one.
    /// Landscape slides (28 Dec 2026, <see cref="PdfPageFit"/>): the page takes the full width; this is the only screen where
    /// the phone may turn (<see cref="AllowsRotation"/>); sideways the page fills the screen and the bars lie over it (a tap
    /// shows / hides them). A one-time hint says so. While zoomed only the part on screen is rendered again, sharp.
    /// </summary>
    public sealed class PdfReaderScreen : AppScreen
    {
        readonly PdfFile pdf;   // the file of the content language (LearnRules.FileFor)
        readonly string title;
        public const string LandscapeClass = "pdf--landscape", BarsHiddenClass = "pdf--bars-hidden";

        VisualElement page, topBar, progress, progressFill, error, viewer, frame, sheet, detail, pageLoading;
        Label progressText, errorText, indicator;
        Button previousButton, nextButton;
        IPdfPages pages;
        int pageCount, current = -1, renderTicket, detailTicket;
        bool starting, landscape;
        Rect fit;   // the page in the frame (dp)
        Texture2D detailTexture;
        IVisualElementScheduledItem barsTimer;
        readonly Dictionary<int, Texture2D> rendered = new Dictionary<int, Texture2D>();
        readonly Dictionary<int, int> renderedWidth = new Dictionary<int, int>();   // the width asked for
        readonly PdfGesture gesture = new PdfGesture();

        public PdfReaderScreen(PdfFile pdf, string title)
        {
            this.pdf = pdf;
            this.title = title;
        }

        protected override string UxmlPath => "Screens/PdfReader";

        protected override ScreenLook Look => ScreenLook.Navy;

        protected override VisualElement BackArrowHost => topBar;

        public override bool AllowsRotation => true;

        public int Page => current;
        public int PageCount => pageCount;

        protected override void OnCreate()
        {
            page = Q<VisualElement>("page");
            topBar = Q<VisualElement>("top-bar");
            Q<Label>("pdf-title").text = title ?? string.Empty;   // server text (the content language)
            progress = Q<VisualElement>("progress");
            progressFill = Q<VisualElement>("progress-fill");
            progressText = Q<Label>("progress-text");
            error = Q<VisualElement>("error");
            errorText = Q<Label>("error-text");
            viewer = Q<VisualElement>("viewer");
            frame = Q<VisualElement>("frame");
            sheet = Q<VisualElement>("sheet");
            detail = Q<VisualElement>("detail");
            pageLoading = Q<VisualElement>("page-loading");
            indicator = Q<Label>("page-indicator");
            previousButton = OnClick("previous-button", () => Turn(-1));
            nextButton = OnClick("next-button", () => Turn(1));
            OnClick("retry-button", Start);

            frame.RegisterCallback<PointerDownEvent>(OnPointerDown);
            frame.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            frame.RegisterCallback<PointerUpEvent>(OnPointerUp);
            frame.RegisterCallback<PointerCancelEvent>(e =>
            {
                gesture.Cancel(e.pointerId);
                ReleasePointer(e.pointerId);
                SharpenSoon();
            });
            frame.RegisterCallback<GeometryChangedEvent>(_ => FrameChanged());
            // One frame later: the bars move to another place in the tree, never inside the layout pass.
            page.RegisterCallback<GeometryChangedEvent>(_ => page.schedule.Execute(UpdateOrientation));
        }

        protected override void OnShow()
        {
            // The arrow sits in our navy top bar: its navy-tile look (the inline arrow is made for cream pages).
            topBar.Q(className: BackArrow.ArrowClass)?.AddToClassList(BackArrow.LightClass);
            if (pages == null && !starting) Start();
        }

        // ---- Download, then open ----

        async void Start()
        {
            if (starting || pdf == null || App?.Learn == null) return;
            starting = true;
            Show(error, false);
            Show(viewer, false);
            ShowProgress(0f);
            Show(progress, !App.Learn.Pdfs.IsCached(pdf));
            string path;
            try { path = await App.Learn.Pdfs.Ensure(pdf, ShowProgress); }
            finally { starting = false; }
            if (IsDestroyed) return;
            Show(progress, false);
            if (path == null)
            {
                // A cached file never gets here (it opens offline): offline = it needs the internet the first time.
                Failed(LearnRules.DownloadFailedKey(LearnScreen.Online()));
                return;
            }
            pages?.Dispose();
            pages = PdfPages.ForThisDevice();
            pageCount = pages != null ? pages.Open(path) : 0;
            if (pageCount <= 0)
            {
                pages?.Dispose();
                pages = null;
                Failed("learn.open_failed");
                return;
            }
            Show(viewer, true);
            UpdateOrientation();
            var known = App.LearnProgress?.PageToOpen(pdf);
            if (known != null) App.Learn.Positions.Set(pdf, known.Value);   // e.g. read further on another phone
            ShowPage(App.Learn.Positions.Get(pdf, pageCount));
        }

        void ShowProgress(float value)
        {
            if (IsDestroyed) return;
            SetText(progressText, "learn.downloading", LearnRules.Percent(value));
            progressFill.style.width = Length.Percent(LearnRules.Percent(value));
        }

        void Failed(string key)
        {
            SetText(errorText, key);
            Show(error, true);
        }

        // ---- Pages ----

        void Turn(int step)
        {
            if (pageCount <= 0) return;
            int next = LearnRules.ClampPage(current + step, pageCount);
            if (next != current) ShowPage(next);
        }

        void ShowPage(int index)
        {
            current = LearnRules.ClampPage(index, pageCount);
            App.Learn.Positions.Set(pdf, current, pageCount);   // opens here next time; the card shows Continue / Finished
            App.LearnProgress?.PdfPage(pdf, current, pageCount);
            indicator.text = LearnRules.PageIndicator(current, pageCount);   // digits only
            previousButton.SetEnabled(LearnRules.HasPrevious(current, pageCount));
            nextButton.SetEnabled(LearnRules.HasNext(current, pageCount));
            gesture.Reset();
            ClearDetail();
            PlacePage();
            ApplyZoom();
            Forget(current);
            if (rendered.TryGetValue(current, out var ready))
            {
                ShowTexture(ready);
                Show(pageLoading, false);
            }
            else
            {
                sheet.style.backgroundImage = new StyleBackground(StyleKeyword.None);
                Show(pageLoading, true);
            }
            if (BarsShown) HideBarsSoon();   // the buttons were just used: the bars stay a little longer
            RenderSoon(0);
        }

        /// <summary>Renders the current page a frame later, so the loading Spark is drawn before the (blocking) render.</summary>
        void RenderSoon(long delayMs)
        {
            int ticket = ++renderTicket;
            Root.schedule.Execute(() =>
            {
                if (IsDestroyed || ticket != renderTicket || pages == null) return;
                if (!PdfPageFit.IsKnown(FrameSize)) return;   // not laid out yet: FrameChanged renders it
                var tex = Render(current);
                Show(pageLoading, false);
                if (tex == null)
                {
                    App.Shell.Toast(Loc.Get("learn.open_failed"));
                    return;
                }
                ShowTexture(tex);
                if (App.Learn.TurnHint.Take(PdfPageFit.IsLandscape(pages.PageSize(current)), landscape))
                    App.Shell.Toast(Loc.Get(TurnPhoneHint.TextKey), LearnConfig.TurnHintMs);
                Prefetch();
            }).ExecuteLater(delayMs);
        }

        /// <summary>The page at the pixels it takes on screen now; a copy of another size (the phone was turned) is replaced.</summary>
        Texture2D Render(int index)
        {
            rendered.TryGetValue(index, out var old);
            if (IsSharp(index)) return old;
            if (pages == null) return old;
            int width = WidthFor(index);
            var tex = pages.Render(index, width);
            if (tex == null) return old;
            rendered[index] = tex;
            renderedWidth[index] = width;
            if (old != null) UnityObjects.Release(old);   // the caller shows the new one in the same frame
            return tex;
        }

        bool IsSharp(int index) => rendered.ContainsKey(index) && renderedWidth.TryGetValue(index, out var width) && width == WidthFor(index);

        int WidthFor(int index) => PdfPageFit.RenderWidth(
            PdfPageFit.Fit(FrameSize, pages != null ? pages.PageSize(index) : Vector2.zero).size, PixelsPerDp, LearnConfig.PageMaxPixels);

        Vector2 FrameSize => new Vector2(frame.layout.width, frame.layout.height);

        float PixelsPerDp => Root.panel != null ? Root.scaledPixelsPerPoint : 1f;

        // ---- Layout: the page as large as the frame allows; the phone upright or sideways ----

        void FrameChanged()
        {
            if (pageCount <= 0 || !PdfPageFit.IsKnown(FrameSize)) return;
            gesture.Reset();
            ClearDetail();
            PlacePage();
            ApplyZoom();
            // The old picture stays (stretched) until the sharp one is ready.
            if (!IsSharp(current)) RenderSoon(rendered.ContainsKey(current) ? 100 : 0);
        }

        void PlacePage()
        {
            var size = FrameSize;
            if (!PdfPageFit.IsKnown(size)) return;
            fit = PdfPageFit.Fit(size, pages != null ? pages.PageSize(current) : Vector2.zero);
            gesture.Width = size.x;
            gesture.Height = size.y;
            gesture.PageWidth = fit.width;
            gesture.PageHeight = fit.height;
            sheet.style.left = fit.x;
            sheet.style.top = fit.y;
            sheet.style.right = StyleKeyword.Auto;
            sheet.style.bottom = StyleKeyword.Auto;
            sheet.style.width = fit.width;
            sheet.style.height = fit.height;
        }

        void UpdateOrientation()
        {
            if (IsDestroyed || pageCount <= 0) return;   // the bars stay in place while it downloads
            bool wide = PdfPageFit.IsLandscape(page.layout.size);
            if (wide == landscape) return;
            landscape = wide;
            page.EnableInClassList(LandscapeClass, wide);
            if (wide) topBar.BringToFront();   // it lies over the page
            else topBar.SendToBack();          // first in the column again
            ShowBars(true);
        }

        bool BarsShown => !page.ClassListContains(BarsHiddenClass);

        void ShowBars(bool show)
        {
            page.EnableInClassList(BarsHiddenClass, landscape && !show);
            HideBarsSoon();
        }

        void HideBarsSoon()
        {
            barsTimer?.Pause();
            if (!landscape || !BarsShown) return;
            barsTimer = page.schedule.Execute(() => ShowBars(false));
            barsTimer.ExecuteLater(LearnConfig.BarsHideMs);
        }

        // ---- The sharp part of a zoomed page ----

        void SharpenSoon()
        {
            int ticket = ++detailTicket;
            if (!gesture.IsZoomed || !gesture.IsIdle) return;
            Root.schedule.Execute(() =>
            {
                if (!IsDestroyed && ticket == detailTicket) Sharpen();
            }).ExecuteLater(LearnConfig.SharpenDelayMs);
        }

        void Sharpen()
        {
            if (pages == null || !gesture.IsZoomed || !rendered.ContainsKey(current)) return;
            var part = PdfPageFit.Visible(FrameSize, fit.size, gesture.Zoom, gesture.Pan, PixelsPerDp, LearnConfig.PageMaxPixels);
            var tex = pages.RenderPart(current, part);
            if (tex == null) return;   // the page itself stays
            var old = detailTexture;
            detailTexture = tex;
            var place = part.OnPage;
            detail.style.left = Length.Percent(place.x * 100f);
            detail.style.top = Length.Percent(place.y * 100f);
            detail.style.width = Length.Percent(place.width * 100f);
            detail.style.height = Length.Percent(place.height * 100f);
            detail.style.backgroundImage = new StyleBackground(tex);
            Show(detail, true);
            if (old != null) UnityObjects.Release(old);
        }

        void ClearDetail()
        {
            detailTicket++;
            if (detailTexture == null) return;
            Show(detail, false);
            detail.style.backgroundImage = new StyleBackground(StyleKeyword.None);
            UnityObjects.Release(detailTexture);
            detailTexture = null;
        }

        void ShowTexture(Texture2D tex) => sheet.style.backgroundImage = new StyleBackground(tex);

        /// <summary>The next page (else the previous one) a frame later, so a swipe shows it at once.</summary>
        void Prefetch()
        {
            int ticket = renderTicket;
            Root.schedule.Execute(() =>
            {
                if (IsDestroyed || ticket != renderTicket) return;
                if (LearnRules.HasNext(current, pageCount) && !IsSharp(current + 1)) Render(current + 1);
                else if (LearnRules.HasPrevious(current, pageCount) && !IsSharp(current - 1)) Render(current - 1);
            }).ExecuteLater(120);
        }

        /// <summary>Keeps only the pages next to <paramref name="center"/> in memory (<see cref="LearnConfig.PagesKept"/>).</summary>
        void Forget(int center)
        {
            foreach (var index in rendered.Keys.Where(i => Mathf.Abs(i - center) > LearnConfig.PagesKept / 2).ToList())
            {
                UnityObjects.Release(rendered[index]);
                rendered.Remove(index);
                renderedWidth.Remove(index);
            }
        }

        // ---- Touch: swipe, pinch zoom, move the zoomed page ----

        void OnPointerDown(PointerDownEvent e)
        {
            if (pageCount <= 0) return;
            frame.CapturePointer(e.pointerId);
            gesture.Down(e.pointerId, e.position, Time.unscaledTime);
            detailTicket++;   // no render while a finger moves
            ApplyZoom();
        }

        void OnPointerMove(PointerMoveEvent e)
        {
            if (!frame.HasPointerCapture(e.pointerId)) return;
            gesture.Move(e.pointerId, e.position);
            ApplyZoom();
        }

        void OnPointerUp(PointerUpEvent e)
        {
            var turn = gesture.Up(e.pointerId, e.position);
            ReleasePointer(e.pointerId);
            ApplyZoom();
            if (turn == PdfGesture.Turn.Next) Turn(1);
            else if (turn == PdfGesture.Turn.Previous) Turn(-1);
            else
            {
                if (landscape && gesture.Tapped) ShowBars(!BarsShown);
                SharpenSoon();
            }
        }

        void ReleasePointer(int pointerId)
        {
            if (frame.HasPointerCapture(pointerId)) frame.ReleasePointer(pointerId);
        }

        void ApplyZoom()
        {
            if (!gesture.IsZoomed) ClearDetail();
            sheet.style.scale = new Scale(new Vector3(gesture.Zoom, gesture.Zoom, 1f));
            sheet.style.translate = new Translate(gesture.Pan.x, gesture.Pan.y);
        }

        protected override void OnDestroy()
        {
            _ = App?.LearnProgress?.Flush();
            renderTicket++;
            barsTimer?.Pause();
            ClearDetail();
            foreach (var tex in rendered.Values) UnityObjects.Release(tex);
            rendered.Clear();
            renderedWidth.Clear();
            pages?.Dispose();
            pages = null;
        }

        static void Show(VisualElement e, bool show)
        {
            if (e != null) e.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
