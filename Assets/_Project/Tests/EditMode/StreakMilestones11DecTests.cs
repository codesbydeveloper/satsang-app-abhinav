using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Streak milestones (client, Dec 2026; backend 9d5bcf4 + c9dd8a4): the new streak fields, the "Next milestone" card
    /// (progress, days left, badges) and the celebration: once per milestone and app session, then "seen", then the next
    /// pending one; a "seen" that did not arrive is sent again later without a second celebration.
    /// </summary>
    public class StreakMilestones11DecTests
    {
        /// <summary>Gujarati texts written by us, for the client's review (MILESTONES.md).</summary>
        public static readonly string[] GujaratiNeedsClientReview =
        {
            "streak.milestone_title", "streak.milestone_next", "streak.milestone_next_plain", "streak.milestone_left",
            "streak.milestone_left_one", "streak.milestone_all", "streak.milestone_big", "streak.milestone_ok",
            "sparks.type.streak_milestone",
        };

        static string Source(string relative) => File.ReadAllText(Path.Combine(Application.dataPath, "_Project", relative));

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(Source($"Localization/{lang}.json")).Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        static StreakMilestone M(int day, int sparks = 25, int daysLeft = 0) =>
            new StreakMilestone { day = day, sparks = sparks, daysLeft = daysLeft };

        static StreakView Streak(int current, StreakMilestone pending = null, StreakMilestone next = null, params StreakMilestone[] reached) =>
            new StreakView
            {
                profileId = 7, currentStreak = current, nextMilestone = next, milestonesReached = reached.ToList(),
                milestoneCelebrationPending = pending,
            };

        /// <summary>An entry of the server's "milestones" list.</summary>
        static StreakMilestone L(int day, int sparks, bool reached) => new StreakMilestone { day = day, sparks = sparks, reached = reached };

        const MilestoneState Reached = MilestoneState.Reached, Next = MilestoneState.Next, Later = MilestoneState.Later;

        // ---- Fake server ----

        sealed class FakeApi : IHomeApi
        {
            public Func<Task<StreakView>> Get = () => Task.FromResult(Streak(1));
            public Func<Task<StreakView>> CheckIn = () => Task.FromResult(Streak(1));
            public Func<Task<StreakView>> Claim = () => Task.FromResult(Streak(1));
            public Func<int, Task<StreakView>> Seen = day => Task.FromResult(Streak(day));
            public readonly List<int> SeenDays = new List<int>();

            public Task<StreakView> GetStreak(long profileId) => Get();
            public Task<StreakView> CheckInStreak(long profileId) => CheckIn();
            public Task<StreakView> ClaimStreak(long profileId, string transactionId) => Claim();
            public Task<StreakView> StreakMilestoneSeen(long profileId, int day) { SeenDays.Add(day); return Seen(day); }
            public Task<SpinStatus> GetSpin(long profileId) => throw new NotSupportedException();
            public Task<SpinResult> Spin(long profileId, string transactionId) => throw new NotSupportedException();
            public Task<NewsPage> GetNews(int page, int pageSize) => throw new NotSupportedException();
            public Task<FeedbackResponse> SendFeedback(FeedbackRequest request) => throw new NotSupportedException();
            public Task<SpinWinners> GetSpinWinners() => throw new NotSupportedException();
        }

        static HomeService Service(FakeApi api)
        {
            var store = new MemoryStore();
            return new HomeService(api, new HomeCache(store), new RewardAttempts(store, () => "tx"));
        }

        static Task<StreakView> Fails(long status, string code) =>
            Task.FromException<StreakView>(new ApiException(status, code, "x"));

        // ---- Parsing ----

        [Test]
        public void StreakView_ReadsTheMilestoneFields()
        {
            var s = ApiClient.Deserialize<StreakView>("{\"currentStreak\":30,\"nextMilestone\":{\"day\":100,\"sparks\":50,\"daysLeft\":70}," +
                "\"milestonesReached\":[{\"day\":30,\"sparks\":25,\"awardedAt\":\"2026-12-11T06:00:00.000Z\"}]," +
                "\"milestoneAwarded\":{\"day\":30,\"sparks\":25}," +
                "\"milestoneCelebrationPending\":{\"day\":30,\"sparks\":25,\"awardedAt\":\"2026-12-11T06:00:00.000Z\"}}");
            Assert.AreEqual(100, s.nextMilestone.day);
            Assert.AreEqual(50, s.nextMilestone.sparks);
            Assert.AreEqual(70, s.nextMilestone.daysLeft);
            Assert.AreEqual(1, s.milestonesReached.Count);
            Assert.AreEqual(30, s.milestonesReached[0].day);
            Assert.IsFalse(string.IsNullOrEmpty(s.milestonesReached[0].awardedAt));
            Assert.AreEqual(25, s.milestoneAwarded.sparks);
            Assert.AreEqual(30, s.milestoneCelebrationPending.day);
        }

        [Test]
        public void StreakView_ReadsTheFullList()
        {
            var s = ApiClient.Deserialize<StreakView>("{\"currentStreak\":31,\"milestones\":[" +
                "{\"day\":30,\"sparks\":25,\"reached\":true,\"awardedAt\":\"2026-12-11T06:00:00.000Z\"}," +
                "{\"day\":100,\"sparks\":50,\"reached\":false,\"awardedAt\":null}]}");
            Assert.AreEqual(2, s.milestones.Count);
            Assert.IsTrue(s.milestones[0].reached);
            Assert.IsFalse(string.IsNullOrEmpty(s.milestones[0].awardedAt));
            Assert.AreEqual(50, s.milestones[1].sparks);
            Assert.IsFalse(s.milestones[1].reached);
            Assert.IsNull(s.milestones[1].awardedAt);
            Assert.IsNull(ApiClient.Deserialize<StreakView>("{\"currentStreak\":31}").milestones, "older server");
        }

        [TestCase("{\"currentStreak\":3,\"milestones\":[],\"nextMilestone\":null,\"milestonesReached\":[]}")]
        [TestCase("{\"currentStreak\":3,\"nextMilestone\":null,\"milestonesReached\":[],\"milestoneAwarded\":null,\"milestoneCelebrationPending\":null}")]
        [TestCase("{\"currentStreak\":3}")]
        public void StreakView_NullOrMissingMilestones_NoCard_NoCelebration(string json)
        {
            var s = ApiClient.Deserialize<StreakView>(json);
            Assert.IsNull(s.nextMilestone);
            Assert.IsNull(s.milestoneAwarded);
            Assert.IsNull(s.milestoneCelebrationPending);
            Assert.IsFalse(StreakRules.ShowsMilestones(s), "nothing known: no card");
            Assert.IsEmpty(StreakRules.MilestoneBadges(s));
            var home = Service(new FakeApi { Get = () => Task.FromResult(s) });
            home.RefreshStreak(7).Wait();
            Assert.IsNull(home.Milestones.Take(7));
        }

        // ---- The card ----

        [TestCase(3, 30, 0.1f)]
        [TestCase(0, 30, 0f)]
        [TestCase(29, 30, 29f / 30f)]
        [TestCase(30, 30, 1f)]
        [TestCase(45, 30, 1f)]
        [TestCase(-1, 30, 0f)]
        [TestCase(5, 0, 0f)]
        public void Progress_IsCurrentOverDay_Between0And1(int current, int day, float expected) =>
            Assert.AreEqual(expected, StreakRules.MilestoneProgress(current, day), 0.0001f);

        [Test]
        public void FullList_EveryBadge_WithItsSparks()
        {
            var s = Streak(31, null, M(100, 50, 69), M(30));
            s.milestones = new List<StreakMilestone> { L(30, 25, true), L(100, 50, false), L(365, 150, false) };
            CollectionAssert.AreEqual(new[] { (30, 25, Reached), (100, 50, Next), (365, 150, Later) }, StreakRules.MilestoneBadges(s));
            Assert.IsTrue(StreakRules.ShowsMilestones(s));
            Assert.IsFalse(StreakRules.AllMilestonesReached(s));

            s.nextMilestone = null;
            s.milestones = new List<StreakMilestone> { L(30, 25, true), L(100, 50, true), L(365, 150, true) };
            Assert.IsTrue(StreakRules.AllMilestonesReached(s));
        }

        [Test]
        public void FullList_OnlyTheReachedFlagCounts_NeverTheStreak()
        {
            // Day 50 was added when the streak was already 120: not paid, so not ticked.
            var s = Streak(120, null, M(365, 150, 245), M(30), M(100));
            s.milestones = new List<StreakMilestone> { L(30, 25, true), L(50, 30, false), L(100, 50, true), L(365, 150, false) };
            CollectionAssert.AreEqual(new[] { (30, 25, Reached), (50, 30, Later), (100, 50, Reached), (365, 150, Next) }, StreakRules.MilestoneBadges(s));

            // The other way round: the streak broke, the paid ones stay ticked.
            s.currentStreak = 1;
            s.nextMilestone = M(50, 30, 49);
            CollectionAssert.AreEqual(new[] { (30, 25, Reached), (50, 30, Next), (100, 50, Reached), (365, 150, Later) }, StreakRules.MilestoneBadges(s));

            // None next, but day 50 was never paid: the badges without "All milestones reached!".
            s.currentStreak = 400;
            s.nextMilestone = null;
            s.milestones[3].reached = true;
            Assert.IsFalse(StreakRules.AllMilestonesReached(s));
            Assert.IsTrue(StreakRules.ShowsMilestones(s));
        }

        [Test]
        public void OlderServer_WithoutTheList_ReachedOnesAndTheNext()
        {
            var first = Streak(3, next: M(30, daysLeft: 27));
            Assert.IsTrue(StreakRules.ShowsMilestones(first));
            Assert.IsFalse(StreakRules.AllMilestonesReached(first));
            CollectionAssert.AreEqual(new[] { (30, 0, Next) }, StreakRules.MilestoneBadges(first));

            var later = Streak(31, null, M(100, 50, 69), M(30));
            CollectionAssert.AreEqual(new[] { (30, 0, Reached), (100, 0, Next) }, StreakRules.MilestoneBadges(later));

            var all = Streak(365, null, null, M(30), M(100), M(365));
            Assert.IsTrue(StreakRules.AllMilestonesReached(all));
            Assert.IsTrue(StreakRules.ShowsMilestones(all));
            CollectionAssert.AreEqual(new[] { (30, 0, Reached), (100, 0, Reached), (365, 0, Reached) }, StreakRules.MilestoneBadges(all));
            Assert.IsFalse(StreakRules.ShowsMilestones(null));
        }

        [Test]
        public void StreakCard_HasTheMilestoneCard_HiddenUntilKnown()
        {
            var card = Resources.Load<VisualTreeAsset>("Screens/Home").Instantiate().Q("streak-card");
            foreach (var name in new[] { "milestone-card", "milestone-title", "milestone-next", "milestone-track", "milestone-bar", "milestone-left", "milestone-badges" })
                Assert.IsNotNull(card.Q(name), name);
            Assert.AreEqual(DisplayStyle.None, card.Q("milestone-card").style.display.value);
        }

        // ---- Celebration ----

        [Test]
        public void AnyStreakAnswer_WithAPendingOne_IsCelebrated()
        {
            var pending = Streak(30, M(30));
            var api = new FakeApi { CheckIn = () => Task.FromResult(pending), Get = () => Task.FromResult(pending), Claim = () => Task.FromResult(pending) };

            var home = Service(api);
            home.CheckIn(7).Wait();
            Assert.AreEqual(30, home.Milestones.Take(7).day, "check-in");
            home = Service(api);
            home.RefreshStreak(7).Wait();
            Assert.AreEqual(30, home.Milestones.Take(7).day, "GET");
            home = Service(api);
            home.Claim(7).Wait();
            Assert.AreEqual(30, home.Milestones.Take(7).day, "claim");
            Assert.IsNull(home.Milestones.Take(8), "only the profile that reached it");
        }

        [Test]
        public void Pending_Celebrated_Seen_ThenTheNextPending()
        {
            var api = new FakeApi
            {
                CheckIn = () => Task.FromResult(Streak(100, M(30))),
                Seen = day => Task.FromResult(Streak(100, day == 30 ? M(100, 50) : null)),
            };
            var home = Service(api);
            home.CheckIn(7).Wait();
            Assert.IsTrue(home.Milestones.IsWaiting(7), "the Daily Spin popup waits for it");
            Assert.AreEqual(30, home.Milestones.Take(7).day, "the lowest day first");
            Assert.IsEmpty(api.SeenDays, "confirmed only after it was shown");

            var next = home.MilestoneSeen(7, 30).Result;
            Assert.AreEqual(100, next.day);
            Assert.AreEqual(50, next.sparks);
            Assert.IsNull(home.MilestoneSeen(7, 100).Result, "none left");
            CollectionAssert.AreEqual(new[] { 30, 100 }, api.SeenDays);
            Assert.IsNull(home.CachedStreak(7).milestoneCelebrationPending);
        }

        [Test]
        public void SameMilestoneAgain_NoSecondCelebration_NoEarlySeen()
        {
            var api = new FakeApi { CheckIn = () => Task.FromResult(Streak(30, M(30))), Get = () => Task.FromResult(Streak(30, M(30))) };
            var home = Service(api);
            home.CheckIn(7).Wait();
            Assert.IsNotNull(home.Milestones.Take(7));
            home.RefreshStreak(7).Wait();   // Home's GET answers while the celebration is open
            Assert.IsNull(home.Milestones.Take(7));
            Assert.IsEmpty(api.SeenDays, "only \"Awesome!\" confirms it");
            home.MilestoneSeen(7, 30).Wait();
            home.RefreshStreak(7).Wait();   // an answer from before the confirmation
            Assert.IsNull(home.Milestones.Take(7));
            CollectionAssert.AreEqual(new[] { 30 }, api.SeenDays);
        }

        [Test]
        public void SeenFails_NotShownAgain_SentAgainLater_ThenTheNextOne()
        {
            var api = new FakeApi { Get = () => Task.FromResult(Streak(100, M(30))), Seen = day => Fails(0, "NETWORK") };
            var home = Service(api);
            home.RefreshStreak(7).Wait();
            home.Milestones.Take(7);
            Assert.IsNull(home.MilestoneSeen(7, 30).Result, "never throws");
            Assert.IsTrue(home.IsOffline(7));

            home.RefreshStreak(7).Wait();   // still failing: tried again, not shown again
            Assert.AreEqual(2, api.SeenDays.Count);
            Assert.IsNull(home.Milestones.Take(7));

            api.Seen = day => Task.FromResult(Streak(100, M(100, 50)));
            home.RefreshStreak(7).Wait();
            CollectionAssert.AreEqual(new[] { 30, 30, 30 }, api.SeenDays);
            Assert.AreEqual(100, home.Milestones.Take(7).day, "the next one is new: celebrated");
        }

        [Test]
        public void SeenOfAnUnknownMilestone_IsNotSentAgain()
        {
            var api = new FakeApi { Get = () => Task.FromResult(Streak(30, M(30))), Seen = day => Fails(404, "MILESTONE_NOT_REACHED") };
            var home = Service(api);
            home.RefreshStreak(7).Wait();
            home.Milestones.Take(7);
            home.MilestoneSeen(7, 30).Wait();
            home.RefreshStreak(7).Wait();
            Assert.AreEqual(1, api.SeenDays.Count);
        }

        [Test]
        public void LogOut_NothingWaits()
        {
            var home = Service(new FakeApi { Get = () => Task.FromResult(Streak(30, M(30))) });
            home.RefreshStreak(7).Wait();
            home.Clear();
            Assert.IsNull(home.Milestones.Take(7));
        }

        [Test]
        public void CelebrationScreen_HasItsPieces_AndRefreshesTheBalance()
        {
            var root = Resources.Load<VisualTreeAsset>("Screens/StreakMilestone").Instantiate();
            foreach (var name in new[] { "milestone-glow", "milestone-stage-art", "milestone-mascot", "milestone-title", "milestone-sparks", "milestone-sparks-text", "ok-button" })
                Assert.IsNotNull(root.Q(name), name);
            Assert.AreEqual(5, root.Q("bursts").childCount);
            StringAssert.Contains("App.RefreshSparks();", Source("Scripts/UI/Screens/StreakMilestoneScreen.cs"));
            StringAssert.Contains("/streak/milestones/{day}/seen", Source("Scripts/Networking/AuthService.cs"));
        }

        // ---- Texts ----

        [Test]
        public void Texts_EnglishAndGujarati()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            foreach (var key in GujaratiNeedsClientReview)
            {
                Assert.IsTrue(en.ContainsKey(key), key + " en");
                Assert.IsTrue(gu.ContainsKey(key), key + " gu");
                Assert.AreNotEqual(en[key], gu[key], key);
                foreach (var slot in new[] { "{0}", "{1}" })
                    Assert.AreEqual(en[key].Contains(slot), gu[key].Contains(slot), key + " " + slot);
            }
            Assert.AreEqual("Day 30 streak - +25 Sparks", string.Format(en["streak.milestone_next"], SparksText.Number(30), SparksText.Number(25)));
            Assert.AreEqual("Day 1,000 streak - +1,500 Sparks", string.Format(en["streak.milestone_next"], SparksText.Number(1000), SparksText.Number(1500)));
            Assert.AreEqual("27 days to go", string.Format(en[StreakRules.DaysLeftKey(27)], 27));
            Assert.AreEqual("1 day to go", en[StreakRules.DaysLeftKey(1)]);
            Assert.AreEqual("30-day streak!", string.Format(en["streak.milestone_big"], 30));
            Assert.AreEqual("All milestones reached!", en["streak.milestone_all"]);
            Assert.AreEqual("Awesome!", en["streak.milestone_ok"]);
        }
    }
}
