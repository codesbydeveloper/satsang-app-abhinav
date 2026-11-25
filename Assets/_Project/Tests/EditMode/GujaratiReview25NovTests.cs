using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>Client text review, 25 Nov 2026 (Gujarati): the client's wording exactly.</summary>
    public class GujaratiReview25NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(Source($"Localization/{lang}.json")).Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        [Test]
        public void SignUpConsentSwitch_Gujarati_KeepsTheLinks()
        {
            var gu = LocFile("gu");
            Assert.AreEqual("આ એપની તમામ શરતો મને બંધનકર્તા રહેશે.", gu["register.accept_policy"]);
            Assert.AreEqual("ગોપનીયતા નીતિ", gu["register.privacy_link"]);
            Assert.AreEqual("શરતો", gu["register.terms_link"]);
            foreach (var pair in gu)
                StringAssert.DoesNotContain("ગોપનીયતા નીતિ અને શરતો સ્વીકારું", pair.Value, pair.Key);

            var uxml = Source("UI/Resources/Screens/Register.uxml");
            StringAssert.Contains("#register.accept_policy", uxml);
            StringAssert.Contains("name=\"privacy-link\" text=\"#register.privacy_link\"", uxml);
            StringAssert.Contains("name=\"terms-link\" text=\"#register.terms_link\"", uxml);
        }
    }
}
