using System;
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
    /// Learn part 2, Sabhas connected to the server (26 Dec 2026; backend docs/postman-sabhas.md, GET /learn/sabhas and
    /// GET /learn/sabhas/{id}): the server's field names mapped onto the app's models, Gujarati when written else English
    /// (the content language, the same rule as the Sanatan PDFs), every block type from server data, the list and each
    /// opened Sabha saved for offline, the quiz button only with an active quiz group, and safe logging.
    /// </summary>
    public class SabhasServer26DecTests
    {
        const string Cs = ".cs", Uxml = ".uxml", Uss = ".uss", Json = ".json";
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

        // The answers exactly as in the backend docs (example.test instead of the local server).
        const string ListAnswer = @"{ ""sabhas"": [ {
  ""id"": 1, ""number"": 1, ""title"": { ""en"": ""Sabha 1"", ""gu"": ""સભા ૧"" }, ""description"": { ""en"": ""Introduction"", ""gu"": null },
  ""cover"": { ""url"": ""https://example.test/media/learn/sabhas/covers/c.png"", ""version"": ""9c1f"", ""width"": 600, ""height"": 800 },
  ""blockCount"": 5, ""hasQuiz"": true },
  { ""id"": 2, ""number"": 7, ""title"": { ""en"": ""Sabha 7"", ""gu"": null }, ""description"": null,
  ""cover"": null, ""blockCount"": 0, ""hasQuiz"": false } ] }";

        const string DetailAnswer = @"{ ""sabha"": {
  ""id"": 1, ""number"": 1, ""title"": { ""en"": ""Sabha 1"", ""gu"": ""સભા ૧"" }, ""description"": { ""en"": ""Introduction"", ""gu"": null },
  ""cover"": null, ""blockCount"": 5, ""hasQuiz"": true,
  ""quizGroup"": { ""id"": 3, ""mode"": ""satsang"", ""name"": { ""en"": ""Sabha 1-10"", ""gu"": null }, ""type"": ""sabha_range"" },
  ""blocks"": [
    { ""id"": 10, ""type"": ""text"", ""text"": { ""en"": ""First line\nSecond line"", ""gu"": ""પહેલી લીટી\nબીજી લીટી"" } },
    { ""id"": 11, ""type"": ""image"", ""caption"": { ""en"": ""Mandir"", ""gu"": null },
      ""image"": { ""url"": ""https://example.test/media/learn/sabhas/images/i.png"", ""version"": ""v11"", ""mimeType"": ""image/png"", ""size"": 81234, ""width"": 1200, ""height"": 800 } },
    { ""id"": 12, ""type"": ""audio"", ""title"": { ""en"": ""Kirtan"", ""gu"": ""કીર્તન"" },
      ""audio"": { ""url"": ""https://example.test/media/learn/sabhas/audio/a.mp3"", ""version"": ""v12"", ""mimeType"": ""audio/mpeg"", ""size"": 4812345, ""duration"": 301.2 } },
    { ""id"": 13, ""type"": ""video_link"", ""title"": { ""en"": ""Katha"", ""gu"": null },
      ""video"": { ""url"": ""https://www.youtube.com/watch?v=dQw4w9WgXcQ"", ""provider"": ""youtube"", ""videoId"": ""dQw4w9WgXcQ"" } },
    { ""id"": 14, ""type"": ""pdf"", ""title"": { ""en"": ""Notes"", ""gu"": null }, ""files"": {
      ""en"": { ""url"": ""https://example.test/media/learn/sabhas/pdfs/p.pdf"", ""version"": ""v14"", ""mimeType"": ""application/pdf"", ""size"": 1843200, ""pageCount"": 12 },
      ""gu"": { ""url"": null, ""version"": null, ""mimeType"": null, ""size"": null, ""pageCount"": null } } }
  ] } }";

        static SabhaList ServerList() => SabhaMapping.List(ApiClient.Deserialize<SabhaListJson>(ListAnswer));

        static Sabha ServerSabha() => SabhaMapping.One(ApiClient.Deserialize<SabhaDetailJson>(DetailAnswer).sabha);

        static SabhaBlock BlockOf(Sabha sabha, long id) => sabha.blocks.First(b => b.id == id);

        sealed class FakeSource : ISabhaSource
        {
            public SabhaList List;
            public Sabha One;
            public Exception Error;

            public Task<SabhaList> Load() => Error != null ? Task.FromException<SabhaList>(Error) : Task.FromResult(List);

            public Task<Sabha> LoadOne(long id) => Error != null ? Task.FromException<Sabha>(Error) : Task.FromResult(One);
        }

        static T Throws<T>(Func<Task> call) where T : Exception
        {
            try { call().GetAwaiter().GetResult(); }
            catch (T e) { return e; }
            Assert.Fail("expected " + typeof(T).Name);
            return null;
        }

        // ---- the Gujarati bug: Gujarati when written, English only as the fallback ----

        [Test]
        public void Gujarati_WhenWritten_ElseEnglish_TheSameRuleAsThePdfs()
        {
            var sabha = ServerSabha();
            Assert.AreEqual("સભા ૧", SabhaRules.Title(sabha, "gu"), "Gujarati content language: the Gujarati title");
            Assert.AreEqual("Sabha 1", SabhaRules.Title(sabha, "en"));
            Assert.AreEqual("Introduction", SabhaRules.Description(sabha, "gu"), "no Gujarati description: English");
            CollectionAssert.AreEqual(new[] { "પહેલી લીટી", "બીજી લીટી" }, SabhaRules.Paragraphs(BlockOf(sabha, 10), "gu"));
            Assert.AreEqual("કીર્તન", SabhaRules.BlockTitle(BlockOf(sabha, 12), "gu"));
            Assert.AreEqual("Katha", SabhaRules.BlockTitle(BlockOf(sabha, 13), "gu"), "no Gujarati title: English");
            Assert.AreEqual("Mandir", SabhaRules.Caption(BlockOf(sabha, 11), "gu"));

            // Exactly the PDFs' rule (LearnRules.Text) for the same {en, gu} text.
            var text = new LearnText { en = "English", gu = "ગુજરાતી" };
            foreach (var language in new[] { "en", "gu", "GU", null })
                Assert.AreEqual(LearnRules.Text(text, language), SabhaRules.Title(new Sabha { title = text }, language), language ?? "null");
            var sabhas = Source("Scripts/Core/Sabhas" + Cs);
            StringAssert.Contains("public static string Title(Sabha sabha, string language) => LearnRules.Text(sabha?.title, language) ?? string.Empty;", sabhas);

            // The cards follow the content language, not the menus: Gujarati content with English menus, and back.
            UseLanguage("en");
            var list = SabhaRules.Shown(ServerList());
            Assert.AreEqual("સભા ૧", LearnScreen.SabhaCard(list[0], "gu", SabhaProgress.NotOpened).Q<Label>(className: LearnScreen.SabhaTitleClass).text);
            Assert.AreEqual("Sabha 7", LearnScreen.SabhaCard(list[1], "gu", SabhaProgress.NotOpened).Q<Label>(className: LearnScreen.SabhaTitleClass).text, "no Gujarati title: English");
            UseLanguage("gu");
            Assert.AreEqual("Sabha 1", LearnScreen.SabhaCard(list[0], "en", SabhaProgress.NotOpened).Q<Label>(className: LearnScreen.SabhaTitleClass).text);

            // Both screens take the language from the same place as the PDFs and redraw when it changes.
            var learn = Source("Scripts/UI/Screens/LearnScreen" + Cs);
            var detail = Source("Scripts/UI/Screens/SabhaDetailScreen" + Cs);
            StringAssert.Contains("string ContentLanguage => App == null ? Loc.Language : LearnScreen.ContentLanguageFor(App);", detail);
            StringAssert.Contains("var language = SabhaRules.DrawLanguage(ContentLanguage);", learn);
            StringAssert.Contains("App.Settings.ContentLanguageChanged += RefreshLanguage;", learn);
            StringAssert.Contains("App.Settings.ContentLanguageChanged -= RefreshLanguage;", learn);
            StringAssert.Contains("App.Settings.ContentLanguageChanged += RefreshLanguage;", detail);
            StringAssert.Contains("App.Settings.ContentLanguageChanged -= RefreshLanguage;", detail);
        }

        // ---- field mapping ----

        [Test]
        public void List_MapsTheServersFields_InItsOrder()
        {
            var list = SabhaRules.Shown(ServerList());
            Assert.AreEqual(2, list.Count);
            var first = list[0];
            Assert.AreEqual(1, first.id);
            Assert.AreEqual(1, first.number);
            Assert.AreEqual("Sabha 1", first.title.en);
            Assert.AreEqual("સભા ૧", first.title.gu);
            Assert.AreEqual("Introduction", first.description.en);
            Assert.IsNull(first.description.gu);
            Assert.AreEqual("9c1f", first.cover.version);
            Assert.AreEqual(600, first.cover.width);
            Assert.AreEqual(5, first.blockCount);
            Assert.IsTrue(first.hasQuiz);
            Assert.IsNull(first.blocks, "the list has no blocks");
            Assert.IsNull(first.quiz, "the list has no quiz group");
            Assert.IsNull(list[1].description);
            Assert.IsNull(list[1].cover);

            UseLanguage("en");
            Assert.AreEqual("5 parts", SabhaRules.PartsText(first, "en"), "the list: the server's blockCount");
            Assert.IsNull(SabhaRules.PartsText(list[1], "en"), "0 blocks: no count");
            Assert.AreEqual("Sabha 7", SabhaRules.NumberText(list[1]));
        }

        [Test]
        public void Detail_MapsEveryBlockAndTheQuizGroup()
        {
            var sabha = ServerSabha();
            CollectionAssert.AreEqual(new long[] { 10, 11, 12, 13, 14 }, sabha.blocks.Select(b => b.id).ToArray(), "the admin's order");

            var text = BlockOf(sabha, 10);
            Assert.AreEqual("text", text.type);
            Assert.AreEqual("First line\nSecond line", text.text.en);

            var image = BlockOf(sabha, 11);
            Assert.AreEqual("Mandir", image.caption.en);
            Assert.AreEqual("https://example.test/media/learn/sabhas/images/i.png", image.media.url);
            Assert.AreEqual("v11", image.media.version);
            Assert.AreEqual(1200, image.media.width);
            Assert.AreEqual(800, image.media.height);
            Assert.AreEqual(81234, image.media.size);

            var audio = BlockOf(sabha, 12);
            Assert.AreEqual("Kirtan", audio.title.en);
            Assert.AreEqual("https://example.test/media/learn/sabhas/audio/a.mp3", audio.media.url);
            Assert.AreEqual(301, audio.media.durationSeconds, "duration in seconds, rounded");

            var video = BlockOf(sabha, 13);
            Assert.AreEqual("https://www.youtube.com/watch?v=dQw4w9WgXcQ", video.url);
            Assert.AreEqual("youtube", video.provider);

            var pdf = BlockOf(sabha, 14);
            Assert.AreEqual("Notes", pdf.title.en);
            Assert.AreEqual("https://example.test/media/learn/sabhas/pdfs/p.pdf", pdf.media.url);
            Assert.AreEqual(12, pdf.media.pageCount);
            Assert.AreEqual(1843200, pdf.media.size);
            Assert.IsNull(pdf.mediaGu, "a Gujarati file with every field null = no Gujarati file");

            Assert.AreEqual(3, sabha.quiz.groupId);
            Assert.AreEqual("Sabha 1-10", sabha.quiz.name.en);
            Assert.AreEqual("satsang", sabha.quiz.mode);
            Assert.AreEqual("sabha_range", sabha.quiz.type);

            // An unknown block type is kept by the mapping and skipped by the page (an older app never shows half a block).
            var newer = SabhaMapping.One(new SabhaJson { id = 5, blocks = new List<SabhaBlockJson> { new SabhaBlockJson { id = 1, type = "poll" } } });
            Assert.AreEqual(0, SabhaRules.Blocks(newer, "en").Count);

            // The server source maps both calls; a Sabha without blocks gets an empty list (it loaded).
            var source = new ServerSabhaSource(
                () => Task.FromResult(ApiClient.Deserialize<SabhaListJson>(ListAnswer)),
                id => Task.FromResult(new SabhaDetailJson { sabha = new SabhaJson { id = id, number = 2 } }));
            Assert.AreEqual(2, source.Load().GetAwaiter().GetResult().sabhas.Count);
            var empty = source.LoadOne(9).GetAwaiter().GetResult();
            Assert.AreEqual(9, empty.id);
            Assert.IsNotNull(empty.blocks);

            var auth = Source("Scripts/Networking/AuthService" + Cs);
            StringAssert.Contains("api.Get<SatsangSpark.Core.SabhaListJson>(\"/learn/sabhas\")", auth, "with the session's token (SabhaToken28DecTests)");
            StringAssert.Contains("api.Get<SatsangSpark.Core.SabhaDetailJson>(\"/learn/sabhas/\" + id.ToString(System.Globalization.CultureInfo.InvariantCulture))", auth);
        }

        // ---- each block type from server data ----

        [Test]
        public void TextAndImage_FromServerData()
        {
            UseLanguage("gu");
            var sabha = ServerSabha();
            var text = SabhaDetailScreen.Block(BlockOf(sabha, 10), "gu", null);
            Assert.AreEqual(2, text.Query<Label>(className: SabhaDetailScreen.ParagraphClass).ToList().Count, "a line break = a new paragraph");
            Assert.IsTrue(text.ClassListContains(SabhaDetailScreen.TextGujaratiClass));

            var asked = new List<long>();
            var image = SabhaDetailScreen.Block(BlockOf(sabha, 11), "gu", new SabhaDetailScreen.BlockActions { LoadImage = (_, b) => asked.Add(b.id) });
            var picture = image.Q(className: SabhaDetailScreen.ImagePictureClass);
            Assert.IsNotNull(picture.Q(className: SabhaDetailScreen.ImagePlaceholderClass), "a placeholder while it loads");
            Assert.IsFalse(picture.ClassListContains(SabhaDetailScreen.ImageLoadedClass));
            CollectionAssert.AreEqual(new long[] { 11 }, asked, "the picture is loaded from the server");
            Assert.AreEqual(600f, SabhaRules.ImageHeight(900, BlockOf(sabha, 11).media), 0.01f, "its own ratio (1200 × 800)");
            Assert.AreEqual("sabha_11_v11.png", SabhaRules.ImageFileName(BlockOf(sabha, 11), BlockOf(sabha, 11).media), "cached by block id + version");
            var uss = Source("UI/Resources/Screens/Learn" + Uss);
            StringAssert.Contains(".sabha-image__picture--loaded .sabha-image__placeholder {\n    display: none;", uss);
            var detail = Source("Scripts/UI/Screens/SabhaDetailScreen" + Cs);
            StringAssert.Contains("picture.AddToClassList(ImageLoadedClass);   // hides the placeholder", detail);
            StringAssert.Contains("App.LearnCovers.Get(media.url, SabhaRules.ImageFileName(block, media), SabhaRules.ImageMaxPixels)", detail);
        }

        [Test]
        public void Audio_FromServerData_LoadingErrorRetryAndInternet()
        {
            UseLanguage("en");
            var block = BlockOf(ServerSabha(), 12);
            var toggled = new List<long>();
            var row = SabhaDetailScreen.Block(block, "en", new SabhaDetailScreen.BlockActions { ToggleAudio = b => toggled.Add(b.id) });
            var time = row.Q<Label>(className: SabhaDetailScreen.AudioTimeClass);
            var retry = row.Q<Button>(className: SabhaDetailScreen.AudioRetryClass);
            Assert.AreEqual("0:00 / 5:01", time.text, "the server's duration");
            Assert.AreEqual(DisplayStyle.None, retry.style.display.value);

            SabhaDetailScreen.ShowAudio(row, SabhaAudioState.Loading, 0, 301);
            Assert.AreEqual("Loading audio…", time.text, "loading while it downloads");
            Assert.IsTrue(row.ClassListContains(SabhaDetailScreen.AudioLoadingClass));
            Assert.AreEqual(DisplayStyle.None, retry.style.display.value);

            SabhaDetailScreen.ShowAudio(row, SabhaAudioState.Failed, 0, 301);
            Assert.AreEqual("This audio could not be played.", time.text);
            Assert.AreEqual(DisplayStyle.Flex, retry.style.display.value, "a clear error with Try again");
            Assert.AreEqual("Try again", retry.text);
            StringAssert.Contains("retry.clicked += () => actions?.ToggleAudio?.Invoke(block);", Source("Scripts/UI/Screens/SabhaDetailScreen" + Cs), "Try again plays it again");
            Assert.AreEqual(0, toggled.Count, "building the row plays nothing");

            SabhaDetailScreen.ShowAudio(row, SabhaAudioState.Stopped, 0, 301, needsInternet: true);
            Assert.AreEqual(Loc.Get("learn.sabha_audio_needs_internet"), time.text, "offline: it says the audio needs the internet");
            Assert.AreEqual(DisplayStyle.Flex, retry.style.display.value);

            SabhaDetailScreen.ShowAudio(row, SabhaAudioState.Playing, 30, 301);
            Assert.AreEqual("0:30 / 5:01", time.text);
            Assert.AreEqual(DisplayStyle.None, retry.style.display.value);

            // The rule: a server audio needs a connection to start; one playing or paused keeps going; samples never need one.
            Assert.IsTrue(SabhaRules.AudioNeedsInternet(block.media.url, false, SabhaAudioState.Stopped));
            Assert.IsTrue(SabhaRules.AudioNeedsInternet(block.media.url, false, SabhaAudioState.Failed));
            Assert.IsFalse(SabhaRules.AudioNeedsInternet(block.media.url, false, SabhaAudioState.Playing));
            Assert.IsFalse(SabhaRules.AudioNeedsInternet(block.media.url, false, SabhaAudioState.Paused));
            Assert.IsFalse(SabhaRules.AudioNeedsInternet(block.media.url, true, SabhaAudioState.Stopped));
            Assert.IsFalse(SabhaRules.AudioNeedsInternet("resource:Audio/Sfx/tap", false, SabhaAudioState.Stopped));

            // It plays from the server URL through the app's one AudioManager source (one at a time, stopped on leave).
            var detail = Source("Scripts/UI/Screens/SabhaDetailScreen" + Cs);
            StringAssert.Contains("audio = new SabhaAudioPlayer(new SabhaAudioOutput(App?.Audio));", detail);
            StringAssert.Contains("audio.Toggle(block.id, url);", detail);
            StringAssert.Contains("if (SabhaRules.AudioNeedsInternet(url, LearnScreen.Online(), audio.StateOf(block.id)))", detail);
            var manager = Source("Scripts/Core/AudioManager" + Cs);
            StringAssert.Contains("UnityWebRequestMultimedia.GetAudioClip(url,", manager);
            StringAssert.Contains("if (pausedNow && talk != null && TalkState == SabhaAudioState.Playing) PauseTalk();", manager, "paused in the background");
        }

        [Test]
        public void VideoLink_FromServerData_OpensOutside_YouTubeOrVimeo()
        {
            UseLanguage("en");
            var block = BlockOf(ServerSabha(), 13);
            Assert.AreEqual("https://www.youtube.com/watch?v=dQw4w9WgXcQ", SabhaRules.VideoUrl(block));
            var card = SabhaDetailScreen.Block(block, "en", null);
            Assert.IsTrue(card is Button && card.ClassListContains(SabhaDetailScreen.VideoClass));
            Assert.AreEqual("Opens YouTube", card.Q<Label>(className: SabhaDetailScreen.VideoNoteClass).text);
            Assert.AreEqual("Katha", card.Q<Label>(className: SabhaDetailScreen.BlockTitleClass).text);
            StringAssert.Contains("void Open() => LearnScreen.UrlOpener?.Invoke(url);", Source("Scripts/UI/Screens/SabhaDetailScreen" + Cs), "opens outside the app");

            var vimeo = new SabhaBlock { id = 20, type = "video_link", url = "https://vimeo.com/76979871", provider = "vimeo" };
            Assert.AreEqual("Opens Vimeo", SabhaDetailScreen.Block(vimeo, "en", null).Q<Label>(className: SabhaDetailScreen.VideoNoteClass).text);
            Assert.AreEqual("learn.sabha_opens_vimeo", SabhaRules.VideoNoteKey(new SabhaBlock { url = "https://vimeo.com/1" }), "no provider: from the link");
            Assert.AreEqual("learn.sabha_opens_youtube", SabhaRules.VideoNoteKey(block));

            Assert.IsTrue(SabhaRules.VideoNeedsGate(explore: true, childPlaying: false), "Explore: a grown-up first");
            Assert.IsTrue(SabhaRules.VideoNeedsGate(explore: false, childPlaying: true), "a child: a grown-up first");
            Assert.IsFalse(SabhaRules.VideoNeedsGate(explore: false, childPlaying: false));
            StringAssert.Contains("App.Screens.Push(new ParentalGateScreen(Open));", Source("Scripts/UI/Screens/SabhaDetailScreen" + Cs));
        }

        /// <summary>The video site is found from the link's host (Uri.Host), not from text anywhere in the link; the host
        /// names live in Networking (not UI text), never in screen or rules code.</summary>
        [Test]
        public void VideoHosts_ByUriHost_NotInScreenCode()
        {
            Assert.IsTrue(VideoHosts.IsVimeo("https://vimeo.com/76979871"));
            Assert.IsTrue(VideoHosts.IsVimeo("https://player.vimeo.com/video/1"), "a subdomain");
            Assert.IsTrue(VideoHosts.IsVimeo(" HTTPS://WWW.VIMEO.COM/1 "), "case and spaces");
            Assert.IsFalse(VideoHosts.IsVimeo("https://www.youtube.com/watch?v=x&ref=vimeo.com"), "only the host counts");
            Assert.IsFalse(VideoHosts.IsVimeo("https://notvimeo.com/1"), "not a subdomain");
            Assert.IsFalse(VideoHosts.IsVimeo("vimeo"), "not a link");
            Assert.IsFalse(VideoHosts.IsVimeo(null));
            Assert.IsTrue(VideoHosts.IsYouTube("https://www.youtube.com/watch?v=x"));
            Assert.IsTrue(VideoHosts.IsYouTube("https://m.youtube.com/watch?v=x"));
            Assert.IsTrue(VideoHosts.IsYouTube("https://youtu.be/x"));
            Assert.IsFalse(VideoHosts.IsYouTube("https://vimeo.com/1"));

            Assert.AreEqual("learn.sabha_opens_youtube", SabhaRules.VideoNoteKey(new SabhaBlock { url = "https://youtu.be/x?from=vimeo.com" }));
            Assert.AreEqual("learn.sabha_opens_vimeo", SabhaRules.VideoNoteKey(new SabhaBlock { url = "https://player.vimeo.com/video/1" }));

            var dotCom = new Regex(@"""[a-z0-9\-]+\.(com|be)""");
            foreach (var file in new[] { "Scripts/Core/Sabhas", "Scripts/UI/Screens/SabhaDetailScreen", "Scripts/UI/Screens/LearnScreen" })
                Assert.IsFalse(dotCom.IsMatch(Source(file + Cs)), file + ": a host name in UI / rules code");
            StringAssert.Contains("uri.Host", Source("Scripts/Networking/VideoHosts" + Cs));
        }

        [Test]
        public void Pdf_FromServerData_GujaratiFileWhenThere_OwnCacheAndPage()
        {
            UseLanguage("en");
            var block = BlockOf(ServerSabha(), 14);
            var en = SabhaRules.PdfFileFor(block, "en");
            var guFallback = SabhaRules.PdfFileFor(block, "gu");
            Assert.AreEqual("en", guFallback.language, "no Gujarati file: the English one");
            Assert.AreEqual(en.url, guFallback.url);
            Assert.AreEqual(SabhaRules.PdfScope, en.scope);
            Assert.AreEqual(14, en.id);
            Assert.AreEqual(12, en.pageCount);
            Assert.AreEqual("pdf_sabha_14_en_v14.pdf", LearnRules.PdfFileName(en), "its own cache file, never a Sanatan PDF's");

            var withGu = SabhaMapping.Block(new SabhaBlockJson
            {
                id = 14, type = "pdf", title = new LearnText { en = "Notes" },
                files = new SabhaFilesJson
                {
                    en = new SabhaFileJson { url = "https://example.test/en.pdf", version = "a", pageCount = 12 },
                    gu = new SabhaFileJson { url = "https://example.test/gu.pdf", version = "b", pageCount = 9 },
                },
            });
            var gu = SabhaRules.PdfFileFor(withGu, "gu");
            Assert.AreEqual("gu", gu.language);
            Assert.AreEqual("https://example.test/gu.pdf", gu.url);
            Assert.AreEqual("pdf_sabha_14_gu_b.pdf", LearnRules.PdfFileName(gu), "the Gujarati file has its own cache file and last page");
            Assert.AreEqual("en", SabhaRules.PdfFileFor(withGu, "en").language, "English: always the English file");

            var card = SabhaDetailScreen.Block(withGu, "gu", null);
            Assert.AreEqual(Loc.Count("learn.pages", 9), card.Q<Label>(className: LearnScreen.CardPagesClass).text, "the page count of the file that opens");
            var detail = Source("Scripts/UI/Screens/SabhaDetailScreen" + Cs);
            StringAssert.Contains("App.Screens.Push(new PdfReaderScreen(file, SabhaRules.BlockTitle(block, language)));", detail);
            StringAssert.Contains("LearnScreen.OpenProblem(App.Learn.Pdfs, file, LearnRules.OpenModeHere, LearnScreen.Online())", detail, "a cached PDF opens offline");
        }

        // ---- offline ----

        [Test]
        public void Offline_TheLastListIsSaved_AndShownWhenTheServerCannotBeReached()
        {
            var store = new MemoryStore();
            var online = new SabhaService(new FakeSource { List = ServerList() }, null, store);
            Assert.AreEqual(2, online.Load().GetAwaiter().GetResult().Count);
            Assert.IsNotNull(store.Get(SabhaService.SavedListKey));

            // A new app start without a connection.
            var offline = new SabhaService(new FakeSource { Error = new ApiException(0, "NETWORK", "offline") }, null, store);
            Assert.AreEqual(2, offline.LastOrSaved.Count, "shown at once");
            var error = Throws<ApiException>(() => offline.Load());
            Assert.IsTrue(error.IsNetwork);
            var saved = offline.Saved();
            CollectionAssert.AreEqual(new long[] { 1, 2 }, saved.Select(s => s.id).ToArray(), "the server's order is kept");
            Assert.AreEqual("સભા ૧", saved[0].title.gu, "both languages are saved");
            Assert.IsTrue(saved[0].hasQuiz);
            Assert.AreEqual(5, saved[0].blockCount);
            Assert.AreEqual(LearnListState.Ready, SabhaRules.State(false, true, saved));
            Assert.IsTrue(SabhaRules.ShowsOfflineNote(true, saved), "with the Offline note");
            Assert.IsFalse(SabhaRules.ShowsOfflineNote(false, saved));
            Assert.IsFalse(SabhaRules.ShowsOfflineNote(true, null), "nothing saved: the error + Try again");

            var uxml = Source("UI/Resources/Screens/Learn" + Uxml);
            StringAssert.Contains("<SatsangSpark.UI.StartsHidden name=\"sabhas-offline-note\" class=\"learn__offline\">", uxml);
            var learn = Source("Scripts/UI/Screens/LearnScreen" + Cs);
            StringAssert.Contains("sabhas = App?.Sabhas?.LastOrSaved;", learn);
            StringAssert.Contains("sabhas = sabhas ?? App.Sabhas.Saved();", learn);
            StringAssert.Contains("Show(sabhaOfflineNote, !sabhaBusy && SabhaRules.ShowsOfflineNote(sabhaFailed, sabhas));", learn);
        }

        [Test]
        public void Offline_EachOpenedSabhaIsSaved_PrunedWhenGone()
        {
            var store = new MemoryStore();
            var source = new FakeSource { List = ServerList(), One = ServerSabha() };
            var service = new SabhaService(source, null, store);
            var loaded = service.LoadSabha(1).GetAwaiter().GetResult();
            Assert.AreEqual(5, loaded.blocks.Count);
            Assert.IsNotNull(store.Get(SabhaService.SavedSabhaPrefix + "1"));

            // A new app start without a connection: the saved Sabha shows with all its blocks and its quiz group.
            var offline = new SabhaService(new FakeSource { Error = new ApiException(0, "NETWORK", "offline") }, null, store);
            Throws<ApiException>(() => offline.LoadSabha(1));
            var saved = offline.SavedSabha(1);
            Assert.IsNotNull(saved);
            Assert.IsTrue(SabhaRules.SameContent(loaded, saved), "the same blocks, texts and files");
            Assert.AreEqual("https://example.test/media/learn/sabhas/pdfs/p.pdf", saved.blocks.Last().media.url, "its PDF opens from the cache");
            Assert.IsTrue(SabhaRules.HasQuiz(saved));
            Assert.AreEqual(LearnListState.Ready, SabhaRules.DetailState(false, true, saved));
            Assert.IsTrue(SabhaRules.ShowsOfflineNote(true, saved));
            Assert.IsNull(offline.SavedSabha(2), "never opened: nothing saved");
            Assert.AreEqual(LearnListState.Error, SabhaRules.DetailState(false, true, null));
            Assert.AreEqual(LearnListState.Loading, SabhaRules.DetailState(true, false, null));
            Assert.AreEqual(LearnListState.Loading, SabhaRules.DetailState(true, false, new Sabha { id = 1 }), "the list's card has no blocks");

            // The admin unpublished it: a fresh list without it deletes the saved copy; so does a 404.
            source.List = new SabhaList { sabhas = new List<Sabha> { new Sabha { id = 2, number = 7 } } };
            service.Load().GetAwaiter().GetResult();
            Assert.IsNull(store.Get(SabhaService.SavedSabhaPrefix + "1"));
            Assert.IsNull(new SabhaService(source, null, store).SavedSabha(1));

            source.One = new Sabha { id = 2, number = 7, blocks = new List<SabhaBlock>() };
            service.LoadSabha(2).GetAwaiter().GetResult();
            Assert.IsNotNull(store.Get(SabhaService.SavedSabhaPrefix + "2"));
            source.Error = new ApiException(404, "SABHA_NOT_FOUND", "gone");
            Assert.AreEqual(404, Throws<ApiException>(() => service.LoadSabha(2)).Status);
            Assert.IsNull(store.Get(SabhaService.SavedSabhaPrefix + "2"));
            Assert.IsNull(service.SavedSabha(2));
            Assert.AreEqual("learn.sabha_gone", SabhaRules.DetailErrorKey(true));
            Assert.AreEqual("learn.sabha_error", SabhaRules.DetailErrorKey(false));

            var uxml = Source("UI/Resources/Screens/SabhaDetail" + Uxml);
            StringAssert.Contains("name=\"offline-note\"", uxml);
            StringAssert.Contains("name=\"loading\" class=\"spark-loader learn__loading\"", uxml);
            StringAssert.Contains("name=\"retry-button\" text=\"#common.try_again\"", uxml);
            var detail = Source("Scripts/UI/Screens/SabhaDetailScreen" + Cs);
            StringAssert.Contains("if (detail == null && summary != null) detail = App?.Sabhas?.SavedSabha(summary.id);", detail);
            StringAssert.Contains("var fresh = await App.Sabhas.LoadSabha(summary.id);", detail);
            StringAssert.Contains("Show(offlineNote, !busy && SabhaRules.ShowsOfflineNote(failed, detail));", detail);
        }

        // ---- quiz ----

        [Test]
        public void QuizButton_OnlyWithAnActiveQuizGroupFromTheServer()
        {
            var sabha = ServerSabha();
            Assert.IsTrue(SabhaRules.HasQuiz(sabha));
            var group = SabhaRules.QuizGroupOf(sabha);
            Assert.AreEqual(3, group.id, "opens that group");
            Assert.AreEqual("satsang", group.mode);
            Assert.AreEqual("sabha_range", group.type);
            Assert.AreEqual("Sabha 1-10", group.name.en);

            var noQuiz = SabhaMapping.One(ApiClient.Deserialize<SabhaDetailJson>(
                "{ \"sabha\": { \"id\": 4, \"number\": 4, \"hasQuiz\": false, \"quizGroup\": null, \"blocks\": [] } }").sabha);
            Assert.IsFalse(SabhaRules.HasQuiz(noQuiz), "quizGroup null (none linked, or not active): no button");
            Assert.IsNull(SabhaRules.QuizGroupOf(noQuiz));

            // The list says hasQuiz (the badge) but sends no group: the button waits for the Sabha itself.
            var card = SabhaRules.Shown(ServerList())[0];
            Assert.IsTrue(SabhaRules.ShowsQuizBadge(card));
            Assert.IsFalse(SabhaRules.HasQuiz(card));
            Assert.IsFalse(SabhaRules.ShowsQuizBadge(SabhaRules.Shown(ServerList())[1]));
            UseLanguage("en");
            Assert.IsNotNull(LearnScreen.SabhaCard(card, "en", SabhaProgress.NotOpened).Q<Label>(className: LearnScreen.SabhaQuizClass));

            var detail = Source("Scripts/UI/Screens/SabhaDetailScreen" + Cs);
            StringAssert.Contains("Show(quizArea, SabhaRules.HasQuiz(sabha));", detail);
            StringAssert.Contains("var group = SabhaRules.QuizGroupOf(Current);", detail);
            StringAssert.Contains("App.Screens.Push(new QuizPlayScreen(group));", detail);
        }

        // ---- texts and safe logging ----

        [Test]
        public void NewTexts_EnglishAndGujarati()
        {
            var en = Newtonsoft.Json.Linq.JObject.Parse(Source("Localization/en" + Json));
            var gu = Newtonsoft.Json.Linq.JObject.Parse(Source("Localization/gu" + Json));
            foreach (var key in new[] { "learn.sabha_audio_loading", "learn.sabha_audio_needs_internet", "learn.sabha_opens_vimeo", "learn.sabha_error", "learn.sabha_gone", "learn.sabha_audio_failed" })
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace((string)en[key]), "en " + key);
                Assert.IsFalse(string.IsNullOrWhiteSpace((string)gu[key]), "gu " + key);
                CollectionAssert.Contains(Sabhas24DecTests.GujaratiNeedsClientReview, key);
            }
            Assert.AreEqual("Opens Vimeo", (string)en["learn.sabha_opens_vimeo"]);
        }

        [Test]
        public void SafeLogging_NeverLogsAddressesOrRequests()
        {
            foreach (var file in new[] { "Scripts/Core/Sabhas", "Scripts/UI/Screens/SabhaDetailScreen", "Scripts/UI/Screens/LearnScreen", "Scripts/Core/AudioManager", "Scripts/UI/Learn/SabhaAudioOutput" })
            {
                foreach (var line in Source(file + Cs).Split('\n').Where(l => l.Contains("Debug.Log")))
                {
                    var code = line.Contains("//") ? line.Substring(0, line.IndexOf("//", StringComparison.Ordinal)) : line;
                    Assert.IsFalse(Regex.IsMatch(code, @"(?i)\b(url|uri|request|path)\b"), file + ": " + line.Trim());
                    Assert.IsFalse(Regex.IsMatch(code, @"\b(title|text|caption|description|json)\b"), file + ": " + line.Trim());
                }
            }
            foreach (var file in new[] { "Scripts/Core/Sabhas", "Scripts/UI/Screens/SabhaDetailScreen" })
                StringAssert.DoesNotContain("Debug.LogException", Source(file + Cs), file + ": an exception's message could hold an address");
        }
    }
}
