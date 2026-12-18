using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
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
    /// My Missed Questions and practice (backend migration 041, 18 Dec 2026): the card on the quiz list with the server's
    /// count, the screen (count + Practice + no-Sparks note; empty: "Great job!"; loading; error + Retry), practice on the same
    /// question screen titled "My Missed Questions", and the practice result (no Sparks line, the server's removedFromMissed
    /// and missedRemaining, "All done!", Practice again only while some are left). English and Gujarati.
    /// </summary>
    public class QuizMissed18DecTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));
        static VisualElement Load(string screen) => Resources.Load<VisualTreeAsset>("Screens/" + screen).Instantiate();
        static bool Shown(VisualElement e) => e.style.display != DisplayStyle.None;

        [SetUp]
        public void LoadTexts()
        {
            Loc.Reset();
            foreach (var language in new[] { Loc.English, Loc.Gujarati })
                Loc.Load(language, Source("Localization/" + language + ".json"));
            Loc.SetLanguage(Loc.English);
        }

        [TearDown]
        public void ForgetTexts() => Loc.Reset();

        sealed class FakeApi : IQuizApi
        {
            public int Total;
            public int? Page, PageSize;
            public QuizSession Practice;
            public ApiException PracticeError;
            public Task<QuizList> GetQuizzes(string mode, bool signedIn) => Task.FromResult(new QuizList());
            public Task<QuizSession> StartQuiz(long groupId) => Task.FromResult<QuizSession>(null);
            public Task<QuizResult> SubmitQuiz(string sessionId, QuizSubmitRequest request) => Task.FromResult<QuizResult>(null);
            public Task<MissedQuestionList> GetMissedQuestions(int page, int pageSize)
            {
                Page = page;
                PageSize = pageSize;
                return Task.FromResult(new MissedQuestionList { page = page, pageSize = pageSize, total = Total });
            }
            public Task<QuizSession> StartPractice() =>
                PracticeError != null ? Task.FromException<QuizSession>(PracticeError) : Task.FromResult(Practice);
        }

        const string PracticeStartJson = @"{ ""sessionId"": ""p1"", ""practice"": true, ""quizGroup"": null, ""expiresAt"": ""2026-12-18T15:30:00.000Z"",
            ""total"": 2, ""questions"": [
            { ""id"": 4, ""type"": ""multiple_choice"", ""difficulty"": ""easy"", ""text"": { ""en"": ""Q4"", ""gu"": null }, ""image"": null,
              ""options"": [ { ""id"": 11, ""text"": { ""en"": ""A"", ""gu"": null } }, { ""id"": 12, ""text"": { ""en"": ""B"", ""gu"": null } } ] },
            { ""id"": 9, ""type"": ""arrange_order"", ""difficulty"": ""hard"", ""text"": { ""en"": ""Q9"", ""gu"": null }, ""image"": null,
              ""options"": [ { ""id"": 21, ""text"": { ""en"": ""X"", ""gu"": null } }, { ""id"": 22, ""text"": { ""en"": ""Y"", ""gu"": null } } ] } ] }";

        const string PracticeSubmitJson = @"{ ""sessionId"": ""p1"", ""practice"": true, ""quizGroupId"": null,
            ""score"": { ""correct"": 3, ""total"": 8, ""percent"": 38 }, ""sparksEarned"": 0, ""reason"": null, ""results"": [],
            ""removedFromMissed"": 3, ""missedRemaining"": 5 }";

        static QuizResult PracticeResult(int? removed, int? left) =>
            new QuizResult { practice = true, score = new QuizScore { correct = 1, total = 2, percent = 50 }, removedFromMissed = removed, missedRemaining = left };

        // ---- Entry card on the quiz list ----

        [TestCase(0)]
        [TestCase(7)]
        [TestCase(48)]
        public void EntryCard_ShowsTheServersCount(int total)
        {
            var api = new FakeApi { Total = total };
            int count = new QuizService(api).MissedCount().GetAwaiter().GetResult();
            Assert.AreEqual(total, count, "the server's total, never counted in the app");
            Assert.AreEqual(1, api.Page);
            Assert.AreEqual(1, api.PageSize, "only the count is needed");

            var card = QuizzesScreen.MissedCard(count, null);
            Assert.AreEqual(QuizzesScreen.MissedCardName, card.name);
            Assert.IsTrue(card.ClassListContains("quiz-row"), "the quiz group cards' style");
            Assert.AreEqual("My Missed Questions", card.Q<Label>(className: "quiz-row__name").text);
            Assert.AreEqual(total + " questions", card.Q<Label>(QuizzesScreen.MissedCountName).text);
        }

        [Test]
        public void EntryCard_Gujarati_AndNoCountWhileUnknown()
        {
            Loc.SetLanguage(Loc.Gujarati);
            var card = QuizzesScreen.MissedCard(12, null);
            Assert.AreEqual("મારા ચૂકી ગયેલા પ્રશ્નો", card.Q<Label>(className: "quiz-row__name").text);
            Assert.AreEqual("12 પ્રશ્નો", card.Q<Label>(QuizzesScreen.MissedCountName).text);
            Assert.IsNull(QuizzesScreen.MissedCard(null, null).Q<Label>(QuizzesScreen.MissedCountName), "no number before the server answered");
        }

        [Test]
        public void EntryCard_NegativeServerTotal_IsZero()
        {
            Assert.AreEqual(0, new QuizService(new FakeApi { Total = -3 }).MissedCount().GetAwaiter().GetResult());
        }

        [Test]
        public void EntryCard_AtTheTop_RefreshedOnEveryShow()
        {
            var page = Load("Quizzes");
            var slot = page.Q("missed-slot");
            Assert.IsNotNull(slot);
            var content = slot.parent;
            Assert.Less(content.IndexOf(slot), content.IndexOf(page.Q(className: "quiz__filter")), "above the Satsang / Sanatan tabs");
            Assert.Less(content.IndexOf(slot), content.IndexOf(page.Q("list")));

            var code = Source("Scripts/UI/Screens/QuizzesScreen.cs");
            StringAssert.Contains("LoadMissed();   // fresh from the server after every quiz or practice", code);
            StringAssert.Contains("int total = await App.Quizzes.MissedCount();", code);
            StringAssert.Contains("if (guest) return;", code, "not in Explore mode");
        }

        // ---- My Missed Questions screen ----

        [Test]
        public void Screen_Count_PracticeButton_NoSparksNote()
        {
            var root = Load("MissedQuestions");
            MissedQuestionsScreen.ShowState(root, MissedRules.StateFor(12, failed: false), 12, null);
            Assert.IsTrue(Shown(root.Q("ready")));
            Assert.IsTrue(Shown(root.Q("practice-button")));
            Assert.IsFalse(Shown(root.Q("empty")));
            Assert.IsFalse(Shown(root.Q("loading")));
            Assert.IsFalse(Shown(root.Q("error")));
            Assert.AreEqual("12 questions", root.Q<Label>("count").text);
            var uxml = Source("UI/Resources/Screens/MissedQuestions.uxml");
            StringAssert.Contains("text=\"#missed.practice\"", uxml);
            StringAssert.Contains("text=\"#missed.no_sparks\"", uxml);
            var ready = root.Q("ready");
            var practice = root.Q("practice-button");
            var note = ready.Query<Label>(className: "missed__note").First();
            Assert.IsNotNull(note);
            Assert.Less(ready.IndexOf(practice), ready.IndexOf(note), "the note under the button");
        }

        [Test]
        public void Screen_Empty_WhenZero_NoPracticeButton()
        {
            Assert.AreEqual(MissedRules.State.Empty, MissedRules.StateFor(0, failed: false));
            var root = Load("MissedQuestions");
            MissedQuestionsScreen.ShowState(root, MissedRules.State.Empty, 0, null);
            Assert.IsTrue(Shown(root.Q("empty")));
            Assert.IsFalse(Shown(root.Q("ready")));
            Assert.IsFalse(Shown(root.Q("practice-button")), "no Practice when there is nothing to practise");
            StringAssert.Contains("text=\"#missed.empty\"", Source("UI/Resources/Screens/MissedQuestions.uxml"));
        }

        [Test]
        public void Screen_LoadingFirst()
        {
            Assert.AreEqual(MissedRules.State.Loading, MissedRules.StateFor(null, failed: false));
            var root = Load("MissedQuestions");
            MissedQuestionsScreen.ShowState(root, MissedRules.State.Loading, 0, null);
            Assert.IsTrue(Shown(root.Q("loading")));
            Assert.IsFalse(Shown(root.Q("ready")) || Shown(root.Q("empty")) || Shown(root.Q("error")));
        }

        [TestCase(QuizProblem.Offline)]
        [TestCase(QuizProblem.Server)]
        [TestCase(QuizProblem.RateLimited)]
        public void Screen_Error_ClearMessage_WithRetry(QuizProblem problem)
        {
            Assert.AreEqual(MissedRules.State.Error, MissedRules.StateFor(null, failed: true));
            Assert.AreEqual(MissedRules.State.Error, MissedRules.StateFor(4, failed: true));
            var root = Load("MissedQuestions");
            MissedQuestionsScreen.ShowState(root, MissedRules.State.Error, 0, QuizErrors.KeyFor(problem));
            Assert.IsTrue(Shown(root.Q("error")));
            Assert.IsFalse(Shown(root.Q("practice-button")));
            var text = root.Q<Label>("error-text").text;
            Assert.AreEqual(Loc.Get(QuizErrors.KeyFor(problem)), text);
            Assert.AreNotEqual(QuizErrors.KeyFor(problem), text, "a real message, not a key");
            Assert.IsNotNull(root.Q<Button>("retry-button"), "Retry");
            StringAssert.Contains("OnClick(\"retry-button\", Load);", Source("Scripts/UI/Screens/MissedQuestionsScreen.cs"));
        }

        // ---- Practice on the same question screen ----

        [Test]
        public void Practice_StartsFromTheServer_SameQuestionScreen()
        {
            var api = new FakeApi { Practice = ApiClient.Deserialize<QuizSession>(PracticeStartJson) };
            var session = new QuizService(api).StartPractice().GetAwaiter().GetResult();
            Assert.IsTrue(session.practice);
            Assert.IsNull(session.quizGroup);
            Assert.AreEqual(2, new QuizPlay(session).Total, "the server's questions");

            var screen = QuizPlayScreen.Practice();
            Assert.IsTrue(screen.IsPractice);
            Assert.IsInstanceOf<QuizPlayScreen>(screen, "the normal quiz question screen, every question type");
            StringAssert.Contains("practice ? await App.Quizzes.StartPractice() : await App.Quizzes.Start(group.id)",
                Source("Scripts/UI/Screens/QuizPlayScreen.cs"));
        }

        [Test]
        public void Practice_Title_IsMyMissedQuestions_EnAndGu()
        {
            var group = new QuizGroup { id = 1, name = new QuizText { en = "Sabha 1-10", gu = "સભા 1-10" } };
            Assert.AreEqual("My Missed Questions", QuizPlayScreen.Title(null, practice: true));
            Assert.AreEqual("Sabha 1-10", QuizPlayScreen.Title(group, practice: false));
            Loc.SetLanguage(Loc.Gujarati);
            Assert.AreEqual("મારા ચૂકી ગયેલા પ્રશ્નો", QuizPlayScreen.Title(null, practice: true));
            Assert.AreEqual("સભા 1-10", QuizPlayScreen.Title(group, practice: false));
        }

        [Test]
        public void Practice_NothingToPractise_FriendlyMessage()
        {
            var problem = QuizErrors.Of(new ApiException(404, "NO_MISSED_QUESTIONS", "x"));
            Assert.AreEqual(QuizProblem.NoMissed, problem);
            Assert.AreEqual("missed.empty", QuizErrors.KeyFor(problem));
            var api = new FakeApi { PracticeError = new ApiException(404, "NO_MISSED_QUESTIONS", "x") };
            var e = Assert.Throws<ApiException>(() => new QuizService(api).StartPractice().GetAwaiter().GetResult());
            Assert.AreEqual("NO_MISSED_QUESTIONS", e.Code);
        }

        // ---- Practice result ----

        [Test]
        public void PracticeSubmit_Parses()
        {
            var r = ApiClient.Deserialize<QuizResult>(PracticeSubmitJson);
            Assert.IsTrue(r.practice);
            Assert.AreEqual(3, r.removedFromMissed);
            Assert.AreEqual(5, r.missedRemaining);
            Assert.AreEqual(0, r.sparksEarned);
            Assert.IsNull(r.reason);
            var normal = ApiClient.Deserialize<QuizResult>(@"{ ""sessionId"": ""s"", ""sparksEarned"": 10, ""reason"": ""FULL"" }");
            Assert.IsNull(normal.removedFromMissed, "a normal quiz has neither field");
            Assert.IsNull(normal.missedRemaining);
        }

        [Test]
        public void PracticeResult_RemovedAndLeft_FromTheServer_NoSparksLine()
        {
            var root = Load("QuizResult");
            QuizResultScreen.ShowPractice(root, ApiClient.Deserialize<QuizResult>(PracticeSubmitJson));
            Assert.IsFalse(Shown(root.Q("sparks")), "no Sparks line");
            Assert.IsFalse(Shown(root.Q("reason")), "no reward message");
            Assert.AreEqual("3 questions removed from your list", root.Q<Label>("removed").text);
            Assert.AreEqual("5 left to practice", root.Q<Label>("left").text);
            Assert.IsTrue(Shown(root.Q("removed")));
            Assert.IsTrue(Shown(root.Q("left")));
            Assert.IsTrue(Shown(root.Q("again-button")), "Practice again while some are left");
            Assert.IsNotNull(root.Q<Button>("list-button"), "Back to quizzes");
        }

        [Test]
        public void PracticeResult_Gujarati()
        {
            Loc.SetLanguage(Loc.Gujarati);
            var root = Load("QuizResult");
            QuizResultScreen.ShowPractice(root, PracticeResult(2, 4));
            Assert.AreEqual("2 પ્રશ્નો તમારી યાદીમાંથી દૂર થયા", root.Q<Label>("removed").text);
            Assert.AreEqual("4 પ્રેક્ટિસ માટે બાકી", root.Q<Label>("left").text);
            QuizResultScreen.ShowPractice(root, PracticeResult(4, 0));
            Assert.AreEqual("બધું પૂરું!", root.Q<Label>("left").text);
        }

        [Test]
        public void PracticeResult_NoneLeft_AllDone_NoPracticeAgain()
        {
            var root = Load("QuizResult");
            QuizResultScreen.ShowPractice(root, PracticeResult(6, 0));
            Assert.AreEqual("6 questions removed from your list", root.Q<Label>("removed").text);
            Assert.AreEqual("All done!", root.Q<Label>("left").text);
            Assert.IsFalse(Shown(root.Q("again-button")), "Practice again only while some are left");
            Assert.IsFalse(Shown(root.Q("sparks")));
            var view = MissedRules.Practice(PracticeResult(6, 0));
            Assert.IsFalse(view.PracticeAgain);
            Assert.AreEqual("missed.all_done", view.LeftKey);
        }

        [Test]
        public void PracticeResult_FieldsMissing_LinesHidden_NoCrash()
        {
            var root = Load("QuizResult");
            Assert.DoesNotThrow(() => QuizResultScreen.ShowPractice(root, PracticeResult(null, null)));
            Assert.IsFalse(Shown(root.Q("removed")));
            Assert.IsFalse(Shown(root.Q("left")));
            Assert.IsFalse(Shown(root.Q("again-button")));
            Assert.DoesNotThrow(() => QuizResultScreen.ShowPractice(root, null), "the result never arrived");
            Assert.IsTrue(Shown(root.Q("reason")), "only the submitted note then");
        }

        [Test]
        public void PracticeResult_Screen_UsesTheServersNumbers_NoReward()
        {
            var code = Source("Scripts/UI/Screens/QuizResultScreen.cs");
            StringAssert.Contains("if (practice) ShowPractice(Root, result,", code);
            StringAssert.Contains("if (celebrated || practice ||", code, "no Sparks celebration in practice");
            StringAssert.Contains("App.Screens.Replace(practice ? QuizPlayScreen.Practice() : new QuizPlayScreen(group))", code);
            StringAssert.Contains("SetText(again, \"missed.practice_again\")", code);
            // Practice replaces My Missed Questions, so Back / "Back to quizzes" return to the quiz list (its count reloads).
            StringAssert.Contains("App.Screens.Replace(QuizPlayScreen.Practice())", Source("Scripts/UI/Screens/MissedQuestionsScreen.cs"));
        }

        // ---- Texts and wrapping ----

        [TestCase("missed.title", "My Missed Questions", "મારા ચૂકી ગયેલા પ્રશ્નો")]
        [TestCase("missed.practice", "Practice", "પ્રેક્ટિસ કરો")]
        [TestCase("missed.no_sparks", "Practice gives no Sparks.", "પ્રેક્ટિસમાં સ્પાર્ક્સ મળતા નથી.")]
        [TestCase("missed.empty", "No missed questions. Great job!", "કોઈ ચૂકી ગયેલા પ્રશ્નો નથી. શાબાશ!")]
        [TestCase("missed.all_done", "All done!", "બધું પૂરું!")]
        [TestCase("missed.practice_again", "Practice again", "ફરી પ્રેક્ટિસ કરો")]
        public void Texts_EnglishAndGujarati(string key, string english, string gujarati)
        {
            Assert.AreEqual(english, Loc.GetIn(Loc.English, key));
            Assert.AreEqual(gujarati, Loc.GetIn(Loc.Gujarati, key));
        }

        [Test]
        public void Texts_WithNumbers_EnglishAndGujarati()
        {
            Assert.AreEqual("3 questions removed from your list", Loc.GetIn(Loc.English, "missed.removed", 3));
            Assert.AreEqual("3 પ્રશ્નો તમારી યાદીમાંથી દૂર થયા", Loc.GetIn(Loc.Gujarati, "missed.removed", 3));
            Assert.AreEqual("5 left to practice", Loc.GetIn(Loc.English, "missed.left", 5));
            Assert.AreEqual("5 પ્રેક્ટિસ માટે બાકી", Loc.GetIn(Loc.Gujarati, "missed.left", 5));
        }

        [Test]
        public void LongGujarati_Wraps_NeverCut()
        {
            var uss = Source("UI/Resources/Screens/Quizzes.uss");
            int at = uss.IndexOf(".missed__text {", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0);
            var rule = uss.Substring(at, uss.IndexOf('}', at) - at);
            StringAssert.Contains("white-space: normal;", rule);
            StringAssert.Contains("align-self: stretch;", rule);
            Assert.IsFalse(Regex.IsMatch(rule, @"(?<![-\w])(height|max-height):"), "no fixed height");
            var root = Load("MissedQuestions");
            foreach (var name in new[] { "count", "error-text" })
                Assert.IsTrue(root.Q<Label>(name).ClassListContains("missed__text"), name);
            Assert.IsTrue(root.Query<Label>(className: "missed__text").ToList().Count >= 4, "title, empty, count, note, error");
            var result = Load("QuizResult");
            foreach (var name in new[] { "removed", "left" })
                Assert.IsTrue(result.Q<Label>(name).ClassListContains("quiz-result__reason"), name + ": wraps like the reward message");
            Assert.IsTrue(QuizzesScreen.MissedCard(3, null).Q<Label>(className: "quiz-row__name") != null, "the card's name wraps like the group names");
        }
    }
}
