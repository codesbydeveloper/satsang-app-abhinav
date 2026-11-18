using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>Startup flow (client change, Oct 2026): brand, Language → Welcome, Welcome choices, Explore mode.</summary>
    public class StartupFlowTests
    {
        static readonly DateTime Now = new DateTime(2026, 10, 28, 9, 30, 0, DateTimeKind.Utc);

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

        // ---- Start routes ----

        [Test]
        public void FirstLaunch_OpensLanguage_ThenWelcome()
        {
            Assert.AreEqual(StartScreen.Language, StartRoute.For(BootOutcome.LoggedOut, hasChosenLanguage: false, needsProfileSetup: false, needsMode: false));
            Assert.AreEqual(StartScreen.Welcome, StartRoute.For(BootOutcome.LoggedOut, hasChosenLanguage: true, needsProfileSetup: false, needsMode: false));
        }

        [Test]
        public void ExploreProfile_OpensExploreHome_AlsoOffline()
        {
            Assert.AreEqual(StartScreen.ExploreHome, StartRoute.For(BootOutcome.LoggedOut, true, false, false, hasExploreProfile: true));
            Assert.AreEqual(StartScreen.ExploreHome, StartRoute.For(BootOutcome.Offline, true, false, false, hasExploreProfile: true),
                "Explore lives on the device: no server needed");
            Assert.AreEqual(StartScreen.Offline, StartRoute.For(BootOutcome.Offline, true, false, false, hasExploreProfile: false));
        }

        [Test]
        public void AccountAndUpdate_WinOverExplore()
        {
            Assert.AreEqual(StartScreen.Home, StartRoute.For(BootOutcome.LoggedIn, true, false, false, hasExploreProfile: true));
            Assert.AreEqual(StartScreen.UpdateRequired, StartRoute.For(BootOutcome.UpdateRequired, true, false, false, hasExploreProfile: true));
        }

        // ---- Welcome ----

        [Test]
        public void Welcome_CardsLeadToExplore_SignUp_Login()
        {
            Assert.IsInstanceOf<ExploreSetupScreen>(WelcomeScreen.ScreenFor(WelcomeChoice.Explore), "setup first; the Explore info is its last step (18 Nov 2026)");
            Assert.IsInstanceOf<AboutYouScreen>(WelcomeScreen.ScreenFor(WelcomeChoice.SignUp), "Sign Up step 1, About You: account type first (Just me / Parent)");
            Assert.IsInstanceOf<LoginScreen>(WelcomeScreen.ScreenFor(WelcomeChoice.Login));
        }

        [Test]
        public void Welcome_HasToggle_Spark_AndThreeCardsInOrder_SignUpOrange()
        {
            var root = Load("Screens/Welcome");
            Assert.IsNotNull(root.Q<Button>("lang-en"));
            Assert.IsNotNull(root.Q<Button>("lang-gu"));
            Assert.IsNotNull(root.Q(className: "spark-hero"));
            var cards = root.Q("welcome-cards").Children().Select(c => c.name).ToArray();
            CollectionAssert.AreEqual(new[] { "explore-card", "signup-card", "login-card" }, cards);
            var signUp = root.Q<Button>("signup-card");
            Assert.IsTrue(signUp.ClassListContains("welcome-card--primary"));
            Assert.IsTrue(signUp.ClassListContains(BrandArt.OrangeFillClass), "orange gradient");
            foreach (var card in root.Query<Button>(className: "welcome-card").ToList())
            {
                Assert.IsNotNull(card.Q(className: "welcome-card__icon"), card.name);
                Assert.IsNotNull(card.Q(className: "welcome-card__chevron"), card.name);
            }
        }

        [Test]
        public void ExploreInfo_HasEveryBenefit_AndBothButtons()
        {
            var root = Load("Screens/ExploreInfo");
            Assert.AreEqual(5, root.Query(className: "explore-benefit").ToList().Count);
            Assert.IsNotNull(root.Q<Button>("signup-button"));
            Assert.IsNotNull(root.Q<Button>("continue-button"));
        }

        [Test]
        public void ExploreSetup_AsksOnlyNicknameAndAvatar()
        {
            var root = Load("Screens/ExploreSetup");
            var fields = root.Query<TextField>().ToList().Select(f => f.name).ToArray();
            CollectionAssert.AreEqual(new[] { "nickname" }, fields, "no email, birthday, real name or anything personal");
            Assert.IsNotNull(root.Q("avatar-grid"));
            Assert.AreEqual(16, ExploreSetupScreen.LocalAvatars().Count, "the 16 fixed avatars, without the server");
        }

        [Test]
        public void ExploreSettings_HasNoAccountItems()
        {
            var root = Load("Screens/ExploreSettings");
            foreach (var name in new[] { "language-row", "path-row", "privacy-row", "terms-row", "licenses-row", "create-account", "leave-explore" })
                Assert.IsNotNull(root.Q<Button>(name), name);
            foreach (var name in new[] { "password-row", "logout", "delete-account" })
                Assert.IsNull(root.Q<Button>(name), name);
            Assert.IsTrue(root.Q<Button>("leave-explore").ClassListContains("btn--danger-text"), "deletes local data: red");
        }

        // ---- Explore profile on the device ----

        [Test]
        public void ExploreProfile_IsSaved_AndSurvivesARestart()
        {
            var device = new MemoryStore();
            var explore = new ExploreStore(device);
            Assert.IsFalse(explore.Exists);
            explore.Create("  Radha_7 ", 12, Loc.Gujarati, Now);

            var restarted = new ExploreStore(device);   // new app start
            Assert.IsTrue(restarted.Exists);
            Assert.AreEqual("Radha_7", restarted.Current.nickname, "cleaned like a username");
            Assert.AreEqual(12, restarted.Current.avatarId);
            Assert.AreEqual(Loc.Gujarati, restarted.Current.language);
            Assert.AreEqual(UserSettings.Satsang, restarted.Current.mode, "default path: Satsang");
            Assert.AreEqual("2026-10-28T09:30:00Z", restarted.Current.createdAt);
        }

        [Test]
        public void ExploreProfile_HoldsNoPersonalData()
        {
            var device = new MemoryStore();
            new ExploreStore(device).Create("Radha_7", 3, Loc.English, Now);
            var stored = JObject.Parse(device.Get(ExploreStore.Key));
            CollectionAssert.AreEquivalent(new[] { "version", "nickname", "avatarId", "language", "mode", "createdAt", "sparks", "purchases", "scores", "progress" },
                stored.Properties().Select(p => p.Name));
        }

        [TestCase("ab")]
        [TestCase("two words")]
        [TestCase("no!symbols")]
        [TestCase("")]
        public void ExploreProfile_NicknameFollowsTheUsernameRules(string nickname)
        {
            Assert.Throws<ArgumentException>(() => new ExploreStore(new MemoryStore()).Create(nickname, 1, Loc.English, Now));
        }

        [Test]
        public void ExploreProfile_NeedsAnAvatar()
        {
            Assert.Throws<ArgumentException>(() => new ExploreStore(new MemoryStore()).Create("Radha_7", 0, Loc.English, Now));
        }

        [Test]
        public void LeaveExplore_DeletesEverything()
        {
            var device = new MemoryStore();
            var explore = new ExploreStore(device);
            explore.Create("Radha_7", 3, Loc.English, Now);
            int changes = 0;
            explore.Changed += () => changes++;
            explore.Clear();
            Assert.IsFalse(explore.Exists);
            Assert.IsNull(device.Get(ExploreStore.Key));
            Assert.IsFalse(new ExploreStore(device).Exists, "gone after a restart too");
            Assert.AreEqual(1, changes);
        }

        [Test]
        public void ExploreProfile_PathAndLanguageChangesAreSaved()
        {
            var device = new MemoryStore();
            var explore = new ExploreStore(device);
            explore.Create("Radha_7", 3, Loc.English, Now);
            explore.SetMode(UserSettings.Sanatan);
            explore.SetLanguage(Loc.Gujarati);
            explore.SetMode("other");   // ignored
            var restarted = new ExploreStore(device).Current;
            Assert.AreEqual(UserSettings.Sanatan, restarted.mode);
            Assert.AreEqual(Loc.Gujarati, restarted.language);
        }

        [Test]
        public void BrokenDeviceData_IsIgnored()
        {
            var device = new MemoryStore();
            device.Set(ExploreStore.Key, "{not json");
            Assert.IsFalse(new ExploreStore(device).Exists);
            device.Set(ExploreStore.Key, "{\"nickname\":\"x\",\"avatarId\":3}");
            Assert.IsFalse(new ExploreStore(device).Exists, "an invalid nickname is not an Explore profile");
        }

        [Test]
        public void Handover_GivesTheExploreDataForANewAccount_ThenDeletesIt()
        {
            var device = new MemoryStore();
            IExploreHandover explore = new ExploreStore(device);
            Assert.IsNull(explore.Prepare(), "nothing to hand over");
            ((ExploreStore)explore).Create("Radha_7", 5, Loc.Gujarati, Now);
            var handover = explore.Prepare();
            Assert.AreEqual("Radha_7", handover.SuggestedUsername);
            Assert.AreEqual(5, handover.AvatarId);
            Assert.AreEqual(Loc.Gujarati, handover.Language);
            Assert.AreEqual(UserSettings.Satsang, handover.Mode);
            explore.Complete();
            Assert.IsNull(device.Get(ExploreStore.Key));
        }

        [Test]
        public void LanguageChoice_IsReportedForTheExploreProfile()
        {
            Loc.Load(Loc.English, "{\"a\":\"A\"}");
            Loc.Load(Loc.Gujarati, "{\"a\":\"અ\"}");
            var settings = new UserSettings(new MemoryStore(), new LoggedOut());
            string saved = null;
            settings.LanguageSaved += l => saved = l;
            settings.SetLanguage(Loc.Gujarati);
            Assert.AreEqual(Loc.Gujarati, saved);
        }

        sealed class LoggedOut : Networking.IAccountApi
        {
            public Networking.AuthResponse Current => null;
            public System.Threading.Tasks.Task<Networking.ProfileView> UpdateProfile(long profileId, Networking.ProfilePatch patch) => throw new NotSupportedException();
            public System.Threading.Tasks.Task<Networking.AccountView> UpdateAccount(Networking.AccountPatch patch) => throw new NotSupportedException();
        }

        // ---- Brand ----

        [Test]
        public void NavyScreens_GetTheGradient_AndTheBackdropMatches()
        {
            Assert.AreEqual(AnimationConfig.NavyDeep, Brand.BackdropOf(ScreenLook.Navy));
            Assert.AreEqual(AnimationConfig.ContentBackground, Brand.BackdropOf(ScreenLook.Light));
            Assert.AreEqual(AnimationConfig.Background, Brand.BackdropOf(ScreenLook.Default));
            var navy = new VisualElement();
            navy.AddToClassList(Brand.NavyClass);
            var child = new VisualElement();
            navy.Add(child);
            Assert.IsTrue(Brand.IsNavy(child));
            Assert.IsFalse(Brand.IsNavy(new VisualElement()));
        }

        [Test]
        public void BrandGradients_RunFromNavyDeepThroughNavy_AndOrangeToLight()
        {
            var navy = BrandArt.NavyGradient;
            Assert.AreEqual(1, navy.width);
            var orange = BrandArt.OrangeGradient;
            Assert.AreEqual(1, orange.height);
            Assert.IsNotNull(BrandArt.OrangeGlow);
        }

        [Test]
        public void StartupScreens_UseTheNavyLook_FormsTheLightOne()
        {
            var scripts = Path.Combine(Application.dataPath, "_Project/Scripts/UI/Screens");
            foreach (var name in new[] { "Splash", "Language", "Welcome", "ExploreInfo", "ExploreSetup", "ExploreHome" })
                StringAssert.Contains("ScreenLook.Navy", File.ReadAllText(Path.Combine(scripts, name + "Screen.cs")), name);
            foreach (var name in new[] { "AboutYou", "Register", "Login", "ExploreSettings", "ContentLanguage" })
                StringAssert.Contains("ScreenLook.Light", File.ReadAllText(Path.Combine(scripts, name + "Screen.cs")), name);
        }

        [Test]
        public void NewTexts_ExistInEnglishAndGujarati_WithoutEmoji()
        {
            var dir = Path.Combine(Application.dataPath, "_Project/Localization");
            var en = JObject.Parse(File.ReadAllText(Path.Combine(dir, "en.json")));
            var gu = JObject.Parse(File.ReadAllText(Path.Combine(dir, "gu.json")));
            var keys = en.Properties().Select(p => p.Name).Where(k => k.StartsWith("explore.") || k.StartsWith("brand.") || k.StartsWith("welcome.")).ToList();
            // 40 since 18 Nov 2026: explore.start (Part 7) and explore.change_nickname (Part 8) were removed on purpose.
            Assert.GreaterOrEqual(keys.Count, 40);
            foreach (var removed in new[] { "explore.start", "explore.change_nickname" })
                Assert.IsTrue(en[removed] == null && gu[removed] == null, removed + ": removed from both languages");
            // Noto Sans has no emoji: they would show as empty boxes, so icons are drawn instead.
            var emoji = new Regex(@"[\uD83C-􏰀-\uDFFF☀-➿]");
            foreach (var key in keys)
            {
                Assert.IsNotNull(gu[key], "gu.json: " + key);
                Assert.IsFalse(emoji.IsMatch((string)en[key]) || emoji.IsMatch((string)gu[key]), key);
            }
        }
    }
}
