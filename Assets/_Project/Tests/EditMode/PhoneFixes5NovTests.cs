using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Networking;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>Phone test 5 Nov 2026: UI fixes (branch m1/fixes-5nov), one region per part.</summary>
    public class PhoneFixes5NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(Source($"Localization/{lang}.json")).Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        // ---- Part 1: optional referral code on Sign Up step 4 ----

        [TestCase("k7p2qx", "K7P2QX")]
        [TestCase("k7-p2 qx", "K7P2QX")]
        [TestCase("ab!c@1", "ABC1")]
        [TestCase("abcdefghijk", "ABCDEFGH")]   // at most 8
        [TestCase("કખ12", "12")]               // letters and digits A–Z / 0–9 only
        [TestCase("", "")]
        [TestCase(null, "")]
        public void ReferralField_UpperCaseLettersDigits_Max8(string typed, string expected)
        {
            Assert.AreEqual(expected, ReferralRules.CleanTyped(typed, typed?.Length ?? 0, out int caret));
            Assert.AreEqual(expected.Length, caret, "typing at the end keeps the cursor at the end");
        }

        [Test]
        public void ReferralField_CaretFollowsRemovedCharacters()
        {
            // "ab-|cd" (cursor after the dash) → "AB|CD"
            Assert.AreEqual("ABCD", ReferralRules.CleanTyped("ab-cd", 3, out int caret));
            Assert.AreEqual(2, caret);
        }

        [TestCase("", null)]
        [TestCase("   ", null)]
        [TestCase("K7P2QX", null)]
        [TestCase("K7P", "referral.error.format")]
        [TestCase("K7P2QXAB", "referral.error.format")]
        public void ReferralField_EmptyIsFine_TypedMustBeACode(string typed, string error) =>
            Assert.AreEqual(error, ReferralRules.OptionalFieldError(typed));

        [Test]
        public void ReferralField_AlwaysOpen_AppliedOnFinish()
        {
            var uxml = Source("UI/Resources/Screens/ProfileSetup.uxml");
            StringAssert.Contains("name=\"referral-code\" label=\"#signup.referral_optional\"", uxml);
            StringAssert.Contains("name=\"referral-code-error\"", uxml, "a refusal shows under the field");
            StringAssert.DoesNotContain("referral-toggle", uxml, "no collapsed toggle any more");
            StringAssert.DoesNotContain("referral-apply", uxml);
            StringAssert.DoesNotContain("referral-skip", uxml);
            int field = uxml.IndexOf("name=\"referral-code\"");
            Assert.Greater(field, uxml.IndexOf("name=\"username-section\""), "under the other fields");
            Assert.Less(field, uxml.IndexOf("name=\"finish-button\""));

            var code = Source("Scripts/UI/Screens/ProfileSetupScreen.cs");
            StringAssert.Contains("new FormField(Root, \"referral-code\", FieldKind.Text, ReferralRules.OptionalFieldError)", code);
            StringAssert.Contains("maxLength = ReferralRules.FieldMaxLength", code);
            StringAssert.Contains("bool withCode = ReferralPending;", code, "empty: Finish does not wait");
            StringAssert.Contains("referralCode.ShowServerError(ReferralRules.ErrorKey(e));", code);
            // POST /auth/register has no referral field (backend routes/auth.js): the code goes to /me/referral/apply.
            StringAssert.Contains("await App.Auth.ApplyReferral(ReferralRules.Normalize(referralCode.Value), App.InstallId)", code);
        }

        [Test]
        public void ReferralField_Texts()
        {
            Assert.AreEqual("Referral code (optional)", LocFile("en")["signup.referral_optional"]);
            Assert.AreEqual("રેફરલ કોડ (વૈકલ્પિક)", LocFile("gu")["signup.referral_optional"]);
            Assert.AreEqual(8, ReferralRules.FieldMaxLength);
        }

        // ---- Part 2: Settings rows never wrap ----

        static string Rule(string uss, string selector)
        {
            int at = uss.IndexOf("\n" + selector + " {");
            Assert.GreaterOrEqual(at, 0, selector);
            return uss.Substring(at, uss.IndexOf('}', at) - at);
        }

        [Test]
        public void SettingsRows_OneLine_ValueNeverWrapsOrShrinks()
        {
            var theme = Source("UI/Styles/Theme.uss").Replace("\r\n", "\n");
            var value = Rule(theme, ".settings-row__value");
            StringAssert.Contains("white-space: nowrap;", value);
            StringAssert.Contains("flex-shrink: 0;", value);
            StringAssert.Contains("min-width: var(--settings-value-min-width);", value);
            foreach (var selector in new[] { ".settings-row__title", ".settings-row__hint" })
            {
                var rule = Rule(theme, selector);
                StringAssert.Contains("white-space: nowrap;", rule, selector);
                StringAssert.Contains("text-overflow: ellipsis;", rule, selector);
                StringAssert.Contains("overflow: hidden;", rule, selector);
            }
        }

        [Test]
        public void SettingsRows_ChildContentLanguage_NameInTheHint()
        {
            var uxml = Source("UI/Resources/Screens/Settings.uxml");
            StringAssert.Contains("name=\"content-language-title\" text=\"#settings.content_language\"", uxml);
            StringAssert.Contains("name=\"content-language-hint\" class=\"settings-row__hint\"", uxml);
            var code = Source("Scripts/UI/Screens/SettingsScreen.cs");
            StringAssert.Contains("SetText(hint, \"settings.content_language_for\", child.username)", code);
            StringAssert.DoesNotContain("settings.child_content_language", code);
            Assert.AreEqual("For {0}", LocFile("en")["settings.content_language_for"]);
            Assert.AreEqual("{0} માટે", LocFile("gu")["settings.content_language_for"]);
        }

        // ---- Part 3: a child's content language saves to the child's profile ----

        static AuthResponse ParentSession() => new AuthResponse
        {
            account = new AccountView { accountType = "parent" },
            activeProfileId = null,   // Settings runs in the parent area after the PIN
            profiles = new List<ProfileView>
            {
                new ProfileView { id = 7, isChild = true, language = "en", contentLanguage = "en" },
                new ProfileView { id = 8, isChild = true, language = "en", contentLanguage = "en" },
            },
        };

        [Test]
        public void ChildContentLanguage_CachedChildUpdated_ParentAreaShowsIt()
        {
            var session = ParentSession();
            var fromServer = new ProfileView { id = 7, isChild = true, language = "en", contentLanguage = "gu" };
            Assert.IsTrue(ParentService.ApplyChildContentLanguage(session, 7, fromServer, "gu"));
            var child = ParentService.Children(session).First(p => p.id == 7);
            Assert.AreEqual("gu", UserSettings.ContentLanguageOf(child), "the parent area's Content chip");
            Assert.AreEqual("en", UserSettings.ContentLanguageOf(session.profiles.First(p => p.id == 8)), "the other child is untouched");
            Assert.IsNull(session.activeProfileId, "the parent area stays; nobody is switched");
        }

        [Test]
        public void ChildContentLanguage_ResponseWithoutTheField_StillCached()
        {
            var session = ParentSession();
            Assert.IsTrue(ParentService.ApplyChildContentLanguage(session, 7, new ProfileView { id = 7, isChild = true }, "gu"));
            Assert.AreEqual("gu", session.profiles.First(p => p.id == 7).contentLanguage);
        }

        [Test]
        public void ChildContentLanguage_ServerKeptAnotherValue_NotSaved()
        {
            var session = ParentSession();
            var fromServer = new ProfileView { id = 7, isChild = true, contentLanguage = "en" };
            Assert.IsFalse(ParentService.ApplyChildContentLanguage(session, 7, fromServer, "gu"), "no \"saved\" toast");
        }

        [Test]
        public void ChildContentLanguage_Screen_SavesToTheChild_NeverClaimsSavedWithoutAProfile()
        {
            var code = Source("Scripts/UI/Screens/ContentLanguageScreen.cs");
            StringAssert.Contains("App.Parent.EditChild(childId.Value, new EditChildRequest { contentLanguage = language })", code);
            StringAssert.Contains("ParentService.ApplyChildContentLanguage(App.Auth.Current, childId.Value, updated, language)", code);
            StringAssert.Contains("result == SaveResult.NoProfile", code);
            StringAssert.Contains("\"content_language.not_saved\"", code);
            StringAssert.Contains("new ContentLanguageScreen(PlayingChild.id)", Source("Scripts/UI/Screens/SettingsScreen.cs"));
            StringAssert.Contains("protected override void OnShow() => Build();", Source("Scripts/UI/Screens/ParentAreaScreen.cs"), "cards rebuild on show");
            foreach (var lang in new[] { "en", "gu" }) Assert.IsTrue(LocFile(lang).ContainsKey("content_language.not_saved"), lang);
        }
    }
}
