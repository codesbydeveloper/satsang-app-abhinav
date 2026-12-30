using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Learn tab part 1 (23 Dec 2026; backend GET /learn/sanatan-pdfs, docs/postman-learn): the Sanatan PDFs list (cards,
    /// Gujarati or English titles, loading / empty / error), the PDF cache (downloaded once per id + version, again when
    /// the server's file changed), the last page read per PDF, the reader's touch rules and the Editor fallback (the URL
    /// opens outside the app). No Sparks for reading. Since 23 Dec 2026 each entry has files { en, gu }: a Gujarati reader
    /// opens the Gujarati file when there is one (else English), with its own page count, cache file and last page.
    /// </summary>
    public class LearnPdfs23DecTests
    {
        const string Uxml = ".uxml", Uss = ".uss", Cs = ".cs", Json = ".json";
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative)).Replace("\r\n", "\n");

        string folder;

        [SetUp]
        public void SetUp() => folder = Path.Combine(Application.temporaryCachePath, "learn-tests-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            try { if (Directory.Exists(folder)) Directory.Delete(folder, true); } catch (Exception) { /* temp folder */ }
            LearnScreen.UrlOpener = Application.OpenURL;
            Loc.Reset();
        }

        static SanatanPdf Pdf(long id, string en = "Bhagavad Gita", string gu = "ભગવદ્ ગીતા", string version = "v1", long size = 10, int pages = 48) =>
            new SanatanPdf
            {
                id = id,
                title = new LearnText { en = en, gu = gu },
                description = new LearnText { en = "The song of God", gu = null },
                url = "https://example.test/media/learn/pdfs/" + id,
                version = version,
                size = size,
                pageCount = pages,
            };

        /// <summary>The English file of <see cref="Pdf"/> (what the English list opens).</summary>
        static PdfFile EnFile(long id, string version = "v1", long size = 10) => LearnRules.FileFor(Pdf(id, version: version, size: size), "en");

        /// <summary>A PDF as the server sends it now: files.en always, files.gu with its own file or all null.</summary>
        static SanatanPdf WithFiles(long id, bool gujaratiFile, int enPages = 48, int guPages = 52)
        {
            var pdf = Pdf(id, pages: enPages);
            pdf.files = new LearnFiles
            {
                en = new LearnFile { url = pdf.url, version = "en1", mimeType = "application/pdf", size = 10, pageCount = enPages },
                gu = gujaratiFile
                    ? new LearnFile { url = pdf.url + "-gu", version = "gu1", mimeType = "application/pdf", size = 11, pageCount = guPages }
                    : new LearnFile(),
            };
            pdf.version = "en1";
            return pdf;
        }

        sealed class FakeDownloader : IPdfDownloader
        {
            public int Calls;
            public bool Ok = true;
            public long Bytes = 10;
            public readonly List<float> Progress = new List<float>();

            public Task<bool> Download(string url, string path, Action<float> progress)
            {
                Calls++;
                progress?.Invoke(0.5f);
                if (Ok) File.WriteAllBytes(path, new byte[Bytes]);
                progress?.Invoke(1f);
                return Task.FromResult(Ok);
            }
        }

        static T Run<T>(Task<T> task) => task.GetAwaiter().GetResult();

        // ---- The list ----

        [Test]
        public void List_ShowsTheServersItems_InTheServersOrder()
        {
            var json = "{\"pdfs\":[" +
                "{\"id\":2,\"title\":{\"en\":\"Ramayana\",\"gu\":null},\"description\":{\"en\":null,\"gu\":null},\"cover\":null," +
                "\"url\":\"https://example.test/media/learn/pdfs/2\",\"version\":\"aa\",\"mimeType\":\"application/pdf\",\"size\":100,\"pageCount\":12}," +
                "{\"id\":1,\"title\":{\"en\":\"Bhagavad Gita\",\"gu\":\"ભગવદ્ ગીતા\"},\"description\":{\"en\":\"The song of God\",\"gu\":null}," +
                "\"cover\":{\"url\":\"https://example.test/media/learn/covers/1\",\"version\":\"9c1f\",\"width\":600,\"height\":800}," +
                "\"url\":\"https://example.test/media/learn/pdfs/1\",\"version\":\"3f1c\",\"mimeType\":\"application/pdf\",\"size\":1843200,\"pageCount\":48}," +
                "{\"id\":3,\"title\":{\"en\":\"No file\",\"gu\":null},\"url\":null}]}";
            var server = JsonConvert.DeserializeObject<SanatanPdfList>(json);
            var service = new LearnService(() => Task.FromResult(server), null, null);
            Assert.IsNull(service.Last, "nothing before the first answer");

            var shown = Run(service.Load());
            CollectionAssert.AreEqual(new long[] { 2, 1 }, shown.Select(p => p.id).ToArray(), "the server's order; a PDF without a URL is left out");
            Assert.AreSame(shown, service.Last);
            Assert.AreEqual(LearnListState.Ready, LearnRules.State(false, false, shown));
            Assert.AreEqual(1843200, shown[1].size);
            Assert.AreEqual(48, shown[1].pageCount);
            Assert.AreEqual("9c1f", shown[1].cover.version);
            Assert.IsNull(shown[0].cover);

            Loc.Load(Loc.English, Source("Localization/en" + Json));
            Loc.SetLanguage(Loc.English);
            var card = LearnScreen.Card(shown[1], Loc.English);
            Assert.IsTrue(card.ClassListContains(LearnScreen.CardClass));
            Assert.AreEqual("Bhagavad Gita", card.Q<Label>(className: LearnScreen.CardTitleClass).text);
            Assert.AreEqual("The song of God", card.Q<Label>(className: LearnScreen.CardDescriptionClass).text);
            Assert.AreEqual("48 pages", card.Q<Label>(className: LearnScreen.CardPagesClass).text);
            Assert.IsTrue(card.Q(className: LearnScreen.CoverClass).ClassListContains(LearnScreen.DefaultCoverClass), "the default cover until a picture arrives");

            var plain = LearnScreen.Card(shown[0], Loc.English);
            Assert.IsNull(plain.Q<Label>(className: LearnScreen.CardDescriptionClass), "no description, no empty line");
            Assert.AreEqual("12 pages", plain.Q<Label>(className: LearnScreen.CardPagesClass).text);
            Assert.AreEqual("1 page", Loc.Get(LearnRules.PagesKey(1), 1));
            Assert.IsNull(LearnRules.PagesKey(0), "unknown page count: no chip");
        }

        [Test]
        public void Bootstrap_AndApi_ReadThePublicList()
        {
            StringAssert.Contains("api.Get<SatsangSpark.Core.SanatanPdfList>(\"/learn/sanatan-pdfs\", false)", Source("Scripts/Networking/AuthService" + Cs),
                "public: no login, Explore mode too");
            var boot = Source("Scripts/Core/AppBootstrap" + Cs);
            StringAssert.Contains("Context.Learn = new LearnService(auth.GetSanatanPdfs,", boot);
            StringAssert.Contains("new ReadingPositions(prefs)", boot, "a page number is a device choice");
            StringAssert.Contains("LearnConfig.PdfFolderName", boot);
            StringAssert.Contains("Application.persistentDataPath", boot, "PDFs stay between app starts");
        }

        // ---- Gujarati or English ----

        [TestCase("gu", "ભગવદ્ ગીતા", "ભગવદ્ ગીતા")]
        [TestCase("en", "ભગવદ્ ગીતા", "Bhagavad Gita")]
        [TestCase("gu", null, "Bhagavad Gita")]
        [TestCase("gu", "   ", "Bhagavad Gita")]
        public void Title_GujaratiWhenWrittenInGujaratiMode_ElseEnglish(string language, string gu, string expected)
        {
            var pdf = Pdf(1, gu: gu);
            Assert.AreEqual(expected, LearnRules.Title(pdf, language));
            Assert.AreEqual(expected, LearnScreen.Card(pdf, language).Q<Label>(className: LearnScreen.CardTitleClass).text);
        }

        [Test]
        public void Texts_FallBack_AndDescriptionIsOptional()
        {
            Assert.AreEqual("ભગવદ્ ગીતા", LearnRules.Text(new LearnText { en = null, gu = "ભગવદ્ ગીતા" }, "en"), "no English: the Gujarati");
            Assert.IsNull(LearnRules.Text(new LearnText(), "gu"));
            Assert.IsNull(LearnRules.Text(null, "gu"));
            Assert.AreEqual("The song of God", LearnRules.Description(Pdf(1), "gu"), "no Gujarati description: English");
            Assert.AreEqual(string.Empty, LearnRules.Title(null, "en"));
        }

        [Test]
        public void LongGujaratiTitles_Wrap()
        {
            var uss = Source("UI/Resources/Screens/Learn" + Uss);
            foreach (var selector in new[] { ".learn-pdf__title {", ".learn-pdf__description {", ".pdf__title {", ".learn-section__title {" })
            {
                int at = uss.IndexOf("\n" + selector, StringComparison.Ordinal);
                Assert.GreaterOrEqual(at, 0, selector);
                StringAssert.Contains("white-space: normal;", uss.Substring(at, uss.IndexOf('}', at) - at), selector);
            }
            var long1 = Pdf(1, gu: "શ્રીમદ્ ભગવદ્ ગીતા — અધ્યાય એકથી અઢાર સુધી સરળ ગુજરાતી અર્થ સાથે");
            var title = LearnScreen.Card(long1, "gu").Q<Label>(className: LearnScreen.CardTitleClass);
            Assert.IsTrue(title.ClassListContains("text-fit--off"), "wraps at spaces instead of shrinking");
        }

        // ---- Loading, empty, error ----

        [Test]
        public void States_Loading_Empty_Error_Ready()
        {
            Assert.AreEqual(LearnListState.Loading, LearnRules.State(true, false, null));
            Assert.AreEqual(LearnListState.Error, LearnRules.State(false, true, null));
            Assert.AreEqual(LearnListState.Empty, LearnRules.State(false, false, new List<SanatanPdf>()));
            Assert.AreEqual(LearnListState.Ready, LearnRules.State(false, true, new List<SanatanPdf> { Pdf(1) }), "a failed refresh keeps the list");
            Assert.AreEqual(LearnListState.Ready, LearnRules.State(true, false, new List<SanatanPdf> { Pdf(1) }), "the list stays while it reloads");

            var empty = new LearnService(() => Task.FromResult(new SanatanPdfList { pdfs = new List<SanatanPdf>() }), null, null);
            Assert.AreEqual(LearnListState.Empty, LearnRules.State(false, false, Run(empty.Load())));
            var none = new LearnService(() => Task.FromResult<SanatanPdfList>(null), null, null);
            Assert.AreEqual(LearnListState.Empty, LearnRules.State(false, false, Run(none.Load())), "no list = empty, never a crash");
        }

        [Test]
        public void Error_Throws_AndKeepsTheLastList()
        {
            bool fail = false;
            var service = new LearnService(() => fail
                ? Task.FromException<SanatanPdfList>(new ApiException(0, "NETWORK", "offline"))
                : Task.FromResult(new SanatanPdfList { pdfs = new List<SanatanPdf> { Pdf(1) } }), null, null);
            Run(service.Load());
            fail = true;
            var e = Assert.Throws<ApiException>(() => Run(service.Load()));
            Assert.IsTrue(e.IsNetwork);
            Assert.AreEqual(1, service.Last.Count, "the last list stays");
        }

        [Test]
        public void Page_LoadingEmptyErrorAndRetry_AreInTheMarkup()
        {
            var uxml = Source("UI/Resources/Screens/Learn" + Uxml);
            StringAssert.Contains("text=\"#learn.sanatan_pdfs\"", uxml);
            StringAssert.Contains("name=\"loading\" class=\"spark-loader", uxml, "the Spark while it loads");
            StringAssert.Contains("text=\"#learn.empty\"", uxml);
            StringAssert.Contains("text=\"#learn.error\"", uxml);
            StringAssert.Contains("name=\"retry-button\" text=\"#common.try_again\"", uxml);
            StringAssert.Contains("name=\"sabhas-slot\"", uxml, "the place for Sabhas (later)");
            StringAssert.DoesNotContain("soon-card", uxml, "the Coming soon card is gone");
            StringAssert.Contains("<Style src=\"Learn" + Uss + "\" />", uxml);
            var code = Source("Scripts/UI/Screens/LearnScreen" + Cs);
            StringAssert.Contains("public override string TabPage => TabBackground.Learn;", code, "the purple background stays");
            StringAssert.Contains("OnClick(\"retry-button\", Load);", code);
        }

        [Test]
        public void Texts_EnglishAndGujarati()
        {
            var en = JObject.Parse(Source("Localization/en" + Json));
            var gu = JObject.Parse(Source("Localization/gu" + Json));
            Assert.AreEqual("Sanatan PDFs", (string)en["learn.sanatan_pdfs"]);
            Assert.AreEqual("સનાતન PDF", (string)gu["learn.sanatan_pdfs"]);
            Assert.AreEqual("No PDFs yet", (string)en["learn.empty"]);
            Assert.AreEqual("હજુ કોઈ PDF નથી", (string)gu["learn.empty"]);
            foreach (var key in new[] { "learn.error", "learn.pdf_label", "learn.pages", "learn.pages_one", "learn.downloading",
                         "learn.download_failed", "learn.open_failed", "learn.previous", "learn.next" })
            {
                Assert.IsNotNull((string)en[key], key);
                Assert.IsNotNull((string)gu[key], key);
            }
        }

        /// <summary>Gujarati written by us (the two the client gave are not listed): for the client's review.</summary>
        public static readonly string[] GujaratiNeedsClientReview =
        {
            "learn.error", "learn.pages", "learn.pages_one", "learn.downloading", "learn.download_failed", "learn.open_failed",
            "learn.previous", "learn.next",
        };

        // ---- The PDF cache ----

        [Test]
        public void Cache_DownloadedOnce_ThenReused()
        {
            var downloader = new FakeDownloader();
            var library = new PdfLibrary(folder, downloader);
            var pdf = EnFile(1);
            Assert.IsFalse(library.IsCached(pdf));

            var progress = new List<float>();
            var path = Run(library.Ensure(pdf, progress.Add));
            Assert.IsNotNull(path);
            Assert.IsTrue(File.Exists(path));
            Assert.AreEqual(1, downloader.Calls);
            CollectionAssert.AreEqual(new[] { 0.5f, 1f }, progress, "the progress reaches the reader");
            Assert.IsTrue(library.IsCached(pdf));

            Assert.AreEqual(path, Run(library.Ensure(pdf)), "the same file");
            Assert.AreEqual(1, downloader.Calls, "reused: not downloaded again");
            Assert.AreEqual(path, Run(new PdfLibrary(folder, downloader).Ensure(pdf)), "also after an app restart");
            Assert.AreEqual(1, downloader.Calls);
            Assert.IsFalse(File.Exists(path + AudioFileCache.PartSuffix), "no half file left");
        }

        [Test]
        public void Cache_ServerFileChanged_DownloadsAgain_AndDropsTheOldOne()
        {
            var downloader = new FakeDownloader();
            var library = new PdfLibrary(folder, downloader);
            var oldPath = Run(library.Ensure(EnFile(1, version: "v1")));
            var other = Run(library.Ensure(EnFile(2, version: "v1")));

            downloader.Bytes = 20;
            var changed = EnFile(1, version: "v2", size: 20);   // the admin replaced the file: new version and size
            Assert.IsFalse(library.IsCached(changed));
            var newPath = Run(library.Ensure(changed));
            Assert.AreEqual(3, downloader.Calls, "downloaded again");
            Assert.AreNotEqual(oldPath, newPath);
            Assert.IsTrue(File.Exists(newPath));
            Assert.IsFalse(File.Exists(oldPath), "the old version is deleted");
            Assert.IsTrue(File.Exists(other), "other PDFs stay");
        }

        [Test]
        public void Cache_SizeChanged_DownloadsAgain()
        {
            var downloader = new FakeDownloader();
            var library = new PdfLibrary(folder, downloader);
            Run(library.Ensure(EnFile(1, size: 10)));
            downloader.Bytes = 12;
            var resized = EnFile(1, size: 12);   // same version string, but the server's size differs from the file
            Assert.IsFalse(library.IsCached(resized), "a file of the wrong size is not reused");
            Assert.IsNotNull(Run(library.Ensure(resized)));
            Assert.AreEqual(2, downloader.Calls);
            Assert.AreEqual(12, new FileInfo(library.PathFor(resized)).Length);
        }

        [Test]
        public void Cache_FailedOrIncompleteDownload_ReturnsNull_KeepsNothing()
        {
            var downloader = new FakeDownloader { Ok = false };
            var library = new PdfLibrary(folder, downloader);
            Assert.IsNull(Run(library.Ensure(EnFile(1))), "offline / server error");
            downloader.Ok = true;
            downloader.Bytes = 7;
            Assert.IsNull(Run(library.Ensure(EnFile(1, size: 10))), "not the size the server announced");
            Assert.IsFalse(library.IsCached(EnFile(1)));
            Assert.IsFalse(File.Exists(library.PathFor(EnFile(1)) + AudioFileCache.PartSuffix));
            Assert.IsNull(Run(library.Ensure(null)));
        }

        [Test]
        public void Cache_FileNames_ByIdAndVersion()
        {
            Assert.AreNotEqual(LearnRules.PdfFileName(EnFile(1, version: "v1")), LearnRules.PdfFileName(EnFile(1, version: "v2")));
            Assert.AreNotEqual(LearnRules.PdfFileName(EnFile(1)), LearnRules.PdfFileName(EnFile(12)));
            StringAssert.StartsWith(LearnRules.PdfPrefix(1, "en"), LearnRules.PdfFileName(EnFile(1)));
            StringAssert.DoesNotStartWith(LearnRules.PdfPrefix(1, "en"), LearnRules.PdfFileName(EnFile(12)), "pruning PDF 1 never touches PDF 12");
            Assert.AreEqual("ab12", LearnRules.SafeVersion("a/b..1\\2"), "never a path in a file name");
            Assert.IsNull(LearnRules.CoverFileName(Pdf(1)), "no cover");
        }

        // ---- The last page read ----

        [Test]
        public void LastPage_SavedAndRestored_PerPdf()
        {
            var store = new MemoryStore();
            var positions = new ReadingPositions(store);
            PdfFile one = EnFile(1), two = EnFile(2);
            Assert.AreEqual(0, positions.Get(one, 48), "never read: the first page");
            positions.Set(one, 7);
            positions.Set(two, 3);
            Assert.AreEqual(7, new ReadingPositions(store).Get(one, 48), "kept on the device");
            Assert.AreEqual(3, positions.Get(two, 12), "each PDF its own");
            Assert.AreEqual(4, positions.Get(one, 5), "a shorter new file opens on its last page");
            positions.Set(one, -3);
            Assert.AreEqual(0, positions.Get(one, 48));
            store.Set(ReadingPositions.Key(1, "en"), "x");
            Assert.AreEqual(0, positions.Get(one, 48), "a damaged value: the first page");
            Assert.AreEqual(0, positions.Get(null, 48));

            var reader = Source("Scripts/UI/Screens/PdfReaderScreen" + Cs);
            StringAssert.Contains("ShowPage(App.Learn.Positions.Get(pdf, pageCount));", reader, "opens on the last page read");
            StringAssert.Contains("App.Learn.Positions.Set(pdf, current, pageCount);", reader, "every page shown is saved");
            StringAssert.Contains("readonly PdfFile pdf;", reader, "the reader gets one file, never the whole entry");
        }

        // ---- The reader ----

        [Test]
        public void Reader_PageIndicator_AndButtons()
        {
            Assert.AreEqual("3 / 12", LearnRules.PageIndicator(2, 12));
            Assert.AreEqual("12 / 12", LearnRules.PageIndicator(40, 12));
            Assert.AreEqual(string.Empty, LearnRules.PageIndicator(0, 0));
            Assert.IsFalse(LearnRules.HasPrevious(0, 12));
            Assert.IsTrue(LearnRules.HasNext(0, 12));
            Assert.IsFalse(LearnRules.HasNext(11, 12));
            Assert.AreEqual(0, LearnRules.Percent(-1f));
            Assert.AreEqual(57, LearnRules.Percent(0.57f));
            Assert.AreEqual(100, LearnRules.Percent(1.5f));
        }

        [Test]
        public void Reader_SwipeTurns_PinchZooms_DoubleTapResets()
        {
            var g = new PdfGesture { Width = 360, Height = 600 };
            g.Down(1, new Vector2(300, 300), 0f);
            Assert.AreEqual(PdfGesture.Turn.Next, g.Up(1, new Vector2(200, 310)), "left = next");
            g.Down(1, new Vector2(100, 300), 1f);
            Assert.AreEqual(PdfGesture.Turn.Previous, g.Up(1, new Vector2(200, 300)), "right = previous");
            g.Down(1, new Vector2(100, 300), 2f);
            Assert.AreEqual(PdfGesture.Turn.None, g.Up(1, new Vector2(130, 300)), "too short");
            g.Down(1, new Vector2(100, 100), 3f);
            Assert.AreEqual(PdfGesture.Turn.None, g.Up(1, new Vector2(170, 300)), "mostly down: a scroll, not a turn");

            g.Down(1, new Vector2(150, 300), 4f);
            g.Down(2, new Vector2(210, 300), 4.05f);
            g.Move(2, new Vector2(270, 300));   // the fingers twice as far apart
            Assert.AreEqual(2f, g.Zoom, 0.001f);
            g.Move(2, new Vector2(2000, 300));
            Assert.AreEqual(LearnConfig.MaxZoom, g.Zoom, 0.001f, "never more than the maximum");
            Assert.AreEqual(PdfGesture.Turn.None, g.Up(2, new Vector2(2000, 300)), "a pinch never turns the page");
            Assert.AreEqual(PdfGesture.Turn.None, g.Up(1, new Vector2(150, 300)));
            Assert.IsTrue(g.IsZoomed);

            g.Down(1, new Vector2(150, 300), 5f);
            g.Move(1, new Vector2(10000, 300));
            Assert.LessOrEqual(g.Pan.x, (g.Zoom - 1f) * 360 / 2f + 0.001f, "the page never leaves the frame");
            Assert.AreEqual(PdfGesture.Turn.None, g.Up(1, new Vector2(10000, 300)), "zoomed: one finger moves, never turns");

            g.Down(1, new Vector2(150, 300), 6f);
            g.Up(1, new Vector2(150, 300));
            g.Down(1, new Vector2(150, 300), 6.2f);   // double tap
            g.Up(1, new Vector2(150, 300));
            Assert.AreEqual(1f, g.Zoom, "the whole page again");
            Assert.AreEqual(Vector2.zero, g.Pan);
        }

        [Test]
        public void Reader_DownloadProgress_Error_Retry_NoTextField()
        {
            var uxml = Source("UI/Resources/Screens/PdfReader" + Uxml);
            StringAssert.Contains("name=\"progress\"", uxml);
            StringAssert.Contains("name=\"progress-fill\"", uxml);
            StringAssert.Contains("name=\"retry-button\" text=\"#common.try_again\"", uxml);
            StringAssert.Contains("text=\"#learn.previous\"", uxml);
            StringAssert.Contains("text=\"#learn.next\"", uxml);
            StringAssert.Contains("name=\"page-indicator\"", uxml);
            StringAssert.DoesNotContain("ScrollView", uxml, "the page needs the touch: nothing scrolls");
            var code = Source("Scripts/UI/Screens/PdfReaderScreen" + Cs);
            StringAssert.Contains("App.Learn.Pdfs.Ensure(pdf, ShowProgress)", code);
            StringAssert.Contains("Failed(LearnRules.DownloadFailedKey(LearnScreen.Online()));", code);
            StringAssert.Contains("OnClick(\"retry-button\", Start);", code);
            StringAssert.Contains("pages = PdfPages.ForThisDevice();", code);
        }

        [Test]
        public void Reader_AndroidUsesPdfRenderer_AReviewedPlugin()
        {
            var java = File.ReadAllText(Path.Combine(Application.dataPath, "Plugins", "Android", "SatsangPdfRenderer" + ".java"));
            StringAssert.Contains("import android.graphics.pdf.PdfRenderer;", java, "Android's built-in renderer");
            StringAssert.Contains("ParcelFileDescriptor.MODE_READ_ONLY", java);
            StringAssert.DoesNotContain("http", java.Replace("https://", ""), "no network in the plugin");
            var pages = Source("Scripts/UI/Learn/PdfPages" + Cs);
            StringAssert.Contains("org.loyadham.satsangspark.pdf.SatsangPdfRenderer", pages);
            StringAssert.Contains("#if UNITY_ANDROID && !UNITY_EDITOR", pages, "only in an Android player");
        }

        // ---- The Unity Editor: the URL (iPhone and iPad: IosPdfReader30DecTests) ----

        [Test]
        public void EditorFallback_OpensTheUrlOutsideTheApp()
        {
            Assert.AreEqual(PdfOpenMode.External, LearnRules.OpenModeHere, "the Editor (also with the Android target)");
            Assert.AreEqual(PdfOpenMode.External, LearnRules.OpenMode(RuntimePlatform.WindowsEditor));
            Assert.AreEqual(PdfOpenMode.InApp, LearnRules.OpenMode(RuntimePlatform.Android));
            Assert.IsNull(SatsangSpark.UI.PdfPages.ForThisDevice(), "no renderer in the Editor");

            var opened = new List<string>();
            LearnScreen.UrlOpener = opened.Add;
            var pdf = EnFile(1);
            Assert.IsTrue(LearnScreen.OpenOutside(pdf, PdfOpenMode.External));
            CollectionAssert.AreEqual(new[] { pdf.url }, opened);
            Assert.IsFalse(LearnScreen.OpenOutside(pdf, PdfOpenMode.InApp), "a phone: our reader");
            Assert.IsFalse(LearnScreen.OpenOutside(new PdfFile { id = 2 }, PdfOpenMode.External), "no URL: nothing");
            Assert.AreEqual(1, opened.Count);
            StringAssert.Contains("if (OpenOutside(file, LearnRules.OpenModeHere)) return;",
                Source("Scripts/UI/Screens/LearnScreen" + Cs));
        }

        // ---- Gujarati file (files: { en, gu }) ----

        [Test]
        public void GujaratiFile_ParsedFromTheServerAnswer_NullFieldsWhenMissing()
        {
            var json = "{\"pdfs\":[{\"id\":1,\"title\":{\"en\":\"Gita\",\"gu\":null},\"description\":null,\"cover\":null," +
                "\"url\":\"https://example.test/media/learn/pdfs/a\",\"version\":\"en1\",\"mimeType\":\"application/pdf\",\"size\":10,\"pageCount\":48," +
                "\"files\":{\"en\":{\"url\":\"https://example.test/media/learn/pdfs/a\",\"version\":\"en1\",\"mimeType\":\"application/pdf\",\"size\":10,\"pageCount\":48}," +
                "\"gu\":{\"url\":\"https://example.test/media/learn/pdfs/b\",\"version\":\"gu1\",\"mimeType\":\"application/pdf\",\"size\":11,\"pageCount\":52}}}," +
                "{\"id\":2,\"title\":{\"en\":\"Upanishads\",\"gu\":null},\"description\":null,\"cover\":null," +
                "\"url\":\"https://example.test/media/learn/pdfs/c\",\"version\":\"en2\",\"mimeType\":\"application/pdf\",\"size\":20,\"pageCount\":12," +
                "\"files\":{\"en\":{\"url\":\"https://example.test/media/learn/pdfs/c\",\"version\":\"en2\",\"mimeType\":\"application/pdf\",\"size\":20,\"pageCount\":12}," +
                "\"gu\":{\"url\":null,\"version\":null,\"mimeType\":null,\"size\":null,\"pageCount\":null}}}]}";
            var list = ApiClient.Deserialize<SanatanPdfList>(json);
            var shown = LearnRules.Shown(list);
            Assert.AreEqual(2, shown.Count, "an entry without a Gujarati file is still listed");
            Assert.AreEqual(52, shown[0].files.gu.pageCount);
            Assert.IsNull(shown[1].files.gu.url);
            Assert.AreEqual("https://example.test/media/learn/pdfs/b", LearnRules.FileFor(shown[0], "gu").url);
            Assert.AreEqual("https://example.test/media/learn/pdfs/c", LearnRules.FileFor(shown[1], "gu").url, "no Gujarati file: English");
        }

        [Test]
        public void GujaratiUser_GetsTheGujaratiFile_EnglishUserTheEnglishOne()
        {
            var pdf = WithFiles(1, gujaratiFile: true);
            var gu = LearnRules.FileFor(pdf, "gu");
            Assert.AreEqual("gu", gu.language);
            Assert.AreEqual(pdf.files.gu.url, gu.url);
            Assert.AreEqual("gu1", gu.version);
            Assert.AreEqual(11, gu.size);
            Assert.AreEqual(1, gu.id);

            var en = LearnRules.FileFor(pdf, "en");
            Assert.AreEqual("en", en.language);
            Assert.AreEqual(pdf.files.en.url, en.url, "English: always the English file, even when a Gujarati one exists");
            Assert.AreEqual("en", LearnRules.FileFor(pdf, null).language, "unknown language: English");
        }

        [Test]
        public void GujaratiUser_FallsBackToEnglish_WhenThereIsNoGujaratiFile()
        {
            var pdf = WithFiles(1, gujaratiFile: false);
            var file = LearnRules.FileFor(pdf, "gu");
            Assert.AreEqual("en", file.language);
            Assert.AreEqual(pdf.files.en.url, file.url);
            Assert.AreEqual(48, file.pageCount);

            var older = Pdf(2);   // an older server: no files, only the top-level English fields
            var fromTop = LearnRules.FileFor(older, "gu");
            Assert.AreEqual("en", fromTop.language);
            Assert.AreEqual(older.url, fromTop.url);
            Assert.AreEqual(older.size, fromTop.size);
            Assert.IsNull(LearnRules.FileFor(new SanatanPdf { id = 3 }, "gu"), "nothing to open");
            Assert.IsNull(LearnRules.FileFor(null, "gu"));
        }

        [Test]
        public void PageCountOnTheCard_FollowsTheFileThatOpens()
        {
            Loc.Load(Loc.English, Source("Localization/en" + Json));
            Loc.SetLanguage(Loc.English);
            var pdf = WithFiles(1, gujaratiFile: true, enPages: 48, guPages: 52);
            Assert.AreEqual(52, LearnRules.PageCount(pdf, "gu"));
            Assert.AreEqual(48, LearnRules.PageCount(pdf, "en"));
            Assert.AreEqual("52 pages", LearnScreen.Card(pdf, "gu").Q<Label>(className: LearnScreen.CardPagesClass).text);
            Assert.AreEqual("48 pages", LearnScreen.Card(pdf, "en").Q<Label>(className: LearnScreen.CardPagesClass).text);

            var englishOnly = WithFiles(2, gujaratiFile: false, enPages: 12);
            Assert.AreEqual("12 pages", LearnScreen.Card(englishOnly, "gu").Q<Label>(className: LearnScreen.CardPagesClass).text,
                "no Gujarati file: the English file's pages");

            var code = Source("Scripts/UI/Screens/LearnScreen" + Cs);
            StringAssert.Contains("var file = LearnRules.FileFor(pdf, language);", code, "the reader opens the same file");
            StringAssert.Contains("new PdfReaderScreen(file, ", code);
        }

        [Test]
        public void EnglishAndGujaratiFiles_AreCachedSeparately()
        {
            var downloader = new FakeDownloader();
            var library = new PdfLibrary(folder, downloader);
            var pdf = WithFiles(1, gujaratiFile: true);
            PdfFile en = LearnRules.FileFor(pdf, "en"), gu = LearnRules.FileFor(pdf, "gu");
            Assert.AreNotEqual(LearnRules.PdfFileName(en), LearnRules.PdfFileName(gu));
            StringAssert.DoesNotStartWith(LearnRules.PdfPrefix(1, "en"), LearnRules.PdfFileName(gu), "pruning English never touches Gujarati");
            StringAssert.DoesNotStartWith(LearnRules.PdfPrefix(1, "gu"), LearnRules.PdfFileName(en));

            var enPath = Run(library.Ensure(en));
            Assert.IsTrue(library.IsCached(en));
            Assert.IsFalse(library.IsCached(gu), "the English file is never opened for Gujarati");
            downloader.Bytes = 11;
            var guPath = Run(library.Ensure(gu));
            Assert.AreEqual(2, downloader.Calls);
            Assert.AreNotEqual(enPath, guPath);

            gu.version = "gu2";   // the admin replaced the Gujarati file
            var guNew = Run(library.Ensure(gu));
            Assert.IsFalse(File.Exists(guPath), "the old Gujarati version is deleted");
            Assert.IsTrue(File.Exists(guNew));
            Assert.IsTrue(File.Exists(enPath), "the English file stays");
        }

        [Test]
        public void EnglishAndGujaratiFiles_HaveTheirOwnLastPage()
        {
            var store = new MemoryStore();
            var positions = new ReadingPositions(store);
            var pdf = WithFiles(1, gujaratiFile: true);
            PdfFile en = LearnRules.FileFor(pdf, "en"), gu = LearnRules.FileFor(pdf, "gu");
            positions.Set(en, 10);
            Assert.AreEqual(0, positions.Get(gu, 52), "switching to Gujarati: its own last page, not the English one");
            positions.Set(gu, 30);
            Assert.AreEqual(10, positions.Get(en, 48), "switching back: the English page");
            Assert.AreEqual(30, positions.Get(gu, 52));
            Assert.AreNotEqual(ReadingPositions.Key(1, "en"), ReadingPositions.Key(1, "gu"));

            var englishOnly = WithFiles(2, gujaratiFile: false);
            positions.Set(LearnRules.FileFor(englishOnly, "en"), 5);
            Assert.AreEqual(5, positions.Get(LearnRules.FileFor(englishOnly, "gu"), 48),
                "no Gujarati file: a Gujarati reader reads the English file, at its page");
        }

        [Test]
        public void GujaratiFile_NoLogOfTheUrl()
        {
            foreach (var file in new[] { "Scripts/Core/Learn" + Cs, "Scripts/UI/Screens/LearnScreen" + Cs, "Scripts/UI/Screens/PdfReaderScreen" + Cs })
                foreach (var line in Source(file).Split('\n'))
                    if (line.Contains("Debug.Log") || line.Contains("BootLog."))
                        StringAssert.DoesNotContain("url", line.ToLowerInvariant(), file);
        }

        // ---- No reward yet ----

        [Test]
        public void Reading_GivesNoSparksYet()
        {
            foreach (var file in new[] { "Scripts/UI/Screens/LearnScreen" + Cs, "Scripts/UI/Screens/PdfReaderScreen" + Cs, "Scripts/Core/Learn" + Cs })
            {
                var code = Source(file);
                StringAssert.DoesNotContain("App.Sparks", code, file);
                StringAssert.DoesNotContain("BalanceChanged", code, file);
                StringAssert.DoesNotContain("transactionId", code, file);
            }
        }
    }
}
