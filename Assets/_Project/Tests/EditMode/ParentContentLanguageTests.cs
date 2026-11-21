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
using SatsangSpark.UI.Screens;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Phone test 3 Nov 2026: the Content language in the parent flow. (1) Add child asks it right after Country,
    /// (2) Edit child edits it and each child card shows it, (3) Settings for a parent, (4) parent step 4 text.
    /// </summary>
    public class ParentContentLanguageTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(Source($"Localization/{lang}.json")).Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        // ---- (1) Add child in 3 steps: About your child → Preferences → Avatar & finish ----

        [Test]
        public void AddChild_FourSteps_LikeSignUp()
        {
            // 21 Nov 2026: step 3 "Loyadham Online Classes" for each child; Avatar & finish is step 4.
            Assert.AreEqual(4, AddChildScreen.Steps);
            Assert.AreEqual(4, SignupProgress.Count(SignupFlow.AddChild), "Step X of 4");
            Assert.AreEqual(1, SignupProgress.Number(SignupFlow.AddChild, SignupStep.AboutYou));
            Assert.AreEqual(2, SignupProgress.Number(SignupFlow.AddChild, SignupStep.Preferences));
            Assert.AreEqual(3, SignupProgress.Number(SignupFlow.AddChild, SignupStep.Student));
            Assert.AreEqual(4, SignupProgress.Number(SignupFlow.AddChild, SignupStep.Finish));

            var code = Source("Scripts/UI/Screens/AddChildScreen.cs");
            StringAssert.Contains("const int AboutStep = 1, PreferencesStep = 2, StudentStep = 3, FinishStep = 4;", code,
                "the step numbers of the screen are the ones \"Step X of 4\" shows");
            StringAssert.Contains("childLanguage = App.Settings.Language;", code, "pre-selected from the parent's app language");
        }

        static string StepOf(string uxml, int step)
        {
            int start = uxml.IndexOf($"name=\"step-{step}\""), end = uxml.IndexOf($"name=\"step-{step + 1}\"");
            Assert.That(start, Is.GreaterThan(0), "step-" + step);
            return end < 0 ? uxml.Substring(start) : uxml.Substring(start, end - start);
        }

        [Test]
        public void AddChild_EachStepHoldsItsFields()
        {
            var uxml = Source("UI/Resources/Screens/AddChild.uxml");
            var about = StepOf(uxml, 1);
            foreach (var part in new[] { "name=\"step-label-1\"", "#add_child.about_title", "name=\"username\"", "#add_child.rule_no_real_name", "name=\"birthday-field\"", "name=\"next-1\"" })
                StringAssert.Contains(part, about, "step 1: " + part);
            var prefs = StepOf(uxml, 2);
            foreach (var part in new[] { "name=\"step-label-2\"", "#add_child.preferences_title", "name=\"country-field\"", "#add_child.language_title", "name=\"choice-en\"", "name=\"choice-gu\"", "name=\"choice-sanatan\"", "name=\"choice-satsang\"", "name=\"next-2\"" })
                StringAssert.Contains(part, prefs, "step 2: " + part);
            var student = StepOf(uxml, 3);
            foreach (var part in new[] { "name=\"step-label-3\"", "name=\"student-title\"", "name=\"student-yes\"", "name=\"student-no\"", "name=\"student-follow-up\"", "name=\"next-3\"" })
                StringAssert.Contains(part, student, "step 3: " + part);
            var finish = StepOf(uxml, 4);
            foreach (var part in new[] { "name=\"step-label-4\"", "#add_child.finish_title", "name=\"avatar-grid\"", "name=\"consent\"", "name=\"create-button\"" })
                StringAssert.Contains(part, finish, "step 4: " + part);
            StringAssert.DoesNotContain("name=\"step-5\"", uxml, "no Welcome step: every child ends on Congratulations (18 Nov 2026)");
            StringAssert.DoesNotContain("done-slot", uxml);
            for (int i = 5; i <= 7; i++) StringAssert.DoesNotContain($"step-label-{i}", uxml);

            Assert.AreEqual("Please don't use your child's real name.", LocFile("en")["add_child.rule_no_real_name"]);
            foreach (var key in new[] { "add_child.about_title", "add_child.preferences_title", "add_child.preferences_hint", "add_child.finish_title" })
                foreach (var lang in new[] { "en", "gu" })
                    Assert.IsFalse(string.IsNullOrWhiteSpace(LocFile(lang)[key]), $"{lang} {key}");
        }

        [Test]
        public void AddChild_ContinueOnlyWhenTheStepIsValid_AndTheChildSafetyRulesStay()
        {
            var code = Source("Scripts/UI/Screens/AddChildScreen.cs");
            StringAssert.Contains("bool AboutDone => UsernameOk && dob.HasValue;", code, "step 1: checked username + birthday");
            StringAssert.Contains("bool PreferencesDone => Countries.IsValid(country.Value) && childLanguage != null && path.Selected != null;", code);
            StringAssert.Contains("next1.SetEnabled(AboutDone)", code);
            StringAssert.Contains("next2.SetEnabled(PreferencesDone)", code);
            // 21 Nov 2026: step 3 (Loyadham Online Classes) needs a complete answer too; consent is still required.
            StringAssert.Contains("bool StudentDone => student != null && student.Answer.IsComplete;", code);
            StringAssert.Contains("next3?.SetEnabled(StudentDone)", code);
            StringAssert.Contains("create.SetEnabled(AboutDone && PreferencesDone && StudentDone && avatars.Selected.HasValue && consent.Value)", code, "consent is required");
            StringAssert.Contains("case StudentStep when !AboutDone || !PreferencesDone: return;", code);
            StringAssert.Contains("case PreferencesStep when AgeGate.AgeOn(dob.Value, AgeGate.Today()) > 18:", code, "over 18: stays on step 1");
            StringAssert.Contains("case FinishStep when !AboutDone || !PreferencesDone || !StudentDone: return;", code);
            StringAssert.Contains("case \"CHILD_TOO_OLD\":\n                    ShowStep(AboutStep);", code.Replace("\r\n", "\n"), "the server's refusal goes back to the birthday");
            StringAssert.Contains("if (Step > AboutStep) { ShowStep(Step - 1); return true; }", code, "Back: the previous step");
            StringAssert.Contains("SoftKeyboard.Dismiss(Root);", code.Substring(code.IndexOf("void ShowStep(")), "the keyboard closes between steps");
            StringAssert.Contains("dob = null;   // sent; not kept", code);
            StringAssert.Contains("App.Congratulations.TryClaim(created.id)", code, "every new child: Congratulations");
        }

        [Test]
        public void AddChild_SendsContentLanguage_AndNeverSwitchesTheParentsApp()
        {
            var code = Source("Scripts/UI/Screens/AddChildScreen.cs");
            StringAssert.Contains("contentLanguage = childLanguage", code);
            StringAssert.DoesNotContain("SetLanguage", code);
            StringAssert.DoesNotContain("SetContentLanguage", code, "the parent's own (or the active profile's) setting stays");
            var json = JObject.Parse(JsonConvert.SerializeObject(new AddChildRequest
                { username = "kid", avatarId = 2, dob = "2018-01-01", mode = "satsang", country = "IN", contentLanguage = "gu", parentalConsent = true }));
            Assert.AreEqual("gu", (string)json["contentLanguage"]);
        }

        // ---- (2) Edit child + the child cards ----

        [Test]
        public void EditChild_SendsOnlyAChangedContentLanguage()
        {
            var child = new ProfileView { id = 7, username = "kid_aaa", avatarId = 2, language = "en", contentLanguage = "en", mode = "satsang", country = "IN", isChild = true };
            Assert.IsNull(ChildEdits.Diff(child, "kid_aaa", 2, "satsang", "en", "IN", "en"), "nothing changed");
            var diff = ChildEdits.Diff(child, "kid_aaa", 2, "satsang", "en", "IN", "gu");
            Assert.AreEqual("gu", diff.contentLanguage);
            Assert.IsNull(diff.language, "the app language is not touched");
            var json = JObject.Parse(JsonConvert.SerializeObject(diff));
            CollectionAssert.AreEquivalent(new[] { "contentLanguage" }, json.Properties().Select(p => p.Name).ToArray(), "PATCH /profiles/{id} sends only what changed");
            StringAssert.Contains("content-gu", Source("UI/Resources/Screens/EditChild.uxml"));
        }

        [Test]
        public void EditChild_SameGroupsAsAddChild()
        {
            var uxml = Source("UI/Resources/Screens/EditChild.uxml");
            var order = new[] { "#add_child.about_title", "name=\"username\"", "#add_child.rule_no_real_name", "#add_child.preferences_title",
                    "name=\"country-field\"", "name=\"choice-en\"", "name=\"content-en\"", "name=\"choice-sanatan\"",
                    "#student.row_title", "name=\"student-row\"", "#edit_child.avatar", "name=\"avatar-grid\"", "name=\"delete-profile\"" }
                .Select(s => uxml.IndexOf(s)).ToArray();
            Assert.IsTrue(order.All(p => p >= 0), string.Join(",", order));
            CollectionAssert.IsOrdered(order, "About your child → Preferences (country, app + content language, path) → Loyadham Online Classes → Avatar → Delete");
            // The same 4 groups as Add child's 4 steps (21 Nov 2026): About, Preferences, Loyadham Online Classes, Avatar.
            Assert.AreEqual(4, Regex.Matches(uxml, "class=\"heading edit-child__group\"").Count);
            StringAssert.Contains(".edit-child__group", Source("UI/Resources/Screens/ProfileSetup.uss"));
            StringAssert.DoesNotContain("name=\"birthday", uxml, "the birthday is never shown or edited");
            StringAssert.DoesNotContain("#birthday.", uxml);
        }

        [Test]
        public void ChildCards_ShowAppAndContentLanguage()
        {
            var code = Source("Scripts/UI/Screens/ParentAreaScreen.cs");
            StringAssert.Contains("LanguageChip(\"parent_area.content_chip\", UserSettings.ContentLanguageOf(child))", code,
                "always shown; an older profile without one shows the app language");
            StringAssert.Contains("LanguageChip(\"parent_area.app_chip\", child.language)", code);
            Assert.AreEqual("language.name_gu", ParentAreaScreen.LanguageNameKey(Loc.Gujarati));
            Assert.AreEqual("language.name_en", ParentAreaScreen.LanguageNameKey(Loc.English));
            Assert.AreEqual("gu", UserSettings.ContentLanguageOf(new ProfileView { language = "en", contentLanguage = "gu" }));
            Assert.AreEqual("en", UserSettings.ContentLanguageOf(new ProfileView { language = "en" }), "falls back to the app language");
            foreach (var lang in new[] { "en", "gu" })
            {
                var texts = LocFile(lang);
                StringAssert.Contains("{0}", texts["parent_area.content_chip"], lang);
                StringAssert.Contains("{0}", texts["parent_area.app_chip"], lang);
            }
            Assert.AreEqual("Content: {0}", LocFile("en")["parent_area.content_chip"]);
        }

        // ---- (3) Settings for a parent ----

        [Test]
        public void Settings_ContentLanguageRow_OwnForIndependent_PlayingChildsForAParent()
        {
            Assert.IsTrue(SettingsAccess.ShowsContentLanguage(isParent: false, playingChildId: null), "independent: its own");
            Assert.IsFalse(SettingsAccess.ShowsContentLanguage(isParent: true, playingChildId: null), "parent area: set in Edit child");
            Assert.IsTrue(SettingsAccess.ShowsContentLanguage(isParent: true, playingChildId: 7), "a child was playing (after the PIN)");
            Assert.IsTrue(SettingsAccess.ShowsChildLanguageNote(isParent: true));
            Assert.IsFalse(SettingsAccess.ShowsChildLanguageNote(isParent: false));
            Assert.AreEqual(7, SettingsAccess.PlayingChild(isParent: true, activeProfileId: 7));
            Assert.IsNull(SettingsAccess.PlayingChild(isParent: true, activeProfileId: null), "opened in the parent area");
            Assert.IsNull(SettingsAccess.PlayingChild(isParent: false, activeProfileId: 3), "an independent account's own profile");
        }

        [Test]
        public void Settings_RemembersThePlayingChild_AcrossThePin_AndSavesToThatProfile()
        {
            var settings = Source("Scripts/UI/Screens/SettingsScreen.cs");
            int open = settings.IndexOf("public static void Open"), pin = settings.IndexOf("ParentPinScreen.Ask", open);
            int remember = settings.IndexOf("SettingsAccess.PlayingChild(", open);
            Assert.That(remember, Is.GreaterThan(open).And.LessThan(pin), "read before the PIN switches the session to the parent area");
            StringAssert.Contains("new SettingsScreen(playing)", settings);
            StringAssert.Contains("new ContentLanguageScreen(PlayingChild.id)", settings);
            StringAssert.Contains("\"settings.content_language_for\", child.username", settings);
            StringAssert.Contains("OnClick(\"child-language-link\", OpenParentArea)", settings);
            StringAssert.Contains("new ParentAreaScreen()", settings);

            var screen = Source("Scripts/UI/Screens/ContentLanguageScreen.cs");
            StringAssert.Contains("App.Parent.EditChild(childId.Value, new EditChildRequest { contentLanguage = language })", screen,
                "the child's profile, PATCH /profiles/{id}");
            StringAssert.Contains("ClosesWhenLocked => childId.HasValue", screen, "runs in the parent area");
            StringAssert.DoesNotContain("Settings.SetLanguage", screen, "the parent's app language stays");

            var uxml = Source("UI/Resources/Screens/Settings.uxml");
            StringAssert.Contains("name=\"content-language-title\"", uxml);
            StringAssert.Contains("#settings.child_language_note", uxml);
            StringAssert.Contains("#settings.child_language_link", uxml);
            foreach (var lang in new[] { "en", "gu" })
                StringAssert.Contains("{0}", LocFile(lang)["settings.content_language_for"], lang);
            StringAssert.Contains("Parent area > Edit child", LocFile("en")["settings.child_language_note"]);
        }

        // ---- (4) Parent sign-up step 4 "Almost done" ----

        [Test]
        public void ParentStep4_ShowsAFriendlyLine_AboveTheReferralCode()
        {
            var uxml = Source("UI/Resources/Screens/ProfileSetup.uxml");
            int finish = uxml.IndexOf("name=\"step-finish\""), ready = uxml.IndexOf("name=\"parent-ready\""), referral = uxml.IndexOf("name=\"referral-section\"");
            Assert.That(ready, Is.GreaterThan(finish).And.LessThan(referral), "in step 4, above the referral box");
            StringAssert.Contains("#signup.parent_ready_title", uxml);
            StringAssert.Contains("#signup.parent_ready_text", uxml);
            StringAssert.Contains("Show(Q<VisualElement>(\"parent-ready\"), parent)", Source("Scripts/UI/Screens/ProfileSetupScreen.cs"),
                "only for a parent (Just me sees the avatar grid there)");
            Assert.AreEqual("You're all set!", LocFile("en")["signup.parent_ready_title"]);
            StringAssert.StartsWith("Next, add your first child.", LocFile("en")["signup.parent_ready_text"]);
            foreach (var key in new[] { "signup.parent_ready_title", "signup.parent_ready_text" })
                Assert.IsFalse(string.IsNullOrWhiteSpace(LocFile("gu")[key]), key);
        }
    }
}
