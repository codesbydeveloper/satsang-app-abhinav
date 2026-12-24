using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Learn tab, Sanatan PDFs polish (24 Dec 2026): the card's reading state from the last page saved on the device (per
    /// PDF and file language: page count / "Continue: page X of Y" + a thin bar / "Finished" + a drawn tick), offline
    /// (a cached PDF opens from the cache, the last loaded list is saved on the device and shown with an "Offline" note,
    /// a PDF that is not cached says it needs the internet the first time). Still no Sparks for reading.
    /// </summary>
    public class LearnPolish24DecTests
    {
        const string Uxml = ".uxml", Cs = ".cs", Json = ".json";
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative)).Replace("\r\n", "\n");

        string folder;

        [SetUp]
        public void SetUp() => folder = Path.Combine(Application.temporaryCachePath, "learn-polish-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            try { if (Directory.Exists(folder)) Directory.Delete(folder, true); } catch (Exception) { /* temp folder */ }
            Loc.Reset();
        }

        static void UseLanguage(string language)
        {
            Loc.Load(language, Source("Localization/" + language + Json));
            Loc.SetLanguage(language);
        }

        static SanatanPdf Pdf(long id, int enPages = 48, int guPages = 52, bool gujaratiFile = true)
        {
            var url = "https://example.test/media/learn/pdfs/" + id;
            return new SanatanPdf
            {
                id = id,
                title = new LearnText { en = "Bhagavad Gita", gu = "ભગવદ્ ગીતા" },
                description = new LearnText { en = "The song of God" },
                url = url, version = "en1", size = 10, pageCount = enPages,
                files = new LearnFiles
                {
                    en = new LearnFile { url = url, version = "en1", mimeType = "application/pdf", size = 10, pageCount = enPages },
                    gu = gujaratiFile
                        ? new LearnFile { url = url + "-gu", version = "gu1", mimeType = "application/pdf", size = 10, pageCount = guPages }
                        : new LearnFile(),
                },
            };
        }

        sealed class FakeDownloader : IPdfDownloader
        {
            public int Calls;
            public bool Ok = true;

            public Task<bool> Download(string url, string path, Action<float> progress)
            {
                Calls++;
                if (Ok) File.WriteAllBytes(path, new byte[10]);
                return Task.FromResult(Ok);
            }
        }

        static T Run<T>(Task<T> task) => task.GetAwaiter().GetResult();

        /// <summary>The card as the list builds it: the file of <paramref name="language"/> and its saved reading state.</summary>
        static Button CardFor(SanatanPdf pdf, string language, ReadingPositions positions)
        {
            var file = LearnRules.FileFor(pdf, language);
            return LearnScreen.Card(pdf, language, positions.ProgressOf(file, file.pageCount));
        }

        static string ProgressText(VisualElement card) => card.Q<Label>(className: LearnScreen.CardProgressTextClass)?.text;

        // ---- The three card states, English and Gujarati ----

        [TestCase("en", "48 pages")]
        [TestCase("gu", "52 પાનાં")]
        public void Card_NotOpened_ShowsThePageCount(string language, string expected)
        {
            UseLanguage(language);
            var card = CardFor(Pdf(1), language, new ReadingPositions(new MemoryStore()));
            Assert.AreEqual(expected, card.Q<Label>(className: LearnScreen.CardPagesClass).text, "as before");
            Assert.IsNull(card.Q(className: LearnScreen.CardProgressClass), "no reading line");
            Assert.IsNull(card.Q(className: LearnScreen.CardBarClass), "no bar");
            Assert.AreEqual(ReadingProgress.None.State, LearnRules.Progress(false, 5, true, 48).State, "never opened = not opened");
        }

        [TestCase("en", "Continue: page 7 of 48", 48)]
        [TestCase("gu", "ચાલુ રાખો: પાનું 7 / 52", 52)]
        public void Card_Opened_ShowsContinue_AndAThinBar(string language, string expected, int total)
        {
            UseLanguage(language);
            var positions = new ReadingPositions(new MemoryStore());
            var pdf = Pdf(1);
            positions.Set(LearnRules.FileFor(pdf, language), 6, total);   // the reader showed page 7

            var card = CardFor(pdf, language, positions);
            Assert.AreEqual(expected, ProgressText(card));
            Assert.IsNull(card.Q<Label>(className: LearnScreen.CardPagesClass), "the reading line replaces the page count");
            Assert.IsFalse(card.Q(className: LearnScreen.CardProgressClass).ClassListContains(LearnScreen.CardFinishedClass));
            var fill = card.Q(className: LearnScreen.CardBarFillClass);
            Assert.IsNotNull(fill, "a thin bar");
            Assert.AreEqual(LengthUnit.Percent, fill.style.width.value.unit);
            Assert.AreEqual(Mathf.FloorToInt(7f * 100f / total), fill.style.width.value.value, 0.001f);
            Assert.IsNull(card.Q(className: LearnScreen.CardTickClass), "no tick while reading");
        }

        [TestCase("en", "Finished")]
        [TestCase("gu", "પૂર્ણ")]
        public void Card_LastPageReached_ShowsFinished_WithADrawnTick(string language, string expected)
        {
            UseLanguage(language);
            var positions = new ReadingPositions(new MemoryStore());
            var pdf = Pdf(1);
            var file = LearnRules.FileFor(pdf, language);
            positions.Set(file, file.pageCount - 1, file.pageCount);   // the last page

            var card = CardFor(pdf, language, positions);
            Assert.AreEqual(expected, ProgressText(card));
            Assert.IsTrue(card.Q(className: LearnScreen.CardProgressClass).ClassListContains(LearnScreen.CardFinishedClass));
            var tick = card.Q(className: LearnScreen.CardTickClass);
            Assert.IsNotNull(tick, "the tick is drawn: no app font has the check mark glyph");
            Assert.IsTrue(tick.ClassListContains("art--check"));
            Assert.IsNull(card.Q(className: LearnScreen.CardBarClass), "finished: no bar");

            positions.Set(file, 3, file.pageCount);   // paged back afterwards
            Assert.AreEqual(expected, ProgressText(CardFor(pdf, language, positions)), "finished stays finished");
        }

        [Test]
        public void States_ArePerPdf_AndPerLanguageFile()
        {
            UseLanguage(Loc.English);
            var positions = new ReadingPositions(new MemoryStore());
            var one = Pdf(1);
            positions.Set(LearnRules.FileFor(one, "en"), 47, 48);
            Assert.AreEqual(ReadingState.Finished, positions.ProgressOf(LearnRules.FileFor(one, "en"), 48).State);
            Assert.AreEqual(ReadingState.NotOpened, positions.ProgressOf(LearnRules.FileFor(one, "gu"), 52).State,
                "the Gujarati file is its own");
            Assert.AreEqual(ReadingState.NotOpened, positions.ProgressOf(LearnRules.FileFor(Pdf(2), "en"), 48).State, "another PDF");

            var englishOnly = Pdf(3, gujaratiFile: false);
            positions.Set(LearnRules.FileFor(englishOnly, "en"), 4, 48);
            Assert.AreEqual(ReadingState.Reading, positions.ProgressOf(LearnRules.FileFor(englishOnly, "gu"), 48).State,
                "no Gujarati file: a Gujarati reader reads the English file and sees its state");
        }

        // ---- The bar's value ----

        [Test]
        public void ProgressBar_Value()
        {
            Assert.AreEqual(25, LearnRules.BarPercent(LearnRules.Progress(true, 0, false, 4)), "page 1 of 4");
            Assert.AreEqual(50, LearnRules.BarPercent(LearnRules.Progress(true, 1, false, 4)), "page 2 of 4");
            Assert.AreEqual(2, LearnRules.BarPercent(LearnRules.Progress(true, 0, false, 48)), "page 1 of 48");
            Assert.AreEqual(100, LearnRules.BarPercent(LearnRules.Progress(true, 3, false, 4)), "the last page = finished");
            Assert.AreEqual(ReadingState.Finished, LearnRules.Progress(true, 3, false, 4).State);
            Assert.AreEqual(ReadingState.Finished, LearnRules.Progress(true, 0, true, 4).State, "reached once");
            Assert.AreEqual(0, LearnRules.BarPercent(ReadingProgress.None));

            var shorter = LearnRules.Progress(true, 40, false, 12);   // a replaced, shorter file
            Assert.AreEqual(ReadingState.Finished, shorter.State, "clamped to its last page");

            var unknown = LearnRules.Progress(true, 2, false, 0);
            Assert.AreEqual(3, unknown.Page);
            Assert.IsFalse(unknown.ShowsBar, "no count: no bar");
            Assert.IsTrue(LearnRules.Progress(true, 2, false, 10).ShowsBar);
            Assert.IsFalse(LearnRules.Progress(true, 9, false, 10).ShowsBar, "finished: no bar");
        }

        [Test]
        public void ProgressText_UnknownCount_UsesTheReadersCount()
        {
            UseLanguage(Loc.English);
            var store = new MemoryStore();
            var positions = new ReadingPositions(store);
            var file = new PdfFile { id = 9, language = "en", url = "https://example.test/media/learn/pdfs/9", pageCount = 0 };

            positions.Set(file, 2);   // a page, no count
            Assert.AreEqual("Continue: page 3", LearnRules.ProgressText(positions.ProgressOf(file, 0)));

            positions.Set(file, 2, 20);   // the reader found 20 pages
            var progress = positions.ProgressOf(file, 0);
            Assert.AreEqual("Continue: page 3 of 20", LearnRules.ProgressText(progress));
            Assert.AreEqual(15, LearnRules.BarPercent(progress));
            Assert.AreEqual(ReadingState.Reading, new ReadingPositions(store).ProgressOf(file, 0).State, "kept on the device");
            Assert.IsNull(LearnRules.ProgressText(ReadingProgress.None), "not opened: the page count stays");

            var reader = Source("Scripts/UI/Screens/PdfReaderScreen" + Cs);
            StringAssert.Contains("App.Learn.Positions.Set(pdf, current, pageCount);", reader, "the reader saves page, count and finished");
            var list = Source("Scripts/UI/Screens/LearnScreen" + Cs);
            StringAssert.Contains("positions?.ProgressOf(file, file?.pageCount ?? 0)", list, "every card gets its file's state");
        }

        // ---- Offline: open from the cache ----

        [Test]
        public void Offline_ACachedPdf_OpensFromTheCache()
        {
            var downloader = new FakeDownloader();
            var library = new PdfLibrary(folder, downloader);
            var file = LearnRules.FileFor(Pdf(1), "gu");
            var path = Run(library.Ensure(file));   // read once while online
            Assert.IsNotNull(path);
            Assert.AreEqual(1, downloader.Calls);

            downloader.Ok = false;   // now offline: every download fails
            Assert.IsNull(LearnScreen.OpenProblem(library, file, PdfOpenMode.InApp, online: false), "cached: no message");
            Assert.AreEqual(path, Run(library.Ensure(file)), "the cached file");
            var restarted = new PdfLibrary(folder, downloader);
            Assert.IsNull(LearnScreen.OpenProblem(restarted, file, PdfOpenMode.InApp, online: false), "after an app restart too");
            Assert.AreEqual(path, Run(restarted.Ensure(file)));
            Assert.AreEqual(1, downloader.Calls, "no download was tried");
        }

        // ---- Offline: not cached ----

        [Test]
        public void Offline_NotCached_SaysItNeedsTheInternetTheFirstTime()
        {
            var library = new PdfLibrary(folder, new FakeDownloader { Ok = false });
            var file = LearnRules.FileFor(Pdf(1), "en");
            Assert.AreEqual("learn.needs_internet", LearnScreen.OpenProblem(library, file, PdfOpenMode.InApp, online: false));
            Assert.AreEqual("learn.needs_internet", LearnScreen.OpenProblem(library, file, PdfOpenMode.External, online: false),
                "the system viewer opens the URL: it always needs the internet");
            Assert.IsNull(LearnScreen.OpenProblem(library, file, PdfOpenMode.InApp, online: true), "online: it downloads");
            Assert.IsNull(LearnScreen.OpenProblem(library, file, PdfOpenMode.External, online: true));
            Assert.AreEqual("learn.needs_internet", LearnRules.DownloadFailedKey(online: false), "the reader, offline");
            Assert.AreEqual("learn.download_failed", LearnRules.DownloadFailedKey(online: true), "the reader, online: the general message");

            UseLanguage(Loc.English);
            StringAssert.Contains("internet the first time", Loc.Get("learn.needs_internet"));
            UseLanguage(Loc.Gujarati);
            StringAssert.Contains("પહેલી વાર", Loc.Get("learn.needs_internet"));

            var list = Source("Scripts/UI/Screens/LearnScreen" + Cs);
            StringAssert.Contains("var problem = OpenProblem(App.Learn.Pdfs, file, LearnRules.OpenModeHere, Online());", list);
            StringAssert.Contains("App.Shell.Toast(Loc.Get(problem));", list);
            var reader = Source("Scripts/UI/Screens/PdfReaderScreen" + Cs);
            StringAssert.Contains("Failed(LearnRules.DownloadFailedKey(LearnScreen.Online()));", reader);
        }

        // ---- Offline: the last loaded list ----

        [Test]
        public void Offline_ShowsTheLastLoadedList_WithTheOfflineNote()
        {
            var store = new MemoryStore();
            var online = new LearnService(() => Task.FromResult(new SanatanPdfList { pdfs = new List<SanatanPdf> { Pdf(1), Pdf(2) } }),
                null, null, store);
            Run(online.Load());
            Assert.IsNotNull(store.Get(LearnService.SavedKey), "saved on the device");

            // An app restart without internet: the server cannot answer.
            var offline = new LearnService(() => Task.FromException<SanatanPdfList>(new ApiException(0, "NETWORK", "offline")),
                null, null, store);
            Assert.Throws<ApiException>(() => Run(offline.Load()));
            Assert.IsNull(offline.Last, "nothing from the server this session");
            var shown = offline.LastOrSaved;
            CollectionAssert.AreEqual(new long[] { 1, 2 }, shown.Select(p => p.id).ToArray(), "the last list, in its order");
            Assert.AreEqual("https://example.test/media/learn/pdfs/1-gu", LearnRules.FileFor(shown[0], "gu").url,
                "the files are kept, so the cached ones open");
            Assert.AreEqual(LearnListState.Ready, LearnRules.State(false, true, shown));
            Assert.IsTrue(LearnRules.ShowsOfflineNote(true, shown), "with the Offline note");
            Assert.IsFalse(LearnRules.ShowsOfflineNote(false, shown), "loaded: no note");
            Assert.IsFalse(LearnRules.ShowsOfflineNote(true, null), "nothing saved: the error card, no note");
            Assert.AreEqual(LearnListState.Error, LearnRules.State(false, true, new LearnService(() => null, null, null, new MemoryStore()).LastOrSaved));

            var refreshed = new LearnService(() => Task.FromResult(new SanatanPdfList { pdfs = new List<SanatanPdf> { Pdf(3) } }), null, null, store);
            Run(refreshed.Load());
            CollectionAssert.AreEqual(new long[] { 3 }, new LearnService(null, null, null, store).Saved().Select(p => p.id).ToArray(),
                "a new list replaces the saved one");

            store.Set(LearnService.SavedKey, "{not json");
            LogAssert.Expect(LogType.Warning, new Regex("^Learn: saved list unreadable"));
            Assert.IsNull(new LearnService(null, null, null, store).Saved(), "a damaged value: nothing, never a crash");
        }

        [Test]
        public void Offline_NoteAndSavedList_AreWired()
        {
            var uxml = Source("UI/Resources/Screens/Learn" + Uxml);
            StringAssert.Contains("<SatsangSpark.UI.StartsHidden name=\"offline-note\"", uxml);
            StringAssert.Contains("text=\"#learn.offline\"", uxml);
            var list = Source("Scripts/UI/Screens/LearnScreen" + Cs);
            StringAssert.Contains("pdfs = App?.Learn?.LastOrSaved;", list, "the saved list shows at once");
            StringAssert.Contains("pdfs = pdfs ?? App.Learn.Saved();", list, "a failed load falls back to it");
            StringAssert.Contains("Show(offlineNote, !busy && LearnRules.ShowsOfflineNote(failed, pdfs));", list);
            StringAssert.Contains("new ReadingPositions(prefs), prefs);", Source("Scripts/Core/AppBootstrap" + Cs),
                "the public list in plain prefs");
        }

        // ---- Texts ----

        [Test]
        public void Texts_EnglishAndGujarati()
        {
            var en = JObject.Parse(Source("Localization/en" + Json));
            var gu = JObject.Parse(Source("Localization/gu" + Json));
            Assert.AreEqual("Continue: page {0} of {1}", (string)en["learn.continue"]);
            Assert.AreEqual("ચાલુ રાખો: પાનું {0} / {1}", (string)gu["learn.continue"]);
            Assert.AreEqual("Finished", (string)en["learn.finished"]);
            Assert.AreEqual("પૂર્ણ", (string)gu["learn.finished"]);
            Assert.AreEqual("Offline", (string)en["learn.offline"]);
            foreach (var key in new[] { "learn.continue_page", "learn.offline", "learn.needs_internet" })
            {
                Assert.IsNotNull((string)en[key], key);
                Assert.IsNotNull((string)gu[key], key);
            }
            foreach (var key in new[] { "learn.continue", "learn.continue_page", "learn.finished", "learn.offline", "learn.needs_internet" })
            {
                StringAssert.DoesNotContain("\u2713", (string)en[key], "no font has the check mark: it is drawn");
                StringAssert.DoesNotContain("\u2713", (string)gu[key]);
            }
        }

        /// <summary>Gujarati written by us (the two the client gave, continue and finished, are not listed): for the client's review.</summary>
        public static readonly string[] GujaratiNeedsClientReview = { "learn.continue_page", "learn.offline", "learn.needs_internet" };

        // ---- Still no Sparks, nothing private logged ----

        [Test]
        public void NoSparks_AndNoUrlInLogs()
        {
            foreach (var file in new[] { "Scripts/UI/Screens/LearnScreen" + Cs, "Scripts/UI/Screens/PdfReaderScreen" + Cs, "Scripts/Core/Learn" + Cs })
            {
                var code = Source(file);
                StringAssert.DoesNotContain("App.Sparks", code, file);
                StringAssert.DoesNotContain("BalanceChanged", code, file);
                foreach (var line in code.Split('\n'))
                    if (line.Contains("Debug.Log") || line.Contains("BootLog."))
                    {
                        StringAssert.DoesNotContain("url", line.ToLowerInvariant(), file);
                        StringAssert.DoesNotContain("json", line.ToLowerInvariant().Replace("jsonconvert", ""), file);
                    }
            }
        }
    }
}
