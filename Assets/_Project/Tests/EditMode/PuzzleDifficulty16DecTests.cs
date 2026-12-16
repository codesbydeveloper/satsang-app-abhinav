using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Puzzle difficulty (client, 16 Dec 2026; backend migration 040): parsing on the hub, Featured and the start, the
    /// pill's text (en / gu) and colour per level, no pill for a missing or unknown value, its place on the pages, and the
    /// server's order kept.
    /// </summary>
    public class PuzzleDifficulty16DecTests
    {
        static string Source(string relative) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "_Project", relative)).Replace("\r\n", "\n");
        static string Uss => Source("UI/Resources/Screens/Puzzles.uss");

        static void LoadStrings()
        {
            foreach (var lang in new[] { Loc.English, Loc.Gujarati }) Loc.Load(lang, Source("Localization/" + lang + ".json"));
            Loc.SetLanguage(Loc.English);
        }

        static string Rule(string uss, string selector)
        {
            int at = uss.IndexOf("\n" + selector + " {", StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0, selector);
            return uss.Substring(at, uss.IndexOf('}', at) - at);
        }

        static float Px(string rule, string property)
        {
            var m = Regex.Match(rule, @"\s" + Regex.Escape(property) + @":\s*([0-9.]+)px");
            Assert.IsTrue(m.Success, property);
            return float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        [TearDown]
        public void TearDown() => Loc.Reset();

        // ---- Parsing ----

        const string HubJson = @"{ ""profileId"": 42, ""ageGroup"": ""Shishu"", ""date"": ""2026-12-16"",
            ""featured"": { ""id"": 9, ""type"": ""word_search"", ""difficulty"": ""hard"", ""title"": { ""en"": ""Festivals"", ""gu"": null }, ""bonusSparks"": 10 },
            ""types"": [ { ""type"": ""word_search"", ""comingSoon"": false, ""puzzles"": [
                { ""id"": 9, ""type"": ""word_search"", ""difficulty"": ""hard"", ""title"": { ""en"": ""Festivals"", ""gu"": null } },
                { ""id"": 2, ""type"": ""word_search"", ""difficulty"": ""easy"", ""title"": { ""en"": ""Rivers"", ""gu"": null } },
                { ""id"": 7, ""type"": ""word_search"", ""difficulty"": ""medium"", ""title"": { ""en"": ""Animals"", ""gu"": null } },
                { ""id"": 4, ""type"": ""word_search"", ""title"": { ""en"": ""Older"", ""gu"": null } },
                { ""id"": 5, ""type"": ""word_search"", ""difficulty"": null, ""title"": { ""en"": ""Empty"", ""gu"": null } } ] } ] }";

        [Test]
        public void Hub_AndFeatured_HaveTheDifficulty_InTheServersOrder()
        {
            var hub = ApiClient.Deserialize<PuzzleHub>(HubJson);
            Assert.AreEqual(PuzzleDifficulty.Hard, hub.featured.difficulty);
            var rows = PuzzleRules.Sections(hub).Single().puzzles;
            CollectionAssert.AreEqual(new long[] { 9, 2, 7, 4, 5 }, rows.Select(p => p.id), "the server's order");
            CollectionAssert.AreEqual(new[] { PuzzleDifficulty.Hard, PuzzleDifficulty.Easy, PuzzleDifficulty.Medium, null, null },
                rows.Select(p => p.difficulty));
            var screen = Source("Scripts/UI/Screens/PuzzlesScreen" + ".cs");
            foreach (var sorting in new[] { "OrderBy", ".Sort(", "Reverse(" }) StringAssert.DoesNotContain(sorting, screen);
        }

        [Test]
        public void Start_HasTheDifficulty()
        {
            var session = ApiClient.Deserialize<PuzzleSession>(@"{ ""sessionId"": ""s"",
                ""puzzle"": { ""id"": 3, ""type"": ""guess_difference"", ""difficulty"": ""medium"", ""title"": { ""en"": ""Temple"", ""gu"": null } } }");
            Assert.AreEqual(PuzzleDifficulty.Medium, session.puzzle.difficulty);
            Assert.IsNull(ApiClient.Deserialize<PuzzleSession>(@"{ ""puzzle"": { ""id"": 3 } }").puzzle.difficulty, "older server");
        }

        // ---- The pill ----

        [TestCase("easy", "Easy", "સરળ", "#4CAF7A")]
        [TestCase("medium", "Medium", "મધ્યમ", "#FFC23A")]
        [TestCase("hard", "Hard", "મુશ્કેલ", "#E06A5A")]
        public void Pill_TextAndColour_PerLevel(string level, string en, string gu, string colour)
        {
            LoadStrings();
            foreach (var (lang, text) in new[] { (Loc.English, en), (Loc.Gujarati, gu) })
            {
                Loc.SetLanguage(lang);
                var pill = DifficultyPill.Create(level);
                Assert.AreEqual(text, pill.text, lang);
                Assert.AreEqual(DisplayStyle.Flex, pill.style.display.value);
                Assert.IsTrue(pill.ClassListContains(DifficultyPill.ClassName));
                foreach (var other in PuzzleDifficulty.All)
                    Assert.AreEqual(other == level, pill.ClassListContains(DifficultyPill.LevelClass(other)), other);
            }
            StringAssert.Contains("background-color: var(--color-difficulty-" + level + ");", Rule(Uss, "." + DifficultyPill.LevelClass(level)));
            StringAssert.Contains("--color-difficulty-" + level + ": " + colour + ";", Source("UI/Styles/Theme.uss"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("expert")]
        [TestCase("HARD")]
        public void MissingOrUnknown_NoPill(string difficulty)
        {
            LoadStrings();
            Assert.IsFalse(PuzzleDifficulty.Known(difficulty));
            Assert.IsNull(PuzzleDifficulty.TextKey(difficulty));
            Assert.IsNull(DifficultyPill.LevelClass(difficulty));
            Assert.IsNull(DifficultyPill.Create(difficulty));

            var pill = DifficultyPill.Create(PuzzleDifficulty.Easy);   // one that showed a level before
            DifficultyPill.Show(pill, difficulty);
            Assert.AreEqual(DisplayStyle.None, pill.style.display.value);
            Assert.AreEqual("", pill.text);
            Assert.IsFalse(PuzzleDifficulty.All.Any(l => pill.ClassListContains(DifficultyPill.LevelClass(l))));
        }

        // ---- Where it shows ----

        [TestCase("WordSearch")]
        [TestCase("GuessDifference")]
        public void Game_PillAboveTheTitle_AtTheVeryTop(string page)
        {
            LoadStrings();
            var root = Resources.Load<VisualTreeAsset>("Screens/" + page).Instantiate();
            var heading = root.Q("heading");
            Assert.IsTrue(heading.parent.ClassListContains("ws__top"), "in the top bar");
            Assert.AreEqual(0, heading.IndexOf(heading.Q("difficulty")));
            Assert.AreEqual(1, heading.IndexOf(heading.Q("puzzle-title")));
            Assert.AreEqual(DisplayStyle.None, heading.Q("difficulty").style.display.value, "starts hidden");

            DifficultyPill.ShowInHeading(heading, PuzzleDifficulty.Hard);
            Assert.AreEqual("Hard", heading.Q<Label>("difficulty").text);
            Assert.IsTrue(heading.ClassListContains(DifficultyPill.HeadingClass));
            DifficultyPill.ShowInHeading(heading, null);
            Assert.IsFalse(heading.ClassListContains(DifficultyPill.HeadingClass), "the title as before");
            Assert.AreEqual(DisplayStyle.None, heading.Q("difficulty").style.display.value);

            var code = Source("Scripts/UI/Screens/" + page + "Screen" + ".cs");
            StringAssert.Contains("play?.Session?.puzzle?.difficulty ?? item.difficulty", code, "the started puzzle's, else the hub's");
        }

        [Test]
        public void Game_PillAndTitle_FitTheTopBar()
        {
            float needed = Px(Rule(Uss, "." + DifficultyPill.ClassName), "height") + Px(Rule(Uss, ".ws__heading--pill > .ws__title"), "height");
            Assert.LessOrEqual(needed, WordSearchLayout.TopBar);
            Assert.LessOrEqual(needed, DifferenceLayout.Top);
        }

        [Test]
        public void Hub_PillBesideTheTitle_RowsAndFeatured()
        {
            var root = Resources.Load<VisualTreeAsset>("Screens/Puzzles").Instantiate();
            var pill = root.Q("featured-difficulty");
            var title = root.Q("featured-title");
            Assert.AreSame(title.parent, pill.parent);
            Assert.AreEqual(title.parent.IndexOf(title) + 1, title.parent.IndexOf(pill));
            StringAssert.Contains("flex-direction: row;", Rule(Uss, ".puzzle-title-line"));
            var code = Source("Scripts/UI/Screens/PuzzlesScreen" + ".cs");
            StringAssert.Contains("DifficultyPill.Show(featuredDifficulty, item.difficulty)", code);
            StringAssert.Contains("DifficultyPill.Create(difficulty)", code);
        }
    }
}
