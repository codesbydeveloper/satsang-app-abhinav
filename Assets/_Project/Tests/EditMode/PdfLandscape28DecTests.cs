using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Networking;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Landscape slides in the PDF reader (client, 28 Dec 2026; 960 × 540 points): the page takes the full width, the phone
    /// may turn only while the reader is open, the "turn your phone" hint comes once per device, a zoomed page is rendered
    /// sharp without a huge texture, and a YouTube link keeps its start time.
    /// </summary>
    public class PdfLandscape28DecTests
    {
        const string Cs = ".cs", Json = ".json", Uss = ".uss", Java = ".java";
        static readonly Vector2 Slide = new Vector2(960f, 540f);
        static readonly Vector2 Upright = new Vector2(412f, 700f), Sideways = new Vector2(870f, 412f);
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative)).Replace("\r\n", "\n");

        [SetUp]
        public void SetUp() => ScreenRotation.Reset();

        [TearDown]
        public void TearDown() => ScreenRotation.Reset();

        // ---- The page fits the screen ----

        [Test]
        public void Slide_OnAnUprightPhone_TakesTheFullWidth()
        {
            var fit = PdfPageFit.Fit(Upright, Slide);
            Assert.AreEqual(0f, fit.x, 0.01f);
            Assert.AreEqual(412f, fit.width, 0.01f, "no space left or right");
            Assert.AreEqual(412f * 9f / 16f, fit.height, 0.01f, "never stretched");
            Assert.AreEqual(350f, fit.center.y, 0.01f, "centred");
        }

        [Test]
        public void Slide_OnAPhoneHeldSideways_FillsTheHeight()
        {
            var fit = PdfPageFit.Fit(Sideways, Slide);
            Assert.AreEqual(412f, fit.height, 0.01f);
            Assert.AreEqual(412f * 16f / 9f, fit.width, 0.01f);
            Assert.AreEqual(435f, fit.center.x, 0.01f);
        }

        [Test]
        public void Fit_PortraitPage_AndUnknownSizes()
        {
            var a4 = PdfPageFit.Fit(Upright, new Vector2(595f, 842f));
            Assert.AreEqual(412f, a4.width, 0.01f);
            Assert.LessOrEqual(a4.height, 700f);
            Assert.AreEqual(new Rect(0f, 0f, 412f, 700f), PdfPageFit.Fit(Upright, Vector2.zero), "unknown page: the whole frame");
            Assert.AreEqual(Rect.zero, PdfPageFit.Fit(new Vector2(float.NaN, float.NaN), Slide), "not laid out yet");
            Assert.IsTrue(PdfPageFit.IsLandscape(Slide));
            Assert.IsFalse(PdfPageFit.IsLandscape(new Vector2(595f, 842f)));
            Assert.IsFalse(PdfPageFit.IsLandscape(Vector2.zero));
        }

        [Test]
        public void Stylesheet_NoSidePadding_AndTheBarsLieOverThePageInLandscape()
        {
            var uss = Source("UI/Resources/Screens/Learn" + Uss);
            StringAssert.Contains("padding: var(--space-s) 0;", Block(uss, ".pdf {"));
            StringAssert.Contains("padding: 0;", Block(uss, ".pdf--landscape {"));
            StringAssert.Contains("position: absolute;", Block(uss, ".pdf--landscape .pdf__top {"));
            StringAssert.Contains("position: absolute;", Block(uss, ".pdf--landscape .pdf__nav {"));
        }

        static string Block(string uss, string selector)
        {
            int at = uss.IndexOf("\n" + selector, StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0, selector);
            return uss.Substring(at, uss.IndexOf('}', at) - at);
        }

        [Test]
        public void ZoomedSlide_MovesOnlyWhereItIsLargerThanTheFrame()
        {
            var fit = PdfPageFit.Fit(Upright, Slide);
            var g = new PdfGesture { Width = Upright.x, Height = Upright.y, PageWidth = fit.width, PageHeight = fit.height };
            g.Down(1, new Vector2(100, 300), 0f);
            g.Down(2, new Vector2(200, 300), 0.05f);
            g.Move(2, new Vector2(300, 300));
            Assert.AreEqual(2f, g.Zoom, 0.001f, "pinch zoom stays");
            var pan = g.ClampPan(new Vector2(5000f, 5000f));
            Assert.AreEqual(206f, pan.x, 0.01f);
            Assert.AreEqual(0f, pan.y, 0.01f, "twice as large it is still lower than the frame");
        }

        [Test]
        public void Tap_IsNotASwipeAPinchOrADoubleTap()
        {
            var g = new PdfGesture { Width = 800, Height = 400 };
            g.Down(1, new Vector2(100, 100), 0f);
            g.Up(1, new Vector2(103, 101));
            Assert.IsTrue(g.Tapped);
            g.Down(1, new Vector2(300, 100), 1f);
            g.Up(1, new Vector2(150, 100));
            Assert.IsFalse(g.Tapped, "a swipe");
            g.Down(1, new Vector2(100, 100), 2f);
            g.Down(2, new Vector2(200, 100), 2.05f);
            g.Move(2, new Vector2(300, 100));
            g.Up(2, new Vector2(300, 100));
            g.Up(1, new Vector2(100, 100));
            Assert.IsFalse(g.Tapped, "a pinch");
            g.Down(1, new Vector2(100, 100), 3f);
            g.Up(1, new Vector2(100, 100));
            g.Down(1, new Vector2(100, 100), 3.2f);
            g.Up(1, new Vector2(100, 100));
            Assert.IsFalse(g.Tapped, "the double tap that ends the zoom");
            Assert.IsFalse(g.IsZoomed);
        }

        // ---- Sharp, without much memory ----

        [Test]
        public void Render_OnePixelPerScreenPixel()
        {
            const float scale = 1080f / 412f;
            Assert.AreEqual(1080, PdfPageFit.RenderWidth(PdfPageFit.Fit(Upright, Slide).size, scale, LearnConfig.PageMaxPixels));
            int wide = PdfPageFit.RenderWidth(PdfPageFit.Fit(Sideways, Slide).size, scale, LearnConfig.PageMaxPixels);
            Assert.AreEqual(1920, wide, 1, "sideways: the full 1080 pixels high");
            Assert.AreEqual(0, PdfPageFit.RenderWidth(Vector2.zero, scale, LearnConfig.PageMaxPixels));
            int capped = PdfPageFit.RenderWidth(new Vector2(4000f, 2250f), 2f, LearnConfig.PageMaxPixels);
            Assert.LessOrEqual((double)capped * capped * 9 / 16, LearnConfig.PageMaxPixels * 1.01, "a huge screen: capped");
        }

        [Test]
        public void ZoomedPage_RendersOnlyThePartOnScreen_AtFullSharpness()
        {
            const float scale = 1080f / 412f;
            var fit = PdfPageFit.Fit(Upright, Slide).size;
            var part = PdfPageFit.Visible(Upright, fit, 2f, Vector2.zero, scale, LearnConfig.PageMaxPixels);
            Assert.AreEqual(2160, part.FullWidth, "zoom 2 = twice the pixels");
            Assert.AreEqual(1080, part.Width, 2, "but only the screen's width of them");
            Assert.AreEqual(540, part.X, 2, "the middle");
            Assert.AreEqual(0, part.Y);
            Assert.AreEqual(part.FullHeight, part.Height, "the whole height is on screen");

            var left = PdfPageFit.Visible(Upright, fit, 2f, new Vector2(206f, 0f), scale, LearnConfig.PageMaxPixels);
            Assert.AreEqual(0, left.X, "moved to the right: the page's left half");
            Assert.AreEqual(0.5f, left.OnPage.width, 0.01f);
            Assert.IsTrue(PdfPageFit.Visible(Vector2.zero, fit, 2f, Vector2.zero, scale, LearnConfig.PageMaxPixels).IsEmpty);
        }

        [Test]
        public void ZoomedPage_NeverNeedsMoreThanTheBudget()
        {
            foreach (var frame in new[] { Upright, Sideways, new Vector2(600f, 960f), new Vector2(960f, 600f) })
                foreach (var scale in new[] { 1f, 2.625f, 3.5f, 5f })
                    foreach (var zoom in new[] { 1.1f, 2f, LearnConfig.MaxZoom })
                    {
                        var fit = PdfPageFit.Fit(frame, Slide).size;
                        var part = PdfPageFit.Visible(frame, fit, zoom, Vector2.zero, scale, LearnConfig.PageMaxPixels);
                        var what = frame + " scale " + scale + " zoom " + zoom;
                        Assert.IsFalse(part.IsEmpty, what);
                        Assert.LessOrEqual((long)part.Width * part.Height, (long)(LearnConfig.PageMaxPixels * 1.01f), what);
                        Assert.LessOrEqual(part.X + part.Width, part.FullWidth, what);
                        Assert.LessOrEqual(part.Y + part.Height, part.FullHeight, what);
                    }
        }

        [Test]
        public void Plugin_DrawsAPartOfThePage()
        {
            var java = File.ReadAllText(Path.Combine(Application.dataPath, "Plugins", "Android", "SatsangPdfRenderer" + Java));
            StringAssert.Contains("public synchronized int renderPart(", java);
            StringAssert.Contains("page.render(bitmap, null, matrix,", java);
            StringAssert.Contains("OutOfMemoryError", java, "too little memory: the page stays as it is, no crash");
            StringAssert.Contains("\"renderPart\"", Source("Scripts/UI/Learn/PdfPages" + Cs));
        }

        // ---- Rotation ----

        sealed class PlainScreen : AppScreen
        {
            protected override string UxmlPath => null;
            protected override VisualElement CreateRoot() => new VisualElement();
        }

        sealed class TurningScreen : AppScreen
        {
            protected override string UxmlPath => null;
            protected override VisualElement CreateRoot() => new VisualElement();
            public override bool AllowsRotation => true;
        }

        [Test]
        public void Rotation_IsAllowedOnlyInTheReader()
        {
            Assert.IsTrue(new PdfReaderScreen(null, null).AllowsRotation);
            Assert.IsFalse(new PlainScreen().AllowsRotation, "the default: portrait only");
            var overriding = typeof(AppScreen).Assembly.GetTypes()
                .Where(t => typeof(AppScreen).IsAssignableFrom(t) && t != typeof(AppScreen))
                .Where(t => t.GetProperty(nameof(AppScreen.AllowsRotation)).DeclaringType != typeof(AppScreen))
                .ToArray();
            CollectionAssert.AreEqual(new[] { typeof(PdfReaderScreen) }, overriding);
        }

        [Test]
        public void Rotation_OnWhileOpen_PortraitAgainAfterBackOrReset()
        {
            var calls = new List<bool>();
            ScreenRotation.Apply = calls.Add;
            var screens = new ScreenManager(new VisualElement(), null);
            screens.Push(new PlainScreen());
            screens.Push(new PlainScreen());
            Assert.IsEmpty(calls, "the rest of the app never touches the rotation");

            screens.Push(new TurningScreen());
            Assert.IsTrue(ScreenRotation.Allowed);
            screens.Back();
            Assert.IsFalse(ScreenRotation.Allowed);
            CollectionAssert.AreEqual(new[] { true, false }, calls);

            screens.Push(new TurningScreen());
            screens.ResetTo(new PlainScreen());   // e.g. logged out while reading
            CollectionAssert.AreEqual(new[] { true, false, true, false }, calls);
        }

        [Test]
        public void Rotation_IsSetInOnePlaceOnly()
        {
            var files = Directory.GetFiles(Path.Combine(Project, "Scripts"), "*" + Cs, SearchOption.AllDirectories)
                .Where(f => File.ReadAllText(f).Contains("Screen.orientation"))
                .Select(Path.GetFileNameWithoutExtension).ToArray();
            CollectionAssert.AreEqual(new[] { nameof(ScreenRotation) }, files);
        }

        // ---- The hint ----

        [Test]
        public void Hint_OncePerDevice_ForALandscapePageOnAnUprightPhone()
        {
            var store = new MemoryStore();
            var hint = new TurnPhoneHint(store);
            Assert.IsFalse(hint.Take(landscapePage: false, landscapeScreen: false), "a portrait page");
            Assert.IsFalse(hint.Take(landscapePage: true, landscapeScreen: true), "already sideways");
            Assert.IsTrue(hint.Take(landscapePage: true, landscapeScreen: false), "not used up by the two before");
            Assert.IsFalse(hint.Take(landscapePage: true, landscapeScreen: false), "once");
            Assert.IsFalse(new TurnPhoneHint(store).Take(landscapePage: true, landscapeScreen: false), "also after an app restart");

            var noStore = new TurnPhoneHint(null);
            Assert.IsTrue(noStore.Take(true, false));
            Assert.IsFalse(noStore.Take(true, false));
        }

        [Test]
        public void Hint_Texts()
        {
            Assert.AreEqual("Turn your phone sideways for a bigger view", (string)JObject.Parse(Source("Localization/en" + Json))[TurnPhoneHint.TextKey]);
            Assert.AreEqual("મોટું જોવા માટે ફોન આડો કરો", (string)JObject.Parse(Source("Localization/gu" + Json))[TurnPhoneHint.TextKey]);
        }

        // ---- Video links with a start time ----

        [TestCase("https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=90", "https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=90")]
        [TestCase("https://youtu.be/dQw4w9WgXcQ?t=1h2m3s", "https://youtu.be/dQw4w9WgXcQ?t=1h2m3s")]
        [TestCase("https://www.youtube.com/watch?v=dQw4w9WgXcQ&start=90", "https://www.youtube.com/watch?v=dQw4w9WgXcQ&start=90&t=90")]
        [TestCase("https://youtu.be/dQw4w9WgXcQ?start=45#a", "https://youtu.be/dQw4w9WgXcQ?start=45&t=45#a")]
        [TestCase("https://youtu.be/dQw4w9WgXcQ#t=45s", "https://youtu.be/dQw4w9WgXcQ?t=45s#t=45s")]
        [TestCase("https://www.youtube.com/watch?v=dQw4w9WgXcQ", "https://www.youtube.com/watch?v=dQw4w9WgXcQ")]
        [TestCase("https://www.youtube.com/watch?v=dQw4w9WgXcQ&start=x", "https://www.youtube.com/watch?v=dQw4w9WgXcQ&start=x")]
        [TestCase("https://vimeo.com/76979871#t=90s", "https://vimeo.com/76979871#t=90s")]
        [TestCase("https://vimeo.com/76979871?start=90", "https://vimeo.com/76979871?start=90")]
        public void VideoLink_KeepsItsStartTime(string link, string opened)
        {
            var block = SabhaMapping.Block(new SabhaBlockJson { id = 1, type = "video_link", video = new SabhaVideoJson { url = link } });
            Assert.AreEqual(opened, SabhaRules.VideoUrl(block));
            Assert.AreEqual(opened, VideoHosts.WithStartTime(opened), "a second time changes nothing");
        }

        [Test]
        public void VideoLink_TheScreenOpensThatLink()
        {
            var code = Source("Scripts/UI/Screens/SabhaDetailScreen" + Cs);
            StringAssert.Contains("var url = SabhaRules.VideoUrl(block);", code);
            StringAssert.Contains("LearnScreen.UrlOpener?.Invoke(url)", code);
        }
    }
}
