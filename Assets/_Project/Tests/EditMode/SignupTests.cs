using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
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
    /// Startup flow Step C (client change, Oct 2026): "Your details" (first name, last name, gender) for both account
    /// types, the age gate before any detail, "You've earned 100 Sparks!" and the Explore → account hand-over.
    /// </summary>
    public class SignupTests
    {
        static readonly DateTime Today = new DateTime(2026, 10, 28);
        static string Project => Path.Combine(Application.dataPath, "_Project");

        static VisualElement Load(string path)
        {
            var tree = Resources.Load<VisualTreeAsset>(path);
            Assert.IsNotNull(tree, path);
            return tree.Instantiate();
        }

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(File.ReadAllText(Path.Combine(Project, $"Localization/{lang}.json"))).Properties()
                .ToDictionary(p => p.Name, p => (string)p.Value);

        // ---- Names and gender (same rules as the backend's schemas.js) ----

        [TestCase("Meera", null)]
        [TestCase("  Anne-Marie  ", null)]
        [TestCase("O'Brien", null)]
        [TestCase("D’Souza", null)]
        [TestCase("રવિ", null)]
        [TestCase("Mary Jane", null)]
        [TestCase("", "validation.name_required")]
        [TestCase("   ", "validation.name_required")]
        [TestCase("R@vi", "validation.name_chars")]
        [TestCase("Ravi2", "validation.name_chars")]
        [TestCase("Ravi_K", "validation.name_chars")]
        [TestCase("<b>", "validation.name_chars")]
        [TestCase("--'", "validation.name_letter")]
        public void Name_FollowsTheServerRules(string name, string expected) => Assert.AreEqual(expected, AuthValidation.Name(name));

        [Test]
        public void Name_Is1To50CharactersAfterTrimming()
        {
            Assert.IsNull(AuthValidation.Name(new string('a', 50)));
            Assert.AreEqual("validation.name_length", AuthValidation.Name(new string('a', 51)));
            Assert.IsNull(AuthValidation.Name("  " + new string('a', 50) + "  "), "spaces around the name do not count");
        }

        [Test]
        public void CleanName_TrimsAndStoresTypographicApostrophes()
        {
            Assert.AreEqual("D'Souza", AuthValidation.CleanName("  D’Souza "));
            Assert.AreEqual("", AuthValidation.CleanName(null));
        }

        [Test]
        public void Gender_IsOneOfThree()
        {
            CollectionAssert.AreEqual(new[] { "male", "female", "prefer_not_to_say" }, AuthValidation.Genders);
            foreach (var g in AuthValidation.Genders) Assert.IsNull(AuthValidation.Gender(g));
            Assert.AreEqual("validation.gender", AuthValidation.Gender(null));
            Assert.AreEqual("validation.gender", AuthValidation.Gender("other"));
        }

        [Test]
        public void DetailsValid_NeedsBothNamesAndAGender()
        {
            var ok = new SignupDetails { FirstName = "Meera", LastName = "Patel", Gender = "female" };
            Assert.IsTrue(AuthValidation.DetailsValid(ok));
            Assert.IsFalse(AuthValidation.DetailsValid(null));
            Assert.IsFalse(AuthValidation.DetailsValid(new SignupDetails { FirstName = "Meera", LastName = "", Gender = "female" }));
            Assert.IsFalse(AuthValidation.DetailsValid(new SignupDetails { FirstName = "Meera", LastName = "Patel" }));
        }

        // ---- Order: the age gate before any personal detail (Sign Up step 1 "About You", 3 Nov 2026) ----

        [Test]
        public void Parent_SeesTheDetailsAtOnce_WithoutABirthday()
        {
            Assert.IsTrue(RegisterFlow.ShowsDetails("parent", null, Today, 13), "a parent gives no birthday");
            Assert.IsFalse(RegisterFlow.ShowsDetails(null, null, Today, 13), "nothing before the account type");
            var details = new SignupDetails { FirstName = "Meera", LastName = "Patel", Gender = "female" };
            Assert.IsFalse(RegisterFlow.AboutYouDone("parent", true, details, confirmAdult: false), "\"I am 18 or older\" is required");
            Assert.IsTrue(RegisterFlow.AboutYouDone("parent", true, details, confirmAdult: true));
        }

        [Test]
        public void JustMe_AsksTheBirthdayFirst()
        {
            Assert.IsFalse(RegisterFlow.ShowsDetails("adult", null, Today, 13), "no birthday yet: no name or gender fields");
            var details = new SignupDetails { FirstName = "Meera", LastName = "Patel", Gender = "female" };
            Assert.IsFalse(RegisterFlow.AboutYouDone("adult", false, details, false), "the birthday has to pass first");
            Assert.IsTrue(RegisterFlow.AboutYouDone("adult", true, details, false), "no 18+ switch for Just me");
            Assert.AreEqual("birthday.incomplete", RegisterFlow.BirthdayProblem(null));
            var code = File.ReadAllText(Path.Combine(Project, "Scripts/UI/Screens/AboutYouScreen.cs"));
            StringAssert.Contains("if (accountType == \"adult\" && App.AgeGateBlocked)", code, "stopped once: not again this session");
        }

        [Test]
        public void UnderTheConsentAge_StopsBeforeYourDetails()
        {
            Assert.IsFalse(RegisterFlow.ShowsDetails("adult", Today.AddYears(-12), Today, 13), "12: ask a parent, no details");
            Assert.IsTrue(RegisterFlow.ShowsDetails("adult", Today.AddYears(-13), Today, 13), "13 today: the details appear");
            Assert.IsFalse(RegisterFlow.ShowsDetails("adult", Today.AddDays(1), Today, 13), "a date in the future is not a birthday");
            var code = File.ReadAllText(Path.Combine(Project, "Scripts/UI/Screens/AboutYouScreen.cs"));
            StringAssert.Contains("App.AgeGateBlocked = true;", code);
            StringAssert.Contains("App.Screens.ResetTo(new AgeGateScreen());", code, "no way back to this date");
            StringAssert.Contains("chosen = null;", code, "nothing kept");
        }

        [Test]
        public void AboutYou_AndCreateAccount_AreSignUpSteps()
        {
            Assert.IsTrue(RegisterFlow.IsStep(new AboutYouScreen()));
            Assert.IsTrue(RegisterFlow.IsStep(new RegisterScreen("parent", null, new SignupDetails())));
        }

        // ---- Screens: themed chips, no Toggle / Dropdown, no phone, hint, Light / Navy brand ----

        [Test]
        public void AboutYou_HasTypeBirthdayNamesHintAndThreeGenderChips()
        {
            var root = Load("Screens/AboutYou");
            Assert.IsNotNull(root.Q<Button>("type-independent"));
            Assert.IsNotNull(root.Q<Button>("type-parent"));
            Assert.IsNotNull(root.Q<Button>("birthday-field"));
            Assert.IsNotNull(root.Q<TextField>("first-name"));
            Assert.IsNotNull(root.Q<TextField>("last-name"));
            Assert.IsNotNull(root.Q<Label>("first-name-error"));
            Assert.IsNotNull(root.Q<Label>("last-name-error"));
            Assert.IsNotNull(root.Q<Button>("confirm-adult"), "a parent's \"I am 18 or older\"");
            var chips = root.Q("gender").Query<Button>(className: "choice-chip").ToList();
            CollectionAssert.AreEqual(AuthValidation.Genders.Select(g => "gender-" + g), chips.Select(c => c.name));
            Assert.AreEqual(0, root.Query<Toggle>().ToList().Count, "never Unity's Toggle");
            Assert.AreEqual(0, root.Query<DropdownField>().ToList().Count, "never Unity's DropdownField");
            var uxml = File.ReadAllText(Path.Combine(Project, "UI/Resources/Screens/AboutYou.uxml"));
            StringAssert.Contains("#details.private_hint", uxml);
            Assert.Less(uxml.IndexOf("name=\"birthday-section\""), uxml.IndexOf("name=\"details-section\""), "the birthday comes first");
            StringAssert.Contains("ScreenLook.Light", File.ReadAllText(Path.Combine(Project, "Scripts/UI/Screens/AboutYouScreen.cs")));
        }

        [Test]
        public void RegisterScreen_HasNoPhoneField()
        {
            var root = Load("Screens/Register");
            Assert.IsNull(root.Q<TextField>("phone"), "the client's Sign Up has no phone");
            Assert.IsNotNull(root.Q<TextField>("email"));
            Assert.IsNotNull(root.Q<TextField>("confirm"));
            Assert.IsNotNull(root.Q<TextField>("username"), "Just me: the username on step 2 (3 Nov 2026)");
            Assert.IsNull(root.Q<Button>("confirm-adult"), "18+ moved to step 1");
            Assert.IsNotNull(root.Q<Button>("accept-policy"));
        }

        [Test]
        public void ChoiceChips_UseTheirOwnSelectedClass()
        {
            var a = new Button();
            var b = new Button();
            var chips = ChoiceGroup.Chips();
            chips.Add("male", a);
            chips.Add("female", b);
            chips.Select("female");
            Assert.IsTrue(b.ClassListContains(ChoiceGroup.ChipSelectedClass));
            Assert.IsFalse(a.ClassListContains(ChoiceGroup.ChipSelectedClass));
            Assert.IsFalse(b.ClassListContains(ChoiceGroup.SelectedClass), "not a choice card");
            StringAssert.Contains(".choice-chip--selected", File.ReadAllText(Path.Combine(Project, "UI/Styles/Theme.uss")));
        }

        // ---- Request and server errors ----

        [Test]
        public void RegisterRequest_SendsTheDetails_ForBothTypes()
        {
            var settings = new JsonSerializerSettings { NullValueHandling = NullValueHandling.Include };
            var parent = JObject.Parse(JsonConvert.SerializeObject(new RegisterRequest
                { accountType = "parent", confirmAdult = true, firstName = "Kiran", lastName = "Shah", gender = "prefer_not_to_say" }, settings));
            Assert.AreEqual("Kiran", (string)parent["firstName"]);
            Assert.AreEqual("Shah", (string)parent["lastName"]);
            Assert.AreEqual("prefer_not_to_say", (string)parent["gender"]);
            Assert.IsNull(parent["dob"], "parents never send a dob");
            var adult = JObject.Parse(JsonConvert.SerializeObject(new RegisterRequest
                { accountType = "adult", dob = "2001-03-05", firstName = "Meera", lastName = "Patel", gender = "female" }, settings));
            Assert.AreEqual("2001-03-05", (string)adult["dob"]);
            Assert.AreEqual("female", (string)adult["gender"]);
        }

        static ApiException Validation(params string[] fields) => ApiClient.ParseError(400,
            "{\"error\":{\"code\":\"VALIDATION_ERROR\",\"message\":\"Some fields are invalid\",\"details\":[" +
            string.Join(",", fields.Select(f => $"{{\"field\":\"{f}\",\"message\":\"x\"}}")) + "]}}");

        [Test]
        public void ServerFieldErrors_MapToTheDetailsFields_First()
        {
            Assert.AreEqual("firstName", AuthErrors.FieldOf(Validation("firstName")));
            Assert.AreEqual("lastName", AuthErrors.FieldOf(Validation("email", "lastName")), "the details step is shown first");
            Assert.AreEqual("gender", AuthErrors.FieldOf(Validation("gender")));
            Assert.AreEqual("email", AuthErrors.FieldOf(Validation("email")));
            Assert.AreEqual("validation.name_chars", AuthErrors.MessageKey(Validation("firstName")));
            Assert.AreEqual("validation.gender", AuthErrors.MessageKey(Validation("gender")));
            CollectionAssert.AreEqual(new[] { "firstName", "lastName", "gender" }, AuthErrors.DetailFields);
        }

        [Test]
        public void UnderAgeFromTheServer_IsTheAgeGateMessage()
        {
            var e = ApiClient.ParseError(400, "{\"error\":{\"code\":\"PARENT_ACCOUNT_REQUIRED\",\"message\":\"Please ask a parent\"}}");
            Assert.AreEqual("age_gate.message", AuthErrors.MessageKey(e));
            Assert.IsNull(AuthErrors.FieldOf(e), "no field error is shown");
        }

        // ---- 100 Sparks ----

        [Test]
        public void SignupBonus_ChipShowsAPendingBonus_NotForAChild()
        {
            Assert.AreEqual(100, SignupBonus.Sparks);
            var pending = new SignupBonusView { sparks = 100, status = "pending" };
            Assert.IsTrue(SignupBonus.ShowReservedChip(pending, childPlaying: false));
            Assert.IsFalse(SignupBonus.ShowReservedChip(pending, childPlaying: true), "the bonus belongs to the account owner");
            Assert.IsFalse(SignupBonus.ShowReservedChip(null, false), "unknown (offline, older account): hidden");
            Assert.IsFalse(SignupBonus.ShowReservedChip(new SignupBonusView { sparks = 100, status = "credited" }, false));
        }

        [Test]
        public void GetMe_ReadsTheBonusAndTheOwnersDetails()
        {
            var me = JsonConvert.DeserializeObject<MeResponse>("{\"account\":{\"id\":1,\"accountType\":\"adult\",\"firstName\":\"Meera\"," +
                "\"lastName\":\"Patel\",\"gender\":\"female\",\"signupBonus\":{\"sparks\":100,\"status\":\"pending\"}},\"profiles\":[],\"activeProfileId\":null}");
            Assert.AreEqual(100, me.account.signupBonus.sparks);
            Assert.AreEqual("pending", me.account.signupBonus.status);
            Assert.AreEqual("female", me.account.gender);
            var login = JsonConvert.DeserializeObject<AuthResponse>("{\"account\":{\"id\":1,\"accountType\":\"adult\"}}");
            Assert.IsNull(login.account.signupBonus, "login responses carry no bonus or details");
        }

        [Test]
        public void SignupBonus_ShownOnCongratulations_NoEmoji()
        {
            // 3 Nov 2026: the separate "You've earned 100 Sparks" screen left the flow; the +100 is on the mascot screen.
            var root = Load("Screens/Congratulations");
            Assert.IsTrue(root.Q("congrats-sparks").Q(className: "chip__icon").ClassListContains("art--spark"), "a Spark slot (shows the layered logo)");
            StringAssert.DoesNotContain("SparksRewardScreen", File.ReadAllText(Path.Combine(Project, "Scripts/UI/Screens/VerifyEmailScreen.cs")));
            StringAssert.Contains("AfterVerified(App)", File.ReadAllText(Path.Combine(Project, "Scripts/UI/Screens/VerifyEmailScreen.cs")),
                "verification goes on with step 3");
            var emoji = new Regex(@"[✨⭐]|[\uD83C-\uD83E][\uDC00-\uDFFF]");
            foreach (var lang in new[] { "en", "gu" })
            foreach (var key in new[] { "congrats.sparks", "sparks.count", "sparks.added_plus" })
                Assert.IsFalse(emoji.IsMatch(LocFile(lang)[key]), $"{lang} {key}: no emoji (Noto Sans has none)");
        }

        [Test]
        public void HomeScreen_HasTheSparksBalanceChip()
        {
            // Milestone 2: the "Sparks reserved" chip became the real balance chip in the top bar (Sparks22ATests).
            var root = Load("Screens/Home");
            Assert.IsNull(root.Q("sparks-reserved"));
            var chip = root.Q<Button>("sparks-chip");
            Assert.IsNotNull(chip);
            Assert.IsNotNull(chip.Q(className: "art--spark"));
            Assert.IsNotNull(chip.Q<Label>("sparks-balance"));
        }

        // ---- Explore → account hand-over ----

        static readonly DateTime Now = new DateTime(2026, 10, 28, 9, 30, 0, DateTimeKind.Utc);

        [Test]
        public void Handover_BringsNicknameAvatarPathAndLanguage_ThenDeletesExplore()
        {
            Loc.Load(Loc.English, "{}");
            Loc.Load(Loc.Gujarati, "{}");
            try
            {
                var device = new MemoryStore();
                var explore = new ExploreStore(device);
                explore.Create("Radha_7", 5, Loc.Gujarati, Now);
                explore.SetMode(UserSettings.Sanatan);
                IExploreHandover store = explore;

                var h = store.Prepare();
                Assert.AreEqual("Radha_7", ExploreHandoverFlow.SuggestedUsername(h), "suggested; the live check still runs");
                Assert.AreEqual(5, ExploreHandoverFlow.AvatarToSelect(h, new List<int> { 1, 5, 16 }, null));
                Assert.IsNull(ExploreHandoverFlow.AvatarToSelect(h, new List<int> { 1, 5 }, 3), "the user's own pick wins");
                Assert.IsNull(ExploreHandoverFlow.AvatarToSelect(h, new List<int> { 1, 2 }, null), "not in the list");
                Assert.AreEqual(UserSettings.Sanatan, ExploreHandoverFlow.ModeToSelect(null, h));
                Assert.AreEqual(UserSettings.Satsang, ExploreHandoverFlow.ModeToSelect(UserSettings.Satsang, h), "the profile's own path wins");
                Assert.AreEqual(Loc.Gujarati, ExploreHandoverFlow.LanguageToApply(h, Loc.English));
                Assert.IsNull(ExploreHandoverFlow.LanguageToApply(h, Loc.Gujarati), "already the same");
                Assert.IsTrue(explore.Exists, "nothing is deleted before the profile exists");

                ExploreHandoverFlow.Finish(store, h);
                Assert.IsFalse(explore.Exists);
                Assert.IsNull(device.Get(ExploreStore.Key), "deleted from the device");
            }
            finally { Loc.Reset(); }
        }

        [Test]
        public void Handover_WithoutExplore_ChangesNothing()
        {
            var explore = new ExploreStore(new MemoryStore());
            var h = explore.Prepare();
            Assert.IsNull(h);
            Assert.IsNull(ExploreHandoverFlow.SuggestedUsername(h));
            Assert.IsNull(ExploreHandoverFlow.AvatarToSelect(h, new List<int> { 1 }, null));
            Assert.IsNull(ExploreHandoverFlow.ModeToSelect(null, h));
            Assert.DoesNotThrow(() => ExploreHandoverFlow.Finish(explore, h));
            Assert.IsNull(ExploreHandoverFlow.SuggestedUsername(new ExploreHandover { SuggestedUsername = "x" }), "an invalid nickname is not suggested");
        }

        [Test]
        public void Handover_IsWiredIntoProfileSetup()
        {
            var setup = File.ReadAllText(Path.Combine(Project, "Scripts/UI/Screens/ProfileSetupScreen.cs"));
            StringAssert.Contains("App.ExploreHandoverForSetup()", setup, "taken at sign-in, or again from the kept record after a restart");
            StringAssert.Contains("ExploreHandoverFlow.SuggestedUsername", setup);
            StringAssert.Contains("Answers.SetMode(ExploreSetupPath(Handover))", setup, "the Explore path (3 Nov 2026: step 3, not the Mode screen)");
            var created = File.ReadAllText(Path.Combine(Project, "Scripts/UI/Screens/NewProfile.cs"));
            StringAssert.Contains("app.FinishExploreHandover()", created);
            StringAssert.Contains("app.ImportExplore(null)", created, "the Explore record goes into the new profile");
        }

        // ---- After login / sign-up (30 Oct 2026: kept until imported; a login to an existing account deletes it) ----

        static ExploreStore ExploreWithProfile()
        {
            var explore = new ExploreStore(new MemoryStore());
            explore.Create("lotus_star", 4, Loc.English, new DateTime(2026, 10, 29, 9, 0, 0, DateTimeKind.Utc));
            return explore;
        }

        [Test]
        public void AfterSignUp_Independent_MovesTheExploreData_AndKeepsTheRecordUntilImported()
        {
            var explore = ExploreWithProfile();
            var h = ExploreHandoverFlow.AfterSignIn(explore, 7, independentAccount: true, needsProfileSetup: true, parentWithoutChildren: false);
            Assert.AreEqual("lotus_star", h.SuggestedUsername);
            Assert.AreEqual(4, h.AvatarId);
            Assert.AreEqual(UserSettings.Satsang, h.Mode);
            Assert.IsTrue(explore.Exists, "deleted only after POST /me/explore-import succeeded");
        }

        [Test]
        public void AfterLogin_ExistingIndependentAccount_DeletesTheExploreProfile()
        {
            var explore = ExploreWithProfile();
            Assert.IsNull(ExploreHandoverFlow.AfterSignIn(explore, 7, true, false, false));
            Assert.IsFalse(explore.Exists, "29 Oct rule for an existing account");
            Assert.AreEqual(StartScreen.Welcome, StartRoute.For(BootOutcome.LoggedOut, true, false, false, hasExploreProfile: explore.Exists),
                "Remember me off: the next start opens Welcome, not Explore Home");
        }

        [Test]
        public void AfterLogin_ParentWithChildren_DeletesIt_ParentWithoutChildren_KeepsItForTheOffer()
        {
            var withKids = ExploreWithProfile();
            Assert.IsNull(ExploreHandoverFlow.AfterSignIn(withKids, 9, false, false, parentWithoutChildren: false));
            Assert.IsFalse(withKids.Exists);

            var noKids = ExploreWithProfile();
            Assert.IsNull(ExploreHandoverFlow.AfterSignIn(noKids, 9, false, false, parentWithoutChildren: true));
            Assert.IsTrue(noKids.Exists, "offered for the first child");
            Assert.IsTrue(ExploreHandoverFlow.OfferToParent(noKids.Current, 9, 0));
            Assert.IsFalse(ExploreHandoverFlow.OfferToParent(noKids.Current, 9, 1), "only for the first child");
        }

        [Test]
        public void AfterSignIn_NothingToMove_WithoutAnExploreRecord()
        {
            Assert.IsNull(ExploreHandoverFlow.AfterSignIn(new ExploreStore(new MemoryStore()), 1, true, true, false));
            Assert.IsNull(ExploreHandoverFlow.AfterSignIn(null, 1, true, true, false));

            var services = File.ReadAllText(Path.Combine(Project, "Scripts/Core/AppServices.cs"));
            StringAssert.Contains("auth.PasswordSignIn += () => PendingExploreHandover = ExploreHandoverFlow.AfterSignIn(Explore", services,
                "after every login and email verification");
        }

        // ---- Texts (en + gu) and privacy ----

        static readonly string[] NewKeys =
        {
            "details.title", "details.subtitle", "details.parent_subtitle", "details.first_name", "details.last_name",
            "details.private_hint", "details.gender", "gender.male", "gender.female", "gender.prefer_not_to_say",
            "validation.name_required", "validation.name_length", "validation.name_chars", "validation.name_letter",
            "validation.gender", "reward.amount", "reward.title", "reward.subtitle", "sparks.count",
        };

        [Test]
        public void NewTexts_ExistInEnglishAndGujarati()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            foreach (var key in NewKeys)
            {
                Assert.IsTrue(en.TryGetValue(key, out var e) && e.Trim().Length > 0, "en: " + key);
                Assert.IsTrue(gu.TryGetValue(key, out var g) && g.Trim().Length > 0, "gu: " + key);
                if (key != "validation.name_chars" && key != "validation.name_length" && key != "reward.amount")
                    Assert.IsTrue(g.Any(c => c >= '઀' && c <= '૿'), "gu should be Gujarati: " + key);
            }
            Assert.AreEqual("+{0}", en["reward.amount"]);
            StringAssert.Contains("{0}", gu["reward.amount"]);
            StringAssert.Contains("{0}", en["reward.title"]);
            StringAssert.Contains("{0}", gu["reward.title"]);
            StringAssert.Contains("{0}", gu["sparks.count"]);
            Assert.AreEqual("Private — only your username is shown to others.", en["details.private_hint"]);
        }

        [Test]
        public void SignupDetails_NeverPrintTheirValues()
        {
            var d = new SignupDetails { FirstName = "Meera", LastName = "Patel", Gender = "female" };
            StringAssert.DoesNotContain("Meera", d.ToString());
            StringAssert.DoesNotContain("female", $"{d}");
        }

        [Test]
        public void NoLogLine_PrintsNamesGenderDobEmailOrPassword()
        {
            var risky = new Regex(@"(Debug\.Log\w*|BootLog\.\w+|Console\.Write\w*)\(.*(firstName|lastName|FirstName|LastName|gender|Gender|details|Details|dob|email|password)",
                RegexOptions.IgnoreCase);
            foreach (var file in Directory.GetFiles(Path.Combine(Project, "Scripts"), "*.cs", SearchOption.AllDirectories))
            foreach (var line in File.ReadAllLines(file))
                Assert.IsFalse(risky.IsMatch(line), $"{Path.GetFileName(file)} may log personal data: {line.Trim()}");
        }

        [Test]
        public void SignupDetails_AreNeverStoredOnTheDevice()
        {
            foreach (var file in Directory.GetFiles(Path.Combine(Project, "Scripts"), "*.cs", SearchOption.AllDirectories))
            foreach (var line in File.ReadAllLines(file))
                if (Regex.IsMatch(line, @"\.(Set|SetString)\(") && Regex.IsMatch(line, "firstName|lastName|gender|SignupDetails", RegexOptions.IgnoreCase))
                    Assert.Fail($"{Path.GetFileName(file)} may store sign-up details: {line.Trim()}");
        }
    }
}
