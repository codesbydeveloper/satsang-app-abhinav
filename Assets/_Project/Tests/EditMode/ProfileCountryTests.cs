using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using SatsangSpark.UI.Screens;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Startup flow Steps D + E (client change, Oct 2026): Profile setup order with Country / region and Language
    /// preference, the country list (device default, pinned, search, validation, en + gu names), country in Add child /
    /// Edit child / Settings, and Login "Remember me".
    /// </summary>
    public class ProfileCountryTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(Source($"Localization/{lang}.json")).Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        [TearDown]
        public void TearDown() => Loc.Reset();

        static void LoadBothLanguages()
        {
            Loc.Load(Loc.English, Source("Localization/en.json"));
            Loc.Load(Loc.Gujarati, Source("Localization/gu.json"));
            Loc.SetLanguage(Loc.English);
        }

        // ---- Profile setup order (Sign Up steps 3–4 since 3 Nov 2026) ----

        [Test]
        public void ProfileSetup_Order_PreferencesThenFinish()
        {
            // 21 Nov 2026: Just me answers "Loyadham Online Classes" between Preferences and Finish; a parent skips it.
            CollectionAssert.AreEqual(new[] { SetupStep.Preferences, SetupStep.Student, SetupStep.Finish }, ProfileSetupFlow.Order);
            CollectionAssert.AreEqual(new[] { SetupStep.Preferences, SetupStep.Finish }, ProfileSetupFlow.StepsFor(parent: true));
            Assert.AreEqual(SetupStep.Student, ProfileSetupFlow.Next(SetupStep.Preferences));
            Assert.AreEqual(SetupStep.Finish, ProfileSetupFlow.Next(SetupStep.Student));
            Assert.AreEqual(SetupStep.Finish, ProfileSetupFlow.Next(SetupStep.Preferences, parent: true));
            Assert.IsNull(ProfileSetupFlow.Next(SetupStep.Finish), "Finish creates the profile → Congratulations → Home");
            Assert.IsNull(ProfileSetupFlow.Previous(SetupStep.Preferences), "Back on step 3 asks to log out");
            Assert.AreEqual(SetupStep.Student, ProfileSetupFlow.Previous(SetupStep.Finish));
            Assert.AreEqual(SetupStep.Preferences, ProfileSetupFlow.Previous(SetupStep.Student));
            Assert.AreEqual(SetupStep.Preferences, ProfileSetupFlow.Previous(SetupStep.Finish, parent: true));
            Assert.AreEqual(SignupStep.Preferences, ProfileSetupFlow.ToSignupStep(SetupStep.Preferences));
            Assert.AreEqual(3, SignupProgress.Number(SignupFlow.JustMe, ProfileSetupFlow.ToSignupStep(SetupStep.Preferences)));
            Assert.AreEqual(4, SignupProgress.Number(SignupFlow.JustMe, ProfileSetupFlow.ToSignupStep(SetupStep.Student)));
            Assert.AreEqual(5, SignupProgress.Number(SignupFlow.JustMe, ProfileSetupFlow.ToSignupStep(SetupStep.Finish)));
            Assert.AreEqual(4, SignupProgress.Number(SignupFlow.Parent, ProfileSetupFlow.ToSignupStep(SetupStep.Finish)));
            Assert.AreEqual(0, SignupProgress.Number(SignupFlow.Parent, ProfileSetupFlow.ToSignupStep(SetupStep.Student)), "never shown to a parent");
            Assert.AreEqual(3, ProfileSetupScreen.Steps);
        }

        [Test]
        public void ProfileSetup_Uxml_HasTheStepsInThatOrder()
        {
            var uxml = Source("UI/Resources/Screens/ProfileSetup.uxml");
            var positions = new[] { "step-preferences", "path-section", "content-language-section", "country-section", "step-finish",
                    "username-section", "avatar-section", "referral-section", "finish-button" }
                .Select(n => uxml.IndexOf($"name=\"{n}\"")).ToArray();
            Assert.IsTrue(positions.All(p => p >= 0), "every part exists");
            CollectionAssert.IsOrdered(positions);
            foreach (var i in new[] { 3, 4 }) StringAssert.Contains($"name=\"step-label-{i}\"", uxml);
            StringAssert.Contains("name=\"country-field\"", uxml);
            StringAssert.Contains("#country.private_hint", uxml);
            StringAssert.Contains("name=\"choice-en\"", uxml);
            StringAssert.Contains("name=\"choice-gu\"", uxml);
            StringAssert.DoesNotContain("DropdownField", uxml);
        }

        [Test]
        public void ProfileSetup_ContinueNeedsEachAnswer_CountryIsAlwaysSent()
        {
            Assert.IsFalse(ProfileSetupFlow.PreferencesDone(false, "satsang", "en", null), "no country yet: pick one");
            Assert.IsFalse(ProfileSetupFlow.PreferencesDone(false, "satsang", "en", "UK"), "not an ISO code");
            Assert.IsFalse(ProfileSetupFlow.PreferencesDone(false, null, "en", "IN"), "no path yet");
            Assert.IsTrue(ProfileSetupFlow.PreferencesDone(false, "satsang", "gu", "IN"));
            Assert.IsTrue(ProfileSetupFlow.PreferencesDone(true, null, null, null), "a parent: only the app language");
            Assert.IsFalse(ProfileSetupFlow.ReadyToCreate(true, null, 3, "en", "satsang"), "the country is always sent");
            Assert.IsFalse(ProfileSetupFlow.ReadyToCreate(true, "US", null, "en", "satsang"), "no avatar");
            Assert.IsFalse(ProfileSetupFlow.ReadyToCreate(false, "US", 3, "en", "satsang"), "no username");
            Assert.IsTrue(ProfileSetupFlow.ReadyToCreate(true, "US", 3, "en", "satsang"));

            var request = JObject.Parse(JsonConvert.SerializeObject(new CreateProfileRequest { username = "lotus_star", avatarId = 3, mode = "satsang", country = "IN" }));
            Assert.AreEqual("IN", (string)request["country"]);
            StringAssert.Contains("setup.Country", Source("Scripts/UI/Screens/NewProfile.cs"), "sent with POST /me/profile");
        }

        // ---- Country list ----

        [Test]
        public void Countries_AreThe249IsoCodes_SameAsTheBackend()
        {
            Assert.AreEqual(249, Countries.Codes.Count);
            Assert.AreEqual(249, Countries.Codes.Distinct().Count());
            Assert.IsTrue(Countries.Codes.All(c => Regex.IsMatch(c, "^[A-Z]{2}$")));
            CollectionAssert.IsOrdered(Countries.Codes);
            foreach (var c in new[] { "IN", "US", "GB", "CA", "AU", "KE", "AE", "NZ" }) Assert.IsTrue(Countries.IsValid(c), c);
            foreach (var c in new[] { "UK", "XK", "EU", "in", "IND", "", null }) Assert.IsFalse(Countries.IsValid(c), c ?? "null");
        }

        [Test]
        public void Countries_PinnedAtTheTop_IndiaUsaUkCanadaAustralia()
        {
            CollectionAssert.AreEqual(new[] { "IN", "US", "GB", "CA", "AU" }, Countries.Pinned);
            CollectionAssert.AreEqual(new[] { "KE", "IN", "US", "GB", "CA", "AU" }, Countries.TopGroup("KE"), "the device country first when not pinned");
            CollectionAssert.AreEqual(Countries.Pinned, Countries.TopGroup("GB"), "a pinned device country is not repeated");
            CollectionAssert.AreEqual(Countries.Pinned, Countries.TopGroup(null));
        }

        [TestCase("IN", "IN")]
        [TestCase("in", "IN")]
        [TestCase("en-IN", "IN")]
        [TestCase("en_GB", "GB")]
        [TestCase("gu-IN", "IN")]
        [TestCase("UK", "GB")]
        [TestCase(" us ", "US")]
        [TestCase("XK", null)]
        [TestCase("419", null)]
        [TestCase("en", null)]
        [TestCase("", null)]
        [TestCase(null, null)]
        public void Countries_DefaultFromTheDeviceRegion(string region, string expected) => Assert.AreEqual(expected, Countries.FromRegion(region));

        [TestCase("gu-IN", "IN")]
        [TestCase("en_US", "US")]
        [TestCase("gu", null)]   // a language: not Guam
        [TestCase("it", null)]   // not Italy
        [TestCase("", null)]
        public void Countries_FromACultureName_NeedsARegionPart(string culture, string expected) => Assert.AreEqual(expected, Countries.FromCulture(culture));

        [Test]
        public void Countries_Search_FindsLocalAndEnglishNamesCodesAndShortNames()
        {
            LoadBothLanguages();
            bool Find(string code, string q) => Countries.Matches(code, q, Loc.Get(Countries.NameKey(code)), Loc.GetIn(Loc.English, Countries.NameKey(code)));
            Assert.IsTrue(Find("IN", ""), "an empty search shows everything");
            Assert.IsTrue(Find("IN", "ind"));
            Assert.IsTrue(Find("IN", "  INDIA "));
            Assert.IsTrue(Find("US", "usa"));
            Assert.IsTrue(Find("US", "america"));
            Assert.IsTrue(Find("GB", "uk"));
            Assert.IsTrue(Find("GB", "england"));
            Assert.IsTrue(Find("CI", "cote"), "Latin accents are ignored");
            Assert.IsTrue(Find("AX", "aland"));
            Assert.IsTrue(Find("CA", "ca"), "the code");
            Assert.IsFalse(Find("CA", "india"));

            Loc.SetLanguage(Loc.Gujarati);
            Assert.IsTrue(Find("IN", "ભારત"), "the Gujarati name");
            Assert.IsTrue(Find("IN", "ભાર"));
            Assert.IsTrue(Find("IN", "india"), "the English name works in Gujarati too");
            Assert.IsFalse(Find("US", "ભારત"));
        }

        [Test]
        public void Countries_SortedByTheShownName()
        {
            LoadBothLanguages();
            var en = Countries.Sorted(c => Loc.GetIn(Loc.English, Countries.NameKey(c)));
            Assert.AreEqual(249, en.Count);
            Assert.AreEqual("AF", en[0], "Afghanistan first");
            Assert.AreEqual("AX", en[1], "Åland sorts as Aland");
            Assert.AreEqual("ZW", en[248]);
            var gu = Countries.Sorted(c => Loc.GetIn(Loc.Gujarati, Countries.NameKey(c)));
            CollectionAssert.AreEquivalent(Countries.Codes, gu);
        }

        [Test]
        public void CountryNames_InEnglishAndGujarati_ForEveryCode()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            foreach (var code in Countries.Codes)
            {
                var key = Countries.NameKey(code);
                Assert.IsTrue(en.ContainsKey(key) && en[key].Length > 0, "en " + key);
                Assert.IsTrue(gu.ContainsKey(key) && gu[key].Length > 0, "gu " + key);
                Assert.IsTrue(gu[key].Any(ch => ch >= '઀' && ch <= '૿'), "Gujarati script: " + key);
            }
            var extra = en.Keys.Where(k => Regex.IsMatch(k, @"^country\.[A-Z]{2}$") && !Countries.IsValid(k.Substring(8))).ToList();
            Assert.IsEmpty(extra, "a name for a code the API refuses");
            foreach (var key in new[] { "country.field_label", "country.placeholder", "country.private_hint", "country.picker_title",
                         "country.search_placeholder", "country.suggested", "country.all", "country.no_match", "country.saved",
                         "profile_setup.country_title", "profile_setup.language_title", "profile_setup.language_hint",
                         "add_child.country_title", "add_child.language_title", "add_child.language_hint",
                         "edit_child.country", "settings.country", "settings.country_none", "login.remember_me" })
            {
                Assert.IsTrue(en.ContainsKey(key), "en " + key);
                Assert.IsTrue(gu.ContainsKey(key), "gu " + key);
            }
            Assert.AreEqual("Private — used for age rules and local content.", en["country.private_hint"]);
        }

        [Test]
        public void CountryPicker_IsThemed_SearchableAndUsedEverywhere()
        {
            var uxml = Source("UI/Resources/Screens/CountryPicker.uxml");
            StringAssert.Contains("name=\"search\"", uxml);
            StringAssert.Contains("name=\"top-group\"", uxml);
            StringAssert.Contains("name=\"all-group\"", uxml);
            StringAssert.DoesNotContain("DropdownField", uxml);
            StringAssert.DoesNotContain("<ui:ListView", uxml, "settings-style rows, not a desktop list");
            foreach (var screen in new[] { "ProfileSetupScreen", "AddChildScreen", "EditChildScreen", "SettingsScreen" })
                StringAssert.Contains("new CountryPickerScreen(", Source($"Scripts/UI/Screens/{screen}.cs"), screen);
            StringAssert.Contains("DeviceRegion.Country()", Source("Scripts/UI/Screens/ProfileSetupScreen.cs"), "pre-selected from the device");
            StringAssert.Contains("DeviceRegion.Country()", Source("Scripts/UI/Screens/AddChildScreen.cs"));
        }

        // ---- Continue state (phone test 29 Oct 2026: Continue stayed disabled on the Language step and after Back) ----

        static readonly SetupStep[] AllSteps = { SetupStep.Preferences, SetupStep.Finish };

        /// <summary>A checker whose debounce never ends unless released: like a hidden username field on a phone.</summary>
        static UsernameChecker StuckChecker(List<TaskCompletionSource<bool>> pauses, List<string> calls) =>
            new UsernameChecker(name =>
            {
                calls.Add(name);
                return Task.FromResult(new UsernameCheck { available = true });
            }, _ =>
            {
                var t = new TaskCompletionSource<bool>();
                pauses.Add(t);
                return t.Task;
            });

        static UsernameChecker AvailableChecker(string name, List<TaskCompletionSource<bool>> pauses, List<string> calls)
        {
            var c = StuckChecker(pauses, calls);
            var update = c.Update(name);
            pauses[0].SetResult(true);
            update.GetAwaiter().GetResult();
            Assert.AreEqual(UsernameState.Available, c.State);
            return c;
        }

        /// <summary>Steps 3–4 answered as the screen stores them: the username from step 2, the device country, …</summary>
        static SetupAnswers Answered(string country = "IN", int? avatar = 7, string language = null, string mode = "satsang")
        {
            var a = new SetupAnswers();
            a.AcceptUsername("radha_7");
            a.SetCountry(country);
            a.SetAvatar(avatar);
            a.SetLanguage(language ?? Loc.Language);
            a.SetMode(mode);
            return a;
        }

        [Test]
        public void ContinueState_PreselectedLanguageAndDeviceCountry_CountAsAnswers()
        {
            LoadBothLanguages();
            Assert.IsTrue(Answered().CanContinue(SetupStep.Preferences), "nothing tapped but the path: the app language counts");
            Assert.IsTrue(Answered(language: Loc.Gujarati).CanContinue(SetupStep.Preferences));
            Assert.IsTrue(Answered(country: Countries.FromRegion("IN")).CanContinue(SetupStep.Preferences), "the device country counts");
            Assert.IsFalse(Answered(mode: null).CanContinue(SetupStep.Preferences), "the path is asked");
        }

        [Test]
        public void ContinueState_SameNameAgain_KeepsTheAnswer_NoNewCheck()
        {
            var pauses = new List<TaskCompletionSource<bool>>();
            var calls = new List<string>();
            var c = AvailableChecker("radha_7", pauses, calls);
            // The keyboard re-sends its text after it closed (Samsung), maybe with a trailing space.
            var again = c.Update("radha_7 ");
            Assert.IsTrue(again.IsCompleted, "no new pause or request for the same name");
            Assert.AreEqual(UsernameState.Available, c.State);
            Assert.AreEqual(1, pauses.Count);
            CollectionAssert.AreEqual(new[] { "radha_7" }, calls);
            // A really different name is still checked.
            c.Update("radha_8");
            Assert.AreEqual(UsernameState.Waiting, c.State);
        }

        [Test]
        public void ContinueState_BackAndForward_KeepsContinueEnabled()
        {
            LoadBothLanguages();
            var answers = Answered();
            foreach (var shown in new[] { SetupStep.Preferences, SetupStep.Finish, SetupStep.Preferences, SetupStep.Finish })
                Assert.IsTrue(answers.CanContinue(shown), $"Continue / Finish on {shown}");

            // Add child keeps its own username step: a re-check of the accepted name (Waiting / Checking) never disables it.
            const string accepted = "radha_7";
            foreach (var state in new[] { UsernameState.Waiting, UsernameState.Checking })
                Assert.IsTrue(ProfileSetupFlow.UsernameAnswered(false, state, accepted, "radha_7"), state.ToString());
            Assert.IsFalse(ProfileSetupFlow.UsernameAnswered(false, UsernameState.Taken, accepted, "radha_7"));
            Assert.IsFalse(ProfileSetupFlow.UsernameAnswered(false, UsernameState.Waiting, accepted, "radha_8"));
            Assert.IsFalse(ProfileSetupFlow.UsernameAnswered(false, UsernameState.Waiting, null, "radha_7"), "not accepted yet");

            Assert.IsFalse(Answered(country: null).CanContinue(SetupStep.Preferences), "no country");
            Assert.IsFalse(Answered(avatar: null).CanContinue(SetupStep.Finish), "no avatar");
            Assert.IsTrue(Answered(avatar: null).CanContinue(SetupStep.Preferences), "the avatar is not needed before its step");
        }

        [Test]
        public void ContinueState_LanguageSwitch_KeepsItEnabled()
        {
            LoadBothLanguages();
            var c = AvailableChecker("radha_7", new List<TaskCompletionSource<bool>>(), new List<string>());
            var answers = Answered();
            new UserSettings(new MemoryStore(), new FakeAccount()).SetLanguage(Loc.Gujarati);
            Assert.AreEqual(Loc.Gujarati, Loc.Language);
            foreach (var step in AllSteps)
                Assert.IsTrue(answers.CanContinue(step), $"Gujarati: {step}");
            Loc.SetLanguage(Loc.English);
            foreach (var step in AllSteps)
                Assert.IsTrue(answers.CanContinue(step), $"English again: {step}");
            Assert.AreEqual(UsernameState.Available, c.State, "a language switch never re-checks the name");
        }

        [Test]
        public void ContinueState_EveryStepScreen_RecomputesOnShowStepChangeAndLanguage()
        {
            foreach (var screen in new[] { "ProfileSetupScreen", "AddChildScreen", "ExploreSetupScreen" })
            {
                var code = Source($"Scripts/UI/Screens/{screen}.cs");
                StringAssert.IsMatch(@"override void OnShow\(\)\s*\{[^}]*UpdateState\(\);", code, $"{screen}: on show (also back from a pushed screen)");
                StringAssert.IsMatch(@"UiFade\.In\(to[^;]*;[\s\S]{0,300}UpdateState\(\);[^\n]*\n\s*\}, to:", code, $"{screen}: once the step is on screen (forward and back)");
                StringAssert.IsMatch(@"Loc\.LanguageChanged \+= (UpdateState|OnLanguageChanged)", code, $"{screen}: after a language switch");
                StringAssert.IsMatch(@"Loc\.LanguageChanged -= (UpdateState|OnLanguageChanged)", code, $"{screen}: unsubscribed");
            }
            var setup = Source("Scripts/UI/Screens/ProfileSetupScreen.cs");
            StringAssert.Contains("Answers.CanContinue(", setup);
            StringAssert.Contains("Answers.SetLanguage(Loc.Language)", setup, "the pre-selected language counts");
            StringAssert.Contains("Answers.AcceptUsername(username.Value)", setup);
            StringAssert.Contains("ProfileSetupFlow.UsernameAnswered", Source("Scripts/UI/Screens/AddChildScreen.cs"));
        }

        // ---- Language preference ----

        [Test]
        public void SettingsLanguage_SwitchesTheAppAtOnce_ButTheSetupStepIsTheContentLanguage()
        {
            LoadBothLanguages();
            var settings = new UserSettings(new MemoryStore(), new FakeAccount());
            var task = settings.SetLanguage(Loc.Gujarati);
            Assert.AreEqual(Loc.Gujarati, Loc.Language, "before anything is awaited");
            Assert.IsTrue(task.IsCompleted, "logged out: nothing to send");

            var code = Source("Scripts/UI/Screens/ProfileSetupScreen.cs");
            StringAssert.DoesNotContain("App.Settings.SetLanguage(lang)", code.Substring(0, code.IndexOf("appLanguage.Changed")),
                "3 Nov 2026: the setup step is the Content Language; the menus stay (only a parent's app-language cards switch them)");
            StringAssert.Contains("setup.ContentLanguage", Source("Scripts/UI/Screens/NewProfile.cs"), "sent as contentLanguage with POST /me/profile");
            StringAssert.Contains("Answers.SetLanguage(Loc.Language)", code, "pre-selected from the current app language");
            StringAssert.DoesNotContain("LanguageToApply", Source("Scripts/UI/Screens/ModeScreen.cs"), "the Explore language no longer overrides the choice");
        }

        [Test]
        public void AddChild_HasCountryAndLanguageSteps_TheParentsAppDoesNotSwitch()
        {
            Assert.AreEqual(4, AddChildScreen.Steps);   // + Loyadham Online Classes (21 Nov 2026)
            var uxml = Source("UI/Resources/Screens/AddChild.uxml");
            var order = new[] { "name=\"username\"", "name=\"birthday-field\"", "name=\"country-field\"", "name=\"choice-en\"", "name=\"choice-sanatan\"", "name=\"student-yes\"", "name=\"avatar-grid\"", "name=\"consent\"" }
                .Select(s => uxml.IndexOf(s)).ToArray();
            Assert.IsTrue(order.All(p => p >= 0));
            CollectionAssert.IsOrdered(order, "Username + Birthday → Country + Content language + Path → Online Classes → Avatar + consent");
            for (int i = 1; i <= AddChildScreen.Steps; i++) StringAssert.Contains($"name=\"step-{i}\"", uxml);
            StringAssert.DoesNotContain("name=\"step-5\"", uxml, "no Welcome step since 18 Nov 2026: every child ends on Congratulations");
            // Country and the child's Content Language are asked on step 2 (Preferences), before the avatar step.
            int step2 = uxml.IndexOf("name=\"step-2\""), step3 = uxml.IndexOf("name=\"step-3\"");
            foreach (var part in new[] { "name=\"country-field\"", "name=\"choice-en\"", "name=\"choice-gu\"" })
            {
                int at = uxml.IndexOf(part);
                Assert.IsTrue(at > step2 && at < step3, part + " on step 2 (Preferences)");
            }
            var code = Source("Scripts/UI/Screens/AddChildScreen.cs");
            StringAssert.Contains("country = country.Value", code, "sent with POST /profiles");
            StringAssert.Contains("contentLanguage = childLanguage", code, "3 Nov 2026: the child's Content Language");
            StringAssert.DoesNotContain("SetLanguage", code, "the child's language never switches the parent's app");

            var request = JObject.Parse(JsonConvert.SerializeObject(new AddChildRequest { username = "kid", avatarId = 2, dob = "2018-01-01", country = "US", contentLanguage = "gu", parentalConsent = true }));
            Assert.AreEqual("US", (string)request["country"]);
            Assert.AreEqual("gu", (string)request["contentLanguage"]);
            Assert.IsFalse(request.ContainsKey("language"), "the child's app language starts as the parent's (server default)");
        }

        [Test]
        public void EditChild_SendsTheCountryOnlyWhenChanged()
        {
            var child = new ProfileView { id = 7, username = "kid_aaa", avatarId = 2, language = "en", mode = "satsang", country = "IN", isChild = true };
            Assert.IsNull(ChildEdits.Diff(child, "kid_aaa", 2, "satsang", "en", "IN"), "nothing changed");
            Assert.AreEqual("GB", ChildEdits.Diff(child, "kid_aaa", 2, "satsang", "en", "GB").country);
            Assert.IsNull(ChildEdits.Diff(child, "kid_aaa", 2, "satsang", "en", "UK"), "an invalid code is never sent");
            var json = JsonConvert.SerializeObject(ChildEdits.Diff(child, "kid_aaa", 3, "satsang", "en", "IN"));
            StringAssert.DoesNotContain("country", json, "unchanged fields are not sent");
            StringAssert.Contains("name=\"country-field\"", Source("UI/Resources/Screens/EditChild.uxml"));
        }

        // ---- Settings ----

        [Test]
        public void Settings_CountryRow_ForIndependentAccountsOnly()
        {
            Assert.IsTrue(SettingsAccess.ShowsCountry(isParent: false));
            Assert.IsFalse(SettingsAccess.ShowsCountry(isParent: true), "a child's country: Edit child in the parent area (PIN)");
            StringAssert.Contains("name=\"country-row\"", Source("UI/Resources/Screens/Settings.uxml"));
        }

        [Test]
        public void Settings_SetCountry_SavesOnTheServer_NeverOnTheDevice()
        {
            var store = new MemoryStore();
            var account = new FakeAccount
            {
                Current = new AuthResponse { activeProfileId = 5, profiles = new List<ProfileView> { new ProfileView { id = 5, country = "IN" } } },
            };
            var settings = new UserSettings(store, account);
            Assert.AreEqual("IN", settings.Country);
            Assert.AreEqual(SaveResult.Saved, settings.SetCountry("GB").Result);
            Assert.AreEqual(5, account.PatchedId);
            Assert.AreEqual("GB", account.Patch.country);
            Assert.IsNull(account.Patch.language);
            Assert.IsEmpty(store.Values, "private: nothing in plain device storage");

            account.Fail = new ApiException(0, "NETWORK", "offline");
            Assert.Throws<ApiException>(() => settings.SetCountry("US").GetAwaiter().GetResult(), "offline: the caller keeps the old value");
            Assert.IsEmpty(store.Values, "never queued");
            Assert.Throws<System.ArgumentException>(() => settings.SetCountry("UK").GetAwaiter().GetResult());
            Assert.AreEqual(SaveResult.NoProfile, new UserSettings(store, new FakeAccount()).SetCountry("US").Result);
        }

        // ---- Remember me ----

        [Test]
        public void RememberMe_On_KeepsTheSessionAfterARestart()
        {
            var secure = new MemorySecureStore();
            var tokens = new SecureTokenStore(secure) { Persist = true, AccessToken = "a", RefreshToken = "r1" };
            Assert.AreEqual("r1", secure.Get(SecureTokenStore.RefreshKey));
            Assert.AreEqual("r1", new SecureTokenStore(secure).RefreshToken, "restart: resumed");
            Assert.IsTrue(LoginScreen.RememberByDefault, "on by default");
        }

        [Test]
        public void RememberMe_Off_OnlyWhileTheAppRuns_NextStartGoesToWelcome()
        {
            var secure = new MemorySecureStore();
            var tokens = new SecureTokenStore(secure) { Persist = false, AccessToken = "a", RefreshToken = "r1" };
            Assert.AreEqual("r1", tokens.RefreshToken, "the session works while the app runs");
            Assert.IsEmpty(secure.Values, "never written to storage");
            tokens.RefreshToken = "r2";   // rotated by a refresh
            Assert.AreEqual("r2", tokens.RefreshToken);
            Assert.IsEmpty(secure.Values, "rotated tokens are not stored either");
            Assert.IsNull(new SecureTokenStore(secure).RefreshToken, "next start: no session → Welcome");
        }

        [Test]
        public void RememberMe_Off_ClearsAStoredRefreshToken()
        {
            var secure = new MemorySecureStore();
            var old = new SecureTokenStore(secure) { RefreshToken = "old" };
            Assert.AreEqual("old", secure.Get(SecureTokenStore.RefreshKey));
            var tokens = new SecureTokenStore(secure);
            tokens.Persist = false;
            Assert.IsNull(secure.Get(SecureTokenStore.RefreshKey), "the stored refresh token is cleared at once");
            tokens.Persist = true;
            tokens.RefreshToken = "new";
            Assert.AreEqual("new", secure.Get(SecureTokenStore.RefreshKey), "remembering again stores it");
            tokens.Clear();
            Assert.IsEmpty(secure.Values);
        }

        [Test]
        public void RememberMe_IsAThemedSwitch_PasswordNeverStored()
        {
            var uxml = Source("UI/Resources/Screens/Login.uxml");
            StringAssert.Contains("name=\"remember-me\" class=\"switch-row", uxml);
            StringAssert.Contains("#login.remember_me", uxml);
            StringAssert.DoesNotContain("<ui:Toggle", uxml);
            var login = Source("Scripts/UI/Screens/LoginScreen.cs");
            StringAssert.Contains("new SwitchControl(Root, \"remember-me\", memory?.RememberMe ?? RememberByDefault)", login);   // 21 Nov 2026: remembered
            StringAssert.Contains("App.Auth.Login(address, password.Value, keep)", login);
            var auth = Source("Scripts/Networking/AuthService.cs");
            StringAssert.Contains("api.Tokens.Persist = remember;", auth);
            foreach (var file in new[] { "Scripts/Networking/TokenStore.cs", "Scripts/Networking/AuthService.cs", "Scripts/UI/Screens/LoginScreen.cs" })
                Assert.IsFalse(Regex.IsMatch(Source(file), @"(secure|store|PlayerPrefs)\.Set\([^)]*password", RegexOptions.IgnoreCase), file + ": the password is never stored");
            StringAssert.Contains("ForgotPasswordScreen", login, "Forgot password unchanged");
        }

        // ---- Privacy ----

        [Test]
        public void NothingPersonalIsLogged_CountryNeverInALogLine()
        {
            var log = new Regex(@"(Debug\.Log\w*|BootLog\.\w+)\(([^;]*)\);");
            foreach (var file in new[]
                     {
                         "Scripts/Core/Countries.cs", "Scripts/Core/UserSettings.cs", "Scripts/UI/CountryField.cs",
                         "Scripts/UI/Screens/CountryPickerScreen.cs", "Scripts/UI/Screens/ProfileSetupScreen.cs",
                         "Scripts/UI/Screens/AddChildScreen.cs", "Scripts/UI/Screens/EditChildScreen.cs",
                         "Scripts/UI/Screens/SettingsScreen.cs", "Scripts/UI/Screens/ModeScreen.cs", "Scripts/UI/Screens/LoginScreen.cs",
                         "Scripts/Networking/TokenStore.cs", "Scripts/Networking/AuthService.cs",
                     })
            foreach (Match m in log.Matches(Source(file)))
            {
                var args = m.Groups[2].Value;
                Assert.IsFalse(Regex.IsMatch(args, @"country|Country|\bcode\b|Value|password|Username|token", RegexOptions.None),
                    $"{Path.GetFileName(file)} logs a personal value: {m.Value}");
            }
        }

        class FakeAccount : IAccountApi
        {
            public AuthResponse Current { get; set; }
            public ProfilePatch Patch;
            public long PatchedId;
            public ApiException Fail;

            public Task<ProfileView> UpdateProfile(long id, ProfilePatch patch)
            {
                if (Fail != null) return Task.FromException<ProfileView>(Fail);
                PatchedId = id;
                Patch = patch;
                return Task.FromResult<ProfileView>(null);
            }

            public Task<AccountView> UpdateAccount(AccountPatch patch) => Task.FromResult<AccountView>(null);
        }
    }
}
