using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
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
    }
}
