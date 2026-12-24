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
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Milestone 2, chunk 2.2A: Sparks in the app (backend 2.1: GET /profiles/{id}/sparks, /sparks/history, sparksBalance
    /// in profile responses). Real balance instead of "Sparks reserved", the Home top-bar chip → My Sparks (balance,
    /// lifetime earned / spent, pending, paged history), cached first, offline note, refresh on Home / resume / rewards.
    /// </summary>
    public class Sparks22ATests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(Source($"Localization/{lang}.json")).Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        static VisualElement Load(string path) => Resources.Load<VisualTreeAsset>(path).Instantiate();

        /// <summary>Gujarati texts of this chunk: written by us, marked for the client's review (MILESTONES.md).</summary>
        public static readonly string[] GujaratiNeedsClientReview =
        {
            "sparks.title", "sparks.chip_label", "sparks.balance_label", "sparks.offline", "sparks.lifetime_earned",
            "sparks.lifetime_spent", "sparks.pending", "sparks.pending_note", "sparks.history_title", "sparks.empty_title",
            "sparks.empty", "sparks.load_more", "sparks.history_offline", "sparks.history_error", "sparks.status_pending",
            "sparks.status_reversed", "sparks.added_plus", "sparks.count", "referral.success_added", "home.coming_soon",
            "sparks.type.signup_bonus", "sparks.type.student_verified", "sparks.type.student_interest", "sparks.type.referral",
            "sparks.type.explore_import", "sparks.type.daily_spin", "sparks.type.streak", "sparks.type.quiz",
            "sparks.type.game", "sparks.type.puzzle", "sparks.type.learn", "sparks.type.purchase",
            "sparks.type.admin_adjust", "sparks.type.other",
        };

        sealed class FakeApi : ISparksApi
        {
            public Func<long, Task<SparksBalance>> Balance = id => Task.FromResult(new SparksBalance { profileId = id, balance = 120, lifetimeEarned = 150, lifetimeSpent = 30 });
            public Func<long, int, int, Task<SparksHistoryPage>> Page;
            public int BalanceCalls;
            public Task<SparksBalance> GetSparks(long profileId) { BalanceCalls++; return Balance(profileId); }
            public Task<SparksHistoryPage> GetSparksHistory(long profileId, int page, int pageSize) => Page(profileId, page, pageSize);
        }

        static Task<T> Fails<T>(long status) =>
            Task.FromException<T>(new ApiException(status, status == 0 ? "NETWORK" : "ERROR", "x"));

        // ---- API ----

        [Test]
        public void ApiModels_ReadTheBackendShapes()
        {
            var b = ApiClient.Deserialize<SparksBalance>("{\"profileId\":7,\"balance\":120,\"lifetimeEarned\":150,\"lifetimeSpent\":30,\"pending\":25}");
            Assert.AreEqual(7, b.profileId);
            Assert.AreEqual(120, b.balance);
            Assert.AreEqual(150, b.lifetimeEarned);
            Assert.AreEqual(30, b.lifetimeSpent);
            Assert.AreEqual(25, b.pending);

            var h = ApiClient.Deserialize<SparksHistoryPage>("{\"profileId\":7,\"page\":1,\"pageSize\":25,\"total\":2,\"items\":[" +
                "{\"id\":9,\"transactionId\":\"signup_bonus-account-3\",\"amount\":100,\"type\":\"signup_bonus\",\"status\":\"verified\"," +
                "\"reference\":\"account:3\",\"createdAt\":\"2026-11-20T10:15:00.000Z\",\"verifiedAt\":\"2026-11-20T10:15:00.000Z\",\"reversedAt\":null}," +
                "{\"id\":8,\"transactionId\":\"p-1\",\"amount\":-40,\"type\":\"purchase\",\"status\":\"verified\",\"createdAt\":\"2026-11-19 08:00:00\"}]}");
            Assert.AreEqual(2, h.total);
            Assert.AreEqual(2, h.items.Count);
            Assert.AreEqual("signup_bonus", h.items[0].type);
            Assert.AreEqual(-40, h.items[1].amount);
            Assert.AreEqual("2026-11-20T10:15:00.000Z", h.items[0].createdAt, "timestamps stay the server's strings (ApiTime)");

            Assert.AreEqual(120, ApiClient.Deserialize<ProfileView>("{\"id\":4,\"sparksBalance\":120}").sparksBalance);
            Assert.IsNull(ApiClient.Deserialize<ProfileView>("{\"id\":4}").sparksBalance, "older server: unknown, not 0");
        }

        [Test]
        public void AuthService_CallsTheProfileSparksEndpoints()
        {
            var auth = Source("Scripts/Networking/AuthService.cs");
            StringAssert.Contains("SatsangSpark.Core.ISparksApi", auth);
            StringAssert.Contains("$\"/profiles/{profileId}/sparks\"", auth);
            StringAssert.Contains("$\"/profiles/{profileId}/sparks/history?page={page}&pageSize={pageSize}\"", auth);
            Assert.AreEqual(25, SparksService.PageSize, "the backend's default page size (max 100)");
        }

        // ---- Texts ----

        [Test]
        public void Amounts_Numbers_AndBalance()
        {
            Assert.AreEqual("+10", SparksText.Amount(10));
            Assert.AreEqual("−5", SparksText.Amount(-5), "a real minus sign");
            Assert.AreEqual("+1,250", SparksText.Amount(1250));
            Assert.AreEqual("0", SparksText.Amount(0));
            Assert.IsTrue(SparksText.IsCredit(10));
            Assert.IsFalse(SparksText.IsCredit(-5));
            Assert.AreEqual("–", SparksText.Balance(null), "never loaded: a dash, not a made-up 0");
            Assert.AreEqual("120", SparksText.Balance(new SparksBalance { balance = 120 }));
            Assert.AreEqual("0", SparksText.Balance(new SparksBalance { balance = -3 }), "never below zero");
            Assert.IsFalse(SparksText.ShowsPending(new SparksBalance { pending = 0 }));
            Assert.IsTrue(SparksText.ShowsPending(new SparksBalance { pending = 25 }));
            Assert.IsFalse(SparksText.ShowsPending(null));
        }

        [Test]
        public void Known_CacheFirst_ThenTheProfilesBalance()
        {
            var p = new ProfileView { id = 3, sparksBalance = 90 };
            Assert.AreEqual(140, SparksText.Known(new SparksBalance { profileId = 3, balance = 140 }, p).balance);
            Assert.AreEqual(90, SparksText.Known(null, p).balance);
            Assert.IsNull(SparksText.Known(null, new ProfileView { id = 3 }), "older server, never loaded");
            Assert.IsNull(SparksText.Known(null, null));
        }

        [Test]
        public void EveryTransactionType_HasATitleInEnglishAndGujarati()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            CollectionAssert.AreEquivalent(new[]
            {
                "signup_bonus", "student_verified", "student_interest", "referral", "explore_import", "daily_spin", "streak",
                "streak_milestone", "quiz", "game", "puzzle", "learn", "purchase", "admin_adjust",
            }, SparksText.Types, "the backend's services/sparks.js TYPES");
            foreach (var type in SparksText.Types)
            {
                var key = SparksText.TitleKey(type);
                Assert.AreEqual("sparks.type." + type, key);
                Assert.IsTrue(en.ContainsKey(key) && gu.ContainsKey(key), key);
                Assert.IsNotNull(SparksText.IconKey(type));
            }
            Assert.AreEqual(SparksText.OtherTypeKey, SparksText.TitleKey("lucky_draw"), "a newer server's type: \"Sparks\"");
            Assert.AreEqual(SparksText.OtherTypeKey, SparksText.TitleKey(null));
            Assert.AreEqual("Sign-up bonus", en["sparks.type.signup_bonus"]);
            Assert.AreEqual("Student verified", en["sparks.type.student_verified"]);
            Assert.AreEqual("Interest confirmed", en["sparks.type.student_interest"]);
            Assert.AreEqual("Referral", en["sparks.type.referral"]);
            Assert.AreEqual("Explore", en["sparks.type.explore_import"]);
            Assert.AreEqual("Admin adjustment", en["sparks.type.admin_adjust"]);
            Assert.AreEqual("Purchase", en["sparks.type.purchase"]);
            Assert.AreEqual("sparks.status_pending", SparksText.StatusKey("pending"));
            Assert.AreEqual("sparks.status_reversed", SparksText.StatusKey("reversed"));
            Assert.IsNull(SparksText.StatusKey("verified"));
            Assert.AreEqual("Waiting for verification", en["sparks.pending_note"]);
        }

        [Test]
        public void Date_IsLocalTime_WithTheMonthInTheAppLanguage()
        {
            Loc.Load("en", Source("Localization/en.json"));
            Loc.Load("gu", Source("Localization/gu.json"));
            Loc.SetLanguage("en");
            try
            {
                Assert.AreEqual("5 May 2026, 14:05", SparksText.Date(new DateTime(2026, 5, 5, 14, 5, 0, DateTimeKind.Local)));
                Assert.AreEqual("", SparksText.Date((DateTime?)null));
                Assert.AreEqual("", SparksText.Date("not a date"));
                var utc = new DateTime(2026, 11, 20, 10, 15, 0, DateTimeKind.Utc);
                Assert.AreEqual(SparksText.Date(utc.ToLocalTime()), SparksText.Date("2026-11-20T10:15:00.000Z"), "the server's UTC → device time");
                Loc.SetLanguage("gu");
                StringAssert.Contains(LocFile("gu")["month.5"], SparksText.Date(new DateTime(2026, 5, 5, 9, 0, 0)));
            }
            finally { Loc.SetLanguage("en"); }
        }

        [Test]
        public void GujaratiTexts_Exist_AndAreMarkedForClientReview()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            foreach (var key in GujaratiNeedsClientReview)
            {
                Assert.IsTrue(en.ContainsKey(key), "en: " + key);
                Assert.IsTrue(gu.TryGetValue(key, out var g) && g.Any(c => c >= '઀' && c <= '૿'), "gu should be Gujarati: " + key);
                Assert.AreEqual(en[key].Contains("{0}"), gu[key].Contains("{0}"), key);
            }
            var milestones = File.ReadAllText(Path.Combine(Project, "..", "..", "MILESTONES.md"));
            int chunk = milestones.IndexOf("2.2A", StringComparison.Ordinal);
            Assert.GreaterOrEqual(chunk, 0, "MILESTONES.md has the 2.2A section");
            StringAssert.Contains("Gujarati review", milestones.Substring(chunk));
            Assert.AreEqual("+{0} Sparks added", en["sparks.added_plus"]);
            Assert.AreEqual("{0} Sparks", en["sparks.count"]);
            StringAssert.DoesNotContain("Sparks,", en["home.coming_soon"], "Sparks are here now");
        }

        // ---- Cache ----

        [Test]
        public void Cache_SurvivesARestart_AndClearsAtLogOut()
        {
            var store = new MemoryStore();
            var cache = new SparksCache(store);
            Assert.IsNull(cache.Get(3));
            cache.Put(new SparksBalance { profileId = 3, balance = 120, lifetimeEarned = 150, lifetimeSpent = 30, pending = 5 });
            var again = new SparksCache(store).Get(3);   // a restart
            Assert.AreEqual(120, again.balance);
            Assert.AreEqual(150, again.lifetimeEarned);
            Assert.AreEqual(5, again.pending);

            Assert.IsTrue(cache.PutBalance(3, 130), "a profile response's sparksBalance");
            Assert.AreEqual(130, cache.Get(3).balance);
            Assert.AreEqual(150, cache.Get(3).lifetimeEarned, "the other totals stay as known");
            Assert.IsFalse(cache.PutBalance(3, 130), "unchanged: no event");
            Assert.IsTrue(cache.PutBalance(4, 0));
            Assert.AreEqual(0, cache.Get(4).balance);

            cache.Clear();
            Assert.IsNull(cache.Get(3));
            Assert.IsFalse(store.Values.ContainsKey(SparksCache.Key));
            store.Values[SparksCache.Key] = "{broken";
            Assert.IsNull(new SparksCache(store).Get(3), "unreadable: empty, no exception");
        }

        // ---- Service: cached first, server, offline ----

        [Test]
        public void Refresh_CachesTheServersBalance_AndRaisesChanged()
        {
            var api = new FakeApi();
            var sparks = new SparksService(api, new SparksCache(new MemoryStore()));
            var changed = new List<long>();
            sparks.Changed += changed.Add;
            var b = sparks.Refresh(3).Result;
            Assert.AreEqual(120, b.balance);
            Assert.AreEqual(120, sparks.Cached(3).balance);
            Assert.IsFalse(sparks.IsOffline(3));
            CollectionAssert.AreEqual(new long[] { 3 }, changed);
            Assert.IsNull(sparks.Refresh(0).Result, "no profile playing: nothing is called");
            Assert.AreEqual(1, api.BalanceCalls);
        }

        [Test]
        public void Offline_KeepsTheCachedValue_AndSaysOffline()
        {
            var api = new FakeApi();
            var sparks = new SparksService(api, new SparksCache(new MemoryStore()));
            sparks.Refresh(3).Wait();
            api.Balance = _ => Fails<SparksBalance>(0);
            Assert.IsNull(sparks.Refresh(3).Result, "never throws");
            Assert.AreEqual(120, sparks.Cached(3).balance, "cached value stays");
            Assert.IsTrue(sparks.IsOffline(3));

            api.Balance = _ => Fails<SparksBalance>(500);
            sparks.Refresh(3).Wait();
            Assert.IsFalse(sparks.IsOffline(3), "a server error is not \"offline\"");
            Assert.AreEqual(120, sparks.Cached(3).balance);
            api.Balance = _ => Fails<SparksBalance>(0);
            sparks.Refresh(3).Wait();
            api.Balance = id => Task.FromResult(new SparksBalance { profileId = id, balance = 200 });
            sparks.Refresh(3).Wait();
            Assert.IsFalse(sparks.IsOffline(3), "back online: the note goes");
            Assert.AreEqual(200, sparks.Cached(3).balance);
        }

        [Test]
        public void ProfileResponses_FeedTheCache_ClearForgetsEverything()
        {
            var sparks = new SparksService(new FakeApi(), new SparksCache(new MemoryStore()));
            var changed = new List<long>();
            sparks.Changed += changed.Add;
            sparks.TakeFrom(new[] { new ProfileView { id = 5, sparksBalance = 40 }, new ProfileView { id = 6 }, null });
            Assert.AreEqual(40, sparks.Cached(5).balance);
            Assert.IsNull(sparks.Cached(6), "unknown stays unknown");
            CollectionAssert.AreEqual(new long[] { 5 }, changed);
            sparks.TakeFrom(null);
            sparks.Clear();
            Assert.IsNull(sparks.Cached(5));
        }

        // ---- History paging ----

        static SparksHistoryPage Page(int page, int total, params long[] ids) => new SparksHistoryPage
        {
            page = page, pageSize = 25, total = total,
            items = ids.Select(i => new SparksTransaction { id = i, amount = 10, type = "quiz", status = "verified" }).ToList(),
        };

        [Test]
        public void History_PagesAppend_LoadMoreUntilAllShown()
        {
            var h = new SparksHistoryList();
            Assert.IsFalse(h.Loaded);
            Assert.IsFalse(h.IsEmpty, "not loaded yet: no empty state");
            Assert.AreEqual(1, h.NextPage);
            Assert.AreEqual(2, h.Add(Page(1, 3, 10, 9)).Count);
            Assert.IsTrue(h.HasMore);
            Assert.AreEqual(2, h.NextPage);
            Assert.AreEqual(1, h.Add(Page(2, 3, 9, 8)).Count, "an entry shifted by a new one is never shown twice");
            CollectionAssert.AreEqual(new long[] { 10, 9, 8 }, h.Items.Select(t => t.id));
            Assert.IsFalse(h.HasMore);

            var e = new SparksHistoryList();
            e.Add(Page(1, 0));
            Assert.IsTrue(e.IsEmpty);
            Assert.IsFalse(e.HasMore);
            var stuck = new SparksHistoryList();
            stuck.Add(Page(1, 50, 1));
            stuck.Add(Page(2, 50));
            Assert.IsFalse(stuck.HasMore, "an empty page ends Load more (no endless button)");
        }

        // ---- Screens ----

        [Test]
        public void Home_TopBar_AvatarUsernameAgeGroupAndTheSparksChip()
        {
            var root = Load("Screens/Home");
            var card = root.Q("profile-card");
            Assert.IsNotNull(card.Q("avatar-slot"));
            Assert.IsNotNull(card.Q<Label>("username"));
            Assert.IsNotNull(card.Q("badges"), "the age group badge is inserted here");
            var chip = card.Q<Button>("sparks-chip");
            Assert.IsNotNull(chip, "the chip is in the top bar");
            Assert.IsTrue(chip.ClassListContains("chip--sparks"));
            Assert.IsNotNull(chip.Q(className: "art--spark"), "Spark icon");
            Assert.IsNotNull(chip.Q<Label>("sparks-balance"), "number");
            Assert.AreEqual("#sparks.offline", card.Q<Label>("sparks-offline").text);
            Assert.IsNull(root.Q("sparks-reserved"));

            var home = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("OnClick(\"sparks-chip\", OpenMySparks)", home);
            StringAssert.Contains("App.Screens.Push(new MySparksScreen(profile.id))", home);
            StringAssert.Contains("_ = App.RefreshSparks();", home, "refresh when Home opens");
            StringAssert.Contains("SparksText.AddedKey", home, "celebration: \"+10 Sparks added\"");
            var uss = Source("UI/Resources/Screens/Home.uss");
            StringAssert.Contains("min-height: 44px;", uss, "a 44 dp tap area");
        }

        [Test]
        public void MySparks_Layout()
        {
            var root = Load("Screens/MySparks");
            foreach (var name in new[] { "balance", "lifetime-earned", "lifetime-spent", "pending", "pending-row", "offline-note",
                         "history-loading", "history-card", "history-list", "history-empty", "history-error", "retry-button", "load-more" })
                Assert.IsNotNull(root.Q(name), name);
            Assert.AreEqual(DisplayStyle.None, root.Q("pending-row").style.display.value, "pending hidden until > 0");
            Assert.AreEqual(DisplayStyle.None, root.Q("offline-note").style.display.value);
            Assert.AreEqual("#sparks.load_more", root.Q<Button>("load-more").text);
            Assert.IsTrue(root.Q<Button>("load-more").ClassListContains("btn"));
            Assert.IsTrue(root.Q("history-loading").ClassListContains("spark-loader"), "the Spark loader, never a spinner");
            Assert.AreEqual("#sparks.pending_note", root.Q("pending-row").Q<Label>(className: "my-sparks__stat-note").text);

            var screen = Source("Scripts/UI/Screens/MySparksScreen.cs");
            StringAssert.Contains("public override bool FestiveBackground => true;", screen, "festive style");
            StringAssert.DoesNotContain("AutoBackArrow => false", screen, "an inner screen: the back arrow is added");
            StringAssert.Contains("App.Sparks.History(profileId, history.NextPage)", screen);
            StringAssert.Contains("SparksText.IsCredit(t.amount) ? \"sparks-row__amount--plus\" : \"sparks-row__amount--minus\"", screen);
            StringAssert.Contains("SparksText.Date(t.createdAt)", screen, "date in local time");
            var uss = Source("UI/Resources/Screens/MySparks.uss");
            StringAssert.Contains("color: var(--color-success);", uss, "+ green");
            StringAssert.Contains("color: var(--color-error);", uss, "− red");
        }

        [Test]
        public void Refreshes_OnResume_AfterRewards_AndIsClearedAtLogOut()
        {
            var boot = Source("Scripts/Core/AppBootstrap.cs");
            StringAssert.Contains("_ = Context.RefreshSparks();", boot, "app resume");
            StringAssert.Contains("new SparksService(auth, new SparksCache(new SecureKeyValueStore(secure)))", boot, "cached in secure storage");
            var services = Source("Scripts/Core/AppServices.cs");
            StringAssert.Contains("Sparks?.TakeFrom(me?.profiles);", services);
            StringAssert.Contains("Sparks?.Clear();", services);
            StringAssert.Contains("_ = App.RefreshSparks();", Source("Scripts/UI/Screens/ReferralScreen.cs"), "after a referral reward");
            StringAssert.Contains("_ = app.RefreshSparks();", Source("Scripts/UI/Screens/NewProfile.cs"), "after the Explore import");
        }

        [Test]
        public void Referral_AndCongratulations_SayAddedOnceCredited()
        {
            Assert.AreEqual("referral.success_added", ReferralRules.SuccessKey("credited"));
            Assert.AreEqual("referral.success", ReferralRules.SuccessKey("reserved"), "no profile yet: still reserved");
            Assert.AreEqual("referral.success", ReferralRules.SuccessKey(null));
            Assert.AreEqual(100, Congratulations.SparksForOwnProfile(new SignupBonusView { sparks = 100, status = "credited" }),
                "the new own profile just got the 100 sign-up Sparks");
            Assert.AreEqual(100, Congratulations.SparksForOwnProfile(new SignupBonusView { sparks = 100, status = "pending" }));
            Assert.AreEqual(0, Congratulations.SparksForOwnProfile(null));
            Assert.AreEqual(0, Congratulations.SparksFor(new SignupBonusView { sparks = 100, status = "credited" }),
                "a parent (bonus already with a child): no +100");
        }

        [Test]
        public void ChildCards_ShowEachChildsOwnBalance()
        {
            var a = new ProfileView { id = 1, username = "a", sparksBalance = 10 };
            var b = new ProfileView { id = 1, username = "a", sparksBalance = 20 };
            Assert.AreNotEqual(ProfileListSignature.Of(new[] { a }), ProfileListSignature.Of(new[] { b }), "a new balance rebuilds the card");
            StringAssert.Contains("SetText(text, Plural.Key(SparksText.CountKey, sparks?.balance ?? 0), SparksText.Balance(sparks));", Source("Scripts/UI/Screens/ParentAreaScreen.cs"));
        }
    }
}
