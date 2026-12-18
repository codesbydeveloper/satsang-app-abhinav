using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// The longest quiz texts (client, 16 Dec 2026): a question of 120 characters and options of 75, in English and
    /// Gujarati, built here. The real play and review screens on 360 × 640 and a tall phone: no text cut, nothing overlaps,
    /// Next below the last option, and what does not fit scrolls. The picture gives way before the page scrolls further.
    /// </summary>
    public class QuizLongTexts16DecTests
    {
        const int QuestionLength = 120, OptionLength = 75;
        const string PictureQuestion = "picture";

        const string EnglishWords = "Which of these teachings did Bhagwan Swaminarayan explain to his devotees in the village assembly during the festival season";
        const string GujaratiWords = "ભગવાન સ્વામિનારાયણે ભક્તોને કયા ગામની સભામાં સત્સંગ અને સેવાનો મહિમા સમજાવ્યો હતો તે પ્રસંગનું સાચું વર્ણન પસંદ કરો";

        static readonly Vector2[] Phones = { new Vector2(360f, 640f), new Vector2(412f, 915f) };

        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string path) => File.ReadAllText(Path.Combine(Project, path.Replace('/', Path.DirectorySeparatorChar)));

        [SetUp]
        public void SetUp()
        {
            foreach (var lang in new[] { Loc.English, Loc.Gujarati }) Loc.Load(lang, Source("Localization/" + lang + ".json"));
        }

        [TearDown]
        public void TearDown() => Loc.Reset();

        /// <summary>Real words up to exactly this many characters; <paramref name="first"/> = the word it starts with.</summary>
        static string Long(string language, int length, int first = 0)
        {
            var words = (language == Loc.Gujarati ? GujaratiWords : EnglishWords).Split(' ');
            var text = words[first % words.Length];
            for (int i = first + 1; text.Length < length; i++) text += " " + words[i % words.Length];
            text = text.Substring(0, length);
            return text.EndsWith(" ") ? text.Substring(0, length - 1) + (language == Loc.Gujarati ? "ક" : "s") : text;
        }

        static QuizText Both(int length, int first) =>
            new QuizText { en = Long(Loc.English, length, first), gu = Long(Loc.Gujarati, length, first) };

        static QuizSession Session(string type)
        {
            bool picture = type == PictureQuestion;
            int options = type == QuizTypes.TrueFalse ? 2 : picture ? 4 : 6;
            return new QuizSession
            {
                sessionId = "s", total = 1,
                questions = new List<QuizQuestion>
                {
                    new QuizQuestion
                    {
                        id = 1, type = picture ? QuizTypes.MultipleChoice : type, text = Both(QuestionLength, 0),
                        image = picture ? new QuizImage { url = "x", version = "1", width = 800, height = 600 } : null,
                        options = Enumerable.Range(1, options).Select(i => new QuizOption { id = i, text = Both(OptionLength, i) }).ToList(),
                    },
                },
            };
        }

        sealed class FakeApi : IQuizApi
        {
            public QuizSession Answer;
            public Task<QuizList> GetQuizzes(string mode, bool signedIn) => Task.FromResult(new QuizList());
            public Task<QuizSession> StartQuiz(long groupId) => Task.FromResult(Answer);
            public Task<QuizResult> SubmitQuiz(string sessionId, QuizSubmitRequest request) => Task.FromResult<QuizResult>(null);
            public Task<MissedQuestionList> GetMissedQuestions(int page, int pageSize) => Task.FromResult(new MissedQuestionList());
            public Task<QuizSession> StartPractice() => Task.FromResult(Answer);
        }

        static QuizGroup Group => new QuizGroup { id = 1, name = new QuizText { en = "Sabha 1-10", gu = "સભા 1-10" } };

        /// <summary>Shows the real screen in a window, as large as the phone.</summary>
        static void Open(EditorWindow window, AppScreen screen, Vector2 size, QuizSession session)
        {
            var client = new ApiClient(new MemoryTokenStore());
            var auth = new AuthService(client);
            var app = new AppServices(client, auth, null, new UserSettings(new MemoryStore(), auth), null, null);
            typeof(AppServices).GetProperty(nameof(AppServices.Quizzes)).GetSetMethod(true)
                .Invoke(app, new object[] { new QuizService(new FakeApi { Answer = session }) });
            window.Show();
            var host = new VisualElement();
            host.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/_Project/UI/Styles/Theme" + ".uss"));
            host.style.position = Position.Absolute;
            host.style.width = size.x;
            host.style.height = size.y;
            window.rootVisualElement.Add(host);
            new ScreenManager(host, app).Push(screen);
        }

        static IEnumerator Settle(EditorWindow window, VisualElement part)
        {
            Assert.IsNotNull(part, "the part of the screen this test waits for");
            for (int i = 0; i < 60 && !(part.layout.height > 0f); i++) { window.Repaint(); yield return null; }
            for (int i = 0; i < 8; i++) { window.Repaint(); yield return null; }   // the fonts, then the picture
            Assert.Greater(part.layout.height, 0f, "laid out");
        }

        static float TextHeight(Label label, string text) => label.MeasureTextSize(text, label.contentRect.width,
            VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined).y;

        static int Lines(Label label) => Mathf.RoundToInt(TextHeight(label, label.text) / TextHeight(label, label.text.Substring(0, 1)));

        static void AssertNotCut(Label label, string expected)
        {
            Assert.IsNotNull(label, "no label for: " + expected);
            Assert.AreEqual(expected, label.text);
            Assert.AreEqual(WhiteSpace.Normal, label.resolvedStyle.whiteSpace, "wraps: " + expected);
            Assert.GreaterOrEqual(label.contentRect.height, TextHeight(label, label.text) - 1.5f, "every line has its room: " + expected);
            foreach (var word in label.text.Split(' '))
            {
                float width = label.MeasureTextSize(word, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                Assert.LessOrEqual(width, label.contentRect.width + 2f, "no word is cut: " + word);
            }
        }

        /// <summary>In the column of the page, top to bottom, without overlaps (positions inside the parent: no animation in them).</summary>
        static void AssertStacked(IEnumerable<VisualElement> parts, string label)
        {
            VisualElement last = null;
            foreach (var part in parts.Where(p => p.resolvedStyle.display != DisplayStyle.None))
            {
                Assert.Greater(part.layout.height, 0f, label + ": " + part.name);
                if (last != null) Assert.GreaterOrEqual(part.layout.yMin, last.layout.yMax - 1f, label + ": " + last.name + " and " + part.name);
                last = part;
            }
        }

        /// <summary>The whole page can be reached: it fits, or it scrolls to its very end; never sideways.</summary>
        static void AssertReachable(ScrollView scroll, VisualElement last)
        {
            Assert.IsNotNull(scroll, "the page has a ScrollView named scroll");
            Assert.IsNotNull(last, "the last element of the page");
            Assert.AreSame(scroll, last.GetFirstAncestorOfType<ScrollView>(), last.name + ": inside the scrolling page");
            var content = scroll.contentContainer;
            float end = last.layout.height;
            // hierarchy.parent, not parent: the logical parent of the page is the ScrollView itself, so going up with
            // "parent" skips the content container and runs past the root.
            var e = last;
            for (; e != null && e != content; e = e.hierarchy.parent) end += e.layout.y;
            Assert.IsNotNull(e, last.name + ": inside the ScrollView's content container");
            float room = scroll.contentViewport.layout.height;
            Assert.LessOrEqual(end, content.layout.height + 1f, "the page is as long as its content");
            Assert.GreaterOrEqual(scroll.verticalScroller.highValue, content.layout.height - room - 1f, "scrolls to the end");
            Assert.LessOrEqual(content.layout.width, scroll.contentViewport.layout.width + 1f, "never sideways");
        }

        // ---- The texts of this test ----

        [Test]
        public void GeneratedTexts_HaveTheLongestLength()
        {
            foreach (var lang in new[] { Loc.English, Loc.Gujarati })
            {
                Assert.AreEqual(QuestionLength, Long(lang, QuestionLength).Length);
                for (int i = 1; i <= 6; i++) Assert.AreEqual(OptionLength, Long(lang, OptionLength, i).Length);
            }
            Assert.IsTrue(Long(Loc.Gujarati, OptionLength).Any(c => c >= '઀' && c <= '૿'));
        }

        // ---- Playing ----

        [UnityTest]
        public IEnumerator Play_LongestTexts_NothingCut_FitsOrScrolls(
            [Values("en", "gu")] string language, [Values(0, 1)] int phone,
            [Values(QuizTypes.MultipleChoice, QuizTypes.MultiSelect, QuizTypes.TrueFalse, QuizTypes.ArrangeOrder, PictureQuestion)] string type)
        {
            Loc.SetLanguage(language);
            var session = Session(type);
            var q = session.questions[0];
            var window = ScriptableObject.CreateInstance<EditorWindow>();
            try
            {
                var screen = new QuizPlayScreen(Group);
                Open(window, screen, Phones[phone], session);
                var root = screen.Root;
                var question = root.Q("question");
                yield return Settle(window, question);

                var text = root.Q<Label>("question-text");
                AssertNotCut(text, QuizRules.Text(q.text, language));
                Assert.GreaterOrEqual(text.resolvedStyle.fontSize, QuizRules.QuestionMinFont, "readable");
                Assert.LessOrEqual(Lines(text), 5);

                var optionList = root.Q("options");
                Assert.IsNotNull(optionList, "the option list");
                var options = optionList.Children().ToList();
                Assert.AreEqual(q.options.Count, options.Count);
                var fonts = new List<float>();
                for (int i = 0; i < options.Count; i++)
                {
                    var label = options[i].Q<Label>(className: "quiz-option__text");
                    AssertNotCut(label, QuizRules.Text(q.options[i].text, language));
                    Assert.LessOrEqual(Lines(label), 4, "about 2 to 3 lines");
                    Assert.GreaterOrEqual(label.layout.yMin, 0f, "inside its button");
                    Assert.LessOrEqual(label.layout.yMax, options[i].layout.height, "the button grows with its text");
                    Assert.LessOrEqual(label.layout.xMax, options[i].layout.width);
                    fonts.Add(label.resolvedStyle.fontSize);
                }
                Assert.AreEqual(1, fonts.Distinct().Count(), "one size for all options");
                Assert.GreaterOrEqual(fonts[0], QuizRules.OptionMinFont, "readable");

                AssertStacked(question.Children(), "page");
                AssertStacked(options, "options");
                AssertReachable(root.Q<ScrollView>("scroll"), root.Q("skip-button"));

                if (type != PictureQuestion) yield break;
                var image = root.Q("image");
                Assert.IsNotNull(image, "the question's picture");
                Assert.AreEqual(QuizRules.ImageMinHeight, image.layout.height, 2f, "the picture gave way to the long texts");
                Assert.AreEqual(800f / 600f, image.layout.width / image.layout.height, 0.03f, "never stretched");
            }
            finally { window.Close(); }
        }

        [UnityTest]
        public IEnumerator Play_ShortTexts_KeepTheirSize_AndTheLargePicture([Values("en", "gu")] string language)
        {
            Loc.SetLanguage(language);
            var session = Session(PictureQuestion);
            var q = session.questions[0];
            q.text = Both(12, 0);
            q.options = q.options.Take(2).ToList();
            foreach (var option in q.options) option.text = Both(8, 0);
            var window = ScriptableObject.CreateInstance<EditorWindow>();
            try
            {
                var screen = new QuizPlayScreen(Group);
                Open(window, screen, Phones[1], session);
                yield return Settle(window, screen.Root.Q("question"));
                Assert.AreEqual(QuizRules.QuestionFont, screen.Root.Q<Label>("question-text").resolvedStyle.fontSize, 0.01f);
                foreach (var label in screen.Root.Query<Label>(className: "quiz-option__text").ToList())
                    Assert.AreEqual(QuizRules.OptionFont, label.resolvedStyle.fontSize, 0.01f);
                Assert.AreEqual(QuizRules.ImageMaxHeight, screen.Root.Q("image").layout.height, 2f, "room enough: full size");
            }
            finally { window.Close(); }
        }

        // ---- The review ----

        [UnityTest]
        public IEnumerator Review_LongestTexts_NothingCut([Values("en", "gu")] string language, [Values(0, 1)] int phone,
            [Values(QuizTypes.MultipleChoice, QuizTypes.MultiSelect, QuizTypes.TrueFalse, QuizTypes.ArrangeOrder)] string type)
        {
            Loc.SetLanguage(language);
            var session = Session(type);
            var q = session.questions[0];
            bool several = type == QuizTypes.MultiSelect || type == QuizTypes.ArrangeOrder;
            var chosen = several ? q.options : q.options.Take(1).ToList();
            var result = new QuizResult
            {
                score = new QuizScore { correct = 0, total = 1 }, reason = "LOW_SCORE",
                results = new List<QuizQuestionResult>
                {
                    new QuizQuestionResult
                    {
                        questionId = 1, type = type, yourOptionIds = chosen.Select(o => o.id).ToList(),
                        correctAnswer = chosen.Select(o => o.text).ToList(), explanation = Both(300, 3),
                    },
                },
            };
            var window = ScriptableObject.CreateInstance<EditorWindow>();
            try
            {
                var screen = new QuizResultScreen(Group, session, result);
                Open(window, screen, Phones[phone], session);
                var card = screen.Root.Q(className: "quiz-review");
                yield return Settle(window, card);

                AssertNotCut(card.Q<Label>(className: "quiz-review__question"), QuizRules.Text(q.text, language));
                string Answer(int i) => (type == QuizTypes.ArrangeOrder ? (i + 1).ToString(CultureInfo.InvariantCulture) + ". " : string.Empty)
                    + QuizRules.Text(chosen[i].text, language);
                var values = card.Query<Label>(className: "quiz-review__value").ToList();
                Assert.AreEqual(2 * chosen.Count + 1, values.Count, "your answers, the right ones, the explanation: a text each");
                for (int i = 0; i < chosen.Count; i++)
                {
                    AssertNotCut(values[i], Answer(i));
                    AssertNotCut(values[chosen.Count + i], Answer(i));
                }
                AssertNotCut(values.Last(), QuizRules.Text(result.results[0].explanation, language));
                AssertStacked(card.Children().Where(c => c is Label), "review card");
                Assert.LessOrEqual(values.Last().layout.yMax, card.layout.height, "the card grows with its texts");
                AssertReachable(screen.Root.Q<ScrollView>("scroll"), card);
            }
            finally { window.Close(); }
        }

        // ---- The rules ----

        [Test]
        public void FitFont_ShrinksOnlyAsFarAsNeeded()
        {
            float Fit(float text, float word) => QuizRules.FitFont(text, word, 300f, 4, 24f, 18f);
            Assert.AreEqual(24f, Fit(1000f, 100f), "fits: full size");
            float smaller = Fit(1200f, 100f);
            Assert.That(smaller, Is.InRange(18f, 23f));
            Assert.LessOrEqual(1200f * smaller / 24f, 300f * 4f, "four lines");
            Assert.AreEqual(18f, Fit(9000f, 100f), "never below the readable size: more lines instead");
            Assert.LessOrEqual(500f * Fit(500f, 500f) / 24f, 300f, "one very long word is never cut");
            Assert.AreEqual(24f, QuizRules.FitFont(1000f, 100f, 0f, 4, 24f, 18f), "not laid out yet");
        }

        [Test]
        public void Picture_GivesWayFirst_DownToItsMinimum()
        {
            Assert.AreEqual(QuizRules.ImageMaxHeight, QuizRules.ImageHeightFor(800f, 300f));
            Assert.AreEqual(180f, QuizRules.ImageHeightFor(640f, 460f));
            Assert.AreEqual(QuizRules.ImageMinHeight, QuizRules.ImageHeightFor(640f, 900f), "then the page scrolls");
            Assert.AreEqual(QuizRules.ImageMaxHeight, QuizRules.ImageHeightFor(0f, 300f), "not laid out yet");
        }

        [Test]
        public void FullSizes_MatchTheStylesheet()
        {
            var theme = Source("UI/Styles/Theme" + ".uss");
            StringAssert.Contains("--font-heading: " + QuizRules.QuestionFont.ToString(CultureInfo.InvariantCulture) + "px;", theme);
            StringAssert.Contains("--font-body: " + QuizRules.OptionFont.ToString(CultureInfo.InvariantCulture) + "px;", theme);
            var label = Resources.Load<VisualTreeAsset>("Screens/QuizPlay").Instantiate().Q("question-text");
            Assert.IsTrue(label.ClassListContains(TextFit.OptOutClass), "only one rule sets its font");
            Assert.IsTrue(label.ClassListContains("heading"));
        }
    }
}
