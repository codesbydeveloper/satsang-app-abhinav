using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Localization;
using SatsangSpark.UI;
using UnityEngine;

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
    }
}
