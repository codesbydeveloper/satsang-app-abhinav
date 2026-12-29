using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Networking;
using SatsangSpark.UI.Screens;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Learn part 3 (29 Dec 2026; backend migration 046): reading progress to the server (throttled, queued offline), the
    /// server's state on the cards, the Sparks message only for FULL, the quiz lock, nothing in Explore.
    /// </summary>
    public class LearnProgress29DecTests
    {
        const string Json = ".json", Cs = ".cs", Uxml = ".uxml";

        /// <summary>Written by us: the client reviews it (the lock text is the client's).</summary>
        public static readonly string[] GujaratiNeedsClientReview = { "learn.daily_cap" };

        static string Source(string relative) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "_Project", relative)).Replace("\r\n", "\n");

        sealed class FakeApi : ILearnProgressApi
        {
            public readonly List<string> Calls = new List<string>();
            public Exception Error;
            public string Reason;
            public int Sparks;
            public bool Finished, Locked;
            public LearnProgressAnswer Mine = new LearnProgressAnswer();
            public TaskCompletionSource<PdfProgressAnswer> Wait;

            public Task<PdfProgressAnswer> ReportPdfProgress(long id, string language, int page)
            {
                Calls.Add("pdf " + id + " " + language + " " + page);
                if (Error != null) return Task.FromException<PdfProgressAnswer>(Error);
                if (Wait != null) return Wait.Task;
                return Task.FromResult(new PdfProgressAnswer
                {
                    pdfId = id, language = language, reason = Reason, sparksEarned = Sparks,
                    progress = new PdfProgressJson { lastPage = page, maxPage = page, pageCount = 48, finished = Finished },
                    balance = new SparksBalance { balance = 145 },
                });
            }

            public Task<SabhaProgressAnswer> ReportSabhaProgress(long id, int? blockIndex)
            {
                Calls.Add("sabha " + id + " " + (blockIndex?.ToString() ?? "opened"));
                if (Error != null) return Task.FromException<SabhaProgressAnswer>(Error);
                return Task.FromResult(new SabhaProgressAnswer
                {
                    sabhaId = id, reason = Reason, sparksEarned = Sparks, quizLocked = Locked,
                    progress = new SabhaProgressJson { maxBlockIndex = blockIndex, blockCount = 5, finished = Finished },
                });
            }

            public Task<LearnProgressAnswer> GetLearnProgress()
            {
                Calls.Add("get");
                return Error != null ? Task.FromException<LearnProgressAnswer>(Error) : Task.FromResult(Mine);
            }
        }

        FakeApi api;
        MemoryStore store;
        long playing;
        DateTime now;
        LearnProgressService service;
        List<string> shown;

        [SetUp]
        public void SetUp()
        {
            api = new FakeApi();
            store = new MemoryStore();
            playing = 7;
            now = new DateTime(2026, 12, 29, 12, 0, 0, DateTimeKind.Utc);
            shown = new List<string>();
            service = Create();
        }

        LearnProgressService Create()
        {
            var s = new LearnProgressService(api, store, () => playing, () => now);
            s.Rewarded += (note, sparks) => shown.Add(note + " " + sparks);
            return s;
        }

        static PdfFile File1(string language = "en", string scope = null) =>
            new PdfFile { id = 1, language = language, scope = scope, pageCount = 48 };

        static ApiException Offline => new ApiException(0, "NETWORK", "offline");

        static void Run(Task task) => task.GetAwaiter().GetResult();

        void TickAfter(double seconds, bool online = true)
        {
            now = now.AddSeconds(seconds);
            service.Tick(online);
        }

        // ---- PDFs: throttled ----

        [Test]
        public void Pdf_SwipesAreSentAtMostEveryFewSeconds_AndWhenClosed()
        {
            service.PdfPage(File1(), 0, 48);
            CollectionAssert.IsEmpty(api.Calls, "a swipe itself sends nothing");
            TickAfter(1);
            CollectionAssert.AreEqual(new[] { "pdf 1 en 1" }, api.Calls);

            for (int page = 1; page <= 3; page++)
            {
                service.PdfPage(File1(), page, 48);
                TickAfter(1);
            }
            Assert.AreEqual(1, api.Calls.Count, "three swipes within the pause");
            TickAfter(1);
            Assert.AreEqual("pdf 1 en 4", api.Calls.Last(), "one report with the newest page");
            Assert.AreEqual(2, api.Calls.Count);

            service.PdfPage(File1("gu"), 9, 48);
            Run(service.Flush());
            Assert.AreEqual("pdf 1 gu 10", api.Calls.Last(), "closing sends at once, with the file's language");
            TickAfter(60);
            Assert.AreEqual(3, api.Calls.Count, "nothing waits: nothing is sent");
        }

        [Test]
        public void Pdf_LastPageReachedForAMoment_StillCounts()
        {
            service.PdfPage(File1(), 47, 48);
            service.PdfPage(File1(), 2, 48);
            Run(service.Flush());
            CollectionAssert.AreEqual(new[] { "pdf 1 en 48", "pdf 1 en 3" }, api.Calls, "the furthest page, then the page to continue from");
            Assert.AreEqual(0, service.Pending);
        }

        [Test]
        public void Pdf_ASwipeWhileAReportIsOnItsWay_IsNotLost()
        {
            api.Wait = new TaskCompletionSource<PdfProgressAnswer>();
            service.PdfPage(File1(), 4, 48);
            var run = service.Flush();
            service.PdfPage(File1(), 5, 48);
            var wait = api.Wait;
            api.Wait = null;
            wait.SetResult(new PdfProgressAnswer());
            Run(run);
            Assert.AreEqual(1, service.Pending);
            Run(service.Flush());
            Assert.AreEqual("pdf 1 en 6", api.Calls.Last());
        }

        [Test]
        public void SabhaPdfBlock_IsNeverReportedAsASanatanPdf()
        {
            service.PdfPage(File1(scope: SabhaRules.PdfScope), 3, 48);
            Assert.AreEqual(0, service.Pending);
        }

        // ---- Sabhas ----

        [Test]
        public void Sabha_OpenedAtOnce_ThenTheFurthestBlock()
        {
            service.SabhaOpened(3);
            CollectionAssert.AreEqual(new[] { "sabha 3 opened" }, api.Calls);
            service.SabhaRead(3, 1, 5);
            service.SabhaRead(3, 2, 5);
            TickAfter(1);
            Assert.AreEqual(1, api.Calls.Count, "debounced");
            TickAfter(4);
            CollectionAssert.AreEqual(new[] { "sabha 3 opened", "sabha 3 2" }, api.Calls);

            var reading = new SabhaReading();
            Assert.IsFalse(reading.Reach(-1), "nothing read yet");
            Assert.IsTrue(reading.Reach(2));
            Assert.IsFalse(reading.Reach(1), "scrolling back");
            Assert.IsFalse(reading.Reach(2));
            Assert.IsTrue(reading.Reach(4));
        }

        [Test]
        public void FurthestBlock_ItsEndIsOnScreen_HiddenBlocksCountAsPassed()
        {
            var bottoms = new List<float> { 200, 500, 900 };
            Assert.AreEqual(-1, LearnProgressRules.FurthestShown(bottoms, 150));
            Assert.AreEqual(1, LearnProgressRules.FurthestShown(bottoms, 640));
            Assert.AreEqual(2, LearnProgressRules.FurthestShown(bottoms, 895), "a few dp of rounding");
            Assert.AreEqual(0, LearnProgressRules.FurthestShown(new List<float> { 200, float.NaN, 300 }, 640), "not laid out yet");
            Assert.AreEqual(-1, LearnProgressRules.FurthestShown(null, 640));

            var all = Enumerable.Range(0, 6).Select(i => new SabhaBlock { id = i }).ToList();
            var visible = new List<SabhaBlock> { all[0], all[2], all[4] };   // 1, 3 and 5 are not shown by this app
            Assert.AreEqual(1, LearnProgressRules.ServerIndex(all, visible, 0));
            Assert.AreEqual(3, LearnProgressRules.ServerIndex(all, visible, 1));
            Assert.AreEqual(5, LearnProgressRules.ServerIndex(all, visible, 2), "the end of the page finishes the Sabha");
            Assert.AreEqual(-1, LearnProgressRules.ServerIndex(all, visible, -1));
        }

        // ---- the cards ----

        [Test]
        public void Cards_TheServerWins_ThisDeviceWhenItKnowsNothing()
        {
            var local = new ReadingProgress(ReadingState.Reading, 3, 48);
            Assert.AreEqual(3, service.PdfState(File1(), local).Page, "nothing from the server: this device");
            Assert.IsNull(service.PageToOpen(File1()));
            Assert.AreEqual(SabhaProgress.Finished, service.SabhaState(3, SabhaProgress.Finished));

            api.Mine = ApiClient.Deserialize<LearnProgressAnswer>(@"{ ""profileId"": 7,
                ""pdfs"": [ { ""pdfId"": 1, ""finished"": true, ""languages"": {
                    ""en"": { ""lastPage"": 12, ""maxPage"": 20, ""pageCount"": 48, ""finished"": false },
                    ""gu"": { ""lastPage"": 5, ""maxPage"": 52, ""pageCount"": 52, ""finished"": true } } } ],
                ""sabhas"": [ { ""sabhaId"": 3, ""maxBlockIndex"": 1, ""blockCount"": 5, ""finished"": false },
                              { ""sabhaId"": 4, ""maxBlockIndex"": 4, ""blockCount"": 5, ""finished"": true } ] }");
            Assert.IsTrue(service.Load().GetAwaiter().GetResult());
            Assert.AreEqual(12, service.PdfState(File1(), local).Page);
            Assert.AreEqual(11, service.PageToOpen(File1()), "from 0");
            Assert.AreEqual(ReadingState.Finished, service.PdfState(File1("gu"), local).State, "each language its own");
            Assert.AreEqual(SabhaProgress.InProgress, service.SabhaState(3, SabhaProgress.Finished));
            Assert.AreEqual(SabhaProgress.Finished, service.SabhaState(4, SabhaProgress.NotOpened));

            api.Error = Offline;
            service = Create();   // a restart without internet
            Assert.IsFalse(service.Load().GetAwaiter().GetResult());
            Assert.AreEqual(12, service.PdfState(File1(), local).Page, "the last loaded copy");
            service.PdfPage(File1(), 19, 48);
            Assert.AreEqual(20, service.PdfState(File1(), local).Page, "read offline: newer than the server's copy");
            playing = 8;
            Assert.AreEqual(3, service.PdfState(File1(), local).Page, "another profile never sees it");
        }

        [Test]
        public void LastPage_IsKeptPerProfile()
        {
            long reader = 7;
            var positions = new ReadingPositions(new MemoryStore()) { Viewer = () => reader };
            positions.Set(File1(), 47, 48);
            reader = 8;
            Assert.AreEqual(0, positions.Get(File1(), 48), "a brother or sister starts on page 1, never on the last page");
            Assert.IsFalse(positions.Opened(File1()));
            reader = 7;
            Assert.AreEqual(47, positions.Get(File1(), 48));
            StringAssert.Contains("Context.Learn.Positions.Viewer = () => auth.SabhaViewer;", Source("Scripts/Core/AppBootstrap" + Cs));
        }

        // ---- Sparks ----

        [TestCase("FULL", 5, LearnNote.Sparks)]
        [TestCase("FULL", 0, LearnNote.None)]
        [TestCase("ALREADY_EARNED", 0, LearnNote.None)]
        [TestCase("NO_REWARD_SET", 0, LearnNote.None)]
        [TestCase("DAILY_CAP", 0, LearnNote.DailyCap)]
        [TestCase(null, 0, LearnNote.None)]
        [TestCase("SOMETHING_NEW", 5, LearnNote.None)]
        public void SparksMessage_OnlyForFull(string reason, int sparks, LearnNote expected) =>
            Assert.AreEqual(expected, LearnProgressRules.NoteOf(reason, sparks));

        [Test]
        public void Sparks_TheServersNumberAndBalance_ForTheProfileThatRead()
        {
            SparksBalance balance = null;
            service.BalanceChanged += b => balance = b;
            api.Reason = "FULL";
            api.Sparks = 5;
            service.PdfPage(File1(), 47, 48);
            Run(service.Flush());
            CollectionAssert.AreEqual(new[] { "Sparks 5" }, shown);
            Assert.AreEqual(7, balance.profileId);
            Assert.AreEqual(145, balance.balance);

            api.Reason = "DAILY_CAP";
            api.Sparks = 0;
            foreach (var sabha in new long[] { 3, 4 }) service.SabhaOpened(sabha);
            CollectionAssert.AreEqual(new[] { "Sparks 5", "DailyCap 0" }, shown, "the limit note once");
        }

        // ---- the quiz lock ----

        [Test]
        public void QuizLock_UntilTheServersAnswerUnlocks()
        {
            var sabha = new Sabha { id = 3, quizLocked = true, quiz = new SabhaQuiz { groupId = 1 } };
            Assert.IsTrue(SabhaRules.QuizLocked(sabha, false, null));
            Assert.IsFalse(SabhaRules.QuizLocked(sabha, false, false), "a report's answer wins over the loaded copy");
            Assert.IsFalse(SabhaRules.QuizLocked(sabha, true, null), "Explore: the button leads to sign-up");
            Assert.IsFalse(SabhaRules.QuizLocked(new Sabha { quizLocked = true }, false, null), "no quiz, no lock");

            var answers = new List<bool>();
            service.SabhaReported += (profile, answer) => answers.Add(answer.quizLocked);
            api.Locked = true;
            service.SabhaOpened(3);
            api.Locked = false;
            api.Finished = true;
            service.SabhaRead(3, 4, 5);
            Run(service.Flush());
            CollectionAssert.AreEqual(new[] { true, false }, answers);
            Assert.AreEqual(SabhaProgress.Finished, service.SabhaState(3, SabhaProgress.NotOpened));

            var code = Source("Scripts/UI/Screens/SabhaDetailScreen" + Cs);
            StringAssert.Contains("App.LearnProgress.SabhaReported += OnReported;", code);
            StringAssert.Contains("App.LearnProgress.SabhaReported -= OnReported;", code);
            StringAssert.Contains("name=\"quiz-locked\"", Source("UI/Resources/Screens/SabhaDetail" + Uxml));
        }

        [Test]
        public void QuizLock_SavedCopyIsUnlockedToo()
        {
            var kept = new MemoryStore();
            var source = new OneSabha();
            var sabhas = new SabhaService(source, null, kept, () => playing);
            Run(sabhas.LoadSabha(3));
            sabhas.SetQuizLocked(8, 3, false);
            Assert.IsTrue(sabhas.SavedSabha(3).quizLocked, "another profile's answer");
            sabhas.SetQuizLocked(7, 3, false);
            Assert.IsFalse(new SabhaService(source, null, kept, () => playing).SavedSabha(3).quizLocked);
        }

        sealed class OneSabha : ISabhaSource
        {
            public Task<SabhaList> Load() => Task.FromResult(new SabhaList());
            public Task<Sabha> LoadOne(long id) => Task.FromResult(new Sabha { id = id, quizLocked = true, blocks = new List<SabhaBlock>() });
        }

        [Test]
        public void QuizStart_SabhaNotFinished_SaysTheSame()
        {
            var problem = QuizErrors.Of(new ApiException(403, "SABHA_NOT_FINISHED", "x"));
            Assert.AreEqual(QuizProblem.SabhaNotFinished, problem);
            Assert.AreEqual("learn.sabha_quiz_locked", QuizErrors.KeyFor(problem));
            Assert.IsFalse(QuizErrors.CanRetry(problem));
        }

        // ---- Explore ----

        [Test]
        public void Explore_SendsAndKeepsNothing()
        {
            playing = 0;
            service.PdfPage(File1(), 47, 48);
            service.SabhaOpened(3);
            service.SabhaRead(3, 4, 5);
            TickAfter(10);
            Run(service.Flush());
            Assert.IsFalse(service.Load().GetAwaiter().GetResult());
            CollectionAssert.IsEmpty(api.Calls);
            CollectionAssert.IsEmpty(shown);
            CollectionAssert.IsEmpty(store.Values);
        }

        // ---- the offline queue ----

        [Test]
        public void Offline_Waits_AlsoOverARestart_AndIsSentWhenBack()
        {
            api.Error = Offline;
            service.SabhaOpened(3);
            service.SabhaRead(3, 4, 5);
            service.PdfPage(File1(), 47, 48);
            Assert.AreEqual(2, service.Pending);
            service = Create();
            Assert.AreEqual(2, service.Pending, "kept on the device");
            Assert.AreEqual(SabhaProgress.Finished, service.SabhaState(3, SabhaProgress.NotOpened));

            api.Calls.Clear();
            TickAfter(60, online: false);
            CollectionAssert.IsEmpty(api.Calls);
            api.Error = null;
            TickAfter(1);
            CollectionAssert.AreEqual(new[] { "sabha 3 4", "pdf 1 en 48" }, api.Calls);
            Assert.AreEqual(0, service.Pending);
            Assert.IsNull(store.Get(LearnProgressService.QueueKey));
        }

        [Test]
        public void ServerTrouble_IsTriedAgainLater_ARefusalIsDropped()
        {
            api.Error = new ApiException(503, "ERROR", "x");
            service.SabhaRead(3, 4, 5);
            TickAfter(1);
            TickAfter(5);
            Assert.AreEqual(1, api.Calls.Count, "a pause after a failure");
            TickAfter(LearnProgressService.RetrySeconds);
            Assert.AreEqual(2, api.Calls.Count);
            Assert.AreEqual(1, service.Pending);

            foreach (var code in new[] { "PROFILE_NOT_ACTIVE", "SABHA_NOT_FOUND" })
                Assert.AreEqual(code == "PROFILE_NOT_ACTIVE", LearnProgressRules.KeepsReport(new ApiException(code == "SABHA_NOT_FOUND" ? 404 : 403, code, "x")), code);
        }

        [Test]
        public void Queue_OnlyForTheProfileThatPlays_ClearedAtLogOut()
        {
            api.Error = Offline;
            service.SabhaRead(3, 4, 5);
            api.Error = null;
            playing = 8;
            Run(service.Flush());
            CollectionAssert.IsEmpty(api.Calls, "never credited to a brother or sister");
            playing = 7;
            Run(service.BeginSwitch());
            Assert.AreEqual(1, api.Calls.Count, "sent before the switch");
            service.SabhaRead(3, 4, 5);
            Run(service.Flush());
            Assert.AreEqual(1, api.Calls.Count, "held while switching");
            service.EndSwitch();

            service.Clear();
            Assert.AreEqual(0, service.Pending);
            CollectionAssert.IsEmpty(store.Values);
            var app = Source("Scripts/Core/AppServices" + Cs);
            StringAssert.Contains("LearnProgress?.Clear();", app);
            StringAssert.Contains("await LearnProgress.BeginSwitch();", app);
        }

        // ---- wiring, texts, logging ----

        [Test]
        public void Screens_ReportAndLoad()
        {
            var reader = Source("Scripts/UI/Screens/PdfReaderScreen" + Cs);
            StringAssert.Contains("App.LearnProgress?.PdfPage(pdf, current, pageCount);", reader);
            StringAssert.Contains("App?.LearnProgress?.Flush();", reader);
            var learn = Source("Scripts/UI/Screens/LearnScreen" + Cs);
            StringAssert.Contains("App.LearnProgress.Load()", learn);
            StringAssert.Contains("App?.LearnProgress?.PdfState(file, local) ?? local", learn);
            StringAssert.Contains("App.LearnProgress?.SabhaState(item.id, local) ?? local", learn);
            var boot = Source("Scripts/Core/AppBootstrap" + Cs);
            StringAssert.Contains("new LearnProgressService(auth, new SecureKeyValueStore(secure), () => auth.SabhaViewer)", boot);
            StringAssert.Contains("Context.LearnProgress?.Tick(", boot);
            var auth = Source("Scripts/Networking/AuthService" + Cs);
            StringAssert.Contains("\"/progress\", new { language, page })", auth);
            Assert.AreEqual("{\"language\":\"gu\",\"page\":3}", ApiClient.Serialize(new { language = "gu", page = 3 }));
        }

        [Test]
        public void Texts_EnglishAndGujarati()
        {
            JObject en = JObject.Parse(Source("Localization/en" + Json)), gu = JObject.Parse(Source("Localization/gu" + Json));
            Assert.AreEqual("Finish this Sabha to unlock the quiz", (string)en["learn.sabha_quiz_locked"]);
            Assert.AreEqual("ક્વિઝ ખોલવા આ સભા પૂરી કરો", (string)gu["learn.sabha_quiz_locked"]);
            Assert.AreEqual("Daily Learn Sparks limit reached", (string)en["learn.daily_cap"]);
            foreach (var key in GujaratiNeedsClientReview) Assert.IsFalse(string.IsNullOrWhiteSpace((string)gu[key]), key);
        }

        [Test]
        public void SafeLogging_OnlyStatusAndErrorCode()
        {
            var lines = Source("Scripts/Core/LearnProgress" + Cs).Split('\n').Where(l => l.Contains("Debug.Log")).ToList();
            Assert.IsNotEmpty(lines);
            foreach (var line in lines)
                foreach (var word in new[] { "profile", "report.", ".id", "page", "Message" })
                    StringAssert.DoesNotContain(word, line);
        }
    }
}
