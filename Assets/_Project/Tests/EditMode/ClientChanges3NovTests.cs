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
using UnityEngine;
using UnityEngine.UIElements;
using Motion = SatsangSpark.UI.Motion;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Client changes of 3 Nov 2026: named avatars (a), the avatar grid (b), App vs Content language (c), the mascot
    /// Congratulations (d), Sign Up in 4 steps (e); texts in en + gu and nothing personal in logs (f).
    /// </summary>
    public class ClientChanges3NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(Source($"Localization/{lang}.json")).Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        // ---- (a) Avatars: 1–10 named animals, 11–16 people, names in en + gu ----

        [Test]
        public void Avatars_NamedById_AnimalsThenPeople()
        {
            Assert.AreEqual(16, AvatarImage.Keys.Length);
            Assert.AreEqual("shadow", AvatarImage.Keys[0]);
            Assert.AreEqual("coco", AvatarImage.Keys[9]);
            Assert.AreEqual("young_boy", AvatarImage.Keys[10]);
            Assert.AreEqual("lady", AvatarImage.Keys[15]);
            for (int id = 1; id <= 16; id++) Assert.AreEqual(id <= 10 ? "animal" : "human", AvatarImage.KindOf(id), id.ToString());
        }

        [Test]
        public void Avatars_EveryName_InEnglishAndGujarati()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            var expected = new[] { "Shadow", "Frosty", "Waddles", "Turbo", "Blaze", "Zippy", "Bamboo", "Ace", "Mango", "Coco",
                "Young Boy", "Young Man", "Gentleman", "Young Girl", "Young Woman", "Lady" };
            for (int id = 1; id <= 16; id++)
            {
                var key = AvatarImage.NameKey(id);
                Assert.AreEqual(expected[id - 1], en[key], key);
                Assert.IsTrue(gu.TryGetValue(key, out var g) && g.Any(c => c >= '઀' && c <= '૿'), key + ": Gujarati script");
            }
        }

        // ---- (b) Avatar grid: cream card, round picture + navy name pill, orange glow + check, Continue → ----

        static AvatarPicker Grid(out VisualElement grid)
        {
            // The name pills read "avatar.<id>": the real strings, as AppBootstrap loads them before any screen.
            Loc.Load(Loc.English, Source("Localization/en.json"));
            Loc.Load(Loc.Gujarati, Source("Localization/gu.json"));
            grid = new VisualElement();
            var picker = new AvatarPicker(grid);
            picker.SetAvatars(Enumerable.Range(1, 16).Select(id => new AvatarView { id = id, kind = AvatarImage.KindOf(id) }).ToList());
            return picker;
        }

        [Test]
        public void AvatarGrid_EveryTile_PictureThenNamePill()
        {
            Loc.Load(Loc.English, Source("Localization/en.json"));
            Loc.SetLanguage(Loc.English);
            var picker = Grid(out var grid);
            var tiles = grid.Query<Button>(className: AvatarPicker.TileClass).ToList();
            Assert.AreEqual(16, tiles.Count);
            for (int i = 0; i < 16; i++)
            {
                var children = tiles[i].Children().ToList();
                Assert.IsTrue(children[0].ClassListContains(AvatarPicker.RingClass), "the round picture first");
                Assert.IsNotNull(children[0].Q<AvatarImage>());
                Assert.IsNotNull(children[0].Q(className: "avatar-tile__check"));
                var name = (Label)children[1];
                Assert.IsTrue(name.ClassListContains(AvatarPicker.NameClass), "then the name pill");
                Assert.AreEqual(Loc.Get(AvatarImage.NameKey(i + 1)), name.text);
            }
            Assert.AreEqual("Shadow", picker.NameShown(1));
            Assert.AreEqual("Lady", picker.NameShown(16));
            Assert.AreEqual(4, AvatarPicker.Columns(340), "4 per row on phones");
        }

        [Test]
        public void AvatarGrid_Selection_OrangeRingGlowAndCheck_InUss()
        {
            var theme = Source("UI/Styles/Theme.uss");
            StringAssert.Contains("--color-cream: #FFF6E5", theme);
            StringAssert.Contains("background-color: var(--color-cream)", Rule(theme, ".card.avatar-card"));
            var pill = Rule(theme, ".avatar-tile__name");
            StringAssert.Contains("background-color: var(--color-navy)", pill);
            StringAssert.Contains("color: var(--color-on-navy)", pill);
            StringAssert.Contains("border-color: var(--color-gold)", Rule(theme, ".avatar-tile--selected .avatar-tile__ring"));
            StringAssert.Contains("opacity: 1", Rule(theme, ".avatar-tile--selected .avatar-tile__check"));
            StringAssert.Contains("opacity: 1", Rule(theme, ".avatar-tile--selected .avatar-tile__ring > .shadow-layer--glow"));

            var picker = Grid(out var grid);
            picker.Select(5);
            Assert.AreEqual(1, grid.Query(className: AvatarPicker.SelectedClass).ToList().Count);
            Assert.IsTrue(picker.IsSelected(5));
        }

        [TestCase("ProfileSetup")]
        [TestCase("ExploreSetup")]
        [TestCase("AddChild")]
        [TestCase("EditChild")]
        public void AvatarGrid_SameCreamCard_OnEveryScreen(string screen)
        {
            var uxml = Source($"UI/Resources/Screens/{screen}.uxml");
            StringAssert.IsMatch(@"class=""card [^""]*avatar-card[^""]*"">\s*<ui:VisualElement name=""avatar-grid""", uxml);
        }

        [Test]
        public void ContinueArrow_DrawnRightOfTheCentredLabel()
        {
            CollectionAssert.Contains(ArtLibrary.Keys, "arrow");
            // content 300 wide from x = 24, label 80 wide → label ends at 24 + 190 = 214, arrow 8 dp later
            Assert.AreEqual(24 + 190 + ButtonArrow.Gap, ButtonArrow.ArrowLeft(24, 300, 80), 0.01f);
            Assert.AreEqual(24 + 300 + ButtonArrow.Gap, ButtonArrow.ArrowLeft(24, 300, 999), 0.01f, "a too-wide label is clamped");
            var button = new Button { text = "Continue" };
            button.AddToClassList("btn");
            button.AddToClassList(ButtonArrow.ClassName);
            ButtonArrow.Attach(button);
            ButtonArrow.Attach(button);
            Assert.AreEqual(1, button.Query(className: ButtonArrow.ArrowClass).ToList().Count, "attached once");
            Assert.AreEqual("Continue", button.text, "the label stays a normal localized text");
            StringAssert.Contains("btn--arrow", Source("UI/Resources/Screens/ExploreSetup.uxml"));
        }

        // ---- (c) Two languages: App language (menus) vs Content language (questions, games, PDFs, learning) ----

        /// <summary>One independent account with one profile; records PATCH /profiles calls; can fail like the network.</summary>
        sealed class FakeAccount : IAccountApi
        {
            public AuthResponse Current { get; } = new AuthResponse
            {
                account = new AccountView { id = 1, accountType = "adult", language = "en" },
                profiles = new List<ProfileView> { new ProfileView { id = 9, username = "radha_7", language = "en", contentLanguage = "en" } },
                activeProfileId = 9,
            };
            public readonly List<ProfilePatch> Patches = new List<ProfilePatch>();
            public ApiException Fail;

            public Task<ProfileView> UpdateProfile(long id, ProfilePatch patch)
            {
                Patches.Add(patch);
                if (Fail != null) return Task.FromException<ProfileView>(Fail);
                var p = Current.profiles.Single(x => x.id == id);
                return Task.FromResult(new ProfileView { id = id, language = p.language, contentLanguage = patch.contentLanguage ?? p.contentLanguage });
            }

            public Task<AccountView> UpdateAccount(AccountPatch patch) => Task.FromResult(Current.account);
        }

        static T Wait<T>(Task<T> task)
        {
            Assert.IsTrue(task.Wait(2000), "finished");
            return task.Result;
        }

        [Test]
        public void ContentLanguage_SavedToTheProfile_TheMenusStay()
        {
            Loc.Load(Loc.English, Source("Localization/en.json"));
            Loc.Load(Loc.Gujarati, Source("Localization/gu.json"));
            Loc.SetLanguage(Loc.English);
            var api = new FakeAccount();
            var settings = new UserSettings(new MemoryStore(), api);
            int changed = 0;
            settings.ContentLanguageChanged += () => changed++;

            Assert.AreEqual(SaveResult.Saved, Wait(settings.SetContentLanguage(Loc.Gujarati)));
            Assert.AreEqual(Loc.English, Loc.Language, "the app / menu language never changes");
            Assert.AreEqual("gu", api.Patches.Single().contentLanguage);
            Assert.IsNull(api.Patches.Single().language, "PATCH /profiles sends only the content language");
            Assert.AreEqual("gu", settings.ContentLanguage);
            Assert.AreEqual("gu", api.Current.profiles[0].contentLanguage, "the session follows");
            Assert.AreEqual(1, changed);
            Assert.Throws<System.ArgumentException>(() => settings.SetContentLanguage("hi"));
        }

        [Test]
        public void ContentLanguage_Offline_KeptOnTheDevice_SentLater()
        {
            var api = new FakeAccount { Fail = new ApiException(0, "NETWORK", "offline") };
            var store = new MemoryStore();
            var settings = new UserSettings(store, api);
            Assert.AreEqual(SaveResult.SavedOnDevice, Wait(settings.SetContentLanguage("gu")));
            Assert.AreEqual("gu", settings.ContentLanguage, "the device choice wins until it is sent");
            Assert.AreEqual("gu", store.Get(UserSettings.PendingContentLanguagePrefix + 9));

            api.Fail = null;
            Assert.IsTrue(settings.SyncPending().Wait(2000));
            Assert.IsNull(store.Get(UserSettings.PendingContentLanguagePrefix + 9), "sent at the next start");
            Assert.AreEqual("gu", api.Patches.Last().contentLanguage);
        }

        [Test]
        public void ContentLanguage_FallsBackToTheAppLanguage()
        {
            Assert.AreEqual("gu", UserSettings.ContentLanguageOf(new ProfileView { language = "gu", contentLanguage = "gu" }));
            Assert.AreEqual("en", UserSettings.ContentLanguageOf(new ProfileView { language = "gu", contentLanguage = "en" }), "its own wins");
            Assert.AreEqual("gu", UserSettings.ContentLanguageOf(new ProfileView { language = "gu" }), "older server: the app language");
            Assert.AreEqual("en", UserSettings.ContentLanguageOf(null));
            var json = JObject.Parse(Newtonsoft.Json.JsonConvert.SerializeObject(new CreateProfileRequest { username = "radha_7", avatarId = 3, contentLanguage = "gu" }));
            Assert.AreEqual("gu", (string)json["contentLanguage"], "POST /me/profile");
        }

        [Test]
        public void EditChild_ContentLanguage_OnlyWhenChanged()
        {
            var child = new ProfileView { id = 5, username = "kid_aaa", avatarId = 3, mode = "satsang", language = "en", contentLanguage = "en", isChild = true };
            Assert.IsNull(ChildEdits.Diff(child, "kid_aaa", 3, "satsang", "en", null, "en"), "nothing changed");
            var r = ChildEdits.Diff(child, "kid_aaa", 3, "satsang", "en", null, "gu");
            Assert.AreEqual("gu", r.contentLanguage);
            Assert.IsNull(r.language, "the child's app language is a separate choice");
            var uxml = Source("UI/Resources/Screens/EditChild.uxml");
            Assert.Less(uxml.IndexOf("#edit_child.language"), uxml.IndexOf("#edit_child.content_language"), "App language, then Content language");
            StringAssert.Contains("name=\"content-en\"", uxml);
            StringAssert.Contains("name=\"content-gu\"", uxml);
        }

        [Test]
        public void Settings_TwoSeparateRows_AppLanguageAndContentLanguage()
        {
            var uxml = Source("UI/Resources/Screens/Settings.uxml");
            Assert.Less(uxml.IndexOf("name=\"language-row\""), uxml.IndexOf("name=\"content-language-row\""));
            var code = Source("Scripts/UI/Screens/SettingsScreen.cs");
            StringAssert.Contains("new ContentLanguageScreen()", code);
            StringAssert.Contains("SettingsAccess.ShowsContentLanguage(isParent, PlayingChild?.id)", code, "a parent: only the playing child's (ParentContentLanguageTests)");
            StringAssert.DoesNotContain("Loc.SetLanguage", Source("Scripts/UI/Screens/ContentLanguageScreen.cs"));
            StringAssert.DoesNotContain("Settings.SetLanguage", Source("Scripts/UI/Screens/ContentLanguageScreen.cs"));
        }

        [Test]
        public void LanguageTexts_AppLanguageFirst_ContentLanguageInSetup()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            Assert.AreEqual("App Language", en["language.title"]);
            Assert.AreEqual("એપ ભાષા", gu["language.title"]);
            Assert.AreEqual("Content Language", en["profile_setup.language_title"]);
            Assert.AreEqual("સામગ્રી ભાષા", gu["profile_setup.language_title"]);
            foreach (var key in new[] { "settings.language", "settings.content_language", "edit_child.content_language", "content_language.title",
                         "content_language.hint", "content_language.menus_stay", "content_language.save", "content_language.saved" })
                Assert.IsTrue(en.ContainsKey(key) && gu.ContainsKey(key) && gu[key] != en[key], key);
        }

        // ---- (d) Mascot Congratulations ----

        [Test]
        public void Mascot_ArtIsA2DTextureInTheArtFolder()
        {
            var file = Path.Combine(Project, "UI/Resources/Art/mascot.png");
            Assert.IsTrue(File.Exists(file), "Art/mascot.png");
            Assert.IsFalse(File.Exists(Path.Combine(Project, "UI/Resources/Art/avatars/mascot.png")), "not one of the 16 avatars");
            StringAssert.Contains("textureShape: 1", File.ReadAllText(file + ".meta"), "2D, never a Cubemap");
            CollectionAssert.Contains(ArtLibrary.Keys, "mascot");
            var texture = Resources.Load<Texture2D>("Art/mascot");
            Assert.IsNotNull(texture, "loads (run `git lfs pull` if this fails)");
            Assert.AreEqual(texture.width, texture.height);
        }

        [Test]
        public void Congratulations_BubbleMascotRingSparksAndStart_InOrder()
        {
            var uxml = Source("UI/Resources/Screens/Congratulations.uxml");
            var order = new[] { "congrats__bubble", "#congrats.greeting", "name=\"congrats-name\"", "congrats__ring", "art--mascot",
                "name=\"congrats-sparks\"", "#congrats.subtitle", "btn btn--arrow congrats__start" }.Select(s => uxml.IndexOf(s)).ToArray();
            Assert.IsTrue(order.All(i => i >= 0), string.Join(",", order));
            CollectionAssert.IsOrdered(order, "bubble (name) → mascot on its ring → +100 Sparks → subtitle → Let's start →");

            var uss = Source("UI/Resources/Screens/Congratulations.uss");
            StringAssert.Contains("p.fillColor = AnimationConfig.CongratsBubble;", Source("Scripts/UI/Art/CongratsArt.cs"), "cream bubble, drawn (19 Nov 2026)");
            StringAssert.Contains("color: var(--color-brand-orange)", Rule(uss, ".congrats__name"), "the name in orange");
            StringAssert.Contains("congrats__bubble-art", uxml, "the tail is part of the drawn oval (19 Nov 2026)");
            StringAssert.Contains("border-radius: var(--radius-circle)", Rule(uss, ".congrats__ring"), "a soft ellipse under its feet");

            var code = Source("Scripts/UI/Screens/CongratulationsScreen.cs");
            StringAssert.Contains("ScreenLook.Navy", code);
            StringAssert.Contains("Motion.Bounce(Q<VisualElement>(\"congrats-mascot\"))", code);
            StringAssert.Contains("SignupBonus.Sparks", code);
        }

        [Test]
        public void Congratulations_Texts_AndSparksOnlyForAReservedBonus()
        {
            Loc.Load(Loc.English, Source("Localization/en.json"));
            Loc.Load(Loc.Gujarati, Source("Localization/gu.json"));
            Assert.AreEqual("Congratulations,", Loc.GetIn(Loc.English, "congrats.greeting"));
            Assert.AreEqual("અભિનંદન,", Loc.GetIn(Loc.Gujarati, "congrats.greeting"));
            Loc.SetLanguage(Loc.English);
            Assert.AreEqual("Karan!", Loc.Get("congrats.name_line", "Karan"));
            Assert.AreEqual("+100 Sparks", Loc.Get("congrats.sparks", 100));
            Assert.AreEqual(100, Congratulations.SparksFor(new SignupBonusView { sparks = 100, status = "pending" }));
            Assert.AreEqual(0, Congratulations.SparksFor(new SignupBonusView { sparks = 100, status = "credited" }));
            Assert.AreEqual(0, Congratulations.SparksFor(null), "offline / unknown: no Sparks line");
        }

        [Test]
        public void MascotBounce_ReduceMotion_StandsStill()
        {
            Assert.Greater(AnimationConfig.MascotBounce, 1500, "gentle, never bouncy");
            Assert.LessOrEqual(AnimationConfig.MascotHop, 10f);
            Assert.LessOrEqual(AnimationConfig.MascotTilt, 4f);
            var motion = Source("Scripts/UI/Motion/Motion.cs");
            var bounce = motion.Substring(motion.IndexOf("public static IDisposable Bounce("));
            bounce = bounce.Substring(0, bounce.IndexOf("sealed class Handle"));
            StringAssert.Contains("if (AnimationConfig.ReduceMotion || !IsDisplayed(el))", bounce, "reduce motion: no hop, no sway");
            StringAssert.Contains("ClearTransform(el)", bounce);
            var el = new VisualElement();
            using (Motion.Bounce(el)) { }
            Assert.AreEqual(StyleKeyword.Null, el.style.rotate.keyword, "stopping leaves it upright");
        }

        // ---- (e) Sign Up in 4 steps ----

        // 21 Nov 2026: Just me (also from Explore) has 5 steps: "Loyadham Online Classes" before Avatar & Finish; a parent keeps 4.
        [TestCase(SignupFlow.JustMe, true)]
        [TestCase(SignupFlow.JustMeFromExplore, true)]
        [TestCase(SignupFlow.Parent, false)]
        public void SignUp_StepsInEveryFlow(SignupFlow flow, bool withStudent)
        {
            var expected = withStudent
                ? new[] { SignupStep.AboutYou, SignupStep.Account, SignupStep.Preferences, SignupStep.Student, SignupStep.Finish }
                : new[] { SignupStep.AboutYou, SignupStep.Account, SignupStep.Preferences, SignupStep.Finish };
            CollectionAssert.AreEqual(expected, SignupProgress.Steps(flow));
            Assert.AreEqual(withStudent ? 5 : 4, SignupProgress.Count(flow));
        }

        [Test]
        public void SignUp_EachScreenShowsItsStep()
        {
            StringAssert.Contains("SignupStep.AboutYou", Source("Scripts/UI/Screens/AboutYouScreen.cs"));
            StringAssert.Contains("SignupStep.Account", Source("Scripts/UI/Screens/RegisterScreen.cs"));
            StringAssert.Contains("AddProgress(flow.Value, SignupStep.Account)", Source("Scripts/UI/Screens/VerifyEmailScreen.cs"),
                "the email code is part of step 2");
            Assert.AreEqual(SignupStep.Preferences, ProfileSetupFlow.ToSignupStep(SetupStep.Preferences));
            Assert.AreEqual(SignupStep.Finish, ProfileSetupFlow.ToSignupStep(SetupStep.Finish));
            Assert.IsInstanceOf<SatsangSpark.UI.Screens.AboutYouScreen>(SatsangSpark.UI.Screens.WelcomeScreen.ScreenFor(SatsangSpark.UI.Screens.WelcomeChoice.SignUp));
            foreach (var gone in new[] { "RegisterType", "Birthday", "Details", "SparksReward" })
            {
                Assert.IsFalse(File.Exists(Path.Combine(Project, $"Scripts/UI/Screens/{gone}Screen.cs")), gone + ": merged into the 4 steps");
                Assert.IsFalse(File.Exists(Path.Combine(Project, $"UI/Resources/Screens/{gone}.uxml")), gone);
            }
        }

        [Test]
        public void Step1_AboutYou_ChildSafety_DetailsOnlyAfterTheBirthday()
        {
            var today = new System.DateTime(2026, 11, 3);
            Assert.IsFalse(SatsangSpark.UI.Screens.RegisterFlow.ShowsDetails("adult", null, today, 13), "no birthday: no names");
            Assert.IsFalse(SatsangSpark.UI.Screens.RegisterFlow.ShowsDetails("adult", today.AddYears(-12), today, 13), "12: ask a parent");
            Assert.IsTrue(SatsangSpark.UI.Screens.RegisterFlow.ShowsDetails("adult", today.AddYears(-13), today, 13));
            Assert.IsTrue(SatsangSpark.UI.Screens.RegisterFlow.ShowsDetails("parent", null, today, 13));
            var uxml = Source("UI/Resources/Screens/AboutYou.uxml");
            var order = new[] { "type-independent", "type-parent", "birthday-section", "details-section", "first-name", "last-name",
                "gender", "confirm-adult", "continue-button" }.Select(n => uxml.IndexOf($"name=\"{n}\"")).ToArray();
            Assert.IsTrue(order.All(i => i >= 0));
            CollectionAssert.IsOrdered(order, "type → birthday → names → gender → 18+ → Continue");
            StringAssert.Contains("name=\"details-section\" class=\"card form-card no-stagger\" style=\"display: none;\"", uxml, "hidden until allowed");
        }

        [Test]
        public void Step2_CreateYourAccount_UsernameForJustMe_PrefilledFromExplore()
        {
            var uxml = Source("UI/Resources/Screens/Register.uxml");
            var order = new[] { "email", "password", "confirm", "username", "accept-policy", "register-button" }
                .Select(n => uxml.IndexOf($"name=\"{n}\"")).ToArray();
            Assert.IsTrue(order.All(i => i >= 0));
            CollectionAssert.IsOrdered(order, "Email, Password, Confirm, Username, privacy switch → Create");
            var code = Source("Scripts/UI/Screens/RegisterScreen.cs");
            StringAssert.Contains("(IsParent || username.CanContinue)", code, "Just me: an available username before Create");
            StringAssert.Contains("App.RememberSignupUsername(", code);
            Assert.AreEqual("radha_7", ExploreHandoverFlow.SuggestedUsername("radha_7"));
            Assert.IsNull(ExploreHandoverFlow.SuggestedUsername("x"), "an invalid nickname is not suggested");
            Assert.IsNull(ExploreHandoverFlow.SuggestedUsername((string)null));
        }

        [Test]
        public void PendingUsername_BelongsToTheRegisteredEmailOnly()
        {
            Assert.IsTrue(AppServices.KeepsPendingUsername("Meera@Example.org", "meera@example.org"), "the same account");
            Assert.IsFalse(AppServices.KeepsPendingUsername("meera@example.org", "ravi@example.org"), "another account signs in");
            Assert.IsFalse(AppServices.KeepsPendingUsername(null, "ravi@example.org"));
            StringAssert.Contains("PendingUsername = null;", Source("Scripts/Core/AppServices.cs"), "cleared at log out");
        }

        [Test]
        public void Step3And4_JustMe_ParentAndExplore_SeeTheirOwnParts()
        {
            var code = Source("Scripts/UI/Screens/ProfileSetupScreen.cs");
            StringAssert.Contains("Show(Q<VisualElement>(\"path-section\"), !parent && !FromExplore);", code);
            StringAssert.Contains("Show(Q<VisualElement>(\"content-language-section\"), !parent);", code);
            StringAssert.Contains("Show(Q<VisualElement>(\"country-section\"), !parent);", code);
            StringAssert.Contains("Show(Q<VisualElement>(\"app-language-section\"), parent);", code);
            StringAssert.Contains("Show(Q<VisualElement>(\"avatar-section\"), !parent && !FromExplore);", code);
            StringAssert.Contains("ReferralRules.ShowsEnterRow(view)", code, "the referral code only while the account may apply one");
            StringAssert.Contains("App.Auth.ApplyReferral(ReferralRules.Normalize(referralCode.Value), App.InstallId)", code);
            StringAssert.Contains("creator.Create(Answers.Mode)", code, "Finish creates the profile");
            StringAssert.Contains("new CongratulationsScreen(name, App.ShowSignedInStart", code, "a parent: Congratulations → Add your first child");
            var verify = Source("Scripts/UI/Screens/VerifyEmailScreen.cs");
            StringAssert.Contains("app.Screens.ResetTo(ProfileSetupScreen.ForParent())", verify);
            StringAssert.Contains("contentLanguage = contentLanguage", Source("Scripts/Networking/AuthService.cs"), "POST /me/profile");
        }

        [Test]
        public void Step4_UsernameRefused_TheFinishStepAsksAgain()
        {
            var answers = new SetupAnswers();
            answers.AcceptUsername("radha_7");
            answers.SetCountry("IN");
            answers.SetLanguage("en");
            answers.SetMode("satsang");
            answers.SetAvatar(3);
            Assert.IsTrue(answers.ReadyToCreate);
            answers.RejectUsername();
            Assert.IsFalse(answers.CanContinue(SetupStep.Finish), "Finish waits for a new name");
            Assert.IsTrue(answers.CanContinue(SetupStep.Finish, usernameLiveOk: true));
            var code = Source("Scripts/UI/Screens/ProfileSetupScreen.cs");
            StringAssert.Contains("public void ShowUsernameError(UsernameState state, string key)", code);
            StringAssert.Contains("Show(usernameSection, true);", code);
            StringAssert.Contains("setup.ShowUsernameError(", Source("Scripts/UI/Screens/NewProfile.cs"));
        }

        [Test]
        public void SignUpTexts_InEnglishAndGujarati()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            Assert.AreEqual("About You", en["signup.about_title"]);
            Assert.AreEqual("Create Your Account", en["signup.account_title"]);
            Assert.AreEqual("Your Preferences", en["signup.preferences_title"]);
            Assert.AreEqual("Avatar & Finish", en["signup.finish_title"]);
            Assert.AreEqual("Referral code (optional)", en["signup.referral_optional"]);
            Assert.AreEqual("રેફરલ કોડ (વૈકલ્પિક)", gu["signup.referral_optional"]);
            foreach (var key in en.Keys.Where(k => k.StartsWith("signup.")))
                Assert.IsTrue(gu.ContainsKey(key) && gu[key].Any(c => c >= '઀' && c <= '૿'), key + " in Gujarati");
        }

        // ---- (f) Texts and logs ----

        [Test]
        public void Logs_NeverContainNamesBirthdaysUsernamesOrCodes()
        {
            var files = new[]
            {
                "Scripts/UI/Screens/AboutYouScreen.cs", "Scripts/UI/Screens/RegisterScreen.cs", "Scripts/UI/Screens/VerifyEmailScreen.cs",
                "Scripts/UI/Screens/ProfileSetupScreen.cs", "Scripts/UI/Screens/NewProfile.cs", "Scripts/UI/Screens/CongratulationsScreen.cs",
                "Scripts/UI/Screens/ContentLanguageScreen.cs", "Scripts/UI/Screens/EditChildScreen.cs", "Scripts/UI/Screens/AddChildScreen.cs",
                "Scripts/UI/Screens/SettingsScreen.cs", "Scripts/UI/Profile/AvatarPicker.cs", "Scripts/Core/UserSettings.cs",
                "Scripts/Core/ProfileRules.cs", "Scripts/Core/SignupProgress.cs", "Scripts/Core/Congratulations.cs", "Scripts/Core/AppServices.cs",
            };
            var log = new Regex(@"(Debug\.Log\w*|BootLog\.\w+)\(([^;]*)\);");
            var personal = new Regex(@"name|dob|birthday|chosen|email|address|password|username|code|country|details|gender|InstallId|deviceId",
                RegexOptions.IgnoreCase);
            foreach (var file in files)
                foreach (Match m in log.Matches(Source(file)))
                {
                    // An API error code / status / server message and an exception object are not personal.
                    var args = Regex.Replace(m.Groups[2].Value, @"\be\.(Code|Status|Message)\b|GetType\(\)\.Name", "");
                    Assert.IsFalse(personal.IsMatch(args), $"{file}: {m.Value}");
                }
            Assert.AreEqual("SignupDetails(private)", new SignupDetails { FirstName = "Meera", LastName = "Patel", Gender = "female" }.ToString());
        }

        [Test]
        public void EveryTextOfToday_InEnglishAndGujarati()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            CollectionAssert.AreEquivalent(en.Keys, gu.Keys, "the same keys in both");
            var today = en.Keys.Where(k => k.StartsWith("avatar.") || k.StartsWith("signup.") || k.StartsWith("content_language.")
                || k == "congrats.greeting" || k == "congrats.sparks" || k == "congrats.alone" || k == "settings.content_language"
                || k == "edit_child.content_language").ToList();
            Assert.Greater(today.Count, 35);
            foreach (var key in today)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(gu[key]), key);
                Assert.AreNotEqual(en[key], gu[key], "translated: " + key);
            }
            Assert.AreEqual(en["congrats.name_line"], gu["congrats.name_line"], "just the name and \"!\"");
        }

        /// <summary>The body of the USS rule that starts with <paramref name="selector"/> (possibly one of a selector list).</summary>
        static string Rule(string uss, string selector) =>
            Regex.Match(uss, @"(^|\n)" + Regex.Escape(selector) + @"(,[^{]*)?\s*\{([^}]*)\}").Groups[3].Value;
    }
}
