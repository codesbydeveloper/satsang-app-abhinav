using System.IO;
using Newtonsoft.Json;
using NUnit.Framework;
using SatsangSpark.Core;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Fix 27 Nov 2026: News showed English while the app was in Gujarati. GET /news sends both languages
    /// (<c>title: {en, gu}</c>, <c>body: {en, gu}</c>, backend <c>utils/home.js newsView</c>); the app now picks by the
    /// APP (menu) language (<c>Loc.Language</c>), not the profile's content language, falls back to English only when
    /// the Gujarati text is empty, keeps both languages in the cache and redraws on <c>Loc.LanguageChanged</c>.
    /// </summary>
    public class NewsGujarati27NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        // The shape the backend really sends (routes/home.js GET /news → utils/home.js newsView).
        const string SampleResponse = @"{
  ""page"": 1, ""pageSize"": 20, ""total"": 2,
  ""items"": [
    { ""id"": 7, ""title"": { ""en"": ""Diwali Sabha"", ""gu"": ""દિવાળી સભા"" },
      ""body"": { ""en"": ""Join us this Sunday."", ""gu"": ""આ રવિવારે જોડાઓ."" },
      ""imageUrl"": null, ""publishAt"": ""2026-11-25T10:00:00.000Z"", ""pinned"": true },
    { ""id"": 6, ""title"": { ""en"": ""New quiz"", ""gu"": null },
      ""body"": { ""en"": ""Try it now."", ""gu"": """" },
      ""imageUrl"": null, ""publishAt"": ""2026-11-20T10:00:00.000Z"", ""pinned"": false }
  ]
}";

        [Test]
        public void SampleResponse_BothLanguagesParsed_GujaratiChosenForGujaratiApp()
        {
            var page = JsonConvert.DeserializeObject<NewsPage>(SampleResponse);
            Assert.AreEqual(2, page.items.Count);
            Assert.AreEqual("દિવાળી સભા", page.items[0].title.gu, "the JSON names match the backend (title.gu)");
            Assert.AreEqual("આ રવિવારે જોડાઓ.", page.items[0].body.gu, "body.gu");

            Assert.AreEqual("દિવાળી સભા", NewsRules.Text(page.items[0].title, "gu"));
            Assert.AreEqual("આ રવિવારે જોડાઓ.", NewsRules.Text(page.items[0].body, "gu"));
            Assert.AreEqual("Diwali Sabha", NewsRules.Text(page.items[0].title, "en"));
            Assert.AreEqual("New quiz", NewsRules.Text(page.items[1].title, "gu"), "no Gujarati written (null): English");
            Assert.AreEqual("Try it now.", NewsRules.Text(page.items[1].body, "gu"), "empty Gujarati: English");
            Assert.AreEqual("દિવાળી સભા", NewsRules.Text(page.items[0].title, "gu-IN"), "a regional code still counts as Gujarati");
        }

        [Test]
        public void Cache_KeepsBothLanguages()
        {
            var store = new MemoryStore();
            new HomeCache(store).PutNews(JsonConvert.DeserializeObject<NewsPage>(SampleResponse));
            var cached = new HomeCache(store).News;   // read back from the device, as after a restart
            Assert.AreEqual("Diwali Sabha", cached.items[0].title.en);
            Assert.AreEqual("દિવાળી સભા", cached.items[0].title.gu, "a language switch while offline still shows Gujarati");
            Assert.AreEqual("આ રવિવારે જોડાઓ.", cached.items[0].body.gu);
        }

        [Test]
        public void Screens_UseAppLanguage_AndRedrawWhenItChanges()
        {
            // Explore Home is the same HomeScreen since 3 Dec 2026 (ExploreHomeScreen only switches it to Explore mode).
            StringAssert.Contains("class ExploreHomeScreen : HomeScreen", Source("Scripts/UI/Screens/ExploreHomeScreen.cs"));
            var screens = new[] { "HomeScreen.cs", "NewsScreen.cs", "NewsDetailScreen.cs" };
            foreach (var name in screens)
            {
                var src = Source("Scripts/UI/Screens/" + name);
                StringAssert.DoesNotContain("ContentLanguage", src, name + ": news follows the app language, not the content language");
                StringAssert.Contains("Loc.Language", src, name);
                StringAssert.IsMatch(@"Loc\.LanguageChanged \+=|override void RefreshLanguage\(\)", src, name + ": redraws on a language change");
            }
            StringAssert.Contains("NewsLanguage => Loc.Language", Source("Scripts/UI/Screens/HomeScreen.cs"));
            StringAssert.Contains("var language = Loc.Language", Source("Scripts/UI/Screens/NewsDetailScreen.cs"));
            StringAssert.Contains("string Language => Loc.Language", Source("Scripts/UI/Screens/NewsScreen.cs"));
            StringAssert.Contains("NewsRules.Text(items[0].title, NewsLanguage)", Source("Scripts/UI/Screens/HomeScreen.cs"), "Explore Home too");
        }
    }
}
