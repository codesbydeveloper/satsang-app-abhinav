using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Learn tab part 2, Sabhas (24 Dec 2026; design and structure from the local sample, no server call): the list by
    /// number with its own loading / empty / error + Try again, the cards ("Sabha 3", Quiz badge, progress, "N parts"),
    /// Gujarati → English fallback, the detail page's blocks (text, image, audio, video link, PDF), one audio at a time,
    /// the quiz button only when a quiz group is linked, and the data behind <see cref="ISabhaSource"/>.
    /// </summary>
    public class Sabhas24DecTests
    {
        const string Cs = ".cs", Uxml = ".uxml", Json = ".json";
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative)).Replace("\r\n", "\n");
        static JObject Strings(string language) => JObject.Parse(Source("Localization/" + language + Json));

        [TearDown]
        public void TearDown() => Loc.Reset();

        static void UseLanguage(string language)
        {
            Loc.Reset();
            foreach (var l in new[] { "en", "gu" }) Loc.Load(l, Source("Localization/" + l + Json));
            Loc.SetLanguage(language);
        }

        static LearnText T(string en, string gu) => new LearnText { en = en, gu = gu };

        static List<Sabha> SampleShown() => SabhaRules.Shown(SampleSabhaSource.Sample());

        sealed class ListSource : ISabhaSource
        {
            public SabhaList List;
            public Exception Error;
            public int Calls;

            public Task<SabhaList> Load()
            {
                Calls++;
                return Error != null ? Task.FromException<SabhaList>(Error) : Task.FromResult(List);
            }

            public Task<Sabha> LoadOne(long id) =>
                Error != null ? Task.FromException<Sabha>(Error) : Task.FromResult(List?.sabhas?.FirstOrDefault(s => s.id == id));
        }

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

        // ---- data: sample, order, source ----

        [Test]
        public void Sample_ThreeSabhas_WithEveryBlockType_InBothLanguages()
        {
            var shown = SampleShown();
            Assert.AreEqual(3, shown.Count);
            var types = shown.SelectMany(s => s.blocks).Select(b => SabhaRules.TypeOf(b.type)).ToList();
            foreach (SabhaBlockType type in Enum.GetValues(typeof(SabhaBlockType)))
                CollectionAssert.Contains(types, (SabhaBlockType?)type, type.ToString());
            foreach (var sabha in shown)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(sabha.title.en), "English title");
                Assert.IsFalse(string.IsNullOrWhiteSpace(sabha.title.gu), "Gujarati title");
                Assert.IsFalse(string.IsNullOrWhiteSpace(sabha.description.gu), "Gujarati description");
            }
            var ids = shown.SelectMany(s => s.blocks).Select(b => b.id).ToList();
            CollectionAssert.AllItemsAreUnique(ids, "block ids are unique (audio rows and PDF files use them)");
        }

        [Test]
        public void ListOrder_TheServersDisplayOrder_NullsDropped()
        {
            // Changed 26 Dec 2026: the server sends the admin's display order (backend docs), so the app never sorts by number.
            var list = new SabhaList
            {
                sabhas = new List<Sabha>
                {
                    new Sabha { id = 9, number = 3 }, null, new Sabha { id = 7, number = 0 },
                    new Sabha { id = 5, number = 1 }, new Sabha { id = 2, number = 2 }, new Sabha { id = 1, number = 2 },
                },
            };
            CollectionAssert.AreEqual(new long[] { 9, 7, 5, 2, 1 }, SabhaRules.Shown(list).Select(s => s.id).ToArray());
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, SampleShown().Select(s => s.number).ToArray());
            Assert.AreEqual(0, SabhaRules.Shown(null).Count);
        }

        [Test]
        public void Service_UsesItsSource_AndTheSourceCanBeReplaced()
        {
            var first = new ListSource { List = new SabhaList { sabhas = new List<Sabha> { new Sabha { id = 1, number = 1 } } } };
            var service = new SabhaService(first);
            Assert.IsNull(service.Last);
            var shown = service.Load().GetAwaiter().GetResult();
            Assert.AreEqual(1, shown.Count);
            Assert.AreSame(shown, service.Last);
            Assert.AreEqual(1, service.Find(1).number);
            var later = new ListSource { List = new SabhaList { sabhas = new List<Sabha>() } };
            service.Source = later;   // the screens only call Load
            Assert.AreEqual(0, service.Load().GetAwaiter().GetResult().Count);
            Assert.AreEqual(1, later.Calls);
            // Since 26 Dec 2026 the app uses the server source; the sample stays for tests (see SabhasServer26DecTests).
            var bootstrap = Source("Scripts/Core/AppBootstrap" + Cs);
            StringAssert.Contains("Context.Sabhas = new SabhaService(new ServerSabhaSource(auth.GetSabhas, auth.GetSabha), new SabhaProgressStore(prefs), prefs, () => auth.SabhaViewer);", bootstrap);
            StringAssert.DoesNotContain("new SampleSabhaSource()", bootstrap);
            StringAssert.Contains("public SabhaService Sabhas { get; internal set; }", Source("Scripts/Core/AppServices" + Cs));
            StringAssert.Contains("App.Sabhas.Load()", Source("Scripts/UI/Screens/LearnScreen" + Cs));
            var sample = Source("Scripts/Core/Sabhas" + Cs);
            StringAssert.Contains("public sealed class SampleSabhaSource : ISabhaSource", sample);
        }

        // ---- states ----

        [Test]
        public void States_Loading_Empty_Error_Ready()
        {
            Assert.AreEqual(LearnListState.Loading, SabhaRules.State(true, false, null));
            Assert.AreEqual(LearnListState.Error, SabhaRules.State(false, true, null));
            Assert.AreEqual(LearnListState.Empty, SabhaRules.State(false, false, new List<Sabha>()));
            Assert.AreEqual(LearnListState.Ready, SabhaRules.State(false, false, SampleShown()));
            Assert.AreEqual(LearnListState.Ready, SabhaRules.State(true, true, SampleShown()), "a list on screen stays while it reloads or fails");

            var empty = new SabhaService(new ListSource { List = new SabhaList() });
            Assert.AreEqual(LearnListState.Empty, SabhaRules.State(false, false, empty.Load().GetAwaiter().GetResult()));

            var failing = new SabhaService(new ListSource { Error = new InvalidOperationException("offline") });
            bool threw = false;
            try { failing.Load().GetAwaiter().GetResult(); }
            catch (InvalidOperationException) { threw = true; }   // the screen shows Error + Try again (nothing logged here)
            Assert.IsTrue(threw);
            Assert.IsNull(failing.Last);
        }

        [Test]
        public void LearnPage_HasTheSabhasSection_WithItsOwnStates()
        {
            var uxml = Source("UI/Resources/Screens/Learn" + Uxml);
            StringAssert.Contains("name=\"sabhas-slot\"", uxml);
            StringAssert.Contains("text=\"#learn.sabhas\"", uxml);
            StringAssert.Contains("name=\"sabhas-loading\"", uxml);
            StringAssert.Contains("name=\"sabhas-empty\"", uxml);
            StringAssert.Contains("text=\"#learn.sabhas_empty\"", uxml);
            StringAssert.Contains("name=\"sabhas-error\"", uxml);
            StringAssert.Contains("name=\"sabhas-retry\" text=\"#common.try_again\"", uxml);
            StringAssert.Contains("name=\"sabha-list\"", uxml);
            Assert.Less(uxml.IndexOf("name=\"pdf-list\"", StringComparison.Ordinal), uxml.IndexOf("name=\"sabhas-slot\"", StringComparison.Ordinal),
                "below the Sanatan PDFs");
            var code = Source("Scripts/UI/Screens/LearnScreen" + Cs);
            StringAssert.Contains("OnClick(\"sabhas-retry\", LoadSabhas);", code);
            StringAssert.Contains("SabhaRules.State(sabhaBusy || App?.Sabhas == null, sabhaFailed, sabhas)", code);
            StringAssert.Contains("App.Screens.Push(new SabhaDetailScreen(sabha));", code);
        }

        [Test]
        public void Texts_EnglishAndGujarati()
        {
            var en = Strings("en");
            var gu = Strings("gu");
            Assert.AreEqual("Sabhas", (string)en["learn.sabhas"]);
            Assert.AreEqual("સભા", (string)gu["learn.sabhas"]);
            Assert.AreEqual("No Sabhas yet", (string)en["learn.sabhas_empty"]);
            Assert.AreEqual("હજુ કોઈ સભા નથી", (string)gu["learn.sabhas_empty"]);
            Assert.AreEqual("Take the quiz", (string)en["learn.sabha_take_quiz"]);
            Assert.AreEqual("ક્વિઝ આપો", (string)gu["learn.sabha_take_quiz"]);
            Assert.AreEqual("Opens YouTube", (string)en["learn.sabha_opens_youtube"]);
            Assert.AreEqual("Sabha {0}", (string)en["learn.sabha_number"]);
            Assert.AreEqual("સભા {0}", (string)gu["learn.sabha_number"]);
            foreach (var key in en.Properties().Select(p => p.Name).Where(k => k.StartsWith("learn.sabha", StringComparison.Ordinal)))
            {
                Assert.IsNotNull(gu[key], "gu has " + key);
                CollectionAssert.Contains(GujaratiNeedsClientReview, key, "written by us: listed for the client's review");
            }
        }

        /// <summary>The Gujarati Sabha texts we wrote (the sample's content too): the client reviews them.</summary>
        public static readonly string[] GujaratiNeedsClientReview =
        {
            "learn.sabhas", "learn.sabhas_empty", "learn.sabhas_error", "learn.sabha_number", "learn.sabha_quiz_badge",
            "learn.sabha_parts", "learn.sabha_parts_one", "learn.sabha_in_progress", "learn.sabha_take_quiz",
            "learn.sabha_opens_youtube", "learn.sabha_video", "learn.sabha_audio", "learn.sabha_play", "learn.sabha_pause",
            "learn.sabha_audio_failed", "learn.sabha_pdf_unavailable", "learn.sabha_video_unavailable",
            // 26 Dec 2026 (server connection):
            "learn.sabha_audio_loading", "learn.sabha_audio_needs_internet", "learn.sabha_opens_vimeo", "learn.sabha_error",
            "learn.sabha_gone",
            // 29 Dec 2026 (Learn progress; learn.daily_cap is listed in LearnProgress29DecTests):
            "learn.sabha_quiz_locked",
        };

        [Test]
        public void Counts_UseThePluralHelper()
        {
            UseLanguage("en");
            CollectionAssert.Contains(Plural.Keys.ToList(), "learn.sabha_parts");
            var one = new Sabha { id = 1, blocks = new List<SabhaBlock> { new SabhaBlock { id = 1, type = "text", text = T("Hello", null) } } };
            Assert.AreEqual("1 part", SabhaRules.PartsText(one, "en"));
            Assert.AreEqual("4 parts", SabhaRules.PartsText(SampleShown()[0], "en"));
            UseLanguage("gu");
            Assert.AreEqual("1 ભાગ", SabhaRules.PartsText(one, "gu"));
            Assert.IsNull(SabhaRules.PartsText(new Sabha { id = 2 }, "gu"), "no blocks: no count");
            StringAssert.Contains("Loc.Count(\"learn.sabha_parts\", count)", Source("Scripts/Core/Sabhas" + Cs));
        }

        // ---- language fallback ----

        [Test]
        public void Texts_GujaratiWhenWritten_ElseEnglish()
        {
            var sabha = new Sabha { id = 1, number = 4, title = T("Seva", "સેવા"), description = T("About seva", null) };
            Assert.AreEqual("સેવા", SabhaRules.Title(sabha, "gu"));
            Assert.AreEqual("Seva", SabhaRules.Title(sabha, "en"));
            Assert.AreEqual("About seva", SabhaRules.Description(sabha, "gu"), "no Gujarati description: English");
            Assert.AreEqual("ગુજરાતી", SabhaRules.Title(new Sabha { title = T(null, "ગુજરાતી") }, "en"), "no English: Gujarati");
            Assert.IsNull(SabhaRules.Description(new Sabha(), "en"));

            var block = new SabhaBlock
            {
                id = 3, type = "audio", title = T("Katha", null),
                media = new SabhaMedia { url = "https://example.test/a-en.mp3" },
                mediaGu = new SabhaMedia { url = "https://example.test/a-gu.mp3" },
            };
            Assert.AreEqual("https://example.test/a-gu.mp3", SabhaRules.MediaFor(block, "gu").url);
            Assert.AreEqual("https://example.test/a-en.mp3", SabhaRules.MediaFor(block, "en").url);
            block.mediaGu = new SabhaMedia();
            Assert.AreEqual("https://example.test/a-en.mp3", SabhaRules.MediaFor(block, "gu").url, "no Gujarati file: English");
            Assert.AreEqual("Katha", SabhaRules.BlockTitle(block, "gu"));

            var text = new SabhaBlock { id = 4, type = "text", text = T("One\n\nTwo\r\nThree", "એક\nબે") };
            CollectionAssert.AreEqual(new[] { "એક", "બે" }, SabhaRules.Paragraphs(text, "gu"));
            CollectionAssert.AreEqual(new[] { "One", "Two", "Three" }, SabhaRules.Paragraphs(text, "en"));

            UseLanguage("gu");
            Assert.AreEqual("સભા 4", SabhaRules.NumberText(sabha), "the number in the app language");
            UseLanguage("en");
            Assert.AreEqual("Sabha 4", SabhaRules.NumberText(sabha));
            Assert.IsNull(SabhaRules.NumberText(new Sabha { number = 0 }));
        }

        // ---- blocks ----

        [Test]
        public void Blocks_KeepTheirOrder_UnknownAndEmptyOnesSkipped()
        {
            var sabha = new Sabha
            {
                id = 1,
                blocks = new List<SabhaBlock>
                {
                    new SabhaBlock { id = 1, type = "pdf" },
                    new SabhaBlock { id = 2, type = "quiz_card" },
                    new SabhaBlock { id = 3, type = "text", text = T("  ", null) },
                    new SabhaBlock { id = 4, type = "TEXT", text = T("Hello", null) },
                    new SabhaBlock { id = 5, type = "image", media = new SabhaMedia() },
                    new SabhaBlock { id = 6, type = "video_link", url = "https://www.youtube.com/" },
                    null,
                    new SabhaBlock { id = 7, type = "audio", media = new SabhaMedia { url = "https://example.test/a.mp3" } },
                },
            };
            CollectionAssert.AreEqual(new long[] { 1, 4, 6, 7 }, SabhaRules.Blocks(sabha, "en").Select(b => b.id).ToArray());
            UseLanguage("en");
            Assert.IsNull(SabhaDetailScreen.Block(sabha.blocks[1], "en", null), "unknown type: nothing");
            Assert.IsNull(SabhaDetailScreen.Block(sabha.blocks[2], "en", null), "empty text: nothing");
        }

        [Test]
        public void EachBlockType_Renders()
        {
            UseLanguage("en");
            var blocks = SampleShown().SelectMany(s => s.blocks).ToList();
            var loaded = new List<long>();
            var actions = new SabhaDetailScreen.BlockActions { LoadImage = (picture, block) => loaded.Add(block.id) };
            foreach (var block in blocks)
            {
                var element = SabhaDetailScreen.Block(block, "en", actions);
                Assert.IsNotNull(element, block.type);
                Assert.AreEqual("block-" + block.id, element.name);
                switch (SabhaRules.TypeOf(block.type))
                {
                    case SabhaBlockType.Text:
                        Assert.IsTrue(element.ClassListContains(SabhaDetailScreen.TextClass));
                        var paragraphs = element.Query<Label>(className: SabhaDetailScreen.ParagraphClass).ToList();
                        Assert.AreEqual(SabhaRules.Paragraphs(block, "en").Count, paragraphs.Count);
                        Assert.GreaterOrEqual(paragraphs.Count, 1);
                        foreach (var p in paragraphs) Assert.IsTrue(p.ClassListContains("text-fit--off"), "wraps, never shrinks");
                        Assert.IsFalse(element.ClassListContains(SabhaDetailScreen.TextGujaratiClass));
                        break;
                    case SabhaBlockType.Image:
                        Assert.IsTrue(element.ClassListContains(SabhaDetailScreen.ImageClass));
                        Assert.IsNotNull(element.Q(className: SabhaDetailScreen.ImagePictureClass));
                        Assert.AreEqual(block.caption != null, element.Q<Label>(className: SabhaDetailScreen.ImageCaptionClass) != null, "caption only when written");
                        CollectionAssert.Contains(loaded, block.id, "the picture is asked for");
                        break;
                    case SabhaBlockType.Audio:
                        Assert.IsTrue(element.ClassListContains(SabhaDetailScreen.AudioClass));
                        Assert.IsNotNull(element.Q<Button>(className: SabhaDetailScreen.AudioPlayClass));
                        Assert.IsNotNull(element.Q<SabhaGlyph>());
                        Assert.IsNotNull(element.Q(className: SabhaDetailScreen.AudioFillClass));
                        Assert.AreEqual("0:00", element.Q<Label>(className: SabhaDetailScreen.AudioTimeClass).text);
                        Assert.AreEqual(SabhaRules.BlockTitle(block, "en"), element.Q<Label>(className: SabhaDetailScreen.AudioTitleClass).text);
                        break;
                    case SabhaBlockType.VideoLink:
                        Assert.IsTrue(element is Button && element.ClassListContains(SabhaDetailScreen.VideoClass));
                        Assert.AreEqual("Opens YouTube", element.Q<Label>(className: SabhaDetailScreen.VideoNoteClass).text);
                        Assert.IsNotNull(element.Q<SabhaGlyph>(), "the play sign");
                        break;
                    case SabhaBlockType.Pdf:
                        Assert.IsTrue(element is Button && element.ClassListContains(SabhaDetailScreen.PdfClass));
                        Assert.IsNotNull(element.Q(className: LearnScreen.CoverClass));
                        Assert.AreEqual(SabhaRules.BlockTitle(block, "en"), element.Q<Label>(className: SabhaDetailScreen.BlockTitleClass).text);
                        break;
                }
            }
            UseLanguage("gu");
            var gu = SabhaDetailScreen.Block(blocks.First(b => b.type == "text"), "gu", null);
            Assert.IsTrue(gu.ClassListContains(SabhaDetailScreen.TextGujaratiClass), "Gujarati text gets its roomier spacing");
            var uss = Source("UI/Resources/Screens/Learn.uss");
            StringAssert.Contains(".sabha-text--gu .sabha-text__paragraph", uss);
            StringAssert.Contains(".sabha-image__picture {\n    height: 180px;\n    border-radius: 16px;\n    overflow: hidden;", uss);
        }

        [Test]
        public void Image_HeightFollowsTheWidth()
        {
            Assert.AreEqual(180f, SabhaRules.ImageHeight(360f, new SabhaMedia { width = 1774, height = 887 }), 0.5f);
            Assert.AreEqual(202.5f, SabhaRules.ImageHeight(360f, null), 0.01f, "16 : 9 until known");
            Assert.AreEqual(0f, SabhaRules.ImageHeight(0f, null));
            Assert.AreEqual("sabha_7_v2.jpg", SabhaRules.ImageFileName(new SabhaBlock { id = 7 }, new SabhaMedia { url = "https://example.test/p.jpg?x=1", version = "v2" }));
            Assert.IsNull(SabhaRules.ImageFileName(new SabhaBlock { id = 7 }, new SabhaMedia { url = SabhaRules.ResourceScheme + "Art/mascot" }), "app files are never cached");
            Assert.AreEqual("Art/mascot", SabhaRules.ResourcePath(SabhaRules.ResourceScheme + "Art/mascot"));
        }

        [Test]
        public void PdfBlock_OpensOurReader_WithItsOwnCacheAndPage()
        {
            var block = new SabhaBlock
            {
                id = 12, type = "pdf", title = T("Notes", null),
                media = new SabhaMedia { url = "https://example.test/n.pdf", version = "a1", size = 5, pageCount = 9 },
            };
            var file = SabhaRules.PdfFileFor(block, "gu");
            Assert.AreEqual(SabhaRules.PdfScope, file.scope);
            Assert.AreEqual("en", file.language, "no Gujarati file: English");
            Assert.AreEqual(9, file.pageCount);
            var sanatan = new PdfFile { id = 12, language = "en", url = "https://example.test/s.pdf", version = "a1" };
            Assert.AreEqual("pdf_12_en_a1.pdf", LearnRules.PdfFileName(sanatan), "Sanatan names unchanged");
            Assert.AreEqual("pdf_sabha_12_en_a1.pdf", LearnRules.PdfFileName(file));
            var store = new MemoryStore();
            var positions = new ReadingPositions(store);
            positions.Set(file, 3, 9);
            Assert.IsTrue(positions.Opened(file));
            Assert.IsFalse(positions.Opened(sanatan), "a Sanatan PDF with the same id is not touched");
            Assert.AreEqual(3, positions.Get(file, 9));
            Assert.IsNull(store.Get(ReadingPositions.Key(12, "en")));
            Assert.IsNull(SabhaRules.PdfFileFor(new SabhaBlock { id = 13, type = "pdf" }, "en"), "no file yet: the card says so");
            var code = Source("Scripts/UI/Screens/SabhaDetailScreen" + Cs);
            StringAssert.Contains("App.Screens.Push(new PdfReaderScreen(file, SabhaRules.BlockTitle(block, language)));", code);
            StringAssert.Contains("LearnScreen.OpenProblem(App.Learn.Pdfs, file, LearnRules.OpenModeHere, LearnScreen.Online())", code);
        }

        [Test]
        public void VideoLink_OpensOutside_AGrownUpFirstForChildrenAndExplore()
        {
            Assert.AreEqual("https://www.youtube.com/watch?v=x", SabhaRules.VideoUrl(new SabhaBlock { url = " https://www.youtube.com/watch?v=x " }));
            Assert.IsNull(SabhaRules.VideoUrl(new SabhaBlock { url = "javascript:alert(1)" }), "only web links");
            Assert.IsNull(SabhaRules.VideoUrl(new SabhaBlock()));
            Assert.IsTrue(SabhaRules.VideoNeedsGate(explore: true, childPlaying: false));
            Assert.IsTrue(SabhaRules.VideoNeedsGate(explore: false, childPlaying: true));
            Assert.IsFalse(SabhaRules.VideoNeedsGate(explore: false, childPlaying: false));
            var code = Source("Scripts/UI/Screens/SabhaDetailScreen" + Cs);
            StringAssert.Contains("void Open() => LearnScreen.UrlOpener?.Invoke(url);", code);
            StringAssert.Contains("App.Screens.Push(new ParentalGateScreen(Open));", code);
        }

        // ---- audio: one at a time ----

        [Test]
        public void Audio_OneAtATime_PauseResume_StopWhenLeaving()
        {
            var output = new FakeOutput();
            var player = new SabhaAudioPlayer(output);
            int changed = 0;
            player.Changed += () => changed++;

            player.Toggle(1, "resource:a");
            Assert.AreEqual(1, player.Current);
            Assert.AreEqual(SabhaAudioState.Playing, player.StateOf(1));

            player.Toggle(2, "resource:b");
            Assert.AreEqual(2, player.Current, "the second audio takes over");
            Assert.AreEqual(SabhaAudioState.Stopped, player.StateOf(1), "the first one stopped");
            CollectionAssert.AreEqual(new[] { "start resource:a", "stop", "start resource:b" }, output.Calls);

            player.Toggle(2, "resource:b");
            Assert.AreEqual(SabhaAudioState.Paused, player.StateOf(2));
            player.Toggle(2, "resource:b");
            Assert.AreEqual(SabhaAudioState.Playing, player.StateOf(2));

            output.State = SabhaAudioState.Loading;
            int calls = output.Calls.Count;
            player.Toggle(2, "resource:b");
            Assert.AreEqual(calls, output.Calls.Count, "a second tap while it loads changes nothing");

            output.State = SabhaAudioState.Stopped;   // it reached its end
            player.Toggle(2, "resource:b");
            Assert.AreEqual("start resource:b", output.Calls.Last(), "Play again starts from the beginning");

            output.Time = 12; output.Length = 185;
            Assert.AreEqual(12, player.TimeOf(2));
            Assert.AreEqual(0, player.TimeOf(1), "other rows show nothing played");

            player.Stop();
            Assert.AreEqual(0, player.Current);
            Assert.AreEqual("stop", output.Calls.Last());
            Assert.Greater(changed, 4);
            player.Toggle(3, "  ");
            Assert.AreEqual(0, player.Current, "no file: nothing starts");

            var code = Source("Scripts/UI/Screens/SabhaDetailScreen" + Cs);
            StringAssert.Contains("audio = new SabhaAudioPlayer(new SabhaAudioOutput(App?.Audio));", code);
            StringAssert.Contains("audio?.Stop();   // leaving the page", code);
            var manager = Source("Scripts/Core/AudioManager" + Cs);
            StringAssert.Contains("public void PlayTalk(string url)", manager);
            StringAssert.Contains("StopTalk();\n            if (talk == null)", manager, "one source: whatever played stops first");
        }

        [Test]
        public void AudioOutput_WithoutAPlayer_OrBeforeSetup_DoesNothing()
        {
            var none = new SabhaAudioOutput(null);
            Assert.DoesNotThrow(() => { none.Start("resource:x"); none.Pause(); none.Resume(); none.Stop(); });
            Assert.AreEqual(SabhaAudioState.Stopped, none.State);
            Assert.AreEqual(0, none.Length);
            var host = new GameObject("sabha-audio-test");
            try
            {
                var bare = host.AddComponent<AudioManager>();   // never set up by Create
                Assert.DoesNotThrow(() => { bare.PauseTalk(); bare.ResumeTalk(); bare.StopTalk(); });
                Assert.AreEqual(SabhaAudioState.Stopped, bare.TalkState);
                Assert.AreEqual(0, bare.TalkTime);
                Assert.AreEqual(0, bare.TalkLength);
                Assert.DoesNotThrow(() => typeof(AudioManager)
                    .GetMethod("OnApplicationPause", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .Invoke(bare, new object[] { true }), "background with no Sabha audio");
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [Test]
        public void AudioRow_ShowsItsState()
        {
            UseLanguage("en");
            var block = new SabhaBlock { id = 5, type = "audio", media = new SabhaMedia { url = "resource:x", durationSeconds = 185 } };
            var row = SabhaDetailScreen.AudioRow(block, "en", null);
            var time = row.Q<Label>(className: SabhaDetailScreen.AudioTimeClass);
            Assert.AreEqual("0:00 / 3:05", time.text, "the length the server knows");
            Assert.AreEqual("Audio", row.Q<Label>(className: SabhaDetailScreen.AudioTitleClass).text, "no title: Audio");

            SabhaDetailScreen.ShowAudio(row, SabhaAudioState.Playing, 12, 185);
            Assert.AreEqual(SabhaGlyph.Shape.Pause, row.Q<SabhaGlyph>().Kind);
            Assert.AreEqual("0:12 / 3:05", time.text);
            Assert.AreEqual("Pause", row.Q<Button>().tooltip);
            Assert.AreEqual(100f * 12f / 185f, row.Q(className: SabhaDetailScreen.AudioFillClass).style.width.value.value, 0.01f);

            SabhaDetailScreen.ShowAudio(row, SabhaAudioState.Paused, 12, 185);
            Assert.AreEqual(SabhaGlyph.Shape.Play, row.Q<SabhaGlyph>().Kind);

            SabhaDetailScreen.ShowAudio(row, SabhaAudioState.Loading, 0, 0);
            Assert.IsTrue(row.ClassListContains(SabhaDetailScreen.AudioLoadingClass));

            SabhaDetailScreen.ShowAudio(row, SabhaAudioState.Failed, 0, 0);
            Assert.IsTrue(row.ClassListContains(SabhaDetailScreen.AudioFailedClass));
            Assert.AreEqual(Loc.Get("learn.sabha_audio_failed"), time.text);
            Assert.IsFalse(row.ClassListContains(SabhaDetailScreen.AudioLoadingClass));

            Assert.AreEqual("0:05", SabhaRules.TimeText(5.9));
            Assert.AreEqual("12:40", SabhaRules.TimeText(760));
            Assert.AreEqual("1:02:03", SabhaRules.TimeText(3723));
            Assert.AreEqual("0:00", SabhaRules.TimeText(-4));
        }

        // ---- quiz ----

        [Test]
        public void QuizButton_OnlyWhenAQuizGroupIsLinked()
        {
            var shown = SampleShown();
            Assert.IsTrue(SabhaRules.HasQuiz(shown[0]));
            Assert.IsFalse(SabhaRules.HasQuiz(shown[1]), "Sabha 2 has no quiz");
            Assert.IsFalse(SabhaRules.HasQuiz(new Sabha { quiz = new SabhaQuiz { groupId = 0 } }));
            Assert.IsNull(SabhaRules.QuizGroupOf(shown[1]));
            var group = SabhaRules.QuizGroupOf(shown[0]);
            Assert.AreEqual(shown[0].quiz.groupId, group.id);
            Assert.AreEqual("satsang", group.mode);
            Assert.AreEqual("sabha_range", group.type);
            Assert.AreEqual("Sabha 1-10", group.name.en);

            var uxml = Source("UI/Resources/Screens/SabhaDetail" + Uxml);
            StringAssert.Contains("<SatsangSpark.UI.StartsHidden name=\"quiz-area\"", uxml);
            StringAssert.Contains("name=\"quiz-button\" text=\"#learn.sabha_take_quiz\"", uxml);
            var code = Source("Scripts/UI/Screens/SabhaDetailScreen" + Cs);
            StringAssert.Contains("Show(quizArea, SabhaRules.HasQuiz(sabha));", code);
            StringAssert.Contains("App.Screens.Push(new QuizPlayScreen(group));", code);

            UseLanguage("en");
            var withQuiz = LearnScreen.SabhaCard(shown[0], "en", SabhaProgress.NotOpened);
            Assert.AreEqual("Quiz", withQuiz.Q<Label>(className: LearnScreen.SabhaQuizClass).text);
            Assert.IsNull(LearnScreen.SabhaCard(shown[1], "en", SabhaProgress.NotOpened).Q<Label>(className: LearnScreen.SabhaQuizClass));
        }

        // ---- cards and progress ----

        [Test]
        public void Card_NumberTitleDescriptionPartsAndProgress()
        {
            UseLanguage("gu");
            var sabha = SampleShown()[2];
            var card = LearnScreen.SabhaCard(sabha, "gu", SabhaProgress.NotOpened);
            Assert.AreEqual("sabha-" + sabha.id, card.name);
            Assert.AreEqual("સભા 3", card.Q<Label>(className: LearnScreen.SabhaNumberClass).text);
            Assert.AreEqual(sabha.title.gu, card.Q<Label>(className: LearnScreen.SabhaTitleClass).text);
            Assert.AreEqual(sabha.description.gu, card.Q<Label>(className: LearnScreen.SabhaDescriptionClass).text);
            Assert.AreEqual("5 ભાગ", card.Q<Label>(className: LearnScreen.SabhaPartsClass).text);
            Assert.IsNull(card.Q<Label>(className: LearnScreen.SabhaProgressClass), "not opened: no chip");

            UseLanguage("en");
            var reading = LearnScreen.SabhaCard(sabha, "en", SabhaProgress.InProgress).Q<Label>(className: LearnScreen.SabhaProgressClass);
            Assert.AreEqual("In progress", reading.text);
            Assert.IsFalse(reading.ClassListContains(LearnScreen.SabhaFinishedClass));
            var done = LearnScreen.SabhaCard(sabha, "en", SabhaProgress.Finished).Q<Label>(className: LearnScreen.SabhaProgressClass);
            Assert.AreEqual("Finished", done.text);
            Assert.IsTrue(done.ClassListContains(LearnScreen.SabhaFinishedClass));
        }

        [Test]
        public void Progress_PerProfile_OpenedThenFinished_NeverBack()
        {
            var store = new MemoryStore();
            var progress = new SabhaProgressStore(store);
            Assert.AreEqual(SabhaProgress.NotOpened, progress.Get(7, 101));
            progress.MarkOpened(7, 101);
            Assert.AreEqual(SabhaProgress.InProgress, progress.Get(7, 101));
            Assert.AreEqual(SabhaProgress.NotOpened, progress.Get(8, 101), "another profile's Sabha is its own");
            progress.MarkFinished(7, 101);
            progress.MarkOpened(7, 101);
            Assert.AreEqual(SabhaProgress.Finished, progress.Get(7, 101), "opening again keeps Finished");
            Assert.AreEqual("ss_sabha_7_101", SabhaProgressStore.Key(7, 101));
            Assert.IsNull(SabhaRules.ProgressKey(SabhaProgress.NotOpened));
        }

        // ---- the page ----

        [Test]
        public void DetailPage_LearnBackground_Header_AndBlocksInOrder()
        {
            var uxml = Source("UI/Resources/Screens/SabhaDetail" + Uxml);
            StringAssert.Contains("<Style src=\"Learn.uss\" />", uxml);
            StringAssert.Contains("class=\"brand-header sabha-header\"", uxml);
            Assert.Less(uxml.IndexOf("name=\"sabha-description\"", StringComparison.Ordinal), uxml.IndexOf("name=\"blocks\"", StringComparison.Ordinal));
            Assert.Less(uxml.IndexOf("name=\"blocks\"", StringComparison.Ordinal), uxml.IndexOf("name=\"quiz-area\"", StringComparison.Ordinal), "the quiz at the bottom");
            var code = Source("Scripts/UI/Screens/SabhaDetailScreen" + Cs);
            StringAssert.Contains("public override string TabPage => TabBackground.Learn;", code);
            StringAssert.Contains("foreach (var block in SabhaRules.Blocks(sabha, language))", code);
            Assert.AreEqual(TabBackground.Learn, new SabhaDetailScreen(SampleShown()[0]).TabPage);
        }

        [Test]
        public void SafeLogging_NeverLogsAddressesOrTexts()
        {
            foreach (var file in new[] { "Scripts/Core/Sabhas", "Scripts/UI/Screens/SabhaDetailScreen", "Scripts/UI/Screens/LearnScreen", "Scripts/Core/AudioManager" })
            {
                foreach (var line in Source(file + Cs).Split('\n').Where(l => l.Contains("Debug.Log")))
                {
                    Assert.IsFalse(Regex.IsMatch(line, @"\burl\b"), file + ": " + line.Trim());
                    Assert.IsFalse(Regex.IsMatch(line, @"\b(title|text|caption|description)\b"), file + ": " + line.Trim());
                }
            }
        }
    }
}
