using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Localization;
using SatsangSpark.UI.Screens;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>Client text review, 24 Nov 2026 (mostly Gujarati): the client's wording exactly.</summary>
    public class GujaratiReview24NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(Source($"Localization/{lang}.json")).Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        [Test]
        public void StudentVerifyNote_IsShort()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            foreach (var key in new[] { "student.self.verify_note", "student.child.verify_note" })
            {
                Assert.AreEqual("+{0} Sparks once verified.", en[key], key);
                Assert.AreEqual("ચકાસણી પછી +{0} સ્પાર્ક્સ.", gu[key], key);
            }
        }

        [Test]
        public void StudentTexts_Gujarati()
        {
            var gu = LocFile("gu");
            Assert.AreEqual("શું તમે હાલમાં લોયાધામ ઓનલાઇન સત્સંગ સભામાં જોડાયેલા છો?", gu["student.self.title"]);
            Assert.AreEqual("શું તમારું બાળક હાલમાં લોયાધામ ઓનલાઇન સત્સંગ સભામાં જોડાયેલું છે?", gu["student.child.title"]);
            Assert.AreEqual("બાલ બાલિકા અથવા કિશોર કિશોરી સત્સંગ સભા", gu["student.subtitle"]);
            // Settings > the student screen uses the same keys as Sign Up / Add child (one StudentQuestionView).
            StringAssert.Contains("student-title", Source("UI/Resources/Screens/StudentStatus.uxml"));
            StringAssert.Contains("#student.row_title", Source("UI/Resources/Screens/Settings.uxml"));
            StringAssert.Contains("#student.row_title", Source("UI/Resources/Screens/EditChild.uxml"));
        }

        [Test]
        public void Welcome_TitleOrderAndCardPunctuation()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            Assert.AreEqual("આપણું સ્વાગત છે", gu["welcome.welcome_to"]);
            Assert.AreEqual("સ્પાર્કમાં", gu["welcome.brand_spark"]);
            Assert.AreEqual("Spark", en["welcome.brand_spark"]);
            Assert.IsTrue(WelcomeScreen.BrandFirst(Loc.Gujarati));
            Assert.IsFalse(WelcomeScreen.BrandFirst(Loc.English));
            var uxml = Source("UI/Resources/Screens/Welcome.uxml");
            StringAssert.Contains("name=\"welcome-to-before\"", uxml);
            StringAssert.Contains("name=\"welcome-to-after\"", uxml);
            StringAssert.Contains("#welcome.brand_spark\" class=\"brand-title__word brand-title__word--accent\"", uxml);

            Assert.AreEqual("સામગ્રી જુઓ અને એપ અજમાવો. તમારી પ્રગતિ ફક્ત આ ઉપકરણ પર સચવાય છે.", gu["welcome.explore_text"]);
            Assert.AreEqual("પહેલેથી એકાઉન્ટ છે? ફરી સ્વાગત છે.", gu["welcome.login_text"]);
            foreach (var t in new[] { en, gu })
            {
                StringAssert.EndsWith(".", t["welcome.explore_text"]);
                StringAssert.EndsWith(".", t["welcome.login_text"]);
                StringAssert.EndsWith("!", t["welcome.signup_text"]);
                StringAssert.DoesNotContain("!", t["welcome.explore_text"]);
                StringAssert.DoesNotContain("!", t["welcome.login_text"]);
            }
        }

        [Test]
        public void UsernameHint_QuotesTheSymbols_AndNoUpnaamLeft()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            Assert.AreEqual("Use 3 to 20 letters or numbers. You can also use \"_\" or \".\" — no spaces.", en["username.hint"]);
            Assert.AreEqual("3 થી 20 અક્ષરો કે અંકો વાપરો. તમે \"_\" કે \".\" પણ વાપરી શકો છો — જગ્યા (space) નહીં.", gu["username.hint"]);
            foreach (var pair in gu)
                StringAssert.DoesNotContain("ઉપનામ", pair.Value, pair.Key);
        }

        [Test]
        public void ExploreInfo_EverySentenceAndItemEndsWithAFullStop()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            foreach (var t in new[] { en, gu })
            {
                foreach (var key in new[] { "explore.info_intro", "explore.info_warning", "explore.benefit_protect", "explore.benefit_sparks",
                             "explore.benefit_devices", "explore.benefit_leaderboards", "explore.benefit_restore" })
                    StringAssert.EndsWith(".", t[key], key);
                StringAssert.EndsWith(":", t["explore.info_create"]);
            }
            Assert.AreEqual("મફત એકાઉન્ટ બનાવીને:", gu["explore.info_create"]);
        }

        [Test]
        public void OtherGujaratiTexts()
        {
            var gu = LocFile("gu");
            Assert.AreEqual("નીચેનામાંથી કોઈ એક કેરેક્ટર પસંદ કરો જે તમારી ડીપીમાં દેખાશે", gu["profile_setup.avatar_title"]);
            Assert.AreEqual("નોંધ: - આપની વિગત ખાનગી રહેશે.\n- બીજા વ્યક્તિને ફક્ત તમારું યુઝરનેમ દેખાશે.", gu["details.private_hint"]);
            Assert.AreEqual("પાસવર્ડ બદલ્યા બાદ અગાઉ લોગિન થયેલા અન્ય તમામ મોબાઇલ અને ડિવાઇસમાંથી તમે આપમેળે લોગઆઉટ થઈ જશો.", gu["change_password.intro"]);
            Assert.AreEqual("તમારું એકાઉન્ટ રદ કરવું છે?", gu["delete_account.title"]);
        }
    }
}
