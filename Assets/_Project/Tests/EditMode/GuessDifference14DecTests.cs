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
using SatsangSpark.Networking;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Guess the Difference (Milestone 3, contract 6.6; backend 8b4bb52: POST /puzzles/{id}/start with pictures A + B,
    /// POST /puzzle-sessions/{id}/tap and /hint, complete without found words): the responses, the tap point → 0..1 of
    /// each picture (letterboxing included), the page layout, progress, hints, the error codes, the complete body and the
    /// English / Gujarati texts.
    /// </summary>
    public class GuessDifference14DecTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));
        static Dictionary<string, string> Strings(string lang) =>
            Loc.Parse(File.ReadAllText(Path.Combine(Project, "Localization", lang + ".json")));

        [TearDown]
        public void TearDown() => Loc.Reset();

        // ---- The responses ----

        const string HubJson = @"{ ""profileId"": 42, ""ageGroup"": ""Bals/Balikas B"", ""date"": ""2026-12-14"",
            ""featured"": { ""id"": 7, ""type"": ""guess_difference"", ""title"": { ""en"": ""Temple garden"", ""gu"": ""મંદિરનો બગીચો"" },
                ""doneToday"": false, ""featured"": true, ""bonusSparks"": 10 },
            ""types"": [
              { ""type"": ""word_search"", ""comingSoon"": false, ""puzzles"": [] },
              { ""type"": ""guess_difference"", ""comingSoon"": false, ""puzzles"": [
                { ""id"": 7, ""type"": ""guess_difference"", ""title"": { ""en"": ""Temple garden"", ""gu"": ""મંદિરનો બગીચો"" }, ""doneToday"": false, ""featured"": true },
                { ""id"": 8, ""type"": ""guess_difference"", ""title"": { ""en"": ""Village fair"", ""gu"": null }, ""doneToday"": true, ""featured"": false } ] },
              { ""type"": ""jigsaw"", ""comingSoon"": false, ""puzzles"": [] } ] }";

        // The backend's view(): pictures + size + the NUMBER of differences, never where they are.
        const string StartJson = @"{ ""sessionId"": ""4c0d8e2a-7f1b-4b6e-9a33-1d2e3f4a5b6c"", ""expiresAt"": ""2026-12-14 15:30:00"",
            ""puzzle"": { ""id"": 7, ""type"": ""guess_difference"", ""title"": { ""en"": ""Temple garden"", ""gu"": ""મંદિરનો બગીચો"" }, ""featured"": true },
            ""content"": {
              ""imageA"": { ""url"": ""https://media.test/media/puzzles/a1"", ""version"": ""a1b2c3d4e5f60718"", ""width"": 800, ""height"": 600 },
              ""imageB"": { ""url"": ""https://media.test/media/puzzles/b2"", ""version"": ""0f1e2d3c4b5a6978"", ""width"": 800, ""height"": 600 },
              ""width"": 800, ""height"": 600, ""differenceCount"": 5 } }";

        const string HitJson = @"{ ""hit"": true, ""index"": 2, ""found"": 1, ""total"": 5, ""alreadyFound"": false }";
        const string AgainJson = @"{ ""hit"": true, ""index"": 2, ""found"": 1, ""total"": 5, ""alreadyFound"": true }";
        const string MissJson = @"{ ""hit"": false, ""found"": 1, ""total"": 5, ""wrongTapsLeft"": 48 }";
        const string HintJson = @"{ ""index"": 4, ""x"": 0.7, ""y"": 0.25, ""r"": 0.06, ""hintsUsed"": 1, ""found"": 1, ""total"": 5 }";

        static PuzzleSession Session() => ApiClient.Deserialize<PuzzleSession>(StartJson);
        static DifferenceTapResult Tap(string json) => ApiClient.Deserialize<DifferenceTapResult>(json);

        [Test]
        public void Start_Parses_PicturesSizeAndCount_NeverPositions()
        {
            var s = Session();
            Assert.AreEqual(PuzzleTypes.GuessDifference, s.puzzle.type);
            Assert.AreEqual("https://media.test/media/puzzles/a1", s.content.imageA.url);
            Assert.AreEqual("https://media.test/media/puzzles/b2", s.content.imageB.url);
            Assert.AreEqual(800, s.content.imageA.width);
            Assert.AreEqual(600, s.content.height);
            Assert.AreEqual(5, s.content.differenceCount);
            Assert.IsNull(s.content.words, "no words in this type");
            Assert.AreEqual(800f / 600f, DifferenceRules.Aspect(s.content), 1e-4f);
            Assert.IsTrue(DifferenceRules.Usable(s.content));
        }

        [Test]
        public void Tap_And_Hint_Parse()
        {
            var hit = Tap(HitJson);
            Assert.IsTrue(hit.hit);
            Assert.AreEqual(2, hit.index);
            Assert.AreEqual(1, hit.found);
            Assert.AreEqual(5, hit.total);
            Assert.IsFalse(hit.alreadyFound);
            Assert.IsNull(hit.x, "the server sends no area for a hit");

            var miss = Tap(MissJson);
            Assert.IsFalse(miss.hit);
            Assert.IsNull(miss.index);
            Assert.AreEqual(48, miss.wrongTapsLeft);

            var hint = ApiClient.Deserialize<DifferenceHint>(HintJson);
            Assert.AreEqual(4, hint.index);
            Assert.AreEqual(0.7f, hint.x, 1e-5f);
            Assert.AreEqual(0.25f, hint.y, 1e-5f);
            Assert.AreEqual(0.06f, hint.r, 1e-5f);
            Assert.AreEqual(1, hint.hintsUsed);
        }

        [Test]
        public void Hub_ShowsTheGuessTheDifferenceRows_AndFeaturedOpensThisGame()
        {
            var hub = ApiClient.Deserialize<PuzzleHub>(HubJson);
            var sections = PuzzleRules.Sections(hub);
            var gd = sections.Single(s => s.type == PuzzleTypes.GuessDifference);
            Assert.IsFalse(PuzzleRules.ShowsComingSoon(gd));
            Assert.AreEqual(2, gd.puzzles.Count);
            Assert.IsTrue(PuzzleTypes.Playable(hub.featured.type), "Featured Today can be this type");
            Assert.AreEqual("મંદિરનો બગીચો", PuzzleRules.Title(hub.featured, "gu"), "titles: the content language");
            Assert.AreEqual("Village fair", PuzzleRules.Title(gd.puzzles[1], "gu"), "falls back to the other language");

            var hubCode = Source("Scripts/UI/Screens/PuzzlesScreen" + ".cs");
            StringAssert.Contains("App.Screens.Push(GameFor(item, hub?.ageGroup));", hubCode, "rows and Featured Today go through GameFor");
            StringAssert.Contains("item?.type == PuzzleTypes.GuessDifference", hubCode);
            StringAssert.Contains("? new GuessDifferenceScreen(item, ageGroup)", hubCode);
            StringAssert.Contains("if (guest && PuzzleTypes.Playable(s.type))", hubCode, "guests: a sign-up row for this type too");
            StringAssert.Contains("if (guest) { AskSignUp(); return; }", hubCode);
            StringAssert.Contains("App.Screens.Replace(PuzzlesScreen.GameFor(item, ageGroup))",
                Source("Scripts/UI/Screens/PuzzleResultScreen" + ".cs"), "Play again opens the same type");
        }

        // ---- The service ----

        sealed class FakeApi : IPuzzleApi
        {
            public Func<PuzzleSession> OnStart = Session;
            public Func<DifferenceTapResult> OnTap = () => Tap(HitJson);
            public DifferenceTapRequest SentTap;
            public PuzzleCompleteRequest Sent;

            public Task<PuzzleHub> GetPuzzles() => Task.FromResult(ApiClient.Deserialize<PuzzleHub>(HubJson));
            public Task<PuzzleSession> StartPuzzle(long puzzleId) => Task.FromResult(OnStart());
            public Task<PuzzleResult> CompletePuzzle(string sessionId, PuzzleCompleteRequest request)
            {
                Sent = request;
                return Task.FromResult(new PuzzleResult { sessionId = sessionId, sparksEarned = 20 });
            }
            public Task<DifferenceTapResult> TapDifference(string sessionId, DifferenceTapRequest request)
            {
                SentTap = request;
                try { return Task.FromResult(OnTap()); }
                catch (ApiException e) { return Task.FromException<DifferenceTapResult>(e); }
            }
            public Task<DifferenceHint> HintDifference(string sessionId) => Task.FromResult(ApiClient.Deserialize<DifferenceHint>(HintJson));
        }

        [Test]
        public void Service_Start_NeedsBothPicturesAndADifference()
        {
            Assert.AreEqual(5, new PuzzleService(new FakeApi()).Start(7).GetAwaiter().GetResult().content.differenceCount);
            foreach (var broken in new Action<PuzzleContent>[]
                     {
                         c => c.imageB = null,
                         c => c.imageA.url = " ",
                         c => c.differenceCount = 0,
                         c => { c.width = c.height = 0; c.imageA.width = c.imageB.width = 0; },
                     })
            {
                var service = new PuzzleService(new FakeApi { OnStart = () => { var s = Session(); broken(s.content); return s; } });
                var e = Assert.Throws<ApiException>(() => service.Start(7).GetAwaiter().GetResult());
                Assert.AreEqual(PuzzleProblem.Server, PuzzleErrors.Of(e), "never an empty game");
            }
        }

        [Test]
        public void Service_Tap_SendsThePoint_Clamped()
        {
            var api = new FakeApi();
            var service = new PuzzleService(api);
            var r = service.Tap("s", 0.25f, 1.0001f).GetAwaiter().GetResult();
            Assert.IsTrue(r.hit);
            Assert.AreEqual(0.25f, api.SentTap.x, 1e-6f);
            Assert.AreEqual(1f, api.SentTap.y, "the server refuses anything over 1");
            var json = JObject.Parse(ApiClient.Serialize(api.SentTap));
            CollectionAssert.AreEquivalent(new[] { "x", "y" }, json.Properties().Select(p => p.Name));
            Assert.AreEqual(4, service.Hint("s").GetAwaiter().GetResult().index);
        }

        [Test]
        public void Api_Endpoints()
        {
            var api = Source("Scripts/Networking/AuthService" + ".cs");
            StringAssert.Contains("\"/puzzle-sessions/\" + Uri.EscapeDataString(sessionId) + \"/tap\", request", api);
            StringAssert.Contains("\"/puzzle-sessions/\" + Uri.EscapeDataString(sessionId) + \"/hint\"", api);
        }

        // ---- Tap point → 0..1 of the picture ----

        [Test]
        public void ToPicture_BoxWithThePicturesShape_WholeBox()
        {
            float aspect = 800f / 600f;
            Assert.IsTrue(DifferenceRules.ToPicture(0f, 0f, 320f, 240f, aspect, out float x, out float y));
            Assert.AreEqual(0f, x, 1e-5f);
            Assert.AreEqual(0f, y, 1e-5f);
            Assert.IsTrue(DifferenceRules.ToPicture(160f, 60f, 320f, 240f, aspect, out x, out y));
            Assert.AreEqual(0.5f, x, 1e-5f);
            Assert.AreEqual(0.25f, y, 1e-5f);
            Assert.IsTrue(DifferenceRules.ToPicture(320f, 240f, 320f, 240f, aspect, out x, out y), "the edge counts");
            Assert.AreEqual(1f, x, 1e-5f);
            Assert.AreEqual(1f, y, 1e-5f);
        }

        [Test]
        public void ToPicture_WideBox_BarsLeftAndRight_AreIgnored()
        {
            // a 4:3 picture in a 400 × 240 box: drawn 320 wide, 40 dp bars on each side
            float aspect = 4f / 3f;
            var r = DifferenceRules.Fit(400f, 240f, aspect);
            Assert.AreEqual(40f, r.X, 1e-4f);
            Assert.AreEqual(0f, r.Y, 1e-4f);
            Assert.AreEqual(320f, r.W, 1e-4f);
            Assert.AreEqual(240f, r.H, 1e-4f);
            Assert.IsFalse(DifferenceRules.ToPicture(20f, 120f, 400f, 240f, aspect, out _, out _), "on the left bar");
            Assert.IsFalse(DifferenceRules.ToPicture(380f, 120f, 400f, 240f, aspect, out _, out _), "on the right bar");
            Assert.IsTrue(DifferenceRules.ToPicture(200f, 120f, 400f, 240f, aspect, out float x, out float y));
            Assert.AreEqual(0.5f, x, 1e-5f);
            Assert.AreEqual(0.5f, y, 1e-5f);
            Assert.IsTrue(DifferenceRules.ToPicture(40f + 80f, 60f, 400f, 240f, aspect, out x, out y));
            Assert.AreEqual(0.25f, x, 1e-5f);
            Assert.AreEqual(0.25f, y, 1e-5f);
        }

        [Test]
        public void ToPicture_TallBox_BarsAboveAndBelow_AreIgnored()
        {
            // a 2:1 picture in a 300 × 300 box: drawn 300 × 150, 75 dp bars above and below
            var r = DifferenceRules.Fit(300f, 300f, 2f);
            Assert.AreEqual(75f, r.Y, 1e-4f);
            Assert.AreEqual(150f, r.H, 1e-4f);
            Assert.IsFalse(DifferenceRules.ToPicture(150f, 50f, 300f, 300f, 2f, out _, out _));
            Assert.IsFalse(DifferenceRules.ToPicture(150f, 260f, 300f, 300f, 2f, out _, out _));
            Assert.IsTrue(DifferenceRules.ToPicture(30f, 75f + 112.5f, 300f, 300f, 2f, out float x, out float y));
            Assert.AreEqual(0.1f, x, 1e-5f);
            Assert.AreEqual(0.75f, y, 1e-5f);
            Assert.IsFalse(DifferenceRules.ToPicture(-1f, 150f, 300f, 300f, 2f, out _, out _), "outside the box");
            Assert.IsFalse(DifferenceRules.ToPicture(10f, 10f, 0f, 0f, 2f, out _, out _), "not laid out yet");
        }

        [TestCase(320f, 240f, 4f / 3f, 0.3f, 0.8f)]
        [TestCase(400f, 240f, 4f / 3f, 0.9f, 0.1f)]
        [TestCase(300f, 300f, 2f, 0f, 1f)]
        [TestCase(250f, 500f, 0.75f, 0.42f, 0.58f)]
        public void FromPicture_IsTheInverse_ForBothPictures(float w, float h, float aspect, float px, float py)
        {
            // Picture A and picture B have the same box: a point found on one lands on the same spot of the other.
            var rect = DifferenceRules.Fit(w, h, aspect);
            var (lx, ly) = DifferenceRules.FromPicture(px, py, rect);
            Assert.IsTrue(DifferenceRules.ToPicture(lx, ly, w, h, aspect, out float x, out float y));
            Assert.AreEqual(px, x, 1e-4f);
            Assert.AreEqual(py, y, 1e-4f);
        }

        [Test]
        public void RingRadius_ShareOfTheShorterSide_WithAFloor()
        {
            var wide = new PictureRect(0f, 0f, 400f, 300f);
            Assert.AreEqual(0.06f * 300f, DifferenceRules.RingRadius(0.06f, wide), 1e-4f, "the server's r is of the shorter side");
            Assert.AreEqual(DifferenceRules.DefaultRingShare * 300f, DifferenceRules.RingRadius(null, wide), 1e-4f, "no area: the default");
            Assert.AreEqual(DifferenceRules.MinRingRadius, DifferenceRules.RingRadius(0.02f, new PictureRect(0f, 0f, 200f, 150f)), 1e-4f);
        }

        // ---- Layout: A above B, same size, ratio kept, never a scroll ----

        [TestCase(360f, 568f, 4f / 3f)]
        [TestCase(360f, 640f, 4f / 3f)]
        [TestCase(393f, 800f, 4f / 3f)]
        [TestCase(412f, 860f, 3f / 4f)]
        [TestCase(412f, 860f, 1f)]
        [TestCase(600f, 900f, 4f / 3f)]
        [TestCase(900f, 560f, 4f / 3f)]
        public void Layout_FitsThePage_RatioKept(float width, float height, float aspect)
        {
            var plan = DifferenceLayout.For(width, height, aspect);
            float inner = width - DifferenceLayout.PagePad * 2f;
            Assert.Greater(plan.PictureW, 0f);
            Assert.AreEqual(plan.PictureW / aspect, plan.PictureH, 1f, "the ratio is kept");
            Assert.LessOrEqual(plan.SideBySide ? plan.PictureW * 2f + DifferenceLayout.Gap : plan.PictureW, inner + 0.01f, "never wider than the screen");
            Assert.LessOrEqual(DifferenceLayout.Height(plan), height + 0.01f, "everything fits without scrolling");
            if (!plan.SideBySide) Assert.LessOrEqual(plan.PictureW, DifferenceLayout.ContentMax);
        }

        [Test]
        public void Layout_TallPhone_FullWidth_ShortPhone_BothShrink()
        {
            var tall = DifferenceLayout.For(412f, 860f, 4f / 3f);
            Assert.IsFalse(tall.SideBySide, "A on top, B below");
            Assert.AreEqual(412f - DifferenceLayout.PagePad * 2f, tall.PictureW, 1f, "the pictures fit the width");

            var shortPhone = DifferenceLayout.For(360f, 568f, 4f / 3f);
            Assert.IsFalse(shortPhone.SideBySide);
            Assert.Less(shortPhone.PictureW, 360f - DifferenceLayout.PagePad * 2f, "a short phone shrinks both pictures");
            Assert.AreEqual((568f - DifferenceLayout.Fixed) / 2f, shortPhone.PictureH, 1f, "the height decides");
        }

        [Test]
        public void Layout_LandscapeTablet_SideBySide()
        {
            var plan = DifferenceLayout.For(1200f, 700f, 4f / 3f);
            Assert.IsTrue(plan.SideBySide, "a wide, low page puts A left of B: much larger pictures");
            var stacked = (700f - DifferenceLayout.Fixed) / 2f * 4f / 3f;
            Assert.Greater(plan.PictureW, stacked * DifferenceLayout.SideBySideGain);
        }

        static float Px(string uss, string selector, string property)
        {
            var m = Regex.Match(uss, Regex.Escape(selector) + @"\s*\{([^}]*)\}");
            Assert.IsTrue(m.Success, selector);
            var p = Regex.Match(m.Groups[1].Value, @"(?<![-\w])" + Regex.Escape(property) + @":\s*([0-9.]+)px");
            Assert.IsTrue(p.Success, selector + " " + property);
            return float.Parse(p.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        }

        [Test]
        public void Layout_Constants_MatchTheStylesheet()
        {
            var uss = Regex.Replace(Source("UI/Resources/Screens/Puzzles.uss"), @"/\*.*?\*/", "", RegexOptions.Singleline);
            Assert.AreEqual(DifferenceLayout.Top, Px(uss, ".ws__top", "height"));
            Assert.AreEqual(DifferenceLayout.Progress, Px(uss, ".gd__progress", "height"));
            Assert.AreEqual(DifferenceLayout.Gap, Px(uss, ".gd__progress", "margin-top"));
            Assert.AreEqual(DifferenceLayout.Gap, Px(uss, ".gd__pictures", "margin-top"));
            Assert.AreEqual(DifferenceLayout.Gap, Px(uss, ".gd-picture--second", "margin-top"));
            Assert.AreEqual(DifferenceLayout.Tools, Px(uss, ".ws__tools", "height"));
            Assert.AreEqual(DifferenceLayout.Gap, Px(uss, ".ws__tools.gd__tools", "margin-top"));
            Assert.AreEqual(22f + 20f + 2f + 16f + 2f + 18f, DifferenceLayout.Progress, 0.01f, "title + instruction + dots + count");
            Assert.AreEqual(20f, Px(uss, ".gd__instruction", "height"));
            Assert.AreEqual(DifferenceLayout.InstructionFont, Px(uss, ".gd__instruction", "font-size"));
            Assert.IsFalse(Regex.IsMatch(uss, @"#[0-9A-Fa-f]{3,8}\b|rgba?\("), "colours only from Theme.uss variables");
        }

        // ---- The game: progress, taps, hints ----

        [Test]
        public void Progress_OneDotPerDifference_FilledWhenFound()
        {
            var game = new DifferenceGame(Session());
            Assert.AreEqual(5, game.Total);
            Assert.AreEqual(0, game.Dots().Count(d => d));
            Assert.AreEqual(5, game.Dots().Length);
            Assert.AreEqual(TapOutcome.Found, game.Apply(Tap(HitJson), 0.3f, 0.4f));
            CollectionAssert.AreEqual(new[] { true, false, false, false, false }, game.Dots());
            Assert.AreEqual(1, game.FoundCount);
            Assert.IsFalse(game.AllFound);
        }

        [Test]
        public void Tap_Hit_RingAtTheTapPoint_Miss_NoRing_AlreadyFound_Nothing()
        {
            var game = new DifferenceGame(Session());
            Assert.AreEqual(TapOutcome.Found, game.Apply(Tap(HitJson), 0.3f, 0.4f));
            Assert.AreEqual(1, game.Marks.Count);
            Assert.AreEqual(0.3f, game.Marks[0].X, 1e-6f, "the server sends no area: the ring goes where the finger was");
            Assert.AreEqual(0.4f, game.Marks[0].Y, 1e-6f);
            Assert.IsNull(game.Marks[0].R, "default ring size");

            Assert.AreEqual(TapOutcome.Miss, game.Apply(Tap(MissJson), 0.9f, 0.9f));
            Assert.AreEqual(1, game.Marks.Count, "a miss never adds a ring");
            Assert.AreEqual(1, game.FoundCount, "no penalty");

            Assert.AreEqual(TapOutcome.AlreadyFound, game.Apply(Tap(AgainJson), 0.31f, 0.41f));
            var sameIndex = Tap(HitJson);   // even if the server forgot to say so
            Assert.AreEqual(TapOutcome.AlreadyFound, game.Apply(sameIndex, 0.32f, 0.42f));
            Assert.AreEqual(1, game.Marks.Count);
            Assert.AreEqual(1, game.FoundCount);
        }

        [Test]
        public void Tap_HitWithAnArea_UsesIt()
        {
            var game = new DifferenceGame(Session());
            var hit = Tap(@"{ ""hit"": true, ""index"": 1, ""found"": 1, ""total"": 5, ""alreadyFound"": false, ""x"": 0.6, ""y"": 0.2, ""r"": 0.05 }");
            Assert.AreEqual(TapOutcome.Found, game.Apply(hit, 0.62f, 0.23f));
            Assert.AreEqual(0.6f, game.Marks[0].X, 1e-6f);
            Assert.AreEqual(0.2f, game.Marks[0].Y, 1e-6f);
            Assert.AreEqual(0.05f, game.Marks[0].R.Value, 1e-6f);
        }

        [Test]
        public void Hint_IsRemembered_AHitOnItGetsItsArea_AndCountsFromTheServer()
        {
            var game = new DifferenceGame(Session());
            game.Remember(ApiClient.Deserialize<DifferenceHint>(HintJson));
            Assert.AreEqual(1, game.HintsUsed);
            game.Remember(ApiClient.Deserialize<DifferenceHint>(HintJson));
            Assert.AreEqual(1, game.HintsUsed, "the same hint again is not counted again");

            var hit = Tap(@"{ ""hit"": true, ""index"": 4, ""found"": 1, ""total"": 5, ""alreadyFound"": false }");
            Assert.AreEqual(TapOutcome.Found, game.Apply(hit, 0.72f, 0.27f));
            Assert.AreEqual(0.7f, game.Marks[0].X, 1e-6f, "the ring sits on the hinted area");
            Assert.AreEqual(0.25f, game.Marks[0].Y, 1e-6f);
            Assert.AreEqual(0.06f, game.Marks[0].R.Value, 1e-6f);
        }

        [Test]
        public void OneRequestAtATime()
        {
            var game = new DifferenceGame(Session());
            Assert.IsTrue(game.TryBegin());
            Assert.IsTrue(game.Waiting);
            Assert.IsFalse(game.TryBegin(), "a second tap while waiting is ignored");
            game.End();
            Assert.IsTrue(game.TryBegin());
            game.End();

            var code = Source("Scripts/UI/Screens/GuessDifferenceScreen" + ".cs");
            StringAssert.Contains("if (!play.TryBegin()) return;   // one request at a time", code);
            StringAssert.Contains("if (!CanPlay || hintShowing || !play.TryBegin()) return;", code, "a hint waits for the tap too, and for the hint showing");
            StringAssert.Contains("finally { game.End(); }", code);
        }

        [Test]
        public void AllFound_FromTheServersCount_ThenNoMoreTaps()
        {
            var game = new DifferenceGame(Session());
            for (int i = 0; i < 5; i++)
            {
                var r = new DifferenceTapResult { hit = true, index = i, found = i + 1, total = 5 };
                Assert.AreEqual(TapOutcome.Found, game.Apply(r, 0.1f * i, 0.5f));
            }
            Assert.IsTrue(game.AllFound);
            Assert.AreEqual(5, game.Marks.Count);
            Assert.IsTrue(game.Dots().All(d => d));
            Assert.IsFalse(game.TryBegin(), "nothing left to tap");

            var other = new DifferenceGame(Session());
            other.MarkAllFound();   // 409 ALL_DIFFERENCES_FOUND to a hint
            Assert.IsTrue(other.AllFound);
        }

        // ---- The hint highlight (client, 14 Dec 2026: the soft yellow glow vanished on a yellow sun) ----

        [TestCase(0.05f)]
        [TestCase(0.2f)]
        [TestCase(null)]
        public void HintRing_OutlineOnly_JustOutsideTheDifference(float? r)
        {
            var rect = new PictureRect(0f, 0f, 396f, 297f);
            var g = DifferenceRules.Hint(r, rect);
            Assert.AreEqual(DifferenceRules.RingRadius(r, rect), g.Area, 1e-4f);
            Assert.AreEqual(g.Area + DifferenceRules.HintGap, g.InnerEdge, 1e-4f, "the white line starts outside the object: it never covers it");
            Assert.Greater(g.InnerEdge, g.Area);
            Assert.AreEqual(g.White + DifferenceRules.HintOrange, g.Orange, 1e-4f, "orange outer line around the white inner line");
            Assert.AreEqual(g.Orange, g.Hole, 1e-4f, "the dimming hole keeps the whole ring bright");
            Assert.GreaterOrEqual(DifferenceRules.HintWhite + DifferenceRules.HintOrange, 6f, "a thick ring");
        }

        [TestCase(0f, 0f)]
        [TestCase(1f, 1f)]
        [TestCase(0.5f, 0.5f)]
        [TestCase(1f, 0f)]
        public void HintDim_CoversEveryCornerOfThePicture_WhereverTheHintIs(float hx, float hy)
        {
            var rect = new PictureRect(0f, 0f, 396f, 297f);
            var g = DifferenceRules.Hint(0.05f, rect);
            var (cx, cy) = DifferenceRules.FromPicture(hx, hy, rect);
            foreach (var (x, y) in new[] { (0f, 0f), (rect.W, 0f), (0f, rect.H), (rect.W, rect.H) })
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                Assert.Less(d, g.DimRadius, "the cover reaches the corner");
            }
            Assert.Greater(g.DimBorder, Mathf.Sqrt(rect.W * rect.W + rect.H * rect.H), "the dark border is wider than the diagonal");
        }

        [Test]
        public void HintPulse_ThreePulses_ThenFades_InAbout3Seconds()
        {
            Assert.AreEqual(3, AnimationConfig.DifferenceHintPulses);
            int p = AnimationConfig.DifferenceHintPulse;
            Assert.AreEqual(3000, AnimationConfig.DifferenceHintGlow);
            for (int i = 0; i < 3; i++)
            {
                var top = GuessDifferenceScreen.HintPulse(i * p + p / 2, false);
                Assert.AreEqual(1f + AnimationConfig.DifferenceHintGrow, top.scale, 1e-4f, "pulse " + (i + 1));
                Assert.AreEqual(1f, top.opacity);
                Assert.AreEqual(1f, GuessDifferenceScreen.HintPulse(i * p, false).scale, 1e-4f, "back to normal between pulses");
            }
            Assert.AreEqual(1f, GuessDifferenceScreen.HintPulse(3 * p - 1, false).opacity, "fully bright while pulsing");
            Assert.AreEqual(0.5f, GuessDifferenceScreen.HintPulse(3 * p + AnimationConfig.DifferenceHintFade / 2, false).opacity, 1e-3f, "then it fades");
            Assert.AreEqual(1f, GuessDifferenceScreen.HintPulse(3 * p + 100, false).scale);
            Assert.AreEqual(0f, GuessDifferenceScreen.HintPulse(AnimationConfig.DifferenceHintGlow, false).opacity, "gone at 3 s");
            for (int ms = 0; ms < 3 * p; ms += 50)
                Assert.AreEqual(1f, GuessDifferenceScreen.HintPulse(ms, true).scale, "reduce motion: no growing");
            Assert.AreEqual(0.5f, GuessDifferenceScreen.HintPulse(3 * p + AnimationConfig.DifferenceHintFade / 2, true).opacity, 1e-3f, "reduce motion: the same fade");
        }

        [Test]
        public void HintStyles_OrangeAndWhiteLines_NoFill_DimmedAround()
        {
            var uss = Regex.Replace(Source("UI/Resources/Screens/Puzzles.uss"), @"/\*.*?\*/", "", RegexOptions.Singleline);
            Assert.AreEqual(DifferenceRules.HintOrange, Px(uss, ".gd-hint", "border-width"));
            Assert.AreEqual(DifferenceRules.HintWhite, Px(uss, ".gd-hint__white", "border-width"));
            string Rule(string selector) => Regex.Match(uss, Regex.Escape(selector) + @"\s*\{([^}]*)\}").Groups[1].Value;
            StringAssert.Contains("border-color: var(--color-brand-orange)", Rule(".gd-hint"), "orange outer line");
            StringAssert.Contains("background-color: var(--color-transparent)", Rule(".gd-hint"), "an outline, never a filled blob");
            StringAssert.Contains("border-color: var(--color-on-navy)", Rule(".gd-hint__white"), "white inner line");
            Assert.IsFalse(Rule(".gd-hint__white").Contains("background-color"), "the white line has no fill");
            StringAssert.Contains("border-color: var(--color-difference-dim)", Rule(".gd-hint-dim"));
            StringAssert.Contains("background-color: var(--color-transparent)", Rule(".gd-hint-dim"), "the hole stays clear");
            var theme = Source("UI/Styles/Theme.uss");
            StringAssert.Contains("--color-difference-dim:", theme);
            StringAssert.DoesNotContain("--color-difference-hint-fill", theme, "the old soft yellow glow is gone");
            StringAssert.Contains("--color-on-navy: #FFFFFF;", theme);
        }

        [Test]
        public void Hint_OnBothPictures_Sound_LookHere_NothingWhileShowing()
        {
            var code = Source("Scripts/UI/Screens/GuessDifferenceScreen" + ".cs");
            int show = code.IndexOf("void ShowHint(DifferenceHint h)", StringComparison.Ordinal);
            Assert.Greater(show, 0);
            var body = code.Substring(show, code.IndexOf("void StepHint()", show, StringComparison.Ordinal) - show);
            StringAssert.Contains("foreach (var layer in new[] { marksA, marksB })", body, "both pictures");
            StringAssert.Contains("Circle(HintDimClass, h.x, h.y, g.DimRadius, rect)", body);
            StringAssert.Contains("Circle(HintClass, h.x, h.y, g.Orange, rect)", body);
            StringAssert.Contains("white.AddToClassList(HintWhiteClass);", body);
            StringAssert.Contains("App.PlaySound(SoundEffect.Tap);", body, "a small sound");
            StringAssert.Contains("Show(hintToast, true);", body, "Look here! near the Hint button");
            StringAssert.Contains("if (!CanPlay || hintShowing || !play.TryBegin()) return;", code, "Hint again does nothing: no extra hint used");
            StringAssert.Contains("if (hintShowing && mark.Index == hintIndex) EndHint();", code, "found: the ring replaces the hint");
            Assert.AreEqual("Look here!", Strings("en")["puzzle.gd_look_here"]);

            var root = Resources.Load<VisualTreeAsset>("Screens/GuessDifference").Instantiate();
            var toast = root.Q("hint-toast");
            Assert.AreEqual(root.Q("hint-button").parent, toast.parent, "in the tools row, next to the Hint button");
            Assert.IsNotNull(toast.Q<Label>(), "the bubble's text");
            StringAssert.Contains("text=\"#puzzle.gd_look_here\"", Source("UI/Resources/Screens/GuessDifference.uxml"));
        }

        // ---- Errors ----

        [TestCase(409, "TOO_MANY_WRONG_TAPS", PuzzleProblem.TooManyWrongTaps)]
        [TestCase(409, "ALL_DIFFERENCES_FOUND", PuzzleProblem.AllFound)]
        [TestCase(409, "PUZZLE_SESSION_EXPIRED", PuzzleProblem.TimesUp)]
        [TestCase(404, "PUZZLE_SESSION_NOT_FOUND", PuzzleProblem.TimesUp)]
        [TestCase(409, "PUZZLE_ALREADY_COMPLETED", PuzzleProblem.AlreadyCompleted)]
        [TestCase(400, "PUZZLE_TOO_FAST", PuzzleProblem.TooFast)]
        [TestCase(400, "PUZZLE_NOT_COMPLETE", PuzzleProblem.NotComplete)]
        [TestCase(400, "PUZZLE_TYPE_MISMATCH", PuzzleProblem.Other)]
        [TestCase(403, "PROFILE_NOT_ACTIVE", PuzzleProblem.ChooseProfile)]
        [TestCase(429, "RATE_LIMITED", PuzzleProblem.RateLimited)]
        [TestCase(503, "ERROR", PuzzleProblem.Server)]
        [TestCase(0, "NETWORK", PuzzleProblem.Offline)]
        public void Errors_Map(int status, string code, PuzzleProblem expected)
        {
            var problem = PuzzleErrors.Of(new ApiException(status, code, "x"));
            Assert.AreEqual(expected, problem);
            var key = PuzzleErrors.KeyFor(problem);
            foreach (var lang in new[] { "en", "gu" }) Assert.IsNotEmpty(Strings(lang)[key], key + " " + lang);
        }

        [Test]
        public void TooManyWrongTaps_FriendlyMessage_PlayAgain()
        {
            Assert.AreEqual("puzzle.gd_too_many", PuzzleErrors.KeyFor(PuzzleProblem.TooManyWrongTaps));
            Assert.AreEqual("Too many guesses! Let's try again", Strings("en")["puzzle.gd_too_many"]);
            Assert.IsFalse(PuzzleErrors.CanRetry(PuzzleProblem.TooManyWrongTaps), "the same tap again would be refused");
            var code = Source("Scripts/UI/Screens/GuessDifferenceScreen" + ".cs");
            StringAssert.Contains("ShowMessage(Stage.Ended, \"puzzle.gd_too_many\", \"puzzle.gd_too_many_note\", \"puzzle.play_again\", StartPuzzle);", code);
            StringAssert.Contains("case PuzzleProblem.TimesUp: TimesUp(); break;", code);
            StringAssert.Contains("case PuzzleProblem.AlreadyCompleted: ShowResult(null, seconds); break;", code);
            StringAssert.Contains("case PuzzleProblem.TooFast:", code);
            StringAssert.Contains("App.Shell.Toast(Loc.Get(PuzzleErrors.KeyFor(problem)));", code, "offline / 429 during a tap: a toast, tap again");
        }

        // ---- Complete ----

        [Test]
        public void Complete_Body_NoFoundWords_TimeAndTheServersHints()
        {
            var game = new DifferenceGame(Session());
            game.Remember(ApiClient.Deserialize<DifferenceHint>(HintJson));
            var json = JObject.Parse(ApiClient.Serialize(game.ToRequest(37)));
            CollectionAssert.AreEquivalent(new[] { "durationSeconds", "hintsUsed" }, json.Properties().Select(p => p.Name),
                "foundWords is left out (the server recorded the taps)");
            Assert.AreEqual(37, (int)json["durationSeconds"]);
            Assert.AreEqual(1, (int)json["hintsUsed"]);
            Assert.AreEqual(0, (int)JObject.Parse(ApiClient.Serialize(game.ToRequest(-5)))["durationSeconds"]);

            var api = new FakeApi();
            var result = new PuzzleService(api).Complete(42, "s", game.ToRequest(37)).GetAwaiter().GetResult();
            Assert.AreEqual(20, result.sparksEarned, "Sparks only from the response");
            Assert.IsNull(api.Sent.foundWords);
        }

        [Test]
        public void MinimumTime_FourSecondsPerDifference_OrTheServers()
        {
            Assert.AreEqual(20, DifferenceRules.MinSeconds(5));
            Assert.AreEqual(30, DifferenceRules.MinSeconds(5, 30), "details.minSeconds of PUZZLE_TOO_FAST");
            Assert.AreEqual(20, DifferenceRules.MinSeconds(5, 8));
            Assert.AreEqual(20, new DifferenceGame(Session()).MinSeconds());
            var code = Source("Scripts/UI/Screens/GuessDifferenceScreen" + ".cs");
            StringAssert.Contains("if (clock.Seconds < play.MinSeconds(serverMinSeconds))", code);
            StringAssert.Contains("App.Screens.Replace(new PuzzleResultScreen(item, ageGroup, result, seconds));", code);
            StringAssert.Contains("Motion.Celebrate(pictures);", code);
        }

        // ---- The screen ----

        [Test]
        public void Screen_HasItsElements_AndNeverScrolls()
        {
            var root = Resources.Load<VisualTreeAsset>("Screens/GuessDifference").Instantiate();
            foreach (var name in ("page pause-button pause-icon puzzle-title timer loading message message-title message-text message-button " +
                                  "message-back game panel-title dots progress pictures picture-a picture-b hint-button hint-icon hint-toast " +
                                  "pause-overlay resume-button exit-button").Split(' '))
                Assert.IsNotNull(root.Q(name), name);
            Assert.AreEqual(0, root.Query<ScrollView>().ToList().Count, "a tap on a picture must never scroll the page");
        }

        [Test]
        public void Screen_PicturesBeforeTheTimer_TapsOnBoth_MarksOnBoth()
        {
            var code = Source("Scripts/UI/Screens/GuessDifferenceScreen" + ".cs");
            StringAssert.Contains("await Task.WhenAll(ta, tb);", code, "both pictures are downloaded");
            int downloaded = code.IndexOf("await Task.WhenAll(ta, tb);", StringComparison.Ordinal);
            int timer = code.IndexOf("if (shown) clock.Resume();", downloaded, StringComparison.Ordinal);
            Assert.Greater(timer, downloaded, "the timer starts only after both pictures are shown");
            StringAssert.Contains("pictureA.RegisterCallback<PointerDownEvent>(e => OnPictureDown(pictureA, e));", code);
            StringAssert.Contains("pictureB.RegisterCallback<PointerDownEvent>(e => OnPictureDown(pictureB, e));", code);
            StringAssert.Contains("DifferenceRules.ToPicture(local.x, local.y, box.x, box.y, play.Aspect, out float x, out float y)", code);
            StringAssert.Contains("foreach (var layer in new[] { marksA, marksB })", code, "rings and the hint glow on both pictures");
            StringAssert.Contains("Motion.GentleShake(picture);", code);
            StringAssert.Contains("App.PlaySound(SoundEffect.Reward);", code);
            StringAssert.Contains("AnimationConfig.DifferenceHintGlow", code);
            Assert.AreEqual(3000, AnimationConfig.DifferenceHintGlow, "the hint shows for 3 seconds");
            StringAssert.Contains("App.Audio?.PlayGameMusic();", code);
            StringAssert.Contains("Application.focusChanged += OnFocusChanged;", code, "time away never counts");
            Assert.IsFalse(code.Contains("Input."), "Input System only (CLAUDE.md)");
            StringAssert.Contains("PuzzleRules.Title(item, App.Settings.ContentLanguage)", code, "the title: the content language");
        }

        // ---- Texts ----

        static readonly string[] Keys =
        {
            "puzzle.type.guess_difference", "puzzle.gd_found", "puzzle.gd_instruction", "puzzle.gd_picture_a", "puzzle.gd_picture_b", "puzzle.gd_pictures_failed",
            "puzzle.gd_too_many", "puzzle.gd_too_many_note", "puzzle.gd_well_done", "puzzle.gd_exit_message",
            "puzzle.gd_progress_kept", "puzzle.gd_too_fast", "puzzle.gd_look_here", "puzzle.hint", "puzzle.pause", "puzzle.paused", "puzzle.resume", "puzzle.exit",
        };

        /// <summary>Written by us in Gujarati: for the client's review (MILESTONES.md).</summary>
        public static readonly string[] GujaratiNeedsClientReview = Keys.Where(k => k.StartsWith("puzzle.gd_")).ToArray();

        [Test]
        public void Texts_InEnglishAndGujarati()
        {
            var en = Strings("en");
            var gu = Strings("gu");
            foreach (var key in Keys)
            {
                Assert.IsNotEmpty(en[key], key);
                Assert.IsTrue(gu[key].Any(c => c >= '઀' && c <= '૿'), key + ": Gujarati");
            }
            Assert.AreEqual("3 of 5 found", string.Format(en["puzzle.gd_found"], 3, 5));
            StringAssert.Contains("3", string.Format(gu["puzzle.gd_found"], 3, 5));
            StringAssert.Contains("5", string.Format(gu["puzzle.gd_found"], 3, 5));
            CollectionAssert.AreEquivalent(en.Keys.Where(k => k.StartsWith("puzzle.gd_")), gu.Keys.Where(k => k.StartsWith("puzzle.gd_")));
        }
    }
}
