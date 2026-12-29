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
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// A child's progress in the parent area (29 Dec 2026; backend docs/postman-parent-report): the Progress button only in
    /// the parent's own session, tiles and chart from the server's numbers, the Quizzes / Learn / Puzzles tabs with data,
    /// empty and error, "Load more", titles in the child's content language, days as New York game days.
    /// </summary>
    public class ChildProgress29DecTests
    {
        const string Json = ".json", Cs = ".cs", Uxml = ".uxml";

        /// <summary>Written by us in Gujarati: for the client's review (MILESTONES).</summary>
        public static IEnumerable<string> GujaratiNeedsClientReview =>
            Strings("gu").Properties().Select(p => p.Name).Where(k => k.StartsWith("child_progress.", StringComparison.Ordinal));

        static string Source(string relative) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "_Project", relative)).Replace("\r\n", "\n");
        static JObject Strings(string language) => JObject.Parse(Source("Localization/" + language + Json));

        sealed class FakeAccount : IAccountApi
        {
            public AuthResponse Current { get; set; }
            public Task<ProfileView> UpdateProfile(long profileId, ProfilePatch patch) => Task.FromResult<ProfileView>(null);
            public Task<AccountView> UpdateAccount(AccountPatch patch) => Task.FromResult(Current.account);
        }

        sealed class FakeApi : IChildProgressApi
        {
            public ChildSummary Summary = new ChildSummary();
            public ChildActivity Activity = new ChildActivity { days = new List<ActivityDay>() };
            public Dictionary<int, ChildQuizPage> QuizPages = new Dictionary<int, ChildQuizPage>();
            public Dictionary<int, ChildLearnPage> LearnPages = new Dictionary<int, ChildLearnPage>();
            public ChildPuzzles Puzzles = new ChildPuzzles();
            public ApiException Error;   // thrown by every call while set
            public readonly List<string> Calls = new List<string>();

            Task<T> Answer<T>(string call, T value)
            {
                Calls.Add(call);
                return Error != null ? Task.FromException<T>(Error) : Task.FromResult(value);
            }

            public Task<ChildSummary> GetChildSummary(long id) => Answer("summary " + id, Summary);
            public Task<ChildActivity> GetActivity(long id, int days) => Answer("activity " + id + " " + days, Activity);
            public Task<ChildQuizPage> GetChildQuizzes(long id, int page, int size) =>
                Answer("quizzes " + id + " " + page, QuizPages.TryGetValue(page, out var p) ? p : new ChildQuizPage { page = page });
            public Task<ChildLearnPage> GetChildLearn(long id, int page, int size) =>
                Answer("learn " + id + " " + page, LearnPages.TryGetValue(page, out var p) ? p : new ChildLearnPage { page = page });
            public Task<ChildPuzzles> GetChildPuzzles(long id) => Answer("puzzles " + id, Puzzles);
        }

        [SetUp]
        public void SetUp()
        {
            Loc.Reset();
            foreach (var language in new[] { Loc.English, Loc.Gujarati }) Loc.Load(language, Source("Localization/" + language + Json));
            Loc.SetLanguage(Loc.English);
        }

        [TearDown]
        public void TearDown() => Loc.Reset();

        static ProfileView Child(string content = "en") =>
            new ProfileView { id = 12, username = "little_ram", isChild = true, mode = "satsang", language = "en", contentLanguage = content };

        static AppServices App(string accountType, long? active, ProfileView profile)
        {
            var settings = new UserSettings(new MemoryStore(), new FakeAccount
            {
                Current = new AuthResponse
                {
                    account = new AccountView { id = 1, accountType = accountType, parentPinSet = true },
                    profiles = new List<ProfileView> { profile },
                    activeProfileId = active,
                },
            });
            var client = new ApiClient(new MemoryTokenStore());
            return new AppServices(client, new AuthService(client), null, settings, null, null);
        }

        /// <summary>The real screen in the parent area, with the fake server's answers.</summary>
        static ChildProgressScreen Open(FakeApi api, string content = "en")
        {
            var child = Child(content);
            var screen = new ChildProgressScreen(child, api);
            new ScreenManager(new VisualElement(), App("parent", null, child)).Push(screen);
            return screen;
        }

        static bool Shown(ChildProgressScreen screen, string name)
        {
            var element = screen.Root.Q<VisualElement>(name);
            Assert.IsNotNull(element, name);
            for (var e = element; e != null && e != screen.Root; e = e.parent)
                if (e.style.display.keyword == StyleKeyword.Undefined && e.style.display.value == DisplayStyle.None) return false;
            return true;
        }

        static string Text(ChildProgressScreen screen, string name) => screen.Root.Q<Label>(name).text;

        static string AllText(ChildProgressScreen screen, string name) =>
            string.Join("\n", screen.Root.Q<VisualElement>(name).Query<Label>().ToList().Select(l => l.text));

        static ChildQuizResult Quiz(int n, string en = "Sabha 1-10", string gu = null, int sparks = 20) => new ChildQuizResult
        {
            sessionId = "s" + n, quizGroup = new QuizGroup { id = 1, name = new QuizText { en = en, gu = gu } }, day = "2026-12-29",
            score = new ChildQuizScore { correct = 8, total = 10, percent = 80 }, sparksEarned = sparks,
        };

        static ChildQuizPage QuizPage(int page, int total, int missed, params ChildQuizResult[] items) =>
            new ChildQuizPage { page = page, pageSize = 20, total = total, missedQuestions = missed, items = items.ToList() };

        // ---- 1. Only the parent's own session ----

        [Test]
        public void ProgressButton_OnlyInTheParentArea()
        {
            var child = Child();
            TextSetter set = (element, key, args) => element.text = Loc.Get(key, args);
            var button = ChildProgressScreen.OpenButton(App("parent", null, child), child, set);
            Assert.IsNotNull(button);
            Assert.AreEqual("Progress", button.text);

            Assert.IsNull(ChildProgressScreen.OpenButton(App("child", 12, child), child, set), "a child's own login");
            Assert.IsNull(ChildProgressScreen.OpenButton(App("parent", 12, child), child, set), "a child plays on the parent's device");
            Assert.IsNull(ChildProgressScreen.OpenButton(App("adult", 12, child), child, set), "an independent account");
            Assert.IsNull(ChildProgressScreen.OpenButton(App("parent", null, child), new ProfileView { id = 3 }, set), "not a child profile");
            StringAssert.Contains("ChildProgressScreen.OpenButton(App, child, SetText)", Source("Scripts/UI/Screens/ParentAreaScreen" + Cs));
        }

        [Test]
        public void AChildSession_NeverAsksTheServer_AndTheScreenClosesWithTheParentArea()
        {
            var api = new FakeApi();
            var child = Child();
            var screen = new ChildProgressScreen(child, api);
            new ScreenManager(new VisualElement(), App("child", 12, child)).Push(screen);
            screen.OpenTab(ChildProgressScreen.Learn);
            Assert.IsEmpty(api.Calls);
            Assert.IsTrue(((IParentAreaScreen)screen).ClosesWhenLocked);
        }

        // ---- 2. Tiles and chart ----

        [Test]
        public void Tiles_ShowTheServersNumbers()
        {
            var api = new FakeApi
            {
                Summary = ApiClient.Deserialize<ChildSummary>(@"{ ""profileId"": 12, ""timeZone"": ""America/New_York"", ""from"": ""2026-12-23"", ""to"": ""2026-12-29"", ""days"": 7,
                    ""activeSeconds"": 4500, ""activeMinutes"": 75, ""quizzesCompleted"": 3, ""puzzlesCompleted"": 2, ""learnItemsFinished"": 1, ""sparksEarned"": 1045, ""currentStreak"": 4 }"),
            };
            var screen = Open(api);
            CollectionAssert.IsSubsetOf(new[] { "summary 12", "activity 12 7" }, api.Calls);
            Assert.AreEqual("1 h 15 min", Text(screen, "tile-time-value"));
            Assert.AreEqual("3", Text(screen, "tile-quizzes-value"));
            Assert.AreEqual("2", Text(screen, "tile-puzzles-value"));
            Assert.AreEqual("1", Text(screen, "tile-learn-value"));
            Assert.AreEqual("1,045", Text(screen, "tile-sparks-value"));
            Assert.AreEqual("4 days", Text(screen, "tile-streak-value"));
            Assert.AreEqual("little_ram", Text(screen, "child-name"));
            Assert.IsFalse(Shown(screen, "overview-loading"));
        }

        [Test]
        public void Chart_HasMinutesQuizzesGamesAndSparksPerDay()
        {
            var api = new FakeApi { Activity = ApiClient.Deserialize<ChildActivity>(@"{ ""days"": [
                { ""day"": ""2026-12-28"", ""seconds"": 0, ""minutes"": 0, ""learnItemsDone"": 0, ""quizzesCompleted"": 0, ""gamesPlayed"": 0, ""sparksEarned"": 0 },
                { ""day"": ""2026-12-29"", ""seconds"": 900, ""minutes"": 15, ""learnItemsDone"": 1, ""quizzesCompleted"": 2, ""gamesPlayed"": 1, ""sparksEarned"": 25 } ] }") };
            var screen = Open(api);
            Assert.IsTrue(Shown(screen, "chart-block"));
            Assert.IsFalse(Shown(screen, "chart-empty"));
            Assert.IsNotNull(screen.Root.Q<ActivityChart>(), "the parent area's chart");
            string Row(string name) => string.Join(" ", screen.Root.Q<VisualElement>(name).Query<Label>(className: "progress-days__value").ToList().Select(l => l.text));
            Assert.AreEqual("0 15", Row("days-minutes"), "oldest first, as the server sends them");
            Assert.AreEqual("0 2", Row("days-quizzes"));
            Assert.AreEqual("0 1", Row("days-games"));
            Assert.AreEqual("0 25", Row("days-sparks"));
        }

        [Test]
        public void Chart_NothingYet()
        {
            var screen = Open(new FakeApi { Activity = new ChildActivity { days = new List<ActivityDay> { new ActivityDay { day = "2026-12-29" } } } });
            Assert.IsTrue(Shown(screen, "chart-empty"));
            Assert.IsFalse(Shown(screen, "chart-block"));
            Assert.AreEqual("0 min", Text(screen, "tile-time-value"));
            Assert.IsFalse(ChildProgressRules.NothingOn(new[] { new ActivityDay { sparksEarned = 1 } }));
        }

        // ---- 3. Quizzes ----

        [Test]
        public void Quizzes_RowsMissedCount_AndLoadMore()
        {
            var api = new FakeApi();
            api.QuizPages[1] = QuizPage(1, 3, 1, Quiz(1), Quiz(2, sparks: 1));
            api.QuizPages[2] = QuizPage(2, 3, 1, Quiz(2), new ChildQuizResult { sessionId = "s3", day = "2026-12-28", score = new ChildQuizScore { correct = 3, total = 20 } });
            var screen = Open(api);
            Assert.IsTrue(Shown(screen, "quizzes-content"));
            Assert.AreEqual("1 question", Text(screen, "missed-count"));
            var list = AllText(screen, "quizzes-list");
            foreach (var part in new[] { "Sabha 1-10", "29 December 2026", "8/10", "20 Sparks", "1 Spark" }) StringAssert.Contains(part, list);
            Assert.AreEqual(2, screen.Root.Q<VisualElement>("quizzes-list").childCount);
            Assert.IsTrue(Shown(screen, "quizzes-more"));

            screen.Load(ChildProgressScreen.Quizzes);
            CollectionAssert.Contains(api.Calls, "quizzes 12 2");
            Assert.AreEqual(3, screen.Root.Q<VisualElement>("quizzes-list").childCount, "a row that moved to page 2 is shown once");
            StringAssert.Contains("This quiz is no longer available", AllText(screen, "quizzes-list"), "the group was deleted");
            Assert.IsFalse(Shown(screen, "quizzes-more"), "all rows are here");
        }

        [Test]
        public void Quizzes_LoadMoreFails_RowsStay_RetryAsksForTheSamePage()
        {
            var api = new FakeApi();
            api.QuizPages[1] = QuizPage(1, 2, 0, Quiz(1));
            api.QuizPages[2] = QuizPage(2, 2, 0, Quiz(2));
            var screen = Open(api);
            api.Error = new ApiException(0, "NETWORK", "offline");
            screen.Load(ChildProgressScreen.Quizzes);
            Assert.IsTrue(Shown(screen, "quizzes-content"));
            Assert.IsTrue(Shown(screen, "quizzes-error"));
            Assert.IsFalse(Shown(screen, "quizzes-more"));
            api.Error = null;
            screen.Load(ChildProgressScreen.Quizzes);
            Assert.AreEqual(2, api.Calls.Count(c => c == "quizzes 12 2"));
            Assert.AreEqual(2, screen.Root.Q<VisualElement>("quizzes-list").childCount);
            Assert.IsFalse(Shown(screen, "quizzes-error"));
        }

        [TestCase(1, 1, false)]    // everything is here
        [TestCase(5, 2, true)]
        [TestCase(5, 0, false)]    // an empty page ends the list
        public void Paging_HasMore(int total, int rows, bool more)
        {
            var paged = new PagedRows<ChildQuizResult>(r => r.sessionId);
            Assert.IsFalse(paged.HasMore, "nothing loaded yet");
            Assert.AreEqual(1, paged.NextPage);
            paged.Add(1, total, Enumerable.Range(1, rows).Select(n => Quiz(n)).ToList());
            Assert.AreEqual(more, paged.HasMore);
            Assert.AreEqual(2, paged.NextPage);
        }

        // ---- 4. Learn ----

        static ChildLearnPage LearnPage() => ApiClient.Deserialize<ChildLearnPage>(@"{ ""profileId"": 12, ""pdfs"": { ""opened"": 2, ""finished"": 1 }, ""sabhas"": { ""opened"": 1, ""finished"": 0 },
            ""sparksEarned"": 5, ""page"": 1, ""pageSize"": 20, ""total"": 3, ""items"": [
            { ""type"": ""pdf"", ""id"": 1, ""sabhaNumber"": null, ""title"": { ""en"": ""Bhagavad Gita"", ""gu"": ""ભગવદ્ ગીતા"" }, ""openedAt"": ""2026-12-28T15:00:00.000Z"",
              ""finished"": true, ""finishedAt"": ""2026-12-30T03:30:00.000Z"", ""lastOpenedAt"": ""2026-12-30T03:30:00.000Z"", ""sparksEarned"": 5 },
            { ""type"": ""sabha"", ""id"": 1, ""sabhaNumber"": 7, ""title"": { ""en"": ""Seva"", ""gu"": null }, ""openedAt"": ""2026-12-27T15:00:00.000Z"",
              ""finished"": false, ""finishedAt"": null, ""lastOpenedAt"": ""2026-12-27T15:00:00.000Z"", ""sparksEarned"": 0 } ] }");

        [Test]
        public void Learn_CountsDatesSparks_AndLoadMore()
        {
            var api = new FakeApi();
            api.LearnPages[1] = LearnPage();
            api.LearnPages[2] = new ChildLearnPage { page = 2, total = 3, sparksEarned = 5, pdfs = new ChildLearnCounts { opened = 2, finished = 1 },
                items = new List<ChildLearnItem> { new ChildLearnItem { type = "pdf", id = 2, title = new LearnText { en = "Upanishads" }, openedAt = "2026-12-20T15:00:00.000Z" } } };
            var screen = Open(api);
            Assert.IsFalse(api.Calls.Any(c => c.StartsWith("learn")), "a tab is asked for when it is opened");
            screen.OpenTab(ChildProgressScreen.Learn);
            Assert.IsTrue(Shown(screen, "learn-content"));
            Assert.IsFalse(Shown(screen, "quizzes-content"), "one tab at a time");
            Assert.AreEqual("2 opened, 1 finished", Text(screen, "learn-pdfs"));
            Assert.AreEqual("1 opened, 0 finished", Text(screen, "learn-sabhas"));
            Assert.AreEqual("5 Sparks", Text(screen, "learn-sparks"));
            var list = AllText(screen, "learn-list");
            foreach (var part in new[] { "Bhagavad Gita", "Opened: 28 December 2026", "Finished: 29 December 2026", "Sabha 7", "Seva" }) StringAssert.Contains(part, list);
            Assert.IsTrue(Shown(screen, "learn-more"));

            screen.Load(ChildProgressScreen.Learn);
            StringAssert.Contains("Upanishads", AllText(screen, "learn-list"));
            Assert.AreEqual(3, screen.Root.Q<VisualElement>("learn-list").childCount, "a PDF and a Sabha with the same id are two rows");
            Assert.IsFalse(Shown(screen, "learn-more"));
        }

        // ---- 5. Puzzles ----

        [Test]
        public void Puzzles_ByTypeAndDifficulty()
        {
            var api = new FakeApi { Puzzles = ApiClient.Deserialize<ChildPuzzles>(@"{ ""profileId"": 12, ""total"": 4, ""lastCompletedAt"": ""2026-12-29T16:05:00.000Z"", ""types"": [
                { ""type"": ""word_search"", ""total"": 4, ""byDifficulty"": { ""easy"": 2, ""medium"": 0, ""hard"": 1, ""unknown"": 1 } },
                { ""type"": ""jigsaw"", ""total"": 0, ""byDifficulty"": { ""easy"": 0, ""medium"": 0, ""hard"": 0, ""unknown"": 0 } },
                { ""type"": ""something_new"", ""total"": 0 } ] }") };
            var screen = Open(api);
            screen.OpenTab(ChildProgressScreen.Puzzles);
            Assert.IsTrue(Shown(screen, "puzzles-content"));
            Assert.AreEqual("4 puzzles completed", Text(screen, "puzzles-total"));
            Assert.AreEqual("Last completed: 29 December 2026", Text(screen, "puzzles-last"));
            Assert.AreEqual("Word Search\n4\nEasy: 2\nMedium: 0\nHard: 1\nNot known: 1", AllText(screen, "puzzle-word_search"));
            Assert.AreEqual("Jigsaw\n0\nEasy: 0\nMedium: 0\nHard: 0", AllText(screen, "puzzle-jigsaw"), "no unknown ones: no pill for them");
            Assert.AreEqual(2, screen.Root.Q<VisualElement>("puzzles-list").childCount, "an unknown type is left out");
        }

        // ---- 6. Empty and error ----

        [TestCase("quizzes")]
        [TestCase("learn")]
        [TestCase("puzzles")]
        public void EachTab_Empty_InBothLanguages(string tab)
        {
            var screen = Open(new FakeApi());
            screen.OpenTab(tab);
            Assert.IsTrue(Shown(screen, tab + "-empty"));
            foreach (var other in new[] { "-loading", "-error", "-content" }) Assert.IsFalse(Shown(screen, tab + other), other);
            Assert.AreEqual("No activity yet", AllText(screen, tab + "-empty"));
            Loc.SetLanguage(Loc.Gujarati);
            Assert.AreEqual("હજુ કોઈ પ્રવૃત્તિ નથી", AllText(screen, tab + "-empty"));
        }

        [TestCase("overview")]
        [TestCase("quizzes")]
        [TestCase("learn")]
        [TestCase("puzzles")]
        public void EachPart_Error_ThenRetry(string part)
        {
            var api = new FakeApi { Error = new ApiException(0, "NETWORK", "offline") };
            var screen = Open(api);
            if (part != ChildProgressScreen.Overview) screen.OpenTab(part);
            Assert.IsTrue(Shown(screen, part + "-error"));
            Assert.IsTrue(Shown(screen, part + "-retry"));
            Assert.IsFalse(Shown(screen, part + "-loading"));
            Assert.IsFalse(Shown(screen, part + "-content"));
            Assert.AreEqual("You're offline. Connect to the internet to see your child's progress.", Text(screen, part + "-error-text"));
            api.Error = null;
            screen.Load(part);
            Assert.IsFalse(Shown(screen, part + "-error"));
            Assert.IsTrue(Shown(screen, part == ChildProgressScreen.Overview ? "overview-content" : part + "-empty"));
        }

        [Test]
        public void States()
        {
            Assert.AreEqual("child_progress.error", ChildProgressRules.ErrorKey(new ApiException(500, "INTERNAL", "x")), "a server error is never called offline");
            var loading = ChildProgressRules.ViewOf(loaded: false, failed: false, isEmpty: false);
            Assert.IsTrue(loading.Loading && !loading.Error && !loading.Empty && !loading.Content && !loading.More);
            var ready = ChildProgressRules.ViewOf(loaded: true, failed: false, isEmpty: false, hasMore: true);
            Assert.IsTrue(ready.Content && ready.More && !ready.Loading && !ready.Empty);
        }

        // ---- 7. Languages and days ----

        [Test]
        public void Titles_FollowTheChildsContentLanguage_ElseEnglish_TheRestTheParentsAppLanguage()
        {
            var api = new FakeApi();
            api.QuizPages[1] = QuizPage(1, 2, 0, Quiz(1, "Sabha 1-10", "સભા 1-10"), Quiz(2, "Only English"));
            api.LearnPages[1] = LearnPage();
            var screen = Open(api, content: "gu");
            screen.OpenTab(ChildProgressScreen.Learn);
            var quizzes = AllText(screen, "quizzes-list");
            StringAssert.Contains("સભા 1-10", quizzes);
            StringAssert.Contains("Only English", quizzes);
            StringAssert.Contains("29 December 2026", quizzes, "the parent's app is in English");
            var learn = AllText(screen, "learn-list");
            StringAssert.Contains("ભગવદ્ ગીતા", learn);
            StringAssert.Contains("Seva", learn);

            Loc.SetLanguage(Loc.Gujarati);
            StringAssert.Contains((string)Strings("gu")["month.12"], AllText(screen, "quizzes-list"), "dates follow the app language at once");

            var english = Open(api);
            StringAssert.DoesNotContain("સભા 1-10", AllText(english, "quizzes-list"), "an English child in a Gujarati app");
        }

        [TestCase("2026-12-30T03:30:00.000Z", 29)]   // winter: UTC-5
        [TestCase("2026-12-29T05:00:00.000Z", 29)]
        [TestCase("2026-07-02T03:59:00.000Z", 1)]    // summer: UTC-4
        [TestCase("2026-07-02T04:00:00.000Z", 2)]
        [TestCase("2026-03-08T06:59:59.000Z", 8)]
        public void Times_AreShownAsNewYorkGameDays(string utc, int day)
        {
            Assert.IsTrue(ApiTime.TryParseUtc(utc, out var time));
            Assert.AreEqual(day, ChildProgressRules.ToNewYork(time).Day);
        }

        [Test]
        public void NewYorkTime_ChangesInMarchAndNovember()
        {
            DateTime Utc(int m, int d, int h) => new DateTime(2026, m, d, h, 0, 0, DateTimeKind.Utc);
            Assert.AreEqual(1, ChildProgressRules.ToNewYork(Utc(3, 8, 6)).Hour);
            Assert.AreEqual(3, ChildProgressRules.ToNewYork(Utc(3, 8, 7)).Hour, "2:00 becomes 3:00 on the second Sunday of March");
            Assert.AreEqual(1, ChildProgressRules.ToNewYork(Utc(11, 1, 5)).Hour);
            Assert.AreEqual(1, ChildProgressRules.ToNewYork(Utc(11, 1, 6)).Hour, "2:00 becomes 1:00 on the first Sunday of November");
            Assert.AreEqual("", ChildProgressRules.DayText("someday"));
            Assert.AreEqual("", ChildProgressRules.DayTextOf(null));
        }

        // ---- 8. Texts and logging ----

        [Test]
        public void Texts_InBothLanguages()
        {
            var en = Strings("en");
            var gu = Strings("gu");
            Assert.IsNotEmpty(GujaratiNeedsClientReview);
            foreach (var key in GujaratiNeedsClientReview)
            {
                Assert.IsNotNull(en[key], key);
                if (key != "child_progress.level_count") StringAssert.IsMatch(@"[\u0A80-\u0AFF]", (string)gu[key], key);
            }
            Assert.AreEqual("1 day", Loc.Count("child_progress.days", 1));
            Assert.AreEqual("1 puzzle completed", Loc.Count("child_progress.puzzles_done", 1));
            foreach (Match m in Regex.Matches(Source("UI/Resources/Screens/ChildProgress" + Uxml), "text=\"#([^\"]+)\"")) Assert.IsNotNull(gu[m.Groups[1].Value], m.Value);
        }

        [Test]
        public void SafeLogging_OnlyPartStatusAndCode()
        {
            var lines = Source("Scripts/UI/Screens/ChildProgressScreen" + Cs).Split('\n').Where(l => l.Contains("Debug.Log")).ToList();
            Assert.AreEqual(2, lines.Count);
            Assert.IsTrue(lines.Any(l => l.Contains("{part.Name} failed ({e.Status} {e.Code})")));
            Assert.IsTrue(lines.All(l => !l.Contains("child.") && !l.Contains("username")), "no name, no id, no numbers of the child");
            StringAssert.DoesNotContain("Debug.Log", Source("Scripts/Core/ChildProgress" + Cs));
        }
    }
}
