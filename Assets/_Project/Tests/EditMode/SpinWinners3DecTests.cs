using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Networking;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Daily Spin winners line (3 Dec 2026; backend GET /api/v1/spin/winners/today → {topReward, winners[]}, usernames
    /// only): under the countdown pill, a gold-bordered pill — trophy + "Today's {topReward} Spark winners:" (italic gold)
    /// + usernames joined by " • ", one line (the font shrinks, then at most 3 names + "+N"). Hidden when the list is
    /// empty or the request fails; asked again when the screen opens and after a spin.
    /// </summary>
    public class SpinWinners3DecTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));
        static VisualElement Load(string path) => Resources.Load<VisualTreeAsset>(path).Instantiate();

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(File.ReadAllText(Path.Combine(Project, "Localization", lang + ".json")))
                .Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        /// <summary>Written by us: the client checks the Gujarati.</summary>
        public static readonly string[] GujaratiNeedsClientReview = { "spin.winners" };

        static SpinWinners Of(int top, params string[] names) => new SpinWinners { topReward = top, winners = names.ToList() };

        // ---- The server's answer ----

        [Test]
        public void Response_ParsesTheBackendShape()
        {
            var w = ApiClient.Deserialize<SpinWinners>("{\"topReward\":50,\"winners\":[\"RadhaRani\",\"Hari_7\"]}");
            Assert.AreEqual(50, w.topReward);
            CollectionAssert.AreEqual(new[] { "RadhaRani", "Hari_7" }, w.winners);
            StringAssert.Contains("api.Get<SatsangSpark.Core.SpinWinners>(\"/spin/winners/today\", false)",
                Source("Scripts/Networking/AuthService.cs"), "public: no login needed");
        }

        [Test]
        public void Visible_OnlyWithNames()
        {
            Assert.IsFalse(SpinWinnersRules.Visible(null), "the request failed");
            Assert.IsFalse(SpinWinnersRules.Visible(Of(50)), "nobody yet / switched off by an admin");
            Assert.IsFalse(SpinWinnersRules.Visible(new SpinWinners { topReward = 50 }), "winners missing");
            Assert.IsFalse(SpinWinnersRules.Visible(Of(50, " ", "")), "blank names count as none");
            Assert.IsFalse(SpinWinnersRules.Visible(Of(0, "Hari")), "no reward to name");
            Assert.IsTrue(SpinWinnersRules.Visible(Of(50, "Hari")));
            CollectionAssert.AreEqual(new[] { "Hari", "Radha" }, SpinWinnersRules.Names(Of(50, " Hari ", "", "Radha")));
        }

        [Test]
        public void Names_JoinedWithADot_AndPlusN()
        {
            var names = new List<string> { "A", "B", "C", "D", "E" };
            Assert.AreEqual("A • B • C • D • E", SpinWinnersRules.NamesText(names, names.Count));
            Assert.AreEqual("A • B • C +2", SpinWinnersRules.NamesText(names, 3));
            Assert.AreEqual("A +4", SpinWinnersRules.NamesText(names, 1));
            Assert.AreEqual("A", SpinWinnersRules.NamesText(new[] { "A" }, 3));
            Assert.AreEqual(string.Empty, SpinWinnersRules.NamesText(new string[0], 3));
        }

        // ---- One line ----

        const float Title = 200f;   // "Today's 50 Spark winners:" at full size (a stand-in measure: 8 dp per character)
        static float Width(string names, float k) => (Title + names.Length * 8f) * k;

        [Test]
        public void Fit_AllNamesAtFullSize_WhenThereIsRoom()
        {
            var names = new List<string> { "Hari", "Radha" };
            var (text, scale) = SpinWinnersRules.Fit(names, 400f, Width);
            Assert.AreEqual("Hari • Radha", text);
            Assert.AreEqual(1f, scale);
        }

        [Test]
        public void Fit_ShrinksTheFontFirst()
        {
            var names = new List<string> { "Hari", "Radha", "Krishna" };   // 200 + 22 × 8 = 376 at full size
            var (text, scale) = SpinWinnersRules.Fit(names, 360f, Width);
            Assert.AreEqual(SpinWinnersRules.NamesText(names, 3), text, "every name still shown");
            Assert.Less(scale, 1f);
            Assert.GreaterOrEqual(scale, SpinWinnersRules.MinScale - 0.001f);
            Assert.LessOrEqual(Width(text, scale), 360f);
        }

        [Test]
        public void Fit_TooLong_AtMostThreeNamesAndPlusN()
        {
            var names = new List<string> { "GopalKrishna", "RadhaRaniDasi", "ShyamSundar", "Hanumanji", "Balaram" };
            var (text, scale) = SpinWinnersRules.Fit(names, 330f, Width);
            StringAssert.EndsWith("+" + (names.Count - CountShown(text)), text);
            Assert.LessOrEqual(CountShown(text), SpinWinnersRules.MaxShown);
            Assert.LessOrEqual(Width(text, scale), 330f, "one line");
            Assert.GreaterOrEqual(scale, SpinWinnersRules.MinScaleShort - 0.001f);
        }

        [Test]
        public void Fit_VeryNarrow_OneNamePlusN_AtTheSmallestSize()
        {
            var names = new List<string> { "GopalKrishna", "RadhaRaniDasi", "ShyamSundar" };
            var (text, scale) = SpinWinnersRules.Fit(names, 100f, Width);
            Assert.AreEqual("GopalKrishna +2", text);
            Assert.AreEqual(SpinWinnersRules.MinScaleShort, scale);
        }

        static int CountShown(string text) => text.Split('•').Length;

        // ---- Service: never throws, never marks the profile offline ----

        sealed class WinnersApi : IHomeApi
        {
            public Func<Task<SpinWinners>> With;
            public Task<SpinWinners> GetSpinWinners() => With();
            public Task<SpinStatus> GetSpin(long profileId) => throw new NotSupportedException();
            public Task<SpinResult> Spin(long profileId, string transactionId) => throw new NotSupportedException();
            public Task<StreakView> GetStreak(long profileId) => throw new NotSupportedException();
            public Task<StreakView> CheckInStreak(long profileId) => throw new NotSupportedException();
            public Task<StreakView> ClaimStreak(long profileId, string transactionId) => throw new NotSupportedException();
            public Task<StreakView> StreakMilestoneSeen(long profileId, int day) => throw new NotSupportedException();
            public Task<NewsPage> GetNews(int page, int pageSize) => throw new NotSupportedException();
            public Task<FeedbackResponse> SendFeedback(FeedbackRequest request) => throw new NotSupportedException();
        }

        static HomeService Service(WinnersApi api)
        {
            var store = new MemoryStore();
            return new HomeService(api, new HomeCache(store), new RewardAttempts(store, () => "tx"));
        }

        [Test]
        public void Service_PassesTheAnswer_FailureIsNull()
        {
            var api = new WinnersApi { With = () => Task.FromResult(Of(50, "Hari")) };
            Assert.AreEqual("Hari", Service(api).SpinWinnersToday().Result.winners[0]);

            api.With = () => Task.FromException<SpinWinners>(new ApiException(0, "NETWORK", "x"));
            var home = Service(api);
            Assert.IsNull(home.SpinWinnersToday().Result, "offline: the line hides");
            Assert.IsFalse(home.IsOffline(3), "the winners line never changes the spin's offline state");
            api.With = () => Task.FromException<SpinWinners>(new ApiException(429, "RATE_LIMITED", "x"));
            Assert.IsNull(Service(api).SpinWinnersToday().Result);
        }

        // ---- Screen ----

        [Test]
        public void Pill_UnderTheCountdown_TrophyTitleNames_StartsHidden()
        {
            var root = Load("Screens/DailySpin");
            var pill = root.Q("winners-pill");
            Assert.IsNotNull(pill);
            Assert.AreEqual(DisplayStyle.None, pill.style.display.value, "hidden until the server names someone");
            var column = pill.parent;
            int at = column.IndexOf(pill);
            Assert.AreEqual("status-pill", column[at - 1].name, "right under the countdown pill");
            Assert.AreEqual("button-row", column[at + 1].name);
            CollectionAssert.AreEqual(new[] { "winners-icon", "winners-title", "winners-names" }, pill.Children().Select(c => c.name).ToArray());
            Assert.IsTrue(pill.Q("winners-title").ClassListContains("text-fit--off"), "sized by FitWinners, not TextFit");

            var uss = Source("UI/Resources/Screens/DailySpin.uss");
            StringAssert.Contains("border-color: var(--color-festive-gold)", Rule(uss, ".spin__winners {"), "gold border");
            StringAssert.DoesNotContain("border", Rule(uss, ".spin--short .spin__winners {"), "short screens: only the spacing changes, the gold border stays");
            var title = Rule(uss, ".spin__winners-title {");
            StringAssert.Contains("-unity-font-style: bold-and-italic", title, "italic");
            StringAssert.Contains("color: var(--color-festive-gold)", title, "gold");
            StringAssert.Contains("white-space: nowrap", Rule(uss, ".spin__winners-names {"));
            StringAssert.Contains($"--font-spin-winners: {DailySpinScreen.WinnersFont:0}px", Source("UI/Styles/Theme.uss"), "the same full size in code and USS");
        }

        static string Rule(string uss, string head)
        {
            // At the start of a line: the rule itself, never a longer selector that ends the same (".spin--short .a {").
            int i = uss.IndexOf("\n" + head, StringComparison.Ordinal);
            if (i < 0)   // a rule shared with other selectors: ".a,\n.b {"
            {
                var m = Regex.Match(uss, Regex.Escape(head.TrimEnd('{', ' ')) + @"\s*,[^{]*\{");
                Assert.IsTrue(m.Success, head);
                i = m.Index;
            }
            int open = uss.IndexOf('{', i), close = uss.IndexOf('}', open);
            return uss.Substring(open + 1, close - open - 1);
        }

        [Test]
        public void Screen_AsksOnOpenAndAfterASpin_HidesOnFailure()
        {
            var screen = Source("Scripts/UI/Screens/DailySpinScreen.cs");
            int showAt = screen.IndexOf("protected override void OnShow()");
            Assert.GreaterOrEqual(showAt, 0, "OnShow not found in DailySpinScreen: update this test's marker");
            int showEnd = screen.IndexOf("}", showAt);
            Assert.GreaterOrEqual(showEnd, 0, "the end of OnShow not found in DailySpinScreen");
            StringAssert.Contains("LoadWinners();", screen.Substring(showAt, showEnd - showAt), "when the screen opens");
            int spinAt = screen.IndexOf("wheel.SpinTo(reward, () =>");
            Assert.GreaterOrEqual(spinAt, 0, "the wheel's SpinTo call not found in DailySpinScreen: update this test's marker");
            var spin = screen.Substring(spinAt);
            StringAssert.Contains("LoadWinners();", spin, "after a spin");
            StringAssert.Contains("await App.Home.SpinWinnersToday()", screen);
            StringAssert.Contains("ask != winnersAsked", screen, "only the newest answer counts");
            StringAssert.Contains("winnersPill.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None", screen);
            StringAssert.Contains("SetText(winnersTitle, \"spin.winners\", SparksText.Number(winners.topReward))", screen);
            StringAssert.Contains("SpinWinnersRules.Fit(names, room,", screen, "one line");
            StringAssert.Contains("new HomeGlyph(HomeGlyph.Kind.Trophy)", screen, "trophy icon");
        }

        [Test]
        public void Texts_InEnglishAndGujarati()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            Assert.AreEqual("Today's {0} Spark winners:", en["spin.winners"]);
            foreach (var key in GujaratiNeedsClientReview)
            {
                Assert.IsTrue(gu.ContainsKey(key), key);
                Assert.IsFalse(string.IsNullOrWhiteSpace(gu[key]), key);
                StringAssert.Contains("{0}", gu[key], key + ": the reward in Gujarati too");
            }
        }
    }
}
