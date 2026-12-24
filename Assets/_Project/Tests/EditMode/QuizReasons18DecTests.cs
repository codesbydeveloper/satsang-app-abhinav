using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// The backend's new quiz rules (migration 041, 18 Dec 2026): the server decides the length (quizRules.questionsPerQuiz,
    /// default 20, 5–50), so the progress text and bar use the questions it sent; the submit response always has a reward
    /// reason, each with its own message in English and Gujarati ({n} = the server's sparksEarned); an unknown or missing
    /// reason shows only the Sparks number.
    /// </summary>
    public class QuizReasons18DecTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        [SetUp]
        public void LoadTexts()
        {
            Loc.Reset();
            foreach (var language in new[] { Loc.English, Loc.Gujarati })
                Loc.Load(language, Source("Localization/" + language + ".json"));
        }

        [TearDown]
        public void ForgetTexts() => Loc.Reset();

        static string In(string language, string key, params object[] args) => Loc.GetIn(language, key, args);

        // ---- Quiz length from the server ----

        /// <summary>A start response with <paramref name="count"/> questions, as the server sends it (total = the count).</summary>
        static QuizSession Session(int count)
        {
            var questions = string.Join(",", Enumerable.Range(1, count).Select(i =>
                $@"{{ ""id"": {i}, ""type"": ""multiple_choice"", ""difficulty"": ""easy"", ""text"": {{ ""en"": ""Q{i}"", ""gu"": null }}, ""image"": null,
                   ""options"": [ {{ ""id"": {1000 + 2 * i}, ""text"": {{ ""en"": ""A"", ""gu"": null }} }}, {{ ""id"": {1001 + 2 * i}, ""text"": {{ ""en"": ""B"", ""gu"": null }} }} ] }}"));
            var json = $@"{{ ""sessionId"": ""s"", ""quizGroup"": {{ ""id"": 1, ""mode"": ""satsang"", ""name"": {{ ""en"": ""Sabha"", ""gu"": null }}, ""type"": ""sabha_range"" }},
                ""expiresAt"": ""2026-12-18T15:30:00.000Z"", ""total"": {count}, ""questions"": [ {questions} ] }}";
            return ApiClient.Deserialize<QuizSession>(json);
        }

        [TestCase(5)]
        [TestCase(20)]
        [TestCase(50)]
        public void Length_IsTheServersCount_ProgressTextAndBar(int count)
        {
            var play = new QuizPlay(Session(count));
            Assert.AreEqual(count, play.Total);
            Assert.AreEqual("1/" + count, QuizRules.Fraction(play.Number, play.Total));
            Assert.AreEqual(100f / count, QuizRules.ProgressPercent(play.Number, play.Total), 0.001f);
            for (int i = 1; i < count; i++)
            {
                Assert.IsFalse(play.IsLast, $"question {play.Number} of {count}");
                play.Next();
            }
            Assert.IsTrue(play.IsLast, "the last question is the server's last");
            Assert.AreEqual(count + "/" + count, QuizRules.Fraction(play.Number, play.Total));
            Assert.AreEqual(100f, QuizRules.ProgressPercent(play.Number, play.Total), 0.001f, "full at the end");
            Assert.AreEqual(count, play.ToRequest().answers.Count, "every question is sent (left out = [])");
        }

        [Test]
        public void Length_FewerQuestionsThanTheRule_UsesWhatWasSent()
        {
            // A group with fewer usable questions gives all of them: the questions sent are the length.
            var session = Session(7);
            session.total = 20;
            Assert.AreEqual(7, new QuizPlay(session).Total);
            Assert.AreEqual(0f, QuizRules.ProgressPercent(1, 0), "never divides by zero");
            Assert.AreEqual(100f, QuizRules.ProgressPercent(60, 50), "never past the end");
        }

        [Test]
        public void Length_NoFixedNumber_ProgressFitsUpTo50()
        {
            var play = Source("Scripts/UI/Screens/QuizPlayScreen.cs");
            StringAssert.Contains("QuizRules.Fraction(play.Number, play.Total)", play);
            StringAssert.Contains("QuizRules.ProgressPercent(play.Number, play.Total)", play);
            var core = Source("Scripts/Core/Quizzes.cs");
            StringAssert.Contains("public int Total => Session.questions.Count;", core);
            StringAssert.DoesNotContain("5–10 questions", core, "the old fixed length is gone");

            // "50/50" stays on one line next to the countdown; the bar is a share of the track, not a fixed width.
            var uss = Source("UI/Resources/Screens/Quizzes.uss");
            var progress = Rule(uss, ".quiz-play__progress");
            StringAssert.Contains("white-space: nowrap;", progress);
            StringAssert.Contains("flex-shrink: 0;", progress);
            Assert.IsFalse(Regex.IsMatch(Rule(uss, ".quiz-play__bar"), @"(?<![-\w])width:"), "the bar's width comes from the code");
            StringAssert.Contains("justify-content: space-between;", Rule(uss, ".quiz-play__top"));
        }

        static string Rule(string uss, string selector)
        {
            int at = uss.IndexOf(selector + " {", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0, selector);
            return uss.Substring(at, uss.IndexOf('}', at) - at);
        }

        // ---- Reward messages ----

        [TestCase("FULL", 20, "You earned 20 Sparks!", "તમે 20 સ્પાર્ક્સ મેળવ્યા!")]
        [TestCase("REPEAT_REDUCED", 10, "Replay reward: 10 Sparks", "ફરીથી રમવાનું ઇનામ: 10 સ્પાર્ક્સ")]
        [TestCase("ALREADY_EARNED_TODAY", 0, "You already earned Sparks for this quiz today.", "આ ક્વિઝ માટે તમે આજે સ્પાર્ક્સ મેળવી લીધા છે.")]
        [TestCase("LOW_SCORE", 0, "Score higher to earn Sparks. Try again!", "સ્પાર્ક્સ મેળવવા વધુ સ્કોર કરો. ફરી પ્રયાસ કરો!")]
        [TestCase("NO_REWARD_SET", 0, "No Sparks for this quiz.", "આ ક્વિઝ માટે કોઈ સ્પાર્ક્સ નથી.")]
        public void EachReason_ItsMessage_EnglishAndGujarati(string reason, int sparks, string english, string gujarati)
        {
            var view = QuizRules.Reward(sparks, reason);
            Assert.IsNotNull(view.MessageKey, reason);
            Assert.AreEqual(english, In(Loc.English, view.MessageKey, sparks));
            Assert.AreEqual(gujarati, In(Loc.Gujarati, view.MessageKey, sparks));
            if (sparks > 0) Assert.AreEqual("quiz.sparks_earned", view.SparksKey, "the big +N Sparks stays when Sparks were earned");
            else Assert.IsNull(view.SparksKey, "no +0 next to the message");
        }

        [Test]
        public void Reasons_AreTheServersNames()
        {
            CollectionAssert.AreEquivalent(new[] { "FULL", "REPEAT_REDUCED", "ALREADY_EARNED_TODAY", "LOW_SCORE", "NO_REWARD_SET" },
                new[] { QuizRules.ReasonFull, QuizRules.ReasonRepeat, QuizRules.ReasonEarnedToday, QuizRules.ReasonLowScore, QuizRules.ReasonNoReward });
        }

        [Test]
        public void SparksNumber_FromTheServer_NeverComputed()
        {
            // The same reason with another server number gives that number: the app only shows sparksEarned.
            Assert.AreEqual("Replay reward: 7 Sparks", In(Loc.English, QuizRules.Reward(7, "REPEAT_REDUCED").MessageKey, 7));
            Assert.AreEqual("You earned 35 Sparks!", In(Loc.English, QuizRules.Reward(35, "FULL").MessageKey, 35));
            var screen = Source("Scripts/UI/Screens/QuizResultScreen.cs");
            StringAssert.Contains("var reward = QuizRules.Reward(result.sparksEarned, result.reason);", screen);
            StringAssert.Contains("SetText(reason, Plural.Key(reward.MessageKey, result.sparksEarned), result.sparksEarned);", screen);
            StringAssert.Contains("SetText(sparks, Plural.Key(reward.SparksKey, result.sparksEarned), result.sparksEarned);", screen);
        }

        [TestCase(null, 0, "0 Sparks", "0 સ્પાર્ક્સ")]
        [TestCase(null, 15, "+15 Sparks", "+15 સ્પાર્ક્સ")]
        [TestCase("SOMETHING_NEW", 0, "0 Sparks", "0 સ્પાર્ક્સ")]
        [TestCase("SOMETHING_NEW", 12, "+12 Sparks", "+12 સ્પાર્ક્સ")]
        [TestCase("", 0, "0 Sparks", "0 સ્પાર્ક્સ")]
        public void UnknownOrMissingReason_OnlyTheSparksNumber_NoCrash(string reason, int sparks, string english, string gujarati)
        {
            QuizRules.RewardView view = default;
            Assert.DoesNotThrow(() => view = QuizRules.Reward(sparks, reason));
            Assert.IsNull(view.MessageKey, "no message for a reason this version does not know");
            Assert.IsNotNull(view.SparksKey, "never an empty card");
            Assert.AreEqual(english, In(Loc.English, view.SparksKey, sparks));
            Assert.AreEqual(gujarati, In(Loc.Gujarati, view.SparksKey, sparks));
        }

        [Test]
        public void UnknownReason_InTheSubmitResponse_Parses()
        {
            var r = ApiClient.Deserialize<QuizResult>(@"{ ""sessionId"": ""s"", ""quizGroupId"": 1, ""score"": { ""correct"": 1, ""total"": 5, ""percent"": 20 },
                ""sparksEarned"": 0, ""reason"": ""SOMETHING_NEW"", ""results"": [] }");
            Assert.AreEqual("SOMETHING_NEW", r.reason);
            Assert.IsNull(QuizRules.Reward(r.sparksEarned, r.reason).MessageKey);
            var missing = ApiClient.Deserialize<QuizResult>(@"{ ""sessionId"": ""s"", ""sparksEarned"": 3, ""results"": [] }");
            Assert.IsNull(missing.reason);
            Assert.AreEqual("quiz.sparks_earned", QuizRules.Reward(missing.sparksEarned, missing.reason).SparksKey);
        }

        [Test]
        public void Messages_SameKeysInBothLanguages_NoNumbersOfTheirOwn()
        {
            foreach (var key in new[] { "quiz.reason_full", "quiz.reason_repeat", "quiz.reason_earned_today", "quiz.reason_low_score",
                         "quiz.reason_no_reward", "quiz.sparks_number" })
            {
                foreach (var language in new[] { Loc.English, Loc.Gujarati })
                {
                    var text = In(language, key, 0);
                    Assert.IsNotEmpty(text, language + " " + key);
                    Assert.AreNotEqual(key, text, language + " " + key + " exists");
                    StringAssert.DoesNotContain("{", text, "formatted");
                }
            }
        }

        // ---- Layout: the existing card, long Gujarati wraps ----

        [Test]
        public void Message_WrapsInTheExistingCard()
        {
            var uxml = Source("UI/Resources/Screens/QuizResult.uxml");
            StringAssert.Contains("name=\"reason\" class=\"body text-center quiz-result__reason\"", uxml, "the same label in the same card");
            StringAssert.Contains("name=\"sparks\" class=\"quiz-result__sparks\"", uxml);
            var rule = Rule(Source("UI/Resources/Screens/Quizzes.uss"), ".quiz-result__reason");
            StringAssert.Contains("white-space: normal;", rule, "long Gujarati wraps at spaces");
            StringAssert.Contains("align-self: stretch;", rule, "as wide as the card");
            Assert.IsFalse(Regex.IsMatch(rule, @"(?<![-\w])(height|max-height):"), "no fixed height: never cut");
            StringAssert.DoesNotContain("overflow: hidden", rule);
        }
    }
}
