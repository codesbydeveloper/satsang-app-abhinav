using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Sabha titles in the content language (bug, 26 Dec 2026: Gujarati PDF but English title). The server answer
    /// (backend docs/postman-sabhas.md, src/utils/sabhas.js) sends title / description as { en, gu }, which the app maps
    /// 1 : 1; the page and the list now draw everything in ONE language (<see cref="SabhaRules.DrawLanguage"/>) and the
    /// taps use that same language, redrawing first when the content language changed without an event (GET /me).
    /// Audio: each block plays its own server URL; a replaced file (new URL, the server names files by content hash)
    /// never resumes the old clip.
    /// </summary>
    public class SabhaLanguageAudio26DecTests
    {
        const string Cs = ".cs", Json = ".json";
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative)).Replace("\r\n", "\n");

        [TearDown]
        public void TearDown() => Loc.Reset();

        static void UseLanguage(string language)
        {
            Loc.Reset();
            foreach (var l in new[] { "en", "gu" }) Loc.Load(l, Source("Localization/" + l + Json));
            Loc.SetLanguage(language);
        }

        // As the server writes it (bi(title_en, title_gu)); example.test instead of the real server.
        const string ListAnswer = @"{ ""sabhas"": [
  { ""id"": 1, ""number"": 1, ""title"": { ""en"": ""Introduction to Satsang"", ""gu"": ""સત્સંગનો પરિચય"" },
    ""description"": { ""en"": ""What Satsang means."", ""gu"": ""સત્સંગ એટલે શું."" }, ""cover"": null, ""blockCount"": 3, ""hasQuiz"": false },
  { ""id"": 2, ""number"": 2, ""title"": { ""en"": ""Seva"", ""gu"": null },
    ""description"": { ""en"": ""Serving others."", ""gu"": null }, ""cover"": null, ""blockCount"": 0, ""hasQuiz"": false } ] }";

        const string DetailAnswer = @"{ ""sabha"": {
  ""id"": 1, ""number"": 1, ""title"": { ""en"": ""Introduction to Satsang"", ""gu"": ""સત્સંગનો પરિચય"" },
  ""description"": { ""en"": ""What Satsang means."", ""gu"": ""સત્સંગ એટલે શું."" }, ""cover"": null, ""blockCount"": 3, ""hasQuiz"": false,
  ""quizGroup"": null,
  ""blocks"": [
    { ""id"": 21, ""type"": ""audio"", ""title"": { ""en"": ""Kirtan"", ""gu"": ""કીર્તન"" },
      ""audio"": { ""url"": ""https://example.test/media/learn/sabhas/audio/aaaa.mp3"", ""version"": ""aaaa"", ""mimeType"": ""audio/mpeg"", ""size"": 1000, ""duration"": 60.4 } },
    { ""id"": 22, ""type"": ""audio"", ""title"": { ""en"": ""Katha"", ""gu"": null },
      ""audio"": { ""url"": ""https://example.test/media/learn/sabhas/audio/bbbb.mp3"", ""version"": ""bbbb"", ""mimeType"": ""audio/mpeg"", ""size"": 2000, ""duration"": 120 } },
    { ""id"": 23, ""type"": ""pdf"", ""title"": { ""en"": ""Notes"", ""gu"": ""નોંધ"" }, ""files"": {
      ""en"": { ""url"": ""https://example.test/media/learn/sabhas/pdfs/en.pdf"", ""version"": ""e1"", ""mimeType"": ""application/pdf"", ""size"": 100, ""pageCount"": 4 },
      ""gu"": { ""url"": ""https://example.test/media/learn/sabhas/pdfs/gu.pdf"", ""version"": ""g1"", ""mimeType"": ""application/pdf"", ""size"": 120, ""pageCount"": 5 } } }
  ] } }";

        static List<Sabha> ServerList() => SabhaRules.Shown(SabhaMapping.List(ApiClient.Deserialize<SabhaListJson>(ListAnswer)));

        static Sabha ServerSabha() => SabhaMapping.One(ApiClient.Deserialize<SabhaDetailJson>(DetailAnswer).sabha);

        static SabhaBlock BlockOf(Sabha sabha, long id) => sabha.blocks.First(b => b.id == id);

        static string CardTitle(Sabha sabha, string language) =>
            LearnScreen.SabhaCard(sabha, language, SabhaProgress.NotOpened).Q<Label>(className: LearnScreen.SabhaTitleClass).text;

        static string CardDescription(Sabha sabha, string language) =>
            LearnScreen.SabhaCard(sabha, language, SabhaProgress.NotOpened).Q<Label>(className: LearnScreen.SabhaDescriptionClass)?.text;

        sealed class FakeOutput : ISabhaAudioOutput
        {
            public readonly List<string> Calls = new List<string>();
            public SabhaAudioState State { get; set; }
            public double Time { get; set; }
            public double Length { get; set; }
            public void Start(string url) { Calls.Add("start " + url); State = SabhaAudioState.Playing; }
            public void Pause() { Calls.Add("pause"); State = SabhaAudioState.Paused; }
            public void Resume() { Calls.Add("resume"); State = SabhaAudioState.Playing; }
            public void Stop() { Calls.Add("stop"); State = SabhaAudioState.Stopped; }
        }

        sealed class OneSource : ISabhaSource
        {
            public Sabha One;
            public Task<SabhaList> Load() => Task.FromResult(new SabhaList { sabhas = new List<Sabha> { One } });
            public Task<Sabha> LoadOne(long id) => Task.FromResult(One);
        }

        // ---- the server's field names = the app's mapping ----

        [Test]
        public void ServerTitleAndDescription_GujaratiFieldsMapped()
        {
            var list = ServerList();
            Assert.AreEqual("Introduction to Satsang", list[0].title.en);
            Assert.AreEqual("સત્સંગનો પરિચય", list[0].title.gu, "title.gu from the server");
            Assert.AreEqual("સત્સંગ એટલે શું.", list[0].description.gu, "description.gu from the server");
            var sabha = ServerSabha();
            Assert.AreEqual("સત્સંગનો પરિચય", sabha.title.gu);
            Assert.AreEqual("સત્સંગ એટલે શું.", sabha.description.gu);

            // The offline copy keeps the Gujarati too.
            var prefs = new MemoryStore();
            var service = new SabhaService(new OneSource { One = sabha }, null, prefs);
            service.LoadSabha(1).GetAwaiter().GetResult();
            service.Load().GetAwaiter().GetResult();
            var again = new SabhaService(new OneSource(), null, prefs);
            Assert.AreEqual("સત્સંગનો પરિચય", again.SavedSabha(1).title.gu);
            Assert.AreEqual("સત્સંગનો પરિચય", again.Saved()[0].title.gu);
        }

        // ---- the list card and the page: Gujarati when written, English fallback ----

        [Test]
        public void ListCard_GujaratiTitleAndDescription_EnglishFallback()
        {
            UseLanguage("en");   // English menus: the card still follows the content language
            var list = ServerList();
            Assert.AreEqual("સત્સંગનો પરિચય", CardTitle(list[0], "gu"));
            Assert.AreEqual("સત્સંગ એટલે શું.", CardDescription(list[0], "gu"));
            Assert.AreEqual("Seva", CardTitle(list[1], "gu"), "no Gujarati title: English");
            Assert.AreEqual("Serving others.", CardDescription(list[1], "gu"), "no Gujarati description: English");
            UseLanguage("gu");   // Gujarati menus, English content
            Assert.AreEqual("Introduction to Satsang", CardTitle(list[0], "en"));
            Assert.AreEqual("What Satsang means.", CardDescription(list[0], "en"));
        }

        [Test]
        public void Page_GujaratiTitleAndDescription_EnglishFallback()
        {
            var sabha = ServerSabha();
            Assert.AreEqual("સત્સંગનો પરિચય", SabhaRules.Title(sabha, "gu"));
            Assert.AreEqual("સત્સંગ એટલે શું.", SabhaRules.Description(sabha, "gu"));
            Assert.AreEqual("Introduction to Satsang", SabhaRules.Title(sabha, "en"));
            sabha.title.gu = " ";
            sabha.description.gu = null;
            Assert.AreEqual("Introduction to Satsang", SabhaRules.Title(sabha, "gu"), "empty Gujarati: English");
            Assert.AreEqual("What Satsang means.", SabhaRules.Description(sabha, "gu"));

            // The page header is written from the drawn language, the same variable as the blocks.
            var detail = Source("Scripts/UI/Screens/SabhaDetailScreen" + Cs);
            StringAssert.Contains("var language = SabhaRules.DrawLanguage(ContentLanguage);", detail);
            StringAssert.Contains("if (title != null) title.text = SabhaRules.Title(sabha, language);", detail);
            StringAssert.Contains("var about = SabhaRules.Description(sabha, language);", detail);
        }

        // ---- PDF and title: one language ----

        [Test]
        public void PdfAndTitle_UseTheSameLanguage()
        {
            var sabha = ServerSabha();
            var pdf = BlockOf(sabha, 23);
            foreach (var content in new[] { "gu", "GU", "en", null, "fr" })
            {
                var language = SabhaRules.DrawLanguage(content);
                var file = SabhaRules.PdfFileFor(pdf, language);
                bool gujaratiTitle = SabhaRules.Title(sabha, language) == "સત્સંગનો પરિચય";
                Assert.AreEqual(gujaratiTitle, file.language == "gu", (content ?? "null") + ": the title and the PDF agree");
                Assert.AreEqual(gujaratiTitle, SabhaRules.BlockTitle(pdf, language) == "નોંધ", (content ?? "null") + ": the PDF card title too");
            }
            Assert.AreEqual("gu", SabhaRules.DrawLanguage("gu"));
            Assert.AreEqual("en", SabhaRules.DrawLanguage(null));

            // A language change without an event (GET /me) is caught before a tap and on show.
            Assert.IsTrue(SabhaRules.NeedsRedraw(null, "en"), "never drawn");
            Assert.IsTrue(SabhaRules.NeedsRedraw("en", "gu"));
            Assert.IsFalse(SabhaRules.NeedsRedraw("gu", "GU"));
            Assert.IsFalse(SabhaRules.NeedsRedraw("en", null));

            var detail = Source("Scripts/UI/Screens/SabhaDetailScreen" + Cs);
            StringAssert.Contains("var language = Language;   // the title's language", detail, "the PDF tap uses the drawn language");
            StringAssert.Contains("App.ProfilesRefreshed += CheckLanguage;", detail);
            StringAssert.Contains("App.ProfilesRefreshed -= CheckLanguage;", detail);
            Assert.IsFalse(Regex.IsMatch(detail, @"MediaFor\(block, ContentLanguage\)|PdfFileFor\(block, ContentLanguage\)"),
                "taps never read the content language past the drawn one");
            var learn = Source("Scripts/UI/Screens/LearnScreen" + Cs);
            StringAssert.Contains("App.ProfilesRefreshed += CheckLanguage;", learn);
            StringAssert.Contains("App.ProfilesRefreshed -= CheckLanguage;", learn);
            StringAssert.Contains("var language = SabhaRules.DrawLanguage(ContentLanguage);   // the language of the card's title", learn);
        }

        // ---- audio ----

        [Test]
        public void AudioBlock_PlaysItsOwnServerUrl()
        {
            var sabha = ServerSabha();
            var first = SabhaRules.MediaFor(BlockOf(sabha, 21), "gu").url;
            var second = SabhaRules.MediaFor(BlockOf(sabha, 22), "gu").url;
            Assert.AreEqual("https://example.test/media/learn/sabhas/audio/aaaa.mp3", first);
            Assert.AreEqual("https://example.test/media/learn/sabhas/audio/bbbb.mp3", second);

            var output = new FakeOutput();
            var player = new SabhaAudioPlayer(output);
            player.Toggle(21, first);
            player.Toggle(22, second);
            CollectionAssert.AreEqual(new[] { "start " + first, "stop", "start " + second }, output.Calls, "one at a time, each its own file");
            Assert.AreEqual(22, player.Current);
            Assert.AreEqual(second, player.CurrentUrl);
            StringAssert.Contains("var url = SabhaRules.MediaFor(block, Language)?.url;   // this block's own server URL",
                Source("Scripts/UI/Screens/SabhaDetailScreen" + Cs));
        }

        [Test]
        public void ReplacedAudio_NotTheOldClip()
        {
            const string oldUrl = "https://example.test/media/learn/sabhas/audio/aaaa.mp3";
            const string newUrl = "https://example.test/media/learn/sabhas/audio/cccc.mp3";   // replaced: new hash, new URL
            var output = new FakeOutput();
            var player = new SabhaAudioPlayer(output);
            player.Toggle(21, oldUrl);
            player.Toggle(21, oldUrl);   // paused
            player.Toggle(21, newUrl);   // the page got the new copy: same block, new file
            CollectionAssert.AreEqual(new[] { "start " + oldUrl, "pause", "stop", "start " + newUrl }, output.Calls,
                "the new file is loaded, the old clip is never resumed");

            // A fresh copy while the old one plays: it stops; the same URL keeps playing.
            player.StopIfChanged(id => id == 21 ? newUrl : null);
            Assert.AreEqual(21, player.Current, "unchanged: keeps playing");
            player.StopIfChanged(id => id == 21 ? oldUrl : null);
            Assert.AreEqual(0, player.Current, "replaced on the server: stops");
            player.Toggle(22, "https://example.test/b.mp3");
            player.StopIfChanged(id => null);
            Assert.AreEqual(0, player.Current, "block removed: stops");

            // No audio cache on the device that could serve an old file: every start downloads the URL it is given.
            var manager = Source("Scripts/Core/AudioManager" + Cs);
            StringAssert.Contains("UnityWebRequestMultimedia.GetAudioClip(url,", manager);
            StringAssert.Contains("audio?.StopIfChanged(", Source("Scripts/UI/Screens/SabhaDetailScreen" + Cs));
        }

        [Test]
        public void SafeLogging_NoUrlsOrTexts()
        {
            foreach (var file in new[] { "Scripts/Core/Sabhas", "Scripts/UI/Screens/SabhaDetailScreen", "Scripts/UI/Screens/LearnScreen" })
                foreach (var line in Source(file + Cs).Split('\n').Where(l => l.Contains("Debug.Log")))
                    Assert.IsFalse(Regex.IsMatch(line, @"\b(url|Url|CurrentUrl|title|language|request)\b"), file + ": " + line.Trim());
        }
    }
}
