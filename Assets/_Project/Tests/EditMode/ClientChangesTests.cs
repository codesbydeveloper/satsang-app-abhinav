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
    /// Client changes of 30 Oct 2026 (chunks 1–10): disabled orange on navy, Explore path, Explore import, Sign Up
    /// from Explore (prefilled username, skipped steps), referral rules, "Step X of N" per flow, back arrows, Login /
    /// verification and Remember me, texts in en + gu, nothing personal in logs. Glow and layered logo: DesignMotionTests.
    /// </summary>
    public class ClientChangesTests
    {
        static readonly DateTime Now = new DateTime(2026, 10, 30, 12, 0, 0, DateTimeKind.Utc);

        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(Source($"Localization/{lang}.json")).Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        [SetUp]
        public void SetUp()
        {
            Loc.Load(Loc.English, "{}");
            Loc.Load(Loc.Gujarati, "{}");
        }

        [TearDown]
        public void TearDown() => Loc.Reset();

        static VisualElement Load(string path)
        {
            var tree = Resources.Load<VisualTreeAsset>(path);
            Assert.IsNotNull(tree, path);
            return tree.Instantiate();
        }

        static ExploreStore NewExplore(out MemoryStore device)
        {
            device = new MemoryStore();
            var store = new ExploreStore(device);
            store.Create("RadhaPlays", 3, Loc.English, Now, UserSettings.Sanatan);
            return store;
        }

        // ---- Chunk 1: disabled primary on navy ----

        [Test]
        public void DisabledPrimaryOnNavy_IsALightOrange_NeverBrown()
        {
            var theme = Source("UI/Styles/Theme.uss");
            var hex = Regex.Match(theme, @"--color-disabled-on-navy:\s*(#[0-9A-Fa-f]{6})").Groups[1].Value;
            Assert.IsTrue(ColorUtility.TryParseHtmlString(hex, out var c), "an opaque hex colour, not a translucent fill");
            Color.RGBToHSV(c, out float h, out float s, out float v);
            Assert.That(h * 360f, Is.InRange(15f, 40f), "orange hue");
            Assert.Greater(v, 0.8f, "bright: brown is a dark orange");
            Assert.That(s, Is.InRange(0.3f, 0.8f), "faded, not the full brand orange");
        }

        // ---- Chunk 2: Explore path ----

        [Test]
        public void ExploreSetup_HasThePathStep_WithBothPaths()
        {
            var root = Load("Screens/ExploreSetup");
            var path = root.Q("step-path");
            Assert.IsNotNull(path);
            Assert.IsNotNull(path.Q<Button>("choice-sanatan"));
            Assert.IsNotNull(path.Q<Button>("choice-satsang"));
            Assert.IsNotNull(root.Q<Label>("step-label-2"), "the path is step 2 (nickname + avatar in one step, 18 Nov 2026)");
            Assert.AreEqual(3, SignupProgress.Count(SignupFlow.ExploreSetup), "the Explore mode info is step 3 (18 Nov 2026)");
            CollectionAssert.AreEqual(new[] { SignupStep.Username, SignupStep.Path, SignupStep.ExploreInfo }, SignupProgress.Steps(SignupFlow.ExploreSetup));
        }

        [Test]
        public void ExploreProfile_SavesThePath_SatsangWhenMissing()
        {
            var device = new MemoryStore();
            new ExploreStore(device).Create("RadhaPlays", 3, Loc.English, Now, UserSettings.Sanatan);
            Assert.AreEqual(UserSettings.Sanatan, new ExploreStore(device).Current.mode, "survives a restart");

            var other = new ExploreStore(new MemoryStore());
            other.Create("RadhaPlays", 3, Loc.English, Now, "something-else");
            Assert.AreEqual(UserSettings.Satsang, other.Current.mode);
        }

        // ---- Chunks 3 + 4: Explore record and import ----

        sealed class FakeImportApi : IExploreImportApi
        {
            public readonly List<ExploreImportRequest> Sent = new List<ExploreImportRequest>();
            public ApiException Fail;

            public Task<ExploreImportResponse> ImportExplore(ExploreImportRequest request)
            {
                Sent.Add(request);
                if (Fail != null) return Task.FromException<ExploreImportResponse>(Fail);
                return Task.FromResult(new ExploreImportResponse { imported = request.Count });
            }
        }

        static IEnumerable<string> TxIds(IEnumerable<ExploreImportRequest> sent) =>
            sent.SelectMany(r => r.sparks.Select(e => e.txId).Concat(r.purchases.Select(e => e.txId))
                .Concat(r.scores.Select(e => e.txId)).Concat(r.progress.Select(e => e.txId)));

        [Test]
        public void ExploreRecord_EveryEntryHasItsOwnTransactionId()
        {
            var store = NewExplore(out _);
            var ids = new[]
            {
                store.AddSparks(10, "quiz_correct", Now), store.AddSparks(10, "quiz_correct", Now),
                store.AddPurchase("item_1", 50, Now), store.AddScore("quiz", "q1", 7, Now), store.AddProgress("learn", "l1", 100, Now),
            };
            Assert.AreEqual(ids.Length, ids.Distinct().Count());
            Assert.IsTrue(ids.All(id => Guid.TryParse(id, out _)), "UUIDs, as the server expects");
            Assert.AreEqual(ExploreProgress.CurrentVersion, store.Current.version);
        }

        [Test]
        public void ExploreImport_Retry_SendsTheSameTransactionIds_AndKeepsTheRecordUntilSuccess()
        {
            var store = NewExplore(out _);
            store.AddSparks(10, "quiz_correct", Now);
            store.AddScore("quiz", "q1", 7, Now);
            store.MarkImport(42, null);

            var api = new FakeImportApi { Fail = new ApiException(0, "NETWORK", "offline") };
            Assert.AreEqual(ExploreImportResult.Retry, ExploreImporter.Run(api, store).Result);
            Assert.IsTrue(store.Exists, "kept: tried again on the next launch");
            var first = TxIds(api.Sent).ToList();

            api.Sent.Clear();
            api.Fail = null;
            Assert.AreEqual(ExploreImportResult.Done, ExploreImporter.Run(api, store).Result);
            CollectionAssert.AreEqual(first, TxIds(api.Sent).ToList(), "same ids: the server counts a retry as duplicates");
            Assert.IsFalse(store.Exists, "deleted only after success");
        }

        [Test]
        public void ExploreImport_ServerRefusal_KeepsThePlainExploreProfile()
        {
            var store = NewExplore(out _);
            store.MarkImport(42, null);
            var api = new FakeImportApi { Fail = new ApiException(409, "EXPLORE_ALREADY_IMPORTED", "x") };
            Assert.AreEqual(ExploreImportResult.Refused, ExploreImporter.Run(api, store).Result);
            Assert.IsTrue(store.Exists);
            Assert.IsNull(store.Current.importAccountId, "no import target any more: not retried");
            Assert.AreEqual(ExploreImportResult.Retry, ExploreImporter.Classify(new ApiException(503, "X", "x")));
            Assert.AreEqual(ExploreImportResult.Retry, ExploreImporter.Classify(new ApiException(403, "PARENT_MODE_REQUIRED", "x")));
        }

        [Test]
        public void ExploreImport_Batches_KeepEveryEntryOnce_AvatarAndPathOnlyInTheFirst()
        {
            var store = NewExplore(out _);
            for (int i = 0; i < ExploreImporter.MaxPerRequest + 5; i++) store.AddSparks(1, "quiz_correct", Now);
            var batches = ExploreImporter.Batches(store.Current, 7);
            Assert.AreEqual(2, batches.Count);
            Assert.IsTrue(batches.All(b => b.Count <= ExploreImporter.MaxPerRequest && b.profileId == 7));
            Assert.AreEqual(3, batches[0].avatarId);
            Assert.AreEqual(UserSettings.Sanatan, batches[0].mode);
            Assert.IsNull(batches[1].avatarId);
            Assert.IsNull(batches[1].mode);
            var ids = TxIds(batches).ToList();
            Assert.AreEqual(ExploreImporter.MaxPerRequest + 5, ids.Distinct().Count());
            Assert.AreEqual(1, ExploreImporter.Batches(NewExplore(out _).Current, null).Count, "always one request (avatar + path)");
        }

        // ---- Chunk 5: Sign Up from Explore ----

        [Test]
        public void SignUpFromExplore_PrefillsTheNickname_AsTheUsername()
        {
            var store = NewExplore(out _);
            var handover = ExploreHandoverFlow.AfterSignIn(store, 42, independentAccount: true, needsProfileSetup: true, parentWithoutChildren: false);
            Assert.IsNotNull(handover);
            Assert.AreEqual("RadhaPlays", ExploreHandoverFlow.SuggestedUsername(handover));
            Assert.IsTrue(store.Exists, "kept until the import succeeded");
            Assert.IsNull(ExploreHandoverFlow.SuggestedUsername(new ExploreHandover { SuggestedUsername = "a" }), "invalid: empty field");
            StringAssert.Contains("ExploreHandoverFlow.SuggestedUsername", Source("Scripts/UI/Screens/ProfileSetupScreen.cs"));
        }

        [Test]
        public void PrefilledUsername_IsCheckedAtOnce_ContinueAsSoonAsAvailable()
        {
            var debounce = new TaskCompletionSource<bool>();   // the typing debounce never ends in this test
            var answer = new TaskCompletionSource<UsernameCheck>();
            int delays = 0;
            var checks = new List<string>();
            var checker = new UsernameChecker(name => { checks.Add(name); return answer.Task; }, _ => { delays++; return debounce.Task; });
            var states = new List<UsernameState>();
            checker.Changed += () => states.Add(checker.State);

            var typing = checker.Update("RadhaPlays");   // the field's own change callback (prefill sets the text)
            Assert.AreEqual(UsernameState.Waiting, checker.State);
            var now = checker.CheckNow("RadhaPlays");
            Assert.AreEqual(UsernameState.Checking, checker.State, "Checking… at once, no debounce");
            Assert.AreEqual("username.checking", checker.MessageKey);
            Assert.AreEqual(1, delays, "only the typing path waited");
            CollectionAssert.AreEqual(new[] { "RadhaPlays" }, checks);
            Assert.IsFalse(checker.CanContinue, "not before the answer");

            answer.SetResult(new UsernameCheck { available = true });
            now.GetAwaiter().GetResult();
            Assert.AreEqual(UsernameState.Available, checker.State);
            Assert.IsTrue(checker.CanContinue, "Continue as soon as it is available");

            debounce.SetResult(true);
            typing.GetAwaiter().GetResult();
            Assert.AreEqual(UsernameState.Available, checker.State, "the replaced typing check changes nothing");
            Assert.AreEqual(1, checks.Count, "one request");

            Assert.IsTrue(checker.CheckNow("RadhaPlays").IsCompleted, "the same name again: no new request");
            Assert.AreEqual(1, checks.Count);
        }

        [Test]
        public void PrefilledUsername_BothScreensUseIt_WithASmallSpinner()
        {
            // 3 Nov 2026: Just me types the username on step 2 (Create Your Account). Add child still has its own.
            // Profile setup asks again only when step 2 never stored one (a restart). Each suggestion goes through
            // Prefill, which checks at once ("Checking…" + the small spinner), not the typing path.
            var register = Source("Scripts/UI/Screens/RegisterScreen.cs");
            StringAssert.Contains("username.Prefill(ExploreHandoverFlow.SuggestedUsername(App.Explore?.Current?.nickname));", register, "Create Your Account");
            StringAssert.DoesNotContain("TextEditing.SetText(username.Field", register, "RegisterScreen: not the typing path");

            var child = Source("Scripts/UI/Screens/AddChildScreen.cs");
            StringAssert.Contains("username.Prefill(suggested);", child, "Add child");
            StringAssert.DoesNotContain("TextEditing.SetText(username.Field", child, "AddChildScreen: not the typing path");

            var setup = Source("Scripts/UI/Screens/ProfileSetupScreen.cs");
            StringAssert.Contains("username.Prefill(ExploreHandoverFlow.SuggestedUsername(Handover));", setup, "restart: still Prefill");
            StringAssert.Contains("TextEditing.SetText(username.Field, refused, refused.Length)", setup, "only to put a refused name back");
            var field = Source("Scripts/UI/Profile/UsernameField.cs");
            StringAssert.Contains("Run(Checker.CheckNow(name));", field);
            StringAssert.Contains("AnimationConfig.StatusSpinTurn", field);
            StringAssert.Contains("AnimationConfig.ReduceMotion) return;", field, "a still arc with reduce motion");
            StringAssert.Contains("case UsernameState.Checking:", field);
        }

        [Test]
        public void SignUpFromExplore_SkipsAvatarAndPath()
        {
            // 3 Nov 2026: the same 4 steps; inside them the Explore path and avatar are used, not asked again.
            Assert.AreEqual(5, SignupProgress.Count(SignupFlow.JustMeFromExplore));   // + Loyadham Online Classes (21 Nov 2026)
            var setup = Source("Scripts/UI/Screens/ProfileSetupScreen.cs");
            StringAssert.Contains("Show(Q<VisualElement>(\"path-section\"), !parent && !FromExplore);", setup);
            StringAssert.Contains("Show(Q<VisualElement>(\"avatar-section\"), !parent && !FromExplore);", setup);
            StringAssert.Contains("Answers.SetMode(ExploreSetupPath(Handover));", setup);
            StringAssert.Contains("ExploreHandoverFlow.SuggestedUsername(App.Explore?.Current?.nickname)", Source("Scripts/UI/Screens/RegisterScreen.cs"),
                "the nickname is pre-filled on step 2");
            Assert.AreEqual(UserSettings.Sanatan, ProfileSetupScreen.ExploreSetupPath(new ExploreHandover { Mode = UserSettings.Sanatan }));
            Assert.AreEqual(UserSettings.Satsang, ProfileSetupScreen.ExploreSetupPath(null));
        }

        [Test]
        public void ParentSignUp_IsOfferedTheExploreProgress_OnlyOnce()
        {
            var store = NewExplore(out _);
            Assert.IsTrue(ExploreHandoverFlow.OfferToParent(store.Current, 42, children: 0));
            Assert.IsFalse(ExploreHandoverFlow.OfferToParent(store.Current, 42, children: 1));
            store.DeclineFor(42);
            Assert.IsFalse(ExploreHandoverFlow.OfferToParent(store.Current, 42, children: 0), "No: not asked again");
            Assert.IsTrue(store.Exists, "No keeps it on the device");
        }

        // ---- Chunks 6 + 7: referral rules (the server decides; tests in the backend's referrals.test.js) ----

        [TestCase("ABC234", true)]
        [TestCase("abc-234", true)]
        [TestCase(" abc 234 ", true)]
        [TestCase("ABC230", false)]   // 0
        [TestCase("ABCO23", false)]   // O
        [TestCase("ABC231", false)]   // 1
        [TestCase("ABCI23", false)]   // I
        [TestCase("ABC23", false)]
        [TestCase("ABC2345", false)]
        [TestCase(null, false)]
        public void ReferralCode_Format(string typed, bool ok) => Assert.AreEqual(ok, ReferralRules.IsWellFormed(typed));

        [Test]
        public void Referral_OnlyWhileTheServerAllows_48hWindowAndOneCode()
        {
            var open = new ReferralView { canApply = true, windowHours = 48 };
            var closed = new ReferralView { canApply = false, windowHours = 48, applied = new ReferralUsed { sparks = 25 } };
            Assert.IsTrue(ReferralRules.ShowsEnterRow(open), "Sign Up step 4 and Settings");
            Assert.IsFalse(ReferralRules.ShowsEnterRow(closed), "after 48 h or once a code was used");
            Assert.IsFalse(ReferralRules.ShowsEnterRow(null), "offline: no row");
            Assert.IsTrue(ReferralRules.ClosesTheOffer(new ApiException(409, "ALREADY_APPLIED", "x")));
            Assert.IsTrue(ReferralRules.ClosesTheOffer(new ApiException(400, "WINDOW_EXPIRED", "x")));
            Assert.IsFalse(ReferralRules.ClosesTheOffer(new ApiException(400, "INVALID_CODE", "x")), "a typo can be fixed");
            Assert.IsFalse(ReferralRules.ClosesTheOffer(new ApiException(400, "SELF_REFERRAL", "x")));
        }

        [Test]
        public void Referral_EveryErrorHasAFriendlyText_InEnglishAndGujarati()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            var expected = new Dictionary<string, string>
            {
                ["INVALID_CODE"] = "referral.error.invalid",
                ["SELF_REFERRAL"] = "referral.error.self",
                ["ALREADY_APPLIED"] = "referral.error.already",
                ["WINDOW_EXPIRED"] = "referral.error.expired",
                ["REFERRER_LIMIT"] = "referral.error.limit",
            };
            foreach (var pair in expected)
            {
                var key = ReferralRules.ErrorKey(new ApiException(400, pair.Key, "server text"));
                Assert.AreEqual(pair.Value, key, pair.Key);
                Assert.IsTrue(en.ContainsKey(key) && gu.ContainsKey(key), key + " in en + gu");
            }
            var offline = ReferralRules.ErrorKey(new ApiException(0, "NETWORK", "x"));
            Assert.IsTrue(en.ContainsKey(offline) && gu.ContainsKey(offline), offline);
        }

        [Test]
        public void Referral_ShareIsBehindTheGate_ForChildrenAndParents()
        {
            Assert.IsTrue(ReferralRules.ShareNeedsGate(isParentAccount: true, childProfileActive: false));
            Assert.IsTrue(ReferralRules.ShareNeedsGate(isParentAccount: false, childProfileActive: true));
            Assert.IsFalse(ReferralRules.ShareNeedsGate(isParentAccount: false, childProfileActive: false));
        }

        // ---- Chunk 9: "Step X of N" and back arrows ----

        [TestCase(SignupFlow.JustMe, 5)]              // + Loyadham Online Classes (21 Nov 2026)
        [TestCase(SignupFlow.JustMeFromExplore, 5)]
        [TestCase(SignupFlow.Parent, 4)]
        [TestCase(SignupFlow.ExploreSetup, 3)]
        [TestCase(SignupFlow.AddChild, 4)]
        public void StepCount_PerFlow(SignupFlow flow, int count)
        {
            Assert.AreEqual(count, SignupProgress.Count(flow));
            Assert.AreEqual(count, SignupProgress.Steps(flow).Distinct().Count(), "each step once");
        }

        [Test]
        public void StepNumbers_FollowTheFlow()
        {
            Assert.AreEqual(1, SignupProgress.Number(SignupFlow.JustMe, SignupStep.AboutYou));
            Assert.AreEqual(2, SignupProgress.Number(SignupFlow.JustMe, SignupStep.Account), "email code: still step 2");
            Assert.AreEqual(3, SignupProgress.Number(SignupFlow.Parent, SignupStep.Preferences));
            Assert.AreEqual(5, SignupProgress.Number(SignupFlow.JustMeFromExplore, SignupStep.Finish));
            Assert.AreEqual(4, SignupProgress.Number(SignupFlow.Parent, SignupStep.Finish), "a parent: no Online Classes step");
            Assert.AreEqual(0, SignupProgress.Number(SignupFlow.JustMe, SignupStep.Birthday), "the birthday is part of step 1");
            Assert.AreEqual(2, SignupProgress.Number(SignupFlow.AddChild, SignupStep.Preferences), "Add child: About, Preferences, Online Classes, Finish");
            Assert.AreEqual(SignupFlow.Parent, SignupProgress.ForAccount("parent", exploreOnDevice: true));
            Assert.AreEqual(SignupFlow.JustMeFromExplore, SignupProgress.ForAccount("adult", exploreOnDevice: true));
            Assert.AreEqual(SignupFlow.JustMe, SignupProgress.ForAccount(null, exploreOnDevice: false));
            foreach (var step in ProfileSetupFlow.Order)
                Assert.Greater(SignupProgress.Number(SignupFlow.JustMe, ProfileSetupFlow.ToSignupStep(step)), 0, step.ToString());
        }

        [Test]
        public void StepDots_DoneCurrentAndLater()
        {
            var row = StepIndicator.Dots(3, 5);
            Assert.AreEqual(5, row.childCount);
            Assert.AreEqual(2, row.Children().Count(d => d.ClassListContains(StepIndicator.DoneClass)));
            Assert.IsTrue(row[2].ClassListContains(StepIndicator.CurrentClass));
            Assert.AreEqual(1, row.Children().Count(d => d.ClassListContains(StepIndicator.CurrentClass)));
            Assert.AreEqual(PickingMode.Ignore, row.pickingMode, "never takes a tap");

            var parent = new VisualElement();
            var label = new Label();
            parent.Add(new Label("title"));
            parent.Insert(0, label);
            StepIndicator.Attach(label, 1, 3);
            StepIndicator.Attach(label, 2, 3);
            var block = StepIndicator.BlockOf(label);
            Assert.IsNotNull(block);
            Assert.AreSame(block, parent[0], "the block takes the label's place");
            Assert.AreEqual(2, parent.childCount);
            Assert.AreEqual(2, block.childCount, "dots + label, replaced, never doubled");
            Assert.IsTrue(block[0].ClassListContains(StepIndicator.DotsClass));
            Assert.IsTrue(label.ClassListContains(StepIndicator.LabelClass));
            StepIndicator.Remove(label);
            Assert.AreEqual(DisplayStyle.None, block.style.display.value);
        }

        [Test]
        public void StepProgress_SameSpotOnEveryScreen_FirstInTheNavyHeader()
        {
            // One-step screens: first in the header card (under the back arrow row), never below the card.
            var content = new VisualElement();
            var header = new VisualElement();
            header.AddToClassList("brand-header");
            header.Add(new VisualElement());   // e.g. the Birthday hero
            content.Add(header);
            content.Add(new VisualElement());  // the form card
            var label = new Label();
            StepIndicator.Place(content, label);
            Assert.AreSame(header, label.parent);
            Assert.AreEqual(0, header.IndexOf(label));

            var navy = new VisualElement();   // a navy screen without a header card (Explore setup)
            navy.Add(new VisualElement());
            var other = new Label();
            StepIndicator.Place(navy, other);
            Assert.AreEqual(0, navy.IndexOf(other));

            // Multi-step screens: each step's label is the first element of its header card.
            foreach (var (screen, first, count) in new[] { ("ProfileSetup", 3, 4), ("AddChild", 1, 3) })
            {
                var root = Load("Screens/" + screen);
                for (int i = first; i <= count; i++)
                {
                    var step = root.Q<Label>("step-label-" + i);
                    Assert.IsNotNull(step, $"{screen} step-label-{i}");
                    Assert.IsTrue(step.parent.ClassListContains("brand-header"), $"{screen} {i}: inside the navy header");
                    Assert.AreEqual(0, step.parent.IndexOf(step), $"{screen} {i}: first in the header");
                }
            }
            foreach (var name in new[] { "AboutYou", "Register", "VerifyEmail" })
                StringAssert.Contains("AddProgress(", Source($"Scripts/UI/Screens/{name}Screen.cs"), name);
            StringAssert.Contains("StepIndicator.Place(content, label)", Source("Scripts/UI/AppScreen.cs"));
        }

        [Test]
        public void StepProgress_IsReadableOnNavy()
        {
            var theme = Source("UI/Styles/Theme.uss");
            string Rule(string selector) => Regex.Match(theme, Regex.Escape(selector) + @"\s*\{([^}]*)\}").Groups[1].Value;
            StringAssert.Contains("color: var(--color-on-navy);", Rule(".brand-header .step-progress > .step-progress__label"), "white label");
            StringAssert.Contains("-unity-font-style: bold", Rule(".step-progress > .step-progress__label"));
            StringAssert.Contains("var(--color-step-upcoming-on-navy)", Rule(".brand-header .step-dots__dot"));
            StringAssert.DoesNotContain("navy-border", Rule(".brand-header .step-dots__dot"), "later dots are never faint");
            StringAssert.Contains("var(--step-progress-top)", Rule(".brand-header > .step-progress"), "below the back arrow row");
            var alpha = Regex.Match(theme, @"--color-step-upcoming-on-navy:\s*rgba\([^,]+,[^,]+,[^,]+,\s*([0-9.]+)\)").Groups[1].Value;
            Assert.GreaterOrEqual(float.Parse(alpha, System.Globalization.CultureInfo.InvariantCulture), 0.5f);
            var top = int.Parse(Regex.Match(theme, @"--step-progress-top:\s*(\d+)px").Groups[1].Value);
            var pad = int.Parse(Regex.Match(theme, @"--space-l:\s*(\d+)px").Groups[1].Value);
            Assert.GreaterOrEqual(pad + top, 4 + 44, "the dots start below the 44 dp arrow");
        }

        static readonly string[] ScreensWithBackArrow =
        {
            "AboutYouScreen", "RegisterScreen", "VerifyEmailScreen", "ReferralScreen", "ContentLanguageScreen",
            "ProfileSetupScreen", "ExploreSetupScreen", "AddChildScreen", "ForgotPasswordScreen",
        };

        static readonly string[] RootScreens = { "WelcomeScreen", "HomeScreen", "ExploreHomeScreen", "ParentHomeScreen", "SplashScreen" };

        [Test]
        public void BackArrow_OnEverySignUpAndSetupStep_NotOnRootScreens()
        {
            foreach (var name in ScreensWithBackArrow)
                StringAssert.Contains("public override bool ShowsBackArrow => true;", Source($"Scripts/UI/Screens/{name}.cs"), name);
            StringAssert.DoesNotContain("ShowsBackArrow", Source("Scripts/UI/Screens/ModeScreen.cs"), "Mode is no longer a setup step (3 Nov 2026)");
            foreach (var name in RootScreens)
            {
                var file = Path.Combine(Project, $"Scripts/UI/Screens/{name}.cs");
                if (File.Exists(file)) StringAssert.DoesNotContain("ShowsBackArrow", File.ReadAllText(file), name);
            }
            var screen = Source("Scripts/UI/AppScreen.cs");
            StringAssert.Contains("public virtual bool ShowsBackArrow => false;", screen);
            StringAssert.Contains("App.Screens.Back();", screen, "the arrow = Android Back (the screen's OnBack first)");
        }

        [Test]
        public void BackArrow_SitsInEveryNavyHeader_OrAtTheTopLeft()
        {
            var withHeaders = new VisualElement();
            for (int i = 0; i < 2; i++)
            {
                var header = new VisualElement();
                header.AddToClassList("brand-header");
                withHeaders.Add(header);
            }
            BackArrow.AttachTo(withHeaders, () => { });
            foreach (var header in withHeaders.Children())
            {
                var arrow = header.Q<Button>(className: BackArrow.ArrowClass);
                Assert.IsNotNull(arrow, "one per step header");
                Assert.IsTrue(arrow.ClassListContains(BackArrow.LightClass), "light on navy");
                Assert.IsFalse(arrow.focusable, "never steals the keyboard focus");
                Assert.IsTrue(header.ClassListContains(BackArrow.HeaderClass), "the header keeps a row free for the arrow");
            }

            var plain = new VisualElement();
            BackArrow.AttachTo(plain, () => { });
            Assert.IsTrue(plain.ClassListContains(BackArrow.ScreenClass), "the content moves below the arrow");
            Assert.IsNotNull(plain.Q<Button>(className: BackArrow.ArrowClass));

            var theme = Source("UI/Styles/Theme.uss");
            var rule = Regex.Match(theme, @"\.unity-button\.back-arrow,[^{]*\{([^}]*)\}").Groups[1].Value;
            StringAssert.Contains("width: 44px", rule, "44 dp tap area");
            StringAssert.Contains("height: 44px", rule);
        }

        [Test]
        public void VerifyEmail_BackAndArrow_AskBeforeLeaving()
        {
            var verify = Source("Scripts/UI/Screens/VerifyEmailScreen.cs");
            StringAssert.Contains("AskToLeave();", verify);
            StringAssert.Contains("verify.leave_title", verify);
        }

        // ---- Chunk 10: Login / email codes / Remember me ----

        [Test]
        public void NormalLogin_NeverAsksForACode()
        {
            var login = Source("Scripts/UI/Screens/LoginScreen.cs");
            Assert.AreEqual(1, Regex.Matches(login, @"new VerifyEmailScreen\(").Count, "only for EMAIL_NOT_VERIFIED");
            StringAssert.Contains("if (e.Code == \"EMAIL_NOT_VERIFIED\" && AuthValidation.LooksLikeEmail(address))", login);
            StringAssert.Contains("App.ShowSignedInStart();", login, "success goes straight in");
            var screens = Directory.GetFiles(Path.Combine(Project, "Scripts/UI/Screens"), "*.cs")
                .Where(f => File.ReadAllText(f).Contains("new VerifyEmailScreen("))
                .Select(Path.GetFileNameWithoutExtension).OrderBy(n => n).ToArray();
            CollectionAssert.AreEqual(new[] { "LoginScreen", "RegisterScreen" }, screens, "codes: first verification (and reset, its own screen)");
        }

        [Test]
        public void RememberMe_Off_AlsoAfterALoginThatNeededVerification()
        {
            Assert.IsTrue(new VerifyEmailScreen("a@b.co").Remember, "sign-up verification remembers");
            Assert.IsFalse(new VerifyEmailScreen("a@b.co", remember: false).Remember);
            StringAssert.Contains("new VerifyEmailScreen(address, remember: keep)", Source("Scripts/UI/Screens/LoginScreen.cs"));
            StringAssert.Contains("App.Auth.VerifyEmail(email, value, remember)", Source("Scripts/UI/Screens/VerifyEmailScreen.cs"));
            StringAssert.DoesNotContain("remember: true));", Source("Scripts/Networking/AuthService.cs"), "VerifyEmail takes the choice");
        }

        [Test]
        public void RememberMe_OnResumes_OffOpensWelcome()
        {
            var secure = new MemorySecureStore();
            new SecureTokenStore(secure) { Persist = true, RefreshToken = "r1" };
            Assert.AreEqual("r1", new SecureTokenStore(secure).RefreshToken, "on: the next start resumes");
            Assert.AreEqual(StartScreen.Home, StartRoute.For(BootOutcome.LoggedIn, true, false, false));
            Assert.AreEqual(StartScreen.ParentHome, StartRoute.For(BootOutcome.LoggedIn, true, false, false, isParentArea: true),
                "a parent: Who is playing?");

            var off = new MemorySecureStore();
            new SecureTokenStore(off) { Persist = false, RefreshToken = "r1" };
            Assert.IsNull(new SecureTokenStore(off).RefreshToken, "off: nothing to resume");
            Assert.AreEqual(StartScreen.Welcome, StartRoute.For(BootOutcome.LoggedOut, true, false, false));
        }

        // ---- Avatars (31 Oct 2026): the 16 PNGs by id, nothing drawn behind them ----

        [Test]
        public void Avatars_AllSixteen_LoadByIdAsFramedArt()
        {
            for (int id = 1; id <= AvatarImage.Count; id++)
            {
                var file = Path.Combine(Project, $"UI/Resources/Art/avatars/{id}.png");
                Assert.IsTrue(File.Exists(file), id + ".png");
                StringAssert.Contains("textureShape: 1", File.ReadAllText(file + ".meta"), id + ": 2D, never a Cubemap");
                var texture = Resources.Load<Texture2D>(AvatarImage.ResourcePath(id));
                Assert.IsNotNull(texture, $"{id}: loads from Art/avatars (run `git lfs pull` if this fails)");
                Assert.AreEqual(texture.width, texture.height, id + ": square");

                var image = new AvatarImage();
                image.Set(id);
                Assert.IsFalse(image.ClassListContains(AvatarImage.PlaceholderClass), id + ": the artwork, not the placeholder");
                Assert.AreSame(texture, image.style.backgroundImage.value.texture);
                Assert.AreEqual(DisplayStyle.None, image.Q<Label>(className: "avatar__number").style.display.value, id + ": no number");
            }
        }

        [Test]
        public void Avatars_NoExtraCircleBehindThem()
        {
            var theme = Source("UI/Styles/Theme.uss");
            var avatar = Regex.Match(theme, @"\n\.avatar \{([^}]*)\}").Groups[1].Value;
            StringAssert.DoesNotContain("border-radius", avatar, "the art is not clipped to a second circle");
            StringAssert.DoesNotContain("background-color", avatar);
            var tile = Regex.Match(theme, @"\.unity-button\.avatar-tile,[^{]*\{([^}]*)\}").Groups[1].Value;
            StringAssert.Contains("background-color: var(--color-transparent)", tile, "no box behind the art");

            Loc.Load(Loc.English, Source("Localization/en.json"));   // the name pills read "avatar.<id>" (SetUp loads "{}")
            Loc.Load(Loc.Gujarati, Source("Localization/gu.json"));
            var grid = new VisualElement();
            var picker = new AvatarPicker(grid);
            picker.SetAvatars(Enumerable.Range(1, AvatarImage.Count).Select(id => new SatsangSpark.Networking.AvatarView { id = id }).ToList());
            foreach (var t in grid.Query(className: AvatarPicker.TileClass).ToList())
            {
                var layers = t.Q(className: AvatarPicker.RingClass).Children().Where(c => c.ClassListContains(ShadowLayer.ClassName)).ToList();
                Assert.AreEqual(1, layers.Count, "the selection glow on the round picture (3 Nov 2026: ring + name pill)");
                Assert.IsTrue(layers.All(l => l.ClassListContains(ShadowLayer.GlowClassName)), "only the selection glow, no shadow");
            }
        }

        // ---- Texts and logs ----

        [Test]
        public void NewTexts_ExistInEnglishAndGujarati()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            foreach (var key in new[] { "common.back", "profile_setup.step", "verify.leave_title", "verify.leave_message" })
                Assert.IsTrue(en.ContainsKey(key) && gu.ContainsKey(key), key);
            var referral = en.Keys.Where(k => k.StartsWith("referral.")).ToList();
            Assert.IsNotEmpty(referral);
            foreach (var key in referral)
                Assert.IsTrue(gu.ContainsKey(key) && !string.IsNullOrWhiteSpace(gu[key]), key + " in gu");
            Assert.That(en["profile_setup.step"], Does.Contain("{0}").And.Contain("{1}"));
        }

        [Test]
        public void Logs_NeverContainCodesNicknamesOrPersonalData()
        {
            var files = new[]
            {
                "Scripts/Core/Referrals.cs", "Scripts/Core/ExploreImport.cs", "Scripts/Core/ExploreStore.cs", "Scripts/Core/SignupProgress.cs",
                "Scripts/UI/Screens/ReferralScreen.cs", "Scripts/UI/Screens/ExploreSetupScreen.cs", "Scripts/UI/Screens/LoginScreen.cs",
                "Scripts/UI/Screens/VerifyEmailScreen.cs", "Scripts/UI/Screens/ProfileSetupScreen.cs", "Scripts/UI/StepIndicator.cs",
            };
            var log = new Regex(@"(Debug\.Log\w*|BootLog\.\w+)\(([^;]*)\);");
            var personal = new Regex(@"code|nickname|email|address|password|username|txId|deviceId|InstallId|dob|firstName|lastName", RegexOptions.IgnoreCase);
            foreach (var file in files)
                foreach (Match m in log.Matches(Source(file)))
                {
                    var args = Regex.Replace(m.Groups[2].Value, @"\be\.(Code|Status)\b", "");   // an API error code is not personal
                    Assert.IsFalse(personal.IsMatch(args), $"{file}: {m.Value}");
                }

            var appServices = Source("Scripts/Core/AppServices.cs");
            foreach (Match m in log.Matches(appServices))
                Assert.IsFalse(Regex.IsMatch(m.Groups[2].Value, @"\b(code|nickname|txId|deviceId)\b"), "AppServices: " + m.Value);
        }
    }
}
