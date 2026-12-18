using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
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
    /// Quizzes (Milestone 3, backend chunk 3.2): the three responses, the answers sent per question type (skipped = []),
    /// English / Gujarati fallback, the reason messages, error codes, the countdown, and Home → Quizzes.
    /// </summary>
    public class Quizzes8DecTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static Dictionary<string, string> Strings(string lang) =>
            Loc.Parse(File.ReadAllText(Path.Combine(Project, "Localization", lang + ".json")));

        [TearDown]
        public void TearDown() => Loc.Reset();

        // ---- The responses ----

        const string ListJson = @"{ ""profileId"": 12, ""ageGroup"": ""Bals/Balikas B"", ""quizzes"": [
            { ""id"": 1, ""mode"": ""satsang"", ""name"": { ""en"": ""Sabha 1-10"", ""gu"": null }, ""type"": ""sabha_range"", ""questionCount"": 5, ""doneToday"": false },
            { ""id"": 2, ""mode"": ""satsang"", ""name"": { ""en"": ""Sabha 11-20"", ""gu"": ""સભા 11-20"" }, ""type"": ""sabha_range"", ""questionCount"": 24, ""doneToday"": true } ] }";

        const string StartJson = @"{ ""sessionId"": ""3f2b8c1e-7a4d-4e9b-9c55-0d1a6f7e8b21"",
            ""quizGroup"": { ""id"": 1, ""mode"": ""satsang"", ""name"": { ""en"": ""Sabha 1-10"", ""gu"": null }, ""type"": ""sabha_range"" },
            ""expiresAt"": ""2026-12-08T15:30:00.000Z"", ""total"": 5, ""questions"": [
            { ""id"": 101, ""type"": ""multiple_choice"", ""difficulty"": ""easy"", ""text"": { ""en"": ""Question 1?"", ""gu"": ""પ્રશ્ન 1?"" },
              ""image"": { ""url"": ""http://localhost:3000/media/questions/one"", ""version"": ""a1b2c3d4e5f60718"", ""width"": 800, ""height"": 600 },
              ""options"": [ { ""id"": 401, ""text"": { ""en"": ""A"", ""gu"": ""ક"" } }, { ""id"": 402, ""text"": { ""en"": ""B"", ""gu"": ""ખ"" } }, { ""id"": 403, ""text"": { ""en"": ""C"", ""gu"": null } } ] },
            { ""id"": 102, ""type"": ""true_false"", ""difficulty"": ""easy"", ""text"": { ""en"": ""Statement 2"", ""gu"": null }, ""image"": null,
              ""options"": [ { ""id"": 404, ""text"": { ""en"": ""True"", ""gu"": null } }, { ""id"": 405, ""text"": { ""en"": ""False"", ""gu"": null } } ] },
            { ""id"": 103, ""type"": ""multi_select"", ""difficulty"": ""medium"", ""text"": { ""en"": ""Question 3"", ""gu"": null }, ""image"": null,
              ""options"": [ { ""id"": 406, ""text"": { ""en"": ""A"", ""gu"": null } }, { ""id"": 407, ""text"": { ""en"": ""B"", ""gu"": null } }, { ""id"": 408, ""text"": { ""en"": ""C"", ""gu"": null } } ] },
            { ""id"": 104, ""type"": ""arrange_order"", ""difficulty"": ""hard"", ""text"": { ""en"": ""Question 4"", ""gu"": null }, ""image"": null,
              ""options"": [ { ""id"": 410, ""text"": { ""en"": ""Second"", ""gu"": null } }, { ""id"": 411, ""text"": { ""en"": ""Third"", ""gu"": null } }, { ""id"": 409, ""text"": { ""en"": ""First"", ""gu"": null } } ] },
            { ""id"": 105, ""type"": ""multiple_choice"", ""difficulty"": ""easy"", ""text"": { ""en"": ""Question 5?"", ""gu"": null }, ""image"": null,
              ""options"": [ { ""id"": 412, ""text"": { ""en"": ""A"", ""gu"": null } }, { ""id"": 413, ""text"": { ""en"": ""B"", ""gu"": null } } ] } ] }";

        const string SubmitJson = @"{ ""sessionId"": ""3f2b8c1e-7a4d-4e9b-9c55-0d1a6f7e8b21"", ""quizGroupId"": 1,
            ""score"": { ""correct"": 4, ""total"": 5, ""percent"": 80 }, ""sparksEarned"": 20, ""reason"": ""FULL"",
            ""balance"": { ""balance"": 145, ""lifetimeEarned"": 195, ""lifetimeSpent"": 50, ""pending"": 0 }, ""results"": [
            { ""questionId"": 101, ""type"": ""multiple_choice"", ""correct"": true, ""yourOptionIds"": [402], ""correctOptionIds"": [402],
              ""correctAnswer"": [ { ""en"": ""B"", ""gu"": ""ખ"" } ], ""explanation"": { ""en"": ""Why B is right."", ""gu"": null } },
            { ""questionId"": 103, ""type"": ""multi_select"", ""correct"": true, ""yourOptionIds"": [408, 406], ""correctOptionIds"": [406, 408],
              ""correctAnswer"": [ { ""en"": ""A"", ""gu"": null }, { ""en"": ""C"", ""gu"": null } ], ""explanation"": { ""en"": null, ""gu"": null } },
            { ""questionId"": 104, ""type"": ""arrange_order"", ""correct"": true, ""yourOptionIds"": [409, 410, 411], ""correctOptionIds"": [409, 410, 411],
              ""correctAnswer"": [ { ""en"": ""First"", ""gu"": null }, { ""en"": ""Second"", ""gu"": null }, { ""en"": ""Third"", ""gu"": null } ], ""explanation"": { ""en"": null, ""gu"": null } },
            { ""questionId"": 105, ""type"": ""multiple_choice"", ""correct"": false, ""yourOptionIds"": [], ""correctOptionIds"": [412],
              ""correctAnswer"": [ { ""en"": ""A"", ""gu"": null } ], ""explanation"": { ""en"": null, ""gu"": null } } ] }";

        static QuizSession Session() => ApiClient.Deserialize<QuizSession>(StartJson);

        static QuizPlay At(int index)
        {
            var play = new QuizPlay(Session());
            for (int i = 0; i < index; i++) play.Next();
            return play;
        }

        [Test]
        public void List_Parses()
        {
            var list = ApiClient.Deserialize<QuizList>(ListJson);
            Assert.AreEqual(12, list.profileId);
            Assert.AreEqual("Bals/Balikas B", list.ageGroup);
            Assert.AreEqual(2, list.quizzes.Count);
            var first = list.quizzes[0];
            Assert.AreEqual(1, first.id);
            Assert.AreEqual("satsang", first.mode);
            Assert.AreEqual("sabha_range", first.type);
            Assert.AreEqual(5, first.questionCount);
            Assert.IsFalse(first.doneToday);
            Assert.IsTrue(list.quizzes[1].doneToday);
            Assert.IsEmpty(ApiClient.Deserialize<QuizList>(@"{ ""quizzes"": [] }").quizzes);
        }

        [Test]
        public void Start_Parses_AllFourTypes()
        {
            var s = Session();
            Assert.AreEqual("3f2b8c1e-7a4d-4e9b-9c55-0d1a6f7e8b21", s.sessionId);
            Assert.AreEqual("2026-12-08T15:30:00.000Z", s.expiresAt, "the exact string");
            Assert.AreEqual(5, s.total);
            Assert.AreEqual(1, s.quizGroup.id);
            CollectionAssert.AreEqual(new[] { QuizTypes.MultipleChoice, QuizTypes.TrueFalse, QuizTypes.MultiSelect, QuizTypes.ArrangeOrder, QuizTypes.MultipleChoice },
                s.questions.Select(q => q.type));
            Assert.AreEqual(800, s.questions[0].image.width);
            Assert.AreEqual(600, s.questions[0].image.height);
            Assert.IsNull(s.questions[1].image);
            CollectionAssert.AreEqual(new long[] { 410, 411, 409 }, s.questions[3].options.Select(o => o.id), "shuffled by the server, kept as sent");
        }

        [Test]
        public void Submit_Parses()
        {
            var r = ApiClient.Deserialize<QuizResult>(SubmitJson);
            Assert.AreEqual(1, r.quizGroupId);
            Assert.AreEqual(4, r.score.correct);
            Assert.AreEqual(5, r.score.total);
            Assert.AreEqual(80, r.score.percent);
            Assert.AreEqual(20, r.sparksEarned);
            Assert.AreEqual(QuizRules.ReasonFull, r.reason, "never null after a quiz since backend migration 041");
            Assert.AreEqual(145, r.balance.balance);
            Assert.AreEqual(195, r.balance.lifetimeEarned);
            Assert.AreEqual(4, r.results.Count);
            Assert.IsTrue(r.results[0].correct);
            CollectionAssert.AreEqual(new long[] { 412 }, r.results[3].correctOptionIds);
        }

        [Test]
        public void TheQuestionModel_HasNoPlaceForTheRightAnswer()
        {
            var names = typeof(QuizQuestion).GetFields().Concat(typeof(QuizOption).GetFields()).Select(f => f.Name.ToLowerInvariant());
            Assert.IsFalse(names.Any(n => n.Contains("correct")), "the answers are known only after the server graded the quiz");
        }

        // ---- The answers sent ----

        static string Sent(QuizPlay play, long questionId) =>
            string.Join(",", play.ToRequest().answers.Single(a => a.questionId == questionId).optionIds);

        [TestCase(0, 101, 401, 402)]
        [TestCase(1, 102, 404, 405)]
        public void OneChoice_TheLastTapCounts(int index, long question, long first, long second)
        {
            var play = At(index);
            Assert.IsFalse(play.CanGoOn);
            play.Tap(first);
            Assert.IsTrue(play.CanGoOn);
            play.Tap(second);
            Assert.AreEqual(second.ToString(), Sent(play, question));
            play.Tap(second);
            Assert.AreEqual(second.ToString(), Sent(play, question), "a second tap does not undo a single choice");
        }

        [Test]
        public void MultiSelect_SendsAllChosen_TapAgainRemoves()
        {
            var play = At(2);
            play.Tap(408);
            play.Tap(407);
            play.Tap(406);
            play.Tap(407);
            Assert.IsTrue(play.IsChosen(408));
            Assert.IsFalse(play.IsChosen(407));
            Assert.AreEqual("408,406", Sent(play, 103));
            play.Tap(408);
            play.Tap(406);
            Assert.IsFalse(play.CanGoOn, "nothing chosen: only Skip");
        }

        [Test]
        public void ArrangeOrder_TapOrder_UndoRenumbers_NeedsAll()
        {
            var play = At(3);
            play.Tap(410);
            play.Tap(409);
            Assert.AreEqual(1, play.Position(410));
            Assert.AreEqual(2, play.Position(409));
            Assert.AreEqual(0, play.Position(411));
            Assert.IsFalse(play.CanGoOn, "every option must be in the order");
            play.Tap(410);
            Assert.AreEqual(1, play.Position(409), "undo: the later ones move up");
            play.Tap(410);
            play.Tap(411);
            Assert.IsTrue(play.CanGoOn);
            Assert.AreEqual("409,410,411", Sent(play, 104));
        }

        [Test]
        public void Payload_EveryQuestionOnce_SkippedIsAnEmptyList()
        {
            var play = new QuizPlay(Session());
            play.Tap(402);
            Assert.IsTrue(play.Next());
            Assert.IsTrue(play.Next(), "102 skipped without a tap");
            play.Tap(408);
            play.Tap(406);
            play.Next();
            play.Tap(410);   // a half-made order …
            play.ClearCurrent();   // … then Skip
            play.Next();
            Assert.IsTrue(play.IsLast);
            play.Tap(413);
            Assert.IsFalse(play.Next(), "the last question: submit");

            var json = JObject.Parse(ApiClient.Serialize(play.ToRequest()));
            var expected = JObject.Parse(@"{ ""answers"": [
                { ""questionId"": 101, ""optionIds"": [402] }, { ""questionId"": 102, ""optionIds"": [] },
                { ""questionId"": 103, ""optionIds"": [408, 406] }, { ""questionId"": 104, ""optionIds"": [] },
                { ""questionId"": 105, ""optionIds"": [413] } ] }");
            Assert.IsTrue(JToken.DeepEquals(expected, json), json.ToString());
        }

        [Test]
        public void Progress_UsesTheTotalFromStart()
        {
            var play = At(2);
            Assert.AreEqual("3/5", QuizRules.Fraction(play.Number, play.Total));
        }

        // ---- English / Gujarati ----

        [TestCase("Hello", "નમસ્તે", "en", "Hello")]
        [TestCase("Hello", "નમસ્તે", "gu", "નમસ્તે")]
        [TestCase("Hello", null, "gu", "Hello")]
        [TestCase(null, "નમસ્તે", "en", "નમસ્તે")]
        [TestCase("Hello", "  ", "gu", "Hello")]
        [TestCase(null, null, "en", "")]
        public void Text_FallsBackToTheOtherLanguage(string en, string gu, string language, string expected) =>
            Assert.AreEqual(expected, QuizRules.Text(new QuizText { en = en, gu = gu }, language));

        [Test]
        public void Text_Null_IsEmpty() => Assert.AreEqual(string.Empty, QuizRules.Text(null, "en"));

        [Test]
        public void Review_YourAnswer_RightAnswer_Explanation()
        {
            var s = Session();
            var r = ApiClient.Deserialize<QuizResult>(SubmitJson).results;
            Assert.AreEqual("ખ", QuizRules.YourAnswer(s.questions[0], r[0], "gu"));
            Assert.AreEqual("Why B is right.", QuizRules.Explanation(r[0], "gu"), "only English written");
            Assert.AreEqual("C\nA", QuizRules.YourAnswer(s.questions[2], r[1], "en"));
            Assert.AreEqual("A\nC", QuizRules.RightAnswer(r[1], "en"));
            Assert.IsNull(QuizRules.Explanation(r[1], "en"));
            Assert.AreEqual("1. First\n2. Second\n3. Third", QuizRules.YourAnswer(s.questions[3], r[2], "en"));
            Assert.IsNull(QuizRules.YourAnswer(s.questions[4], r[3], "en"), "skipped");
        }

        sealed class Account : IAccountApi
        {
            public AuthResponse Current { get; set; }
            public Task<ProfileView> UpdateProfile(long id, ProfilePatch patch) => Task.FromResult<ProfileView>(null);
            public Task<AccountView> UpdateAccount(AccountPatch patch) => Task.FromResult<AccountView>(null);
        }

        [TestCase("en", "gu", "પ્રશ્ન 1?", "ક")]
        [TestCase("gu", "en", "Question 1?", "A")]
        public void QuizTexts_FollowTheContentLanguage_NotTheAppLanguage(string app, string content, string question, string option)
        {
            Loc.Load("en", "{}");
            Loc.Load("gu", "{}");
            Loc.SetLanguage(app);
            var settings = new UserSettings(new MemoryStore(), new Account
            {
                Current = new AuthResponse
                {
                    account = new AccountView { accountType = "adult" }, activeProfileId = 12,
                    profiles = new List<ProfileView> { new ProfileView { id = 12, language = app, contentLanguage = content } },
                },
            });
            var q = Session().questions;
            Assert.AreEqual(question, QuizRules.Text(q[0].text, settings.ContentLanguage));
            Assert.AreEqual(option, QuizRules.Text(q[0].options[0].text, settings.ContentLanguage));
            Assert.AreEqual("Statement 2", QuizRules.Text(q[1].text, settings.ContentLanguage), "no Gujarati written: English");
        }

        [Test]
        public void Screens_UseTheContentLanguage_OnlyGroupNamesTheAppLanguage()
        {
            string Code(string screen) => File.ReadAllText(Path.Combine(Project, "Scripts", "UI", "Screens", screen + ".cs"));
            var play = Code("QuizPlayScreen");
            StringAssert.Contains("QuizRules.Text(q.text, App.Settings.ContentLanguage)", play);
            StringAssert.Contains("QuizRules.Text(option.text, App.Settings.ContentLanguage)", play);
            StringAssert.Contains("QuizRules.Text(group?.name, Loc.Language)", play, "the group name (practice: My Missed Questions)");
            var result = Code("QuizResultScreen");
            StringAssert.Contains("var language = App.Settings.ContentLanguage;", result, "the review");
            StringAssert.Contains("QuizPlayScreen.Title(group, practice)", result, "the same title as the question screen");
        }

        // ---- Reasons ----

        [Test]
        public void LowScore_NamesNoNumber()   // the admin can change the minimum score
        {
            foreach (var lang in new[] { "en", "gu" })
            {
                var text = Strings(lang)["quiz.reason_low_score"];
                Assert.IsFalse(text.Any(char.IsDigit) || text.Contains("%"), lang);
            }
        }

        // Since 18 Dec 2026 every reason has its own message and an unknown or missing one has none (only the Sparks
        // number shows): QuizReasons18DecTests.
        [TestCase("FULL", "quiz.reason_full")]
        [TestCase("REPEAT_REDUCED", "quiz.reason_repeat")]
        [TestCase("LOW_SCORE", "quiz.reason_low_score")]
        [TestCase("ALREADY_EARNED_TODAY", "quiz.reason_earned_today")]
        [TestCase("NO_REWARD_SET", "quiz.reason_no_reward")]
        public void Reason_HasAFriendlyMessage_InBothLanguages(string reason, string key)
        {
            Assert.AreEqual(key, QuizRules.ReasonKey(reason));
            foreach (var lang in new[] { "en", "gu" }) Assert.IsNotEmpty(Strings(lang)[key], lang);
        }

        [TestCase("SOMETHING_NEW")]
        [TestCase(null)]
        public void Reason_UnknownOrMissing_NoMessage(string reason) => Assert.IsNull(QuizRules.ReasonKey(reason));

        // ---- Errors ----

        [TestCase(0, "NETWORK", QuizProblem.Offline, true)]
        [TestCase(429, "RATE_LIMITED", QuizProblem.RateLimited, true)]
        [TestCase(500, "ERROR", QuizProblem.Server, true)]
        [TestCase(503, "ERROR", QuizProblem.Server, true)]
        [TestCase(403, "PROFILE_NOT_ACTIVE", QuizProblem.ChooseProfile, false)]
        [TestCase(403, "EMAIL_NOT_VERIFIED", QuizProblem.Other, false)]
        [TestCase(404, "QUIZ_NOT_FOUND", QuizProblem.NotAvailable, false)]
        [TestCase(404, "QUIZ_SESSION_NOT_FOUND", QuizProblem.NotAvailable, false)]
        [TestCase(409, "QUIZ_SESSION_EXPIRED", QuizProblem.TimesUp, false)]
        [TestCase(409, "QUIZ_ALREADY_SUBMITTED", QuizProblem.AlreadySubmitted, false)]
        [TestCase(400, "VALIDATION_ERROR", QuizProblem.Other, false)]
        [TestCase(400, "DUPLICATE_QUESTION", QuizProblem.Other, false)]
        [TestCase(400, "QUESTION_NOT_IN_QUIZ", QuizProblem.Other, false)]
        [TestCase(401, "UNAUTHORIZED", QuizProblem.SignedOut, false)]
        public void ErrorCodes(int status, string code, QuizProblem expected, bool retry)
        {
            var e = status == 0
                ? new ApiException(0, code, "x")
                : ApiClient.ParseError(status, "{\"error\":{\"code\":\"" + code + "\",\"message\":\"x\"}}");
            var problem = QuizErrors.Of(e);
            Assert.AreEqual(expected, problem);
            Assert.AreEqual(retry, QuizErrors.CanRetry(problem));
            foreach (var lang in new[] { "en", "gu" }) Assert.IsTrue(Strings(lang).ContainsKey(QuizErrors.KeyFor(problem)), problem.ToString());
        }

        // ---- The service ----

        sealed class FakeApi : IQuizApi
        {
            public bool? SignedIn;
            public string Mode;
            public Func<QuizSession> OnStart = Session;
            public Func<QuizResult> OnSubmit = () => ApiClient.Deserialize<QuizResult>(SubmitJson);

            public Task<QuizList> GetQuizzes(string mode, bool signedIn)
            {
                Mode = mode;
                SignedIn = signedIn;
                return Task.FromResult(ApiClient.Deserialize<QuizList>(ListJson));
            }
            public Task<QuizSession> StartQuiz(long groupId) => Task.FromResult(OnStart());
            public Task<QuizResult> SubmitQuiz(string sessionId, QuizSubmitRequest request)
            {
                try { return Task.FromResult(OnSubmit()); }
                catch (ApiException e) { return Task.FromException<QuizResult>(e); }
            }
            public Task<MissedQuestionList> GetMissedQuestions(int page, int pageSize) => Task.FromResult(new MissedQuestionList());
            public Task<QuizSession> StartPractice() => Task.FromResult(OnStart());
        }

        [Test]
        public void Load_SendsTheMode_GuestsWithoutAToken()
        {
            var api = new FakeApi();
            var service = new QuizService(api);
            Assert.AreEqual(2, service.Load("satsang", guest: false).GetAwaiter().GetResult().quizzes.Count);
            Assert.AreEqual("satsang", api.Mode);
            Assert.AreEqual(true, api.SignedIn);
            service.Load("sanatan", guest: true).GetAwaiter().GetResult();
            Assert.AreEqual("sanatan", api.Mode);
            Assert.AreEqual(false, api.SignedIn);
        }

        [Test]
        public void Submit_PassesTheServersBalanceOn_ForTheProfileThatPlayed()
        {
            var service = new QuizService(new FakeApi());
            SparksBalance seen = null;
            service.BalanceChanged += b => seen = b;
            service.Submit(12, "s", new QuizPlay(Session()).ToRequest()).GetAwaiter().GetResult();
            Assert.AreEqual(12, seen.profileId, "the response has no profileId");
            Assert.AreEqual(145, seen.balance);

            var sparks = new SparksService(null, new SparksCache(new MemoryStore()));
            sparks.Accept(seen);
            Assert.AreEqual(145, sparks.Cached(12).balance, "Home's balance");
        }

        [Test]
        public void Submit_Failed_ChangesNoBalance()
        {
            var service = new QuizService(new FakeApi { OnSubmit = () => throw new ApiException(409, "QUIZ_ALREADY_SUBMITTED", "x") });
            int raised = 0;
            service.BalanceChanged += _ => raised++;
            var e = Assert.Throws<ApiException>(() => service.Submit(12, "s", new QuizSubmitRequest()).GetAwaiter().GetResult());
            Assert.AreEqual(QuizProblem.AlreadySubmitted, QuizErrors.Of(e));
            Assert.AreEqual(0, raised);
        }

        [Test]
        public void Start_WithoutQuestions_IsAServerProblem()
        {
            var service = new QuizService(new FakeApi { OnStart = () => new QuizSession { sessionId = "s", questions = new List<QuizQuestion>() } });
            var e = Assert.Throws<ApiException>(() => service.Start(1).GetAwaiter().GetResult());
            Assert.AreEqual(QuizProblem.Server, QuizErrors.Of(e));
        }

        // ---- Countdown and picture ----

        [Test]
        public void Countdown_OnlyInTheLastFiveMinutes()
        {
            var end = new DateTime(2026, 12, 8, 15, 30, 0, DateTimeKind.Utc);
            const string expires = "2026-12-08T15:30:00.000Z";
            Assert.IsFalse(QuizRules.ShowsCountdown(QuizRules.Remaining(expires, end.AddMinutes(-30))));
            Assert.IsFalse(QuizRules.ShowsCountdown(QuizRules.Remaining(expires, end.AddSeconds(-301))));
            Assert.IsTrue(QuizRules.ShowsCountdown(QuizRules.Remaining(expires, end.AddMinutes(-5))));
            Assert.IsFalse(QuizRules.ShowsCountdown(QuizRules.Remaining(expires, end)), "the time is over");
            Assert.IsFalse(QuizRules.ShowsCountdown(null));
            Assert.IsNull(QuizRules.Remaining(null, end));
            Assert.AreEqual("4:59", QuizRules.Countdown(TimeSpan.FromSeconds(298.2)));
            Assert.AreEqual("0:05", QuizRules.Countdown(TimeSpan.FromSeconds(5)));
            Assert.AreEqual("0:00", QuizRules.Countdown(TimeSpan.FromSeconds(-3)));
        }

        [Test]
        public void WrongDeviceClock_NeverEndsAQuiz()
        {
            Assert.IsTrue(QuizRules.ClockUsable(TimeSpan.FromMinutes(30)));
            Assert.IsFalse(QuizRules.ClockUsable(TimeSpan.FromMinutes(-10)));
            Assert.IsFalse(QuizRules.ClockUsable(TimeSpan.FromHours(3)));
            Assert.IsFalse(QuizRules.ClockUsable(null));
        }

        [Test]
        public void Image_KeepsItsShape()
        {
            Assert.AreEqual((320f, 240f), QuizRules.ImageSize(320, 400, 800, 600));
            Assert.AreEqual((200f, 150f), QuizRules.ImageSize(320, 150, 800, 600), "the height limit");
            Assert.AreEqual((0f, 0f), QuizRules.ImageSize(320, 220, 0, 0));
            var q = Session().questions;
            Assert.AreEqual("question-101-a1b2c3d4e5f60718", QuizRules.ImageFile(q[0]));
            Assert.IsNull(QuizRules.ImageFile(q[1]));
        }

        // ---- Home and the screens ----

        [Test]
        public void Home_QuizzesIsOpen_ForGuestsToo()
        {
            Assert.IsFalse(HomeIcons.Ring.Single(i => i.Name == HomeIcons.QuizzesName).ComingSoon);
            Assert.IsFalse(ExploreHomeRules.NeedsAccount(HomeIcons.QuizzesName), "guests see the list; playing asks to sign up");
            Assert.AreEqual(UserSettings.Sanatan, QuizRules.StartMode(UserSettings.Sanatan));
            Assert.AreEqual(UserSettings.Satsang, QuizRules.StartMode(null));
        }

        [TestCase("Quizzes", "mode-satsang mode-sanatan loading list empty error error-text retry-button signup signup-button")]
        [TestCase("QuizPlay", "scroll loading question message progress-area progress countdown bar question-text hint image-slot image image-failed options group-name next-button skip-button message-title message-text message-button message-back")]
        [TestCase("QuizResult", "title group-name percent correct-count sparks reason again-button list-button review-title review")]
        public void Screens_HaveTheirElements(string screen, string names)
        {
            var root = Resources.Load<VisualTreeAsset>("Screens/" + screen).Instantiate();
            foreach (var name in names.Split(' ')) Assert.IsNotNull(root.Q(name), screen + ": " + name);
        }

        // ---- Markers, the disabled button, the review cards ----

        [TestCase(QuizTypes.MultiSelect, QuizPlayScreen.CheckboxClass)]
        [TestCase(QuizTypes.MultipleChoice, QuizPlayScreen.RadioClass)]
        [TestCase(QuizTypes.TrueFalse, QuizPlayScreen.RadioClass)]
        [TestCase(QuizTypes.ArrangeOrder, QuizPlayScreen.OrderClass)]
        public void Marker_SquareOnlyForMultiSelect(string type, string expected)
        {
            Assert.AreEqual(expected, QuizPlayScreen.MarkerClass(type));
            StringAssert.Contains("." + expected, QuizStyles, "the class has a style");
        }

        [Test]
        public void Screen_UsesTheMarkerAndTheDisabledState()
        {
            var code = File.ReadAllText(Path.Combine(Project, "Scripts", "UI", "Screens", "QuizPlayScreen" + ".cs"));
            StringAssert.Contains("BuildMarker(q.type, out var number)", code);
            StringAssert.Contains("SetMarker(badge, position > 0);", code);
            StringAssert.Contains("SetNextEnabled(next, play.CanGoOn);", code);
        }

        [Test]
        public void MultiSelect_Checked_IsTheFilledSquare_NotTheRoundCheck()
        {
            var box = QuizPlayScreen.BuildMarker(QuizTypes.MultiSelect, out _);
            Assert.IsTrue(box.ClassListContains(QuizPlayScreen.CheckboxClass));
            Assert.IsNotNull(box.Q(className: QuizPlayScreen.TickClass), "the white tick");
            Assert.IsNull(box.Q(className: QuizPlayScreen.RadioCheckClass), "no round check");
            Assert.IsFalse(box.ClassListContains(QuizPlayScreen.CheckboxCheckedClass));
            QuizPlayScreen.SetMarker(box, true);
            Assert.IsTrue(box.ClassListContains(QuizPlayScreen.CheckboxCheckedClass));
            QuizPlayScreen.SetMarker(box, false);
            Assert.IsFalse(box.ClassListContains(QuizPlayScreen.CheckboxCheckedClass));
            StringAssert.Contains("." + QuizPlayScreen.CheckboxCheckedClass + " {", QuizStyles);
        }

        [TestCase(QuizTypes.MultipleChoice)]
        [TestCase(QuizTypes.TrueFalse)]
        public void OneChoice_KeepsTheRoundCheck(string type)
        {
            var radio = QuizPlayScreen.BuildMarker(type, out _);
            QuizPlayScreen.SetMarker(radio, true);
            Assert.IsTrue(radio.ClassListContains(QuizPlayScreen.RadioClass));
            Assert.IsNotNull(radio.Q(className: QuizPlayScreen.RadioCheckClass));
            Assert.IsNull(radio.Q(className: QuizPlayScreen.TickClass));
            Assert.IsFalse(radio.ClassListContains(QuizPlayScreen.CheckboxCheckedClass));
        }

        [Test]
        public void ReviewHeading_IsOnASolidNavyPill()
        {
            const string pill = "quiz-result__review-title";
            var heading = Resources.Load<VisualTreeAsset>("Screens/QuizResult").Instantiate().Q("review-title");
            Assert.IsTrue(heading.ClassListContains(pill));
            var css = QuizStyles;
            int start = css.IndexOf("." + pill + " {", StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0);
            StringAssert.Contains("background-color: var(--color-navy-deep);", css.Substring(start, css.IndexOf('}', start) - start));
        }

        [Test]
        public void NextButton_DisabledClass_OnlyWhileDisabled()
        {
            var button = new Button();
            QuizPlayScreen.SetNextEnabled(button, false);
            Assert.IsFalse(button.enabledSelf);
            Assert.IsTrue(button.ClassListContains(QuizPlayScreen.DisabledClass));
            QuizPlayScreen.SetNextEnabled(button, true);
            Assert.IsTrue(button.enabledSelf);
            Assert.IsFalse(button.ClassListContains(QuizPlayScreen.DisabledClass));
            StringAssert.Contains("." + QuizPlayScreen.DisabledClass, QuizStyles);
        }

        [Test]
        public void ReviewCards_AreSolid() =>
            StringAssert.IsMatch(@"\.screen--festive\.screen--navy\s+\.card\.quiz-review\s*\{[^}]*background-color\s*:\s*var\(--color-navy-deep\)\s*;", QuizStyles);

        static string QuizStyles => File.ReadAllText(Path.Combine(Project, "UI", "Resources", "Screens", "Quizzes" + ".uss"));

        /// <summary>Every quiz text was written by us in Gujarati: for the client's review (MILESTONES.md).</summary>
        [Test]
        public void Texts_InEnglishAndGujarati()
        {
            var en = Strings("en").Keys.Where(k => k.StartsWith("quiz.")).ToList();
            var gu = Strings("gu");
            Assert.Greater(en.Count, 30);
            foreach (var key in en) Assert.IsTrue(gu[key].Any(c => c >= '\u0A80' && c <= '\u0AFF'), key);
        }
    }
}
