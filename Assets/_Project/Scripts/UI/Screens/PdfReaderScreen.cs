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
    /// The in-app PDF reader (Learn part 1, 23 Dec 2026; opened from <see cref="LearnScreen"/> in an Android player).
    /// The PDF is downloaded once (progress bar + percent) and kept on the device by id + version
    /// (<see cref="PdfLibrary"/>); a failed download shows an error with Try again. Pages are rendered one at a time by
    /// Android's PdfRenderer (<see cref="PdfPages"/>) at the screen's pixel width: swipe left / right or Previous / Next,
    /// "3 / 12", pinch to zoom (double tap = the whole page again; while zoomed one finger moves the page and only the
    /// buttons turn it). The last page read is remembered per PDF on the device and opens next time
    /// (<see cref="ReadingPositions"/>), with the page count and "finished" once the last page was shown (the card's
    /// reading state). A cached file opens without the internet; a first download offline says it needs the internet.
    /// No Sparks for reading yet (waiting for the client).
    /// </summary>
    public sealed class PdfReaderScreen : AppScreen
    {
        readonly PdfFile pdf;   // the file of the content language (LearnRules.FileFor)
        readonly string title;
        VisualElement topBar, progress, progressFill, error, viewer, frame, sheet, pageLoading;
        Label progressText, errorText, indicator;
        Button previousButton, nextButton;
        IPdfPages pages;
        int pageCount, current = -1, renderTicket;
        bool starting;
        readonly Dictionary<int, Texture2D> rendered = new Dictionary<int, Texture2D>();
        readonly PdfGesture gesture = new PdfGesture();

        public PdfReaderScreen(PdfFile pdf, string title)
        {
            this.pdf = pdf;
            this.title = title;
        }

        protected override string UxmlPath => "Screens/PdfReader";

        protected override ScreenLook Look => ScreenLook.Navy;

        protected override VisualElement BackArrowHost => topBar;

        public int Page => current;
        public int PageCount => pageCount;

        protected override void OnCreate()
        {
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
            pageLoading = Q<VisualElement>("page-loading");
            indicator = Q<Label>("page-indicator");
            previousButton = OnClick("previous-button", () => Turn(-1));
            nextButton = OnClick("next-button", () => Turn(1));
            OnClick("retry-button", Start);

            frame.RegisterCallback<PointerDownEvent>(OnPointerDown);
            frame.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            frame.RegisterCallback<PointerUpEvent>(OnPointerUp);
            frame.RegisterCallback<PointerCancelEvent>(e => { gesture.Cancel(e.pointerId); ReleasePointer(e.pointerId); });
            frame.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                gesture.Width = frame.layout.width;
                gesture.Height = frame.layout.height;
            });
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
            indicator.text = LearnRules.PageIndicator(current, pageCount);   // digits only
            previousButton.SetEnabled(LearnRules.HasPrevious(current, pageCount));
            nextButton.SetEnabled(LearnRules.HasNext(current, pageCount));
            gesture.Reset();
            ApplyZoom();
            Forget(current);
            if (rendered.TryGetValue(current, out var ready))
            {
                ShowTexture(ready);
                Prefetch();
                return;
            }
            sheet.style.backgroundImage = new StyleBackground(StyleKeyword.None);
            Show(pageLoading, true);
            int ticket = ++renderTicket;
            // One frame later, so the loading Spark is drawn before the (blocking) render.
            Root.schedule.Execute(() =>
            {
                if (IsDestroyed || ticket != renderTicket) return;
                var tex = Render(current);
                Show(pageLoading, false);
                if (tex == null)
                {
                    App.Shell.Toast(Loc.Get("learn.open_failed"));
                    return;
                }
                ShowTexture(tex);
                Prefetch();
            });
        }

        Texture2D Render(int index)
        {
            if (rendered.TryGetValue(index, out var tex)) return tex;
            if (pages == null) return null;
            tex = pages.Render(index, Mathf.Clamp(Screen.width, 320, LearnConfig.PageMaxWidth));
            if (tex != null) rendered[index] = tex;
            return tex;
        }

        void ShowTexture(Texture2D tex) => sheet.style.backgroundImage = new StyleBackground(tex);

        /// <summary>The next page (else the previous one) a frame later, so a swipe shows it at once.</summary>
        void Prefetch()
        {
            int ticket = renderTicket;
            Root.schedule.Execute(() =>
            {
                if (IsDestroyed || ticket != renderTicket) return;
                if (LearnRules.HasNext(current, pageCount) && !rendered.ContainsKey(current + 1)) Render(current + 1);
                else if (LearnRules.HasPrevious(current, pageCount) && !rendered.ContainsKey(current - 1)) Render(current - 1);
            }).ExecuteLater(120);
        }

        /// <summary>Keeps only the pages next to <paramref name="center"/> in memory (<see cref="LearnConfig.PagesKept"/>).</summary>
        void Forget(int center)
        {
            foreach (var index in rendered.Keys.Where(i => Mathf.Abs(i - center) > LearnConfig.PagesKept / 2).ToList())
            {
                UnityObjects.Release(rendered[index]);
                rendered.Remove(index);
            }
        }

        // ---- Touch: swipe, pinch zoom, move the zoomed page ----

        void OnPointerDown(PointerDownEvent e)
        {
            if (pageCount <= 0) return;
            frame.CapturePointer(e.pointerId);
            gesture.Down(e.pointerId, e.position, Time.unscaledTime);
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
        }

        void ReleasePointer(int pointerId)
        {
            if (frame.HasPointerCapture(pointerId)) frame.ReleasePointer(pointerId);
        }

        void ApplyZoom()
        {
            sheet.style.scale = new Scale(new Vector3(gesture.Zoom, gesture.Zoom, 1f));
            sheet.style.translate = new Translate(gesture.Pan.x, gesture.Pan.y);
        }

        protected override void OnDestroy()
        {
            renderTicket++;
            foreach (var tex in rendered.Values) UnityObjects.Release(tex);
            rendered.Clear();
            pages?.Dispose();
            pages = null;
        }

        static void Show(VisualElement e, bool show)
        {
            if (e != null) e.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
