using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Networking;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Milestone 2, chunk 2.3B: the Home tab in the app (backend 2.3A, docs/postman-home.md). Festive Home with the top
    /// bar kept; Daily Spark Spin (server segments, transactionId kept for a network retry, server time countdown),
    /// Streak Bonus (check-in on open / resume, day dots, Claim), News (pinned first, Gujarati → English fallback, pull to
    /// refresh, Explore mode), Feedback (categories, 1000 limit, child warning, rate limit), Donate (donateUrl, Parent PIN
    /// for a child), Coming Soon cards; only the active profile spins / claims; offline = cached data.
    /// </summary>
    public class Home23BTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(Source($"Localization/{lang}.json")).Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        static VisualElement Load(string path) => Resources.Load<VisualTreeAsset>(path).Instantiate();

        /// <summary>Gujarati texts of this chunk: written by us, marked for the client's review (MILESTONES.md).</summary>
        public static readonly string[] GujaratiNeedsClientReview =
        {
            "home.section_spin", "home.spin_ready", "home.spin_next", "home.section_streak", "home.streak_days",
            "home.streak_none", "home.streak_unclaimed", "home.streak_next_today", "home.streak_next_tomorrow",
            "home.streak_claim", "home.streak_note", "home.streak_lost", "home.section_news", "home.news_empty",
            "home.news_see_all", "home.section_invite", "home.invite_hint", "home.section_feedback", "home.feedback_hint",
            "home.section_donate", "home.donate_hint", "home.section_leaderboards", "home.section_avatar",
            "home.section_music", "home.coming_soon_chip", "home.coming_soon_toast", "home.connect", "home.offline_cached",
            "home.not_active", "spin.title", "spin.subtitle", "spin.button", "spin.result_title", "spin.next",
            "spin.not_available", "spin.load_error", "streak.nothing", "news.title", "news.empty_title", "news.empty",
            "news.pinned", "news.load_more", "news.offline", "news.error", "news.pull", "feedback.title",
            "feedback.subtitle", "feedback.category", "feedback.cat_bug", "feedback.cat_idea", "feedback.cat_other",
            "feedback.message", "feedback.placeholder", "feedback.child_warning", "feedback.send", "feedback.sent_title",
            "feedback.sent", "feedback.rate_limited", "feedback.error", "pin.title_donate", "pin.title_invite",
        };

        // ---- Fake server ----

        sealed class FakeApi : IHomeApi
        {
            public Func<long, Task<SpinStatus>> SpinStatusOf = id => Task.FromResult(new SpinStatus
            {
                profileId = id, available = true, nextAvailableAt = "2026-11-26T10:00:00.000Z",
                segments = new List<SpinSegment> { new SpinSegment { index = 0, sparks = 5 }, new SpinSegment { index = 1, sparks = 10 } },
            });
            public Func<long, string, Task<SpinResult>> SpinWith;
            public Func<long, Task<StreakView>> StreakOf = id => Task.FromResult(new StreakView { profileId = id, currentStreak = 2, unclaimed = 15 });
            public Func<long, Task<StreakView>> CheckInWith;
            public Func<long, string, Task<StreakView>> ClaimWith;
            public Func<int, int, Task<NewsPage>> NewsWith;
            public readonly List<string> SpinIds = new List<string>(), ClaimIds = new List<string>();
            public int CheckIns;

            public Task<SpinStatus> GetSpin(long profileId) => SpinStatusOf(profileId);
            public Task<SpinResult> Spin(long profileId, string transactionId) { SpinIds.Add(transactionId); return SpinWith(profileId, transactionId); }
            public Task<StreakView> GetStreak(long profileId) => StreakOf(profileId);
            public Task<StreakView> CheckInStreak(long profileId)
            {
                CheckIns++;
                return CheckInWith != null ? CheckInWith(profileId) : Task.FromResult(new StreakView { profileId = profileId, counted = true, currentStreak = 1, unclaimed = 5 });
            }
            public Task<StreakView> ClaimStreak(long profileId, string transactionId) { ClaimIds.Add(transactionId); return ClaimWith(profileId, transactionId); }
            public Task<NewsPage> GetNews(int page, int pageSize) => NewsWith(page, pageSize);
            public Task<FeedbackResponse> SendFeedback(FeedbackRequest request) => Task.FromResult(new FeedbackResponse { id = 1, received = true });
            public Func<Task<SpinWinners>> WinnersWith = () => Task.FromResult(new SpinWinners { topReward = 50, winners = new List<string>() });
            public Task<SpinWinners> GetSpinWinners() => WinnersWith();
        }

        static Task<T> Fails<T>(long status, string code = "ERROR") =>
            Task.FromException<T>(new ApiException(status, status == 0 ? "NETWORK" : code, "x"));

        static int ids;
        static HomeService Service(FakeApi api, MemoryStore store = null, Func<DateTime> now = null)
        {
            store ??= new MemoryStore();
            return new HomeService(api, new HomeCache(store), new RewardAttempts(store, () => "tx-" + (++ids)), now);
        }

        static SpinResult Won(long id, string tx, int index = 1, int reward = 10) => new SpinResult
        {
            profileId = id, transactionId = tx, segmentIndex = index, reward = reward, spunAt = "2026-11-26T10:00:00.000Z",
            nextAvailableAt = "2026-11-27T10:00:00.000Z", balance = new SparksBalance { profileId = id, balance = 130 },
        };

        // ---- API ----

        [Test]
        public void ApiModels_ReadTheBackendShapes()
        {
            var s = ApiClient.Deserialize<SpinStatus>("{\"profileId\":7,\"available\":false,\"nextAvailableAt\":\"2026-11-27T10:00:00.000Z\"," +
                "\"lastSpinAt\":\"2026-11-26T10:00:00.000Z\",\"segments\":[{\"index\":0,\"label\":\"5 Sparks\",\"sparks\":5},{\"index\":1,\"label\":null,\"sparks\":10}]}");
            Assert.IsFalse(s.available);
            Assert.AreEqual(2, s.segments.Count);
            Assert.AreEqual(10, s.segments[1].sparks);

            var r = ApiClient.Deserialize<SpinResult>("{\"profileId\":7,\"duplicate\":true,\"transactionId\":\"a\",\"segmentIndex\":3,\"label\":\"20 Sparks\"," +
                "\"reward\":20,\"spunAt\":\"2026-11-26T10:00:00.000Z\",\"nextAvailableAt\":\"2026-11-27T10:00:00.000Z\",\"balance\":{\"balance\":140,\"lifetimeEarned\":200}}");
            Assert.IsTrue(r.duplicate);
            Assert.AreEqual(3, r.segmentIndex);
            Assert.AreEqual(20, r.reward);
            Assert.AreEqual(140, r.balance.balance);

            var k = ApiClient.Deserialize<StreakView>("{\"profileId\":7,\"counted\":true,\"added\":5,\"currentStreak\":1,\"unclaimed\":5,\"lastActiveDay\":\"2026-11-26\"," +
                "\"checkedInToday\":true,\"nextDayBonus\":10,\"lostUnclaimed\":0,\"gameTimeZone\":\"America/New_York\",\"amounts\":[5,10,15]}");
            Assert.IsTrue(k.counted);
            Assert.AreEqual(10, k.nextDayBonus);
            Assert.AreEqual(3, k.amounts.Count);
            var claim = ApiClient.Deserialize<StreakView>("{\"duplicate\":false,\"claimed\":15,\"currentStreak\":2,\"unclaimed\":0,\"balance\":{\"balance\":115}}");
            Assert.AreEqual(15, claim.claimed);
            Assert.AreEqual(115, claim.balance.balance);

            var n = ApiClient.Deserialize<NewsPage>("{\"page\":1,\"pageSize\":20,\"total\":1,\"items\":[{\"id\":4,\"title\":{\"en\":\"Diwali Sabha\",\"gu\":null}," +
                "\"body\":{\"en\":\"Join us\",\"gu\":null},\"imageUrl\":null,\"publishAt\":\"2026-11-28T14:00:00.000Z\",\"pinned\":true}]}");
            Assert.AreEqual("Diwali Sabha", n.items[0].title.en);
            Assert.IsNull(n.items[0].title.gu);
            Assert.IsTrue(n.items[0].pinned);

            var c = ApiClient.Deserialize<AppConfig>("{\"donateUrl\":\"\",\"features\":{\"leaderboards\":\"coming_soon\",\"customizeAvatar\":\"coming_soon\"}}");
            Assert.AreEqual("", c.donateUrl);
            Assert.AreEqual("coming_soon", c.features.customizeAvatar);
        }

        [Test]
        public void AuthService_CallsTheHomeEndpoints()
        {
            var auth = Source("Scripts/Networking/AuthService.cs");
            StringAssert.Contains("SatsangSpark.Core.IHomeApi", auth);
            StringAssert.Contains("$\"/profiles/{profileId}/spin\", new { transactionId }", auth);
            StringAssert.Contains("$\"/profiles/{profileId}/streak\"", auth);
            StringAssert.Contains("$\"/profiles/{profileId}/streak/check-in\"", auth);
            StringAssert.Contains("$\"/profiles/{profileId}/streak/claim\", new { transactionId }", auth);
            StringAssert.Contains("$\"/news?page={page}&pageSize={pageSize}\", false", auth, "public: Explore mode too");
            StringAssert.Contains("\"/feedback\", request", auth);
            Assert.AreEqual("FeedbackRequest", new FeedbackRequest { message = "my phone is 123" }.ToString(), "the message is never logged");
        }

        // ---- Daily Spin ----

        [TestCase(8, 0f, 0)]
        [TestCase(8, 0f, 5)]
        [TestCase(8, 1234.5f, 7)]
        [TestCase(5, 90f, 2)]
        [TestCase(12, -45f, 11)]
        [TestCase(2, 359f, 1)]
        public void Wheel_StopsOnTheServersSegment_AfterFullTurns(int count, float current, int index)
        {
            float target = SpinRules.TargetRotation(index, count, current, 5);
            Assert.AreEqual(index, SpinRules.SegmentAt(target, count), "the pointer shows the server's segment");
            Assert.GreaterOrEqual(target - current, 5 * 360f, "at least 5 full turns");
            Assert.Less(target - current, 6 * 360f);
            float centre = SpinRules.SegmentCentre(index, count);
            Assert.AreEqual(0f, Mathf.DeltaAngle(-target, centre), 0.01f, "the middle of the segment, not its edge");
        }

        [TestCase(0f)]
        [TestCase(90f)]
        [TestCase(180f)]
        [TestCase(225.5f)]
        [TestCase(-45f)]
        [TestCase(1980f)]
        public void WheelLabels_AlwaysUpright_WhileSpinningAndAfter(float wheel)
        {
            float label = SpinRules.LabelRotation(wheel);
            Assert.That(label, Is.InRange(0f, 360f));
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, wheel + label), 0.01f, "label + wheel = upright on screen (never upside down)");

            var code = Source("Scripts/UI/Home/SpinWheel.cs");
            var setRotation = code.Substring(code.IndexOf("public void SetRotation"));
            StringAssert.Contains("KeepLabelsUpright();", setRotation.Substring(0, setRotation.IndexOf('}')), "every frame of the spin");
            StringAssert.Contains("SpinRules.LabelRotation(Rotation)", code);
            StringAssert.DoesNotContain("new Rotate(new Angle(deg, AngleUnit.Degree))", code, "no label turned with its segment");
        }

        [TestCase(2)]
        [TestCase(5)]
        [TestCase(8)]
        [TestCase(9)]
        [TestCase(11)]
        public void WheelColours_NeverTwoNeighboursAlike(int count)
        {
            // Redesign 3 Dec 2026: the rich palette cycles (SpinRedesign3DecTests covers 2–12 and the palette itself).
            int size = SatsangSpark.UI.AnimationConfig.SpinPalette.Length;
            for (int i = 0; i < count; i++)
                Assert.AreNotEqual(SpinRules.PaletteIndex(i, count, size), SpinRules.PaletteIndex((i + 1) % count, count, size), $"{i} / {count}");
        }

        [Test]
        public void Countdown_UsesTheServersTime_NeverNegative()
        {
            var now = new DateTime(2026, 11, 26, 10, 0, 0, DateTimeKind.Utc);
            Assert.AreEqual("23:59:59", SpinRules.Countdown(SpinRules.Remaining("2026-11-27T09:59:59.000Z", now)));
            Assert.AreEqual("00:00:01", SpinRules.Countdown(TimeSpan.FromMilliseconds(200)), "rounded up: never 00:00:00 while waiting");
            Assert.AreEqual(TimeSpan.Zero, SpinRules.Remaining("2026-11-26T09:00:00.000Z", now));
            Assert.AreEqual(TimeSpan.Zero, SpinRules.Remaining(null, now));
            Assert.AreEqual("00:00:00", SpinRules.Countdown(TimeSpan.FromSeconds(-5)));

            var clock = new ServerClock();
            var device = new DateTime(2026, 11, 26, 9, 0, 0, DateTimeKind.Utc);   // the phone is an hour behind
            clock.Sync("2026-11-26T10:00:00.000Z", device);
            Assert.IsTrue(clock.Synced);
            Assert.AreEqual(new DateTime(2026, 11, 26, 10, 0, 30, DateTimeKind.Utc), clock.Now(device.AddSeconds(30)));
            clock.Sync("not a date", device);
            Assert.AreEqual(TimeSpan.FromHours(1), clock.Offset, "unreadable: kept");
            StringAssert.Contains("Context.Home?.Clock.Sync(result.Config.serverTimeUtc, DateTime.UtcNow)", Source("Scripts/Core/AppBootstrap.cs"));
        }

        [Test]
        public void SpinButton_OnlyWhenTheServerSaysAvailable_AndOnline()
        {
            var two = new List<SpinSegment> { new SpinSegment(), new SpinSegment() };
            Assert.IsTrue(SpinRules.CanSpin(new SpinStatus { available = true, segments = two }, offline: false, spinning: false));
            Assert.IsFalse(SpinRules.CanSpin(new SpinStatus { available = false, segments = two }, false, false), "the server's rule");
            Assert.IsFalse(SpinRules.CanSpin(new SpinStatus { available = true, segments = two }, true, false), "offline: Connect to the internet");
            Assert.IsFalse(SpinRules.CanSpin(new SpinStatus { available = true, segments = two }, false, true), "no double spin");
            Assert.IsFalse(SpinRules.CanSpin(null, false, false));
        }

        [Test]
        public void Spin_NetworkError_RetriesWithTheSameTransactionId_ThenANewOne()
        {
            var api = new FakeApi();
            int calls = 0;
            api.SpinWith = (id, tx) => ++calls == 1 ? Fails<SpinResult>(0) : Task.FromResult(Won(id, tx));
            var store = new MemoryStore();
            var home = Service(api, store);
            SparksBalance paid = null;
            home.Rewarded += b => paid = b;

            var e = Assert.Throws<AggregateException>(() => home.Spin(3).Wait()).InnerException as ApiException;
            Assert.IsTrue(e.IsNetwork);
            Assert.IsTrue(home.IsOffline(3), "Spin waits for the internet");
            Assert.AreEqual(api.SpinIds[0], new RewardAttempts(store).Pending(RewardAttempts.SpinAction, 3), "kept on the device (restart safe)");

            var r = home.Spin(3).Result;
            Assert.AreEqual(api.SpinIds[0], api.SpinIds[1], "the SAME id: the server pays once");
            Assert.AreEqual(1, r.segmentIndex);
            Assert.IsFalse(home.IsOffline(3));
            Assert.AreEqual(130, paid.balance, "the new balance goes to Sparks");
            Assert.IsFalse(home.CachedSpin(3).available, "the countdown starts");
            Assert.AreEqual("2026-11-27T10:00:00.000Z", home.CachedSpin(3).nextAvailableAt);
            Assert.IsNull(home.Attempts.Pending(RewardAttempts.SpinAction, 3));

            home.Spin(3).Wait();
            Assert.AreNotEqual(api.SpinIds[1], api.SpinIds[2], "the next spin is a new transaction");
        }

        [TestCase(409, "SPIN_NOT_AVAILABLE")]
        [TestCase(403, "PROFILE_NOT_ACTIVE")]
        [TestCase(500, "ERROR")]
        public void Spin_ServerRefusal_EndsTheAttempt_NotOffline(long status, string code)
        {
            var api = new FakeApi { SpinWith = (id, tx) => Fails<SpinResult>(status, code) };
            var home = Service(api);
            var e = Assert.Throws<AggregateException>(() => home.Spin(3).Wait()).InnerException as ApiException;
            Assert.AreEqual(code, e.Code);
            Assert.IsFalse(home.IsOffline(3), "a server answer is not offline");
            Assert.IsNull(home.Attempts.Pending(RewardAttempts.SpinAction, 3), "the next try is a new transaction");
            Assert.AreEqual("spin.not_available", HomeErrors.KeyFor(new ApiException(409, "SPIN_NOT_AVAILABLE", "x")));
            Assert.AreEqual("home.not_active", HomeErrors.KeyFor(new ApiException(403, "PROFILE_NOT_ACTIVE", "x")));
            Assert.AreEqual("home.connect", HomeErrors.KeyFor(new ApiException(0, "NETWORK", "x")));
            Assert.AreEqual("streak.nothing", HomeErrors.KeyFor(new ApiException(409, "NOTHING_TO_CLAIM", "x")));
        }

        [Test]
        public void SpinScreen_TurnsOntoTheServersSegment_RespectsReduceMotion()
        {
            var screen = Source("Scripts/UI/Screens/DailySpinScreen.cs");
            StringAssert.Contains("r = await App.Home.Spin(profileId)", screen);
            StringAssert.Contains("wheel.SpinTo(index, () =>", screen);
            StringAssert.Contains("SparksText.AddedKey", screen, "+X Sparks added");
            StringAssert.Contains("SpinRules.Remaining(s.nextAvailableAt, App.Home.ServerNow)", screen, "server time, never the device clock");
            StringAssert.Contains("e.Code == \"PROFILE_NOT_ACTIVE\"", screen);
            StringAssert.DoesNotContain("Random", screen, "the server picks the segment");
            var wheel = Source("Scripts/UI/Home/SpinWheel.cs");
            StringAssert.Contains("if (AnimationConfig.ReduceMotion || panel == null)", wheel, "no turning with reduce motion");
            StringAssert.Contains("AnimationConfig.SpinWheel", wheel);
            StringAssert.DoesNotContain("Random", wheel);
            StringAssert.Contains("Context.Sparks.Accept(b);", Source("Scripts/Core/AppBootstrap.cs"), "the balance refreshes after a reward");
            StringAssert.Contains("_ = Context.RefreshSparks();", Source("Scripts/Core/AppBootstrap.cs"));

            var root = Load("Screens/DailySpin");
            foreach (var name in new[] { "stage", "glow-slot", "wheel-slot", "gloss-slot", "hub-slot", "pointer-slot", "result", "result-sparks", "status-pill", "status", "spin-button", "error", "retry-button" })
                Assert.IsNotNull(root.Q(name), name);
            Assert.AreEqual(DisplayStyle.None, root.Q("result").style.display.value, "no result before a spin");
            Assert.AreEqual("#spin.button", root.Q<Button>("spin-button").text);
        }

        // ---- Streak ----

        [Test]
        public void Streak_DotsAndClaim()
        {
            Assert.AreEqual(0, StreakRules.LitDots(0));
            Assert.AreEqual(1, StreakRules.LitDots(1));
            Assert.AreEqual(7, StreakRules.LitDots(7));
            Assert.AreEqual(1, StreakRules.LitDots(8), "a new week of dots");
            Assert.IsTrue(StreakRules.CanClaim(new StreakView { unclaimed = 5 }, offline: false, claiming: false));
            Assert.IsFalse(StreakRules.CanClaim(new StreakView { unclaimed = 0 }, false, false));
            Assert.IsFalse(StreakRules.CanClaim(new StreakView { unclaimed = 5 }, true, false), "offline");
            Assert.IsTrue(StreakRules.ShowsLost(new StreakView { currentStreak = 0, lostUnclaimed = 15 }));
            Assert.IsFalse(StreakRules.ShowsLost(new StreakView { currentStreak = 2, lostUnclaimed = 15 }), "only right after a break");
        }

        [Test]
        public void CheckIn_OnOpenAndResume_OncePerShortGap_ForceOnResume()
        {
            var api = new FakeApi();
            var now = new DateTime(2026, 11, 26, 10, 0, 0, DateTimeKind.Utc);
            var home = Service(api, now: () => now);
            Assert.IsTrue(home.CheckIn(3).Result.counted);
            Assert.AreEqual(5, home.CachedStreak(3).unclaimed, "cached for offline");
            home.CheckIn(3).Wait();
            Assert.AreEqual(1, api.CheckIns, "Home shown again a moment later: not sent again");
            home.CheckIn(3, force: true).Wait();
            Assert.AreEqual(2, api.CheckIns, "the app came back to the foreground");
            now = now.Add(HomeService.CheckInGap);
            home.CheckIn(3).Wait();
            Assert.AreEqual(3, api.CheckIns);
            Assert.IsNull(home.CheckIn(0).Result, "no profile playing: nothing");

            api.CheckInWith = id => Fails<StreakView>(403, "PROFILE_NOT_ACTIVE");
            Assert.IsNull(home.CheckIn(4).Result, "never throws");

            var services = Source("Scripts/Core/AppServices.cs");
            StringAssert.Contains("return Home.CheckIn(id, force);", services);
            StringAssert.Contains("Home?.Clear();", services, "log out: nothing of the old account stays");
            StringAssert.Contains("_ = Context.CheckInStreak(force: true);", Source("Scripts/Core/AppBootstrap.cs"), "resume");
            StringAssert.Contains("await App.CheckInStreak();", Source("Scripts/UI/Screens/HomeScreen.cs"), "app open (Home)");
        }

        [Test]
        public void Claim_SameIdAfterANetworkError_PaysTheBalance()
        {
            var api = new FakeApi();
            int calls = 0;
            api.ClaimWith = (id, tx) => ++calls == 1 ? Fails<StreakView>(0)
                : Task.FromResult(new StreakView { profileId = id, claimed = 15, currentStreak = 2, unclaimed = 0, balance = new SparksBalance { profileId = id, balance = 115 } });
            var home = Service(api);
            SparksBalance paid = null;
            home.Rewarded += b => paid = b;
            Assert.Throws<AggregateException>(() => home.Claim(3).Wait());
            Assert.IsTrue(home.IsOffline(3));
            var r = home.Claim(3).Result;
            Assert.AreEqual(api.ClaimIds[0], api.ClaimIds[1]);
            Assert.AreEqual(15, r.claimed);
            Assert.AreEqual(0, home.CachedStreak(3).unclaimed, "Claim hides");
            Assert.AreEqual(2, home.CachedStreak(3).currentStreak, "the streak keeps counting");
            Assert.AreEqual(115, paid.balance);
        }

        // ---- Offline ----

        [Test]
        public void Offline_CachedDataStays_ServerErrorIsNotOffline()
        {
            var api = new FakeApi();
            var store = new MemoryStore();
            var home = Service(api, store);
            home.RefreshSpin(3).Wait();
            home.RefreshStreak(3).Wait();
            api.SpinStatusOf = id => Fails<SpinStatus>(0);
            api.StreakOf = id => Fails<StreakView>(0);
            Assert.IsNull(home.RefreshSpin(3).Result, "never throws");
            Assert.IsTrue(home.IsOffline(3));
            Assert.IsTrue(home.CachedSpin(3).available, "the saved wheel stays");
            Assert.AreEqual(15, home.CachedStreak(3).unclaimed);
            Assert.IsTrue(new HomeCache(store).Spin(3) != null, "kept on the device (secure storage in the app)");

            api.SpinStatusOf = id => Fails<SpinStatus>(500);
            home.RefreshSpin(3).Wait();
            Assert.IsFalse(home.IsOffline(3), "a server error is not offline");

            StringAssert.Contains("new HomeCache(new SecureKeyValueStore(secure))", Source("Scripts/Core/AppBootstrap.cs"));
            StringAssert.Contains("new RewardAttempts(new SecureKeyValueStore(secure))", Source("Scripts/Core/AppBootstrap.cs"));
        }

        [Test]
        public void LogOut_ClearsSpinStreakAndIds_KeepsPublicNews()
        {
            var store = new MemoryStore();
            var api = new FakeApi { NewsWith = (p, s) => Task.FromResult(new NewsPage { page = 1, total = 1, items = new List<NewsItem> { new NewsItem { id = 1 } } }) };
            var home = Service(api, store);
            home.RefreshSpin(3).Wait();
            home.News(1).Wait();
            home.Attempts.IdFor(RewardAttempts.SpinAction, 3);
            home.Clear();
            Assert.IsNull(home.CachedSpin(3));
            Assert.IsNull(home.Attempts.Pending(RewardAttempts.SpinAction, 3));
            Assert.AreEqual(1, home.Cache.News.items.Count, "news is public (Explore mode)");
            Assert.IsNull(new HomeCache(store).Spin(3), "also on the device");
        }

        // ---- News ----

        [Test]
        public void News_GujaratiFallsBackToEnglish_PinnedFirst()
        {
            var t = new NewsText { en = "Diwali Sabha", gu = "દિવાળી સભા" };
            Assert.AreEqual("દિવાળી સભા", NewsRules.Text(t, "gu"));
            Assert.AreEqual("Diwali Sabha", NewsRules.Text(t, "en"));
            Assert.AreEqual("Diwali Sabha", NewsRules.Text(new NewsText { en = "Diwali Sabha", gu = null }, "gu"), "no Gujarati written: English");
            Assert.AreEqual("Diwali Sabha", NewsRules.Text(new NewsText { en = "Diwali Sabha", gu = "  " }, "gu"));
            Assert.AreEqual("", NewsRules.Text(null, "gu"));

            var list = NewsRules.Ordered(new[]
            {
                new NewsItem { id = 1, publishAt = "2026-11-20T10:00:00.000Z" },
                new NewsItem { id = 2, publishAt = "2026-11-25T10:00:00.000Z" },
                new NewsItem { id = 3, publishAt = "2026-11-01T10:00:00.000Z", pinned = true },
            });
            CollectionAssert.AreEqual(new long[] { 3, 2, 1 }, list.Select(i => i.id).ToArray(), "pinned first, then newest first");

            Assert.AreEqual("Short", NewsRules.Preview("Short"));
            var preview = NewsRules.Preview(string.Join(" ", Enumerable.Repeat("word", 60)));
            Assert.LessOrEqual(preview.Length, 121);
            StringAssert.EndsWith("…", preview);
            StringAssert.DoesNotContain("\n", NewsRules.Preview("a\nb"));
        }

        [Test]
        public void News_FirstPageCached_OfflineFlag_PullToRefresh_Explore()
        {
            var api = new FakeApi { NewsWith = (p, s) => Task.FromResult(new NewsPage { page = p, pageSize = s, total = 1, items = new List<NewsItem> { new NewsItem { id = 9 } } }) };
            var home = Service(api);
            home.News(1).Wait();
            Assert.AreEqual(9, home.Cache.News.items[0].id);
            api.NewsWith = (p, s) => Fails<NewsPage>(0);
            Assert.Throws<AggregateException>(() => home.News(1).Wait());
            Assert.IsTrue(home.NewsOffline);
            Assert.AreEqual(9, home.Cache.News.items[0].id, "the saved news stays");

            Assert.IsTrue(PullToRefresh.Pulled(startedAtTop: true, dragDown: PullToRefresh.Threshold));
            Assert.IsFalse(PullToRefresh.Pulled(true, PullToRefresh.Threshold - 1));
            Assert.IsFalse(PullToRefresh.Pulled(false, 500f), "only from the top of the list");
            StringAssert.Contains("PullToRefresh.Attach(Q<ScrollView>(\"scroll\"), () => Load(1)", Source("Scripts/UI/Screens/NewsScreen.cs"));

            var news = Load("Screens/News");
            foreach (var name in new[] { "scroll", "pull-hint", "offline-note", "loading", "list", "empty", "error", "retry-button", "load-more" })
                Assert.IsNotNull(news.Q(name), name);
            Assert.AreEqual(DisplayStyle.None, news.Q("pull-hint").style.display.value);
            Assert.AreEqual(DisplayStyle.None, news.Q("offline-note").style.display.value);
            Assert.IsNotNull(Load("Screens/NewsDetail").Q<Label>("body"));

            // Explore Home = the game-style Home since 3 Dec 2026: the News icon on the ring, no lock (public).
            Assert.IsTrue(HomeIcons.Ring.Any(i => i.Name == HomeIcons.NewsName), "Explore mode shows News");
            Assert.IsFalse(ExploreHomeRules.NeedsAccount(HomeIcons.NewsName));
            Assert.IsTrue(typeof(SatsangSpark.UI.Screens.HomeScreen).IsAssignableFrom(typeof(SatsangSpark.UI.Screens.ExploreHomeScreen)));
            StringAssert.Contains("case HomeIcons.NewsName: App.Screens.Push(new NewsScreen()); break;", Source("Scripts/UI/Screens/HomeScreen.cs"));
        }

        // ---- Feedback ----

        [Test]
        public void Feedback_CategoryMessageLimit_ChildWarning_RateLimit()
        {
            CollectionAssert.AreEqual(new[] { "bug", "idea", "other" }, FeedbackRules.Categories, "the backend's categories");
            Assert.AreEqual(1000, FeedbackRules.MaxLength);
            Assert.IsTrue(FeedbackRules.CanSend("bug", "The quiz froze", sending: false));
            Assert.IsFalse(FeedbackRules.CanSend(null, "The quiz froze", false), "choose a category");
            Assert.IsFalse(FeedbackRules.CanSend("bug", "   ", false), "a message");
            Assert.IsFalse(FeedbackRules.CanSend("bug", new string('a', 1001), false));
            Assert.IsTrue(FeedbackRules.CanSend("idea", new string('a', 1000), false));
            Assert.IsFalse(FeedbackRules.CanSend("bug", "x", true), "no double send");
            Assert.AreEqual("12 / 1000", FeedbackRules.Counter("The quiz fro"));
            Assert.AreEqual("0 / 1000", FeedbackRules.Counter(null));

            Assert.IsTrue(FeedbackRules.ShowsChildWarning(new ProfileView { isChild = true }));
            Assert.IsFalse(FeedbackRules.ShowsChildWarning(new ProfileView { isChild = false }));
            Assert.IsFalse(FeedbackRules.ShowsChildWarning(null));
            Assert.AreEqual("feedback.rate_limited", FeedbackRules.ErrorKey(new ApiException(429, "FEEDBACK_RATE_LIMITED", "x")));
            Assert.AreEqual("feedback.rate_limited", FeedbackRules.ErrorKey(new ApiException(429, "RATE_LIMITED", "x")), "the per-IP limit too");
            Assert.AreEqual("home.connect", FeedbackRules.ErrorKey(new ApiException(0, "NETWORK", "x")));
            Assert.AreEqual("feedback.error", FeedbackRules.ErrorKey(new ApiException(400, "VALIDATION_ERROR", "x")));
            Assert.AreEqual("Pixel 7, Android 15", FeedbackRules.Device("Pixel 7", "Android 15"));
            Assert.LessOrEqual(FeedbackRules.Device(new string('m', 200), "x").Length, 100, "the backend's limit");

            var en = LocFile("en");
            Assert.AreEqual("Please don't write your name, phone number, address or school.", en["feedback.child_warning"]);

            var root = Load("Screens/Feedback");
            foreach (var c in FeedbackRules.Categories) Assert.IsTrue(root.Q<Button>("category-" + c).ClassListContains("choice-chip"), c);
            var message = root.Q<TextField>("message");
            Assert.IsTrue(message.multiline);
            Assert.IsNotNull(root.Q<Label>("counter"));
            Assert.AreEqual(DisplayStyle.None, root.Q("child-warning").style.display.value, "shown only for a child profile");
            var warning = root.Q("child-warning");
            Assert.Less(warning.parent.IndexOf(warning), warning.parent.IndexOf(message), "the warning is above the box");
            Assert.AreEqual(DisplayStyle.None, root.Q("sent").style.display.value);

            var code = Source("Scripts/UI/Screens/FeedbackScreen.cs");
            StringAssert.Contains("message.maxLength = FeedbackRules.MaxLength;", code);
            StringAssert.Contains("FeedbackRules.ShowsChildWarning(App.Settings.ActiveProfile)", code);
            StringAssert.DoesNotContain("Debug.Log(", code, "the message is never logged");
        }

        // ---- Donate, Invite, Coming Soon ----

        [Test]
        public void Donate_HiddenWithoutUrl_ChildNeedsTheParentPin()
        {
            Assert.IsFalse(DonateRules.Shows(""));
            Assert.IsFalse(DonateRules.Shows(null));
            Assert.IsFalse(DonateRules.Shows("javascript:alert(1)"));
            Assert.IsTrue(DonateRules.Shows("https://example.org/donate"));
            Assert.IsTrue(DonateRules.NeedsPin(isParentAccount: true, new ProfileView { isChild = true }));
            Assert.IsFalse(DonateRules.NeedsPin(false, new ProfileView { isChild = false }), "an independent account opens it");

            var home = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("DonateRules.Shows(App.Config?.donateUrl)", home);
            StringAssert.Contains("AskPin(\"pin.title_donate\", Open);", home);
            StringAssert.Contains("ParentPinScreen.Ask(titleKey, p => App.Parent.VerifyPin(p)", home);
            StringAssert.Contains("AppLinks.Open(url)", home, "the browser");
            StringAssert.Contains("App.Screens.Push(new MyReferralScreen())", home, "Invite Friends = the existing referral");
            // Since the game-style Home (2 Dec 2026) Donate is a ring icon, shown only while the URL is set (HomeIcons.RingShown).
            StringAssert.Contains("ShowRingItems(hasProfile, DonateRules.Shows(App.Config?.donateUrl))", home);
            Assert.AreEqual(6, HomeIcons.RingShown(showsDonate: false).Count, "no donate icon without a donateUrl");
            Assert.AreEqual(7, HomeIcons.RingShown(showsDonate: true).Count);
        }

        [Test]
        public void Home_GameStyle_TopBarStreakCardAndRewardsKept()
        {
            // The old card list was replaced by the game-style Home on 2 Dec 2026 (HomeRedesign2DecTests): the streak
            // card is a popup from the Streak pill, the rest are ring icons and bottom-bar tabs built from HomeIcons.
            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            var root = Load("Screens/Home");
            foreach (var name in new[] { "profile-card", "avatar-slot", "username", "badges", "sparks-chip", "streak-pill", "music-button",
                         "streak-card", "streak-dots", "streak-claim", "streak-connect", "featured-card", "ring", "bottom-nav",
                         "settings-button", "feedback-button", "switch-button", "avatar-soon", "music-row", "music-status", "home-offline" })
                Assert.IsNotNull(root.Q(name), name);
            Assert.IsTrue(root.Q("streak-card").Query<Label>().ToList().Any(l => l.text == "#home.streak_note"), "the gentle reset note");
            Assert.AreEqual(DisplayStyle.None, root.Q("home-offline").style.display.value);
            Assert.AreEqual(DisplayStyle.None, root.Q("streak-connect").style.display.value);
            Assert.AreEqual("#home.coming_soon_chip", root.Q("avatar-soon").Q<Label>(className: "home-soon").text, "Customize Profile Avatar: Coming Soon");
            Assert.IsNotNull(root.Q("rank-pill").Q<Label>(className: "home-soon"), "Leaderboards: Coming Soon");
            Assert.IsNull(root.Q(className: "ambient-background"), "the client's picture instead");
            var en = LocFile("en");
            Assert.AreEqual("Customize Profile Avatar", en["home.section_avatar"]);
            Assert.IsFalse(en.Values.Any(v => v.Contains("Mascot")), "never \"Mascot\"");
            StringAssert.Contains("hasProfile || item.Icon.Name != HomeIcons.SpinName", code, "only the playing profile spins");
            StringAssert.Contains("profileCard.style.display = hasProfile", code, "the top bar only for a playing profile");
        }

        // ---- Texts ----

        [Test]
        public void Texts_EnAndGu_SameKeys_GujaratiMarkedForReview()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            foreach (var key in GujaratiNeedsClientReview)
            {
                Assert.IsTrue(en.ContainsKey(key), "en: " + key);
                Assert.IsTrue(gu.ContainsKey(key), "gu: " + key);
                Assert.IsFalse(string.IsNullOrWhiteSpace(gu[key]), "gu: " + key);
                Assert.AreEqual(en[key].Contains("{0}"), gu[key].Contains("{0}"), key);
            }
            StringAssert.Contains("2.3B", Source("../../MILESTONES.md"), "the Gujarati review item");
        }
    }
}
