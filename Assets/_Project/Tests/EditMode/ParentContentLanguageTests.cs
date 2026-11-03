using System.Collections.Generic;
using System.IO;
using System.Linq;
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

        // ---- (1) Add child: Username → Birthday → Country → Content language → Avatar → Path + consent ----

        [Test]
        public void AddChild_ContentLanguageComesRightAfterCountry()
        {
            Assert.AreEqual(6, SignupProgress.Count(SignupFlow.AddChild));
            Assert.AreEqual(3, SignupProgress.Number(SignupFlow.AddChild, SignupStep.Country));
            Assert.AreEqual(4, SignupProgress.Number(SignupFlow.AddChild, SignupStep.Language), "Step 4 of 6");
            Assert.AreEqual(5, SignupProgress.Number(SignupFlow.AddChild, SignupStep.Avatar));
            Assert.AreEqual(6, SignupProgress.Number(SignupFlow.AddChild, SignupStep.Path));

            var code = Source("Scripts/UI/Screens/AddChildScreen.cs");
            StringAssert.Contains("const int CountryStep = 3, LanguageStep = 4, AvatarStep = 5, PathStep = 6;", code,
                "the step numbers of the screen are the ones \"Step X of 6\" shows");
            StringAssert.Contains("next3 = OnClick(\"next-3\", () => Go(LanguageStep))", code);
            StringAssert.Contains("next4 = OnClick(\"next-4\", () => Go(AvatarStep))", code);
            StringAssert.Contains("childLanguage = App.Settings.Language;", code, "pre-selected from the parent's app language");

            var uxml = Source("UI/Resources/Screens/AddChild.uxml");
            int step4 = uxml.IndexOf("name=\"step-4\""), step5 = uxml.IndexOf("name=\"step-5\"");
            Assert.That(uxml.IndexOf("name=\"choice-en\""), Is.GreaterThan(step4).And.LessThan(step5), "the language cards are step 4");
            Assert.That(uxml.IndexOf("name=\"avatar-grid\""), Is.GreaterThan(step5), "the avatar is step 5");
            StringAssert.Contains("#add_child.language_title", uxml.Substring(step4, step5 - step4));
            Assert.AreEqual("Content Language", LocFile("en")["add_child.language_title"]);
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
            StringAssert.Contains("\"settings.child_content_language\", child.username", settings);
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
                StringAssert.Contains("{0}", LocFile(lang)["settings.child_content_language"], lang);
            StringAssert.Contains("Parent area → Edit child", LocFile("en")["settings.child_language_note"]);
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
