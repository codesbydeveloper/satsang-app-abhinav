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
using Range = NUnit.Framework.RangeAttribute;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Puzzles hub + Word Search (Milestone 3, contract 6.6; backend GET /puzzles, POST /puzzles/{id}/start,
    /// POST /puzzle-sessions/{id}/complete): the three responses, the grid (every word placed, in bounds, directions by age,
    /// Gujarati letter groups kept as single cells), selection forwards and backwards, the complete body, every error
    /// code, English / Gujarati texts, and Home → Puzzles.
    /// </summary>
    public class Puzzles10DecTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));
        static Dictionary<string, string> Strings(string lang) =>
            Loc.Parse(File.ReadAllText(Path.Combine(Project, "Localization", lang + ".json")));

        [TearDown]
        public void TearDown() => Loc.Reset();

        // ---- The responses ----

        const string HubJson = @"{ ""profileId"": 42, ""ageGroup"": ""Bals/Balikas B"", ""date"": ""2026-12-10"",
            ""featured"": { ""id"": 3, ""type"": ""word_search"", ""title"": { ""en"": ""Festivals"", ""gu"": ""તહેવારો"" },
                ""doneToday"": false, ""featured"": true, ""bonusSparks"": 10 },
            ""types"": [
              { ""type"": ""word_search"", ""comingSoon"": false, ""puzzles"": [
                { ""id"": 3, ""type"": ""word_search"", ""title"": { ""en"": ""Festivals"", ""gu"": ""તહેવારો"" }, ""doneToday"": false, ""featured"": true },
                { ""id"": 4, ""type"": ""word_search"", ""title"": { ""en"": ""Ramayana"", ""gu"": null }, ""doneToday"": true, ""featured"": false } ] },
              { ""type"": ""guess_difference"", ""comingSoon"": false, ""puzzles"": [] },
              { ""type"": ""jigsaw"", ""comingSoon"": false, ""puzzles"": [] },
              { ""type"": ""connect_dots"", ""comingSoon"": true, ""puzzles"": [] },
              { ""type"": ""coloring"", ""comingSoon"": true, ""puzzles"": [] },
              { ""type"": ""crossword"", ""comingSoon"": true, ""puzzles"": [] },
              { ""type"": ""maze"", ""comingSoon"": true, ""puzzles"": [] } ] }";

        const string StartEnJson = @"{ ""sessionId"": ""9b2f6c1e-3d4a-4f8e-9a51-0c7d2e6b1a33"", ""expiresAt"": ""2026-12-10T15:30:00.000Z"",
            ""puzzle"": { ""id"": 3, ""type"": ""word_search"", ""title"": { ""en"": ""Festivals"", ""gu"": ""તહેવારો"" }, ""featured"": true },
            ""content"": { ""language"": ""en"", ""words"": [
              { ""word"": ""Diwali"", ""letters"": [""D"",""I"",""W"",""A"",""L"",""I""], ""hint"": ""Festival of lights"" },
              { ""word"": ""Holi"", ""letters"": [""H"",""O"",""L"",""I""], ""hint"": ""Festival of colours"" },
              { ""word"": ""Navratri"", ""letters"": [""N"",""A"",""V"",""R"",""A"",""T"",""R"",""I""], ""hint"": ""Nine nights of garba"" },
              { ""word"": ""Rama"", ""letters"": [""R"",""A"",""M"",""A""], ""hint"": null },
              { ""word"": ""Om"", ""letters"": [""O"",""M""], ""hint"": null } ] } }";

        const string StartGuJson = @"{ ""sessionId"": ""9b2f6c1e-3d4a-4f8e-9a51-0c7d2e6b1a34"", ""expiresAt"": ""2026-12-10T15:30:00.000Z"",
            ""puzzle"": { ""id"": 3, ""type"": ""word_search"", ""title"": { ""en"": ""Festivals"", ""gu"": ""તહેવારો"" }, ""featured"": true },
            ""content"": { ""language"": ""gu"", ""words"": [
              { ""word"": ""દિવાળી"", ""letters"": [""દિ"",""વા"",""ળી""], ""hint"": ""દીવાનો તહેવાર"" },
              { ""word"": ""નવરાત્રી"", ""letters"": [""ન"",""વ"",""રા"",""ત્રી""], ""hint"": ""ગરબાની નવ રાત"" },
              { ""word"": ""જન્માષ્ટમી"", ""letters"": [""જ"",""ન્મા"",""ષ્ટ"",""મી""], ""hint"": ""કૃષ્ણનો જન્મદિવસ"" },
              { ""word"": ""સ્વામી"", ""letters"": [""સ્વા"",""મી""], ""hint"": null },
              { ""word"": ""હોળી"", ""letters"": [""હો"",""ળી""], ""hint"": null } ] } }";

        const string EarnedJson = @"{ ""sessionId"": ""9b2f6c1e-3d4a-4f8e-9a51-0c7d2e6b1a33"", ""puzzleId"": 3, ""sparksEarned"": 15,
            ""featuredBonus"": 10, ""reason"": null, ""balance"": { ""balance"": 240, ""lifetimeEarned"": 310, ""lifetimeSpent"": 70, ""pending"": 0 } }";

        const string NoSparksJson = @"{ ""sessionId"": ""9b2f6c1e-3d4a-4f8e-9a51-0c7d2e6b1a33"", ""puzzleId"": null, ""sparksEarned"": 0,
            ""featuredBonus"": 0, ""reason"": ""ALREADY_EARNED_TODAY"", ""balance"": { ""balance"": 240, ""lifetimeEarned"": 310, ""lifetimeSpent"": 70, ""pending"": 0 } }";

        static PuzzleSession English() => ApiClient.Deserialize<PuzzleSession>(StartEnJson);
        static PuzzleSession Gujarati() => ApiClient.Deserialize<PuzzleSession>(StartGuJson);

        [Test]
        public void Hub_Parses()
        {
            var hub = ApiClient.Deserialize<PuzzleHub>(HubJson);
            Assert.AreEqual(42, hub.profileId);
            Assert.AreEqual("Bals/Balikas B", hub.ageGroup);
            Assert.AreEqual("2026-12-10", hub.date);
            Assert.AreEqual(3, hub.featured.id);
            Assert.AreEqual(10, hub.featured.bonusSparks);
            Assert.IsTrue(hub.featured.featured);
            Assert.IsFalse(hub.featured.doneToday);
            Assert.AreEqual("તહેવારો", hub.featured.title.gu);
            var ws = hub.types[0];
            Assert.AreEqual(PuzzleTypes.WordSearch, ws.type);
            Assert.IsFalse(ws.comingSoon);
            Assert.AreEqual(2, ws.puzzles.Count);
            Assert.IsTrue(ws.puzzles[1].doneToday);
            Assert.IsTrue(hub.types[3].comingSoon);
            Assert.IsNull(ApiClient.Deserialize<PuzzleHub>(@"{ ""featured"": null, ""types"": [] }").featured, "no Featured puzzle today");
        }

        [Test]
        public void Hub_Sections_OurOrder_UnknownTypesSkipped_EmptyIsComingSoon()
        {
            var sections = PuzzleRules.Sections(ApiClient.Deserialize<PuzzleHub>(HubJson));
            CollectionAssert.AreEqual(PuzzleTypes.All, sections.Select(s => s.type), "maze is not known in this version");
            Assert.IsFalse(PuzzleRules.ShowsComingSoon(sections[0]));
            Assert.IsTrue(PuzzleRules.ShowsComingSoon(sections[1]), "Guess the Difference: listed, no puzzles yet");
            Assert.IsTrue(PuzzleRules.ShowsComingSoon(sections[2]), "Jigsaw");
            Assert.IsTrue(sections.Skip(3).All(s => s.comingSoon && PuzzleRules.ShowsComingSoon(s)));
            foreach (var type in PuzzleTypes.All)
            foreach (var lang in new[] { "en", "gu" })
                Assert.IsNotEmpty(Strings(lang)[PuzzleRules.TypeKey(type)], type + " " + lang);
            Assert.IsNull(PuzzleRules.TypeKey("maze"));
            Assert.IsTrue(PuzzleTypes.Playable(PuzzleTypes.WordSearch));
            Assert.IsTrue(PuzzleTypes.Playable(PuzzleTypes.GuessDifference), "Guess the Difference since 14 Dec 2026");
            Assert.IsTrue(PuzzleTypes.Playable(PuzzleTypes.Jigsaw), "Jigsaw since 17 Dec 2026");
            Assert.IsFalse(PuzzleTypes.All.Skip(3).Any(PuzzleTypes.Playable), "the Coming Soon types cannot be played yet");
        }

        [Test]
        public void Hub_Guest_EveryTypeWithoutPuzzles_AndNeverAStart()
        {
            var sections = PuzzleRules.Sections(null);
            CollectionAssert.AreEqual(PuzzleTypes.All, sections.Select(s => s.type));
            Assert.IsTrue(sections.All(s => s.puzzles.Count == 0));
            CollectionAssert.AreEqual(new[] { PuzzleTypes.ConnectDots, PuzzleTypes.Coloring, PuzzleTypes.Crossword },
                sections.Where(s => s.comingSoon).Select(s => s.type));

            var code = Source("Scripts/UI/Screens/PuzzlesScreen" + ".cs");
            StringAssert.Contains("if (guest) { AskSignUp(); return; }", code, "a guest's tap asks to sign up");
            int load = code.IndexOf("async void Load()", StringComparison.Ordinal);
            int call = code.IndexOf("App.Puzzles.Load()", StringComparison.Ordinal);
            int guestReturn = code.IndexOf("if (guest)", load, StringComparison.Ordinal);
            Assert.That(guestReturn > load && guestReturn < call, "guests never call GET /puzzles (it needs an account)");
            Assert.IsFalse(code.Contains("Puzzles.Start"), "the hub never starts a puzzle itself");
        }

        [Test]
        public void Start_Parses_English_AndGujaratiLetterGroups()
        {
            var en = English();
            Assert.AreEqual("9b2f6c1e-3d4a-4f8e-9a51-0c7d2e6b1a33", en.sessionId);
            Assert.AreEqual("2026-12-10T15:30:00.000Z", en.expiresAt);
            Assert.AreEqual(3, en.puzzle.id);
            Assert.AreEqual("en", en.content.language);
            Assert.AreEqual(5, en.content.words.Count);
            CollectionAssert.AreEqual(new[] { "D", "I", "W", "A", "L", "I" }, en.content.words[0].letters);
            Assert.AreEqual("Festival of lights", en.content.words[0].hint);
            Assert.IsNull(en.content.words[3].hint);

            var gu = Gujarati();
            Assert.AreEqual("gu", gu.content.language);
            CollectionAssert.AreEqual(new[] { "જ", "ન્મા", "ષ્ટ", "મી" }, gu.content.words[2].letters, "conjuncts and vowel signs stay whole");
            CollectionAssert.AreEqual(new[] { "સ્વા", "મી" }, WordSearchRules.CellsOf(gu.content.words[3]), "one item = one cell, unchanged");
            Assert.AreEqual(gu.content.words[2].word, string.Concat(gu.content.words[2].letters));
        }

        [Test]
        public void Complete_Parses_SparksIncludeTheBonus_AndTheReason()
        {
            var earned = ApiClient.Deserialize<PuzzleResult>(EarnedJson);
            Assert.AreEqual(15, earned.sparksEarned);
            Assert.AreEqual(10, earned.featuredBonus);
            Assert.AreEqual(3, earned.puzzleId);
            Assert.IsNull(earned.reason);
            Assert.AreEqual(240, earned.balance.balance);
            Assert.AreEqual(310, earned.balance.lifetimeEarned);

            var none = ApiClient.Deserialize<PuzzleResult>(NoSparksJson);
            Assert.AreEqual(0, none.sparksEarned);
            Assert.IsNull(none.puzzleId, "the puzzle was deleted after the start");
            Assert.AreEqual("ALREADY_EARNED_TODAY", none.reason);

            var result = Source("Scripts/UI/Screens/PuzzleResultScreen" + ".cs");
            StringAssert.Contains("SetText(sparks, Plural.Key(\"puzzle.sparks_earned\", result.sparksEarned), result.sparksEarned);", result, "never sparks + bonus on the device");
            Assert.IsFalse(Regex.IsMatch(result, @"sparksEarned\s*\+|\+\s*result\.featuredBonus"), "the app never adds Sparks up");
        }

        // ---- Titles: the content language; labels: the app language ----

        [TestCase("en", "Festivals")]
        [TestCase("gu", "તહેવારો")]
        public void Title_FollowsTheContentLanguage(string content, string expected) =>
            Assert.AreEqual(expected, PuzzleRules.Title(ApiClient.Deserialize<PuzzleHub>(HubJson).featured, content));

        [Test]
        public void Title_FallsBackToTheOtherLanguage()
        {
            var ramayana = ApiClient.Deserialize<PuzzleHub>(HubJson).types[0].puzzles[1];
            Assert.AreEqual("Ramayana", PuzzleRules.Title(ramayana, "gu"));
            Assert.AreEqual(string.Empty, PuzzleRules.Title(null, "en"));
        }

        [Test]
        public void Screens_UseTheContentLanguage_ForTitles()
        {
            foreach (var screen in new[] { "PuzzlesScreen", "WordSearchScreen", "PuzzleResultScreen" })
            {
                var code = Source("Scripts/UI/Screens/" + screen + ".cs");
                StringAssert.IsMatch(@"PuzzleRules\.(Shown)?Title\(", code, screen);
                Assert.IsFalse(code.Contains("Title(item, Loc.Language)"), screen + ": never the app language for a title");
            }
            StringAssert.Contains("App.Settings.ContentLanguage", Source("Scripts/UI/Screens/PuzzlesScreen" + ".cs"));
            StringAssert.Contains("PuzzleRules.Title(item, App.Settings.ContentLanguage)", Source("Scripts/UI/Screens/WordSearchScreen" + ".cs"));
        }

        // ---- The grid ----

        static void AssertGrid(WordSearchGame game)
        {
            var grid = game.Grid;
            var allowed = WordSearchRules.Directions(game.AgeGroup);
            var open = Enumerable.Range(0, game.Count).Where(i => !game.IsFound(i)).ToList();
            CollectionAssert.AreEqual(open, grid.Placements.Select(p => p.WordIndex), "every word not found yet placed once");
            foreach (var p in grid.Placements)
            {
                var cells = p.Cells().ToList();
                var word = game.WordCells[p.WordIndex];
                Assert.AreEqual(word.Count, cells.Count);
                CollectionAssert.Contains(allowed, p.Direction, game.AgeGroup);
                for (int k = 0; k < cells.Count; k++)
                {
                    Assert.IsTrue(WordSearchRules.Inside(cells[k], grid.Size), "in bounds");
                    // Exactly the item as sent: an overlap with a different letter would break this for one of the words.
                    Assert.AreEqual(word[k], grid[cells[k]], "word " + p.WordIndex + " cell " + k);
                }
            }
            var set = WordSearchRules.LetterSet(game.WordCells);
            for (int r = 0; r < grid.Size; r++)
            for (int c = 0; c < grid.Size; c++)
                CollectionAssert.Contains(set, grid[r, c], "filler only from the puzzle's own letters");
        }

        static readonly string[] Ages = AgeGroups.ServerKeys.Concat(new string[] { null }).ToArray();

        [Test]
        public void Grid_EveryWordPlaced_InBounds_ForEveryAgeGroup([Range(1, 12)] int seed)
        {
            foreach (var age in Ages)
            {
                AssertGrid(new WordSearchGame(English(), age, new System.Random(seed)));
                AssertGrid(new WordSearchGame(Gujarati(), age, new System.Random(seed)));
            }
        }

        [TestCase("Shishu", 6)]
        [TestCase("Bals/Balikas A", 6)]
        [TestCase("Bals/Balikas B", 8)]
        [TestCase("Bals/Balikas C", 8)]
        [TestCase("Kishors/Kishoris", 10)]     // 13–25 since 12 Dec 2026: what Kishors A / B had
        [TestCase("Kishors/Kishoris A", 10)]   // retired keys (an older server) still play as Kishor
        [TestCase("Kishors/Kishoris B", 10)]
        [TestCase("Yuvak/Yuvatis A", 10)]
        [TestCase("Yuvaks/Yuvatis B", 10)]
        [TestCase("Vadil", 10)]
        public void Grid_SizeByAgeGroup(string age, int size)
        {
            Assert.AreEqual(size, WordSearchRules.BaseSize(age));
            var gu = new WordSearchGame(Gujarati(), age, new System.Random(3));   // the longest Gujarati word has 4 cells
            Assert.AreEqual(size, gu.Grid.Size);
        }

        [Test]
        public void Grid_Grows_WhenTheLongestWordDoesNotFit()
        {
            var game = new WordSearchGame(English(), "Shishu", new System.Random(5));   // Navratri: 8 cells on a 6 × 6 base
            Assert.GreaterOrEqual(game.Grid.Size, 8);
            AssertGrid(game);

            var many = English();
            many.content.words = Enumerable.Range(0, 20).Select(i => new PuzzleWord
            {
                word = "Word" + i,
                letters = Enumerable.Range(0, 12).Select(k => ((char)('A' + (i + k) % 26)).ToString()).ToList(),
            }).ToList();
            foreach (var age in new[] { "Shishu", "Vadil" })
            {
                var big = new WordSearchGame(many, age, new System.Random(7));   // 20 words of 12 cells still fit
                Assert.LessOrEqual(big.Grid.Size, WordSearchRules.MaxSize);
                AssertGrid(big);
            }
        }

        [Test]
        public void Directions_YoungForwardOnly_OlderAlsoDiagonalAndBackwards()
        {
            foreach (var young in new[] { "Shishu", "Bals/Balikas A", "Bals/Balikas B" })
                CollectionAssert.AreEquivalent(new[] { GridDirection.Right, GridDirection.Down }, WordSearchRules.Directions(young), young);
            foreach (var older in new[] { "Bals/Balikas C", "Kishors/Kishoris", "Kishors/Kishoris A", "Kishors/Kishoris B", "Yuvak/Yuvatis A", "Yuvaks/Yuvatis B", "Vadil" })
                Assert.AreEqual(8, WordSearchRules.Directions(older).Distinct().Count(), older);
            Assert.IsTrue(WordSearchRules.IsYoung(null), "an unknown age group plays it simple");

            var used = new HashSet<GridDirection>();
            for (int seed = 0; seed < 30; seed++)
                foreach (var p in new WordSearchGame(English(), "Vadil", new System.Random(seed)).Grid.Placements) used.Add(p.Direction);
            Assert.That(used.Any(d => d.DRow != 0 && d.DCol != 0), "diagonals are used");
            Assert.That(used.Any(d => d.DRow < 0 || d.DCol < 0), "backwards is used");
        }

        [Test]
        public void Gujarati_LetterGroupsStayWhole_OneCellEach()
        {
            for (int seed = 0; seed < 10; seed++)
            {
                var game = new WordSearchGame(Gujarati(), "Vadil", new System.Random(seed));
                var items = new HashSet<string>(game.Session.content.words.SelectMany(w => w.letters));
                for (int r = 0; r < game.Grid.Size; r++)
                for (int c = 0; c < game.Grid.Size; c++)
                    Assert.IsTrue(items.Contains(game.Grid[r, c]), "every cell is one whole item as sent: " + game.Grid[r, c]);
                Assert.IsTrue(items.Contains("ન્મા") && items.Contains("ત્રી"));
            }
            Assert.IsFalse(Source("Scripts/Core/WordSearch" + ".cs").Contains("StringInfo"), "never split into characters on the device");
        }

        [Test]
        public void CellFont_OneSizeForTheGrid_OnlyTooWideGroupsShrink()
        {
            foreach (var cell in new[] { 28f, 40f, 56f })
            {
                float font = WordSearchRules.GridFont(cell), room = cell * WordSearchRules.LetterRoomShare;
                Assert.That(font / cell, Is.InRange(0.5f, 0.6f), "large letters");
                Assert.LessOrEqual(font * 1.2f, cell, "a sign above and one below still fit the cell's height");
                Assert.AreEqual(font, WordSearchRules.LetterFont(cell, 0f), "not measured yet: the grid's size");
                Assert.AreEqual(font, WordSearchRules.LetterFont(cell, float.NaN));
                Assert.AreEqual(font, WordSearchRules.LetterFont(cell, font * 0.6f), "a single letter");
                Assert.AreEqual(font, WordSearchRules.LetterFont(cell, font * 1.3f), "a conjunct that fits has the SAME size");
                float wide = font * 2.2f, smaller = WordSearchRules.LetterFont(cell, wide);
                Assert.Less(smaller, font, "wider than its cell: smaller");
                Assert.LessOrEqual(wide * smaller / font, room + 0.01f, "and it fits");
                Assert.AreEqual(room, wide * smaller / font, 1.5f, "only as much smaller as needed");
            }
            var code = Source("Scripts/UI/Screens/WordSearchScreen.cs");
            StringAssert.Contains("letter.MeasureTextSize(letter.text", code, "each group's real width");
            StringAssert.Contains("letter.RegisterCallback<GeometryChangedEvent>(_ => FitLetter(letter));", code);
        }

        // ---- Selecting ----

        [Test]
        public void Line_SnapsToEightDirections_AndStopsAtTheEdge()
        {
            string Cells(List<GridCell> l) => string.Join(" ", l.Select(c => c.ToString()));
            Assert.AreEqual("(2,1) (2,2) (2,3)", Cells(WordSearchRules.Line(new GridCell(2, 1), new GridCell(2, 3), 6)));
            Assert.AreEqual("(4,1) (3,1) (2,1)", Cells(WordSearchRules.Line(new GridCell(4, 1), new GridCell(2, 1), 6)), "upwards");
            Assert.AreEqual("(0,0) (1,1) (2,2)", Cells(WordSearchRules.Line(new GridCell(0, 0), new GridCell(2, 2), 6)));
            Assert.AreEqual("(0,0) (1,1) (2,2) (3,3)", Cells(WordSearchRules.Line(new GridCell(0, 0), new GridCell(3, 2), 6)), "nearly diagonal");
            Assert.AreEqual("(1,0) (1,1) (1,2) (1,3) (1,4)", Cells(WordSearchRules.Line(new GridCell(1, 0), new GridCell(2, 4), 6)), "nearly flat");
            Assert.AreEqual("(4,4) (5,5)", Cells(WordSearchRules.Line(new GridCell(4, 4), new GridCell(9, 9), 6)), "cut at the edge");
            Assert.AreEqual("(3,3)", Cells(WordSearchRules.Line(new GridCell(3, 3), new GridCell(3, 3), 6)));
        }

        [Test]
        public void Select_ForwardAndBackward_OnlyOnce()
        {
            var game = new WordSearchGame(English(), "Vadil", new System.Random(11));
            var first = game.Grid.PlacementOf(0).Cells().ToList();
            Assert.AreEqual(0, game.Select(first), "forwards");
            Assert.IsTrue(game.IsFound(0));
            Assert.IsNull(game.Select(first), "found already");

            var second = game.Grid.PlacementOf(1).Cells().Reverse().ToList();
            Assert.AreEqual(1, game.Select(second), "backwards counts too");
            Assert.AreEqual(2, game.FoundCount);
            CollectionAssert.AreEqual(second, game.FoundCells[1], "stays highlighted");

            Assert.IsNull(game.Select(new List<GridCell> { new GridCell(0, 0) }), "one cell is no word");
            Assert.IsNull(game.Select(new List<GridCell>()));
        }

        [Test]
        public void Select_Gujarati_MatchesWholeGroups()
        {
            var game = new WordSearchGame(Gujarati(), "Shishu", new System.Random(2));
            var janmashtami = game.Grid.PlacementOf(2).Cells().ToList();
            Assert.AreEqual(2, game.Select(janmashtami));
            Assert.IsTrue(WordSearchRules.Same("Diwali", "DIWALI"), "English without regard to case");
            Assert.IsTrue(WordSearchRules.Same("દિ", "દિ"), "NFC");
            Assert.IsFalse(WordSearchRules.Same("દિ", "દી"));
        }

        // ---- Hint, Shuffle ----

        [Test]
        public void Hint_FirstCellOfAWordNotFound_CountsHints()
        {
            var game = new WordSearchGame(English(), "Shishu", new System.Random(4));
            game.Select(game.Grid.PlacementOf(0).Cells().ToList());
            var hint = game.Hint();
            Assert.AreEqual(game.Grid.PlacementOf(1).Start, hint, "word 0 is found: the next one");
            Assert.AreEqual(1, game.HintsUsed);
            game.Hint();
            Assert.AreEqual(2, game.HintsUsed);
            for (int i = 1; i < game.Count; i++) game.Select(game.Grid.PlacementOf(i).Cells().ToList());
            Assert.IsTrue(game.AllFound);
            Assert.IsNull(game.Hint(), "nothing left to hint");
            Assert.AreEqual(2, game.HintsUsed, "a hint that shows nothing does not count");
        }

        [Test]
        public void Shuffle_OnlyTheWordsNotFound_FoundStayFound()
        {
            var game = new WordSearchGame(English(), "Kishors/Kishoris", new System.Random(9));
            game.Select(game.Grid.PlacementOf(0).Cells().ToList());
            game.Select(game.Grid.PlacementOf(3).Cells().ToList());
            game.Shuffle();
            Assert.IsTrue(game.IsFound(0) && game.IsFound(3));
            Assert.AreEqual(2, game.FoundCount);
            Assert.IsEmpty(game.FoundCells, "the new grid has no highlights");
            CollectionAssert.AreEqual(new[] { 1, 2, 4 }, game.Grid.Placements.Select(p => p.WordIndex));
            AssertGrid(game);
        }

        // ---- Complete: the body, the time, the minimum ----

        [Test]
        public void Payload_WordValues_Seconds_Hints()
        {
            var game = new WordSearchGame(Gujarati(), "Bals/Balikas C", new System.Random(1));
            game.Hint();
            foreach (var i in new[] { 2, 0, 1, 4, 3 }) game.Select(game.Grid.PlacementOf(i).Cells().ToList());
            Assert.IsTrue(game.AllFound);
            var json = JObject.Parse(ApiClient.Serialize(game.ToRequest(45)));
            var expected = JObject.Parse(@"{ ""foundWords"": [""જન્માષ્ટમી"", ""દિવાળી"", ""નવરાત્રી"", ""હોળી"", ""સ્વામી""],
                ""durationSeconds"": 45, ""hintsUsed"": 1 }");
            Assert.IsTrue(JToken.DeepEquals(expected, json), json.ToString());
            Assert.IsTrue(json["foundWords"].All(t => t.Type == JTokenType.String), "never the letters arrays (400 VALIDATION_ERROR)");
            Assert.AreEqual(86400, game.ToRequest(100000).durationSeconds, "the server's range");
        }

        [Test]
        public void PlayClock_WholeSeconds_PauseExcluded()
        {
            double now = 100;
            var clock = new PlayClock(() => now);
            Assert.AreEqual(0, clock.Seconds);
            clock.Resume();
            now = 112.7;
            Assert.AreEqual(12, clock.Seconds);
            clock.Pause();
            now = 400;   // paused (menu, app in the background)
            Assert.AreEqual(12, clock.Seconds);
            clock.Resume();
            clock.Resume();   // twice changes nothing
            now = 405.4;
            Assert.AreEqual(18, clock.Seconds, "12.7 + 5.4");
            clock.Pause();
            clock.Pause();
            Assert.AreEqual(18, clock.Seconds);
        }

        [Test]
        public void MinSeconds_ThreePerWord_TheServersAnswerWins()
        {
            var game = new WordSearchGame(English(), "Vadil", new System.Random(1));
            Assert.AreEqual(15, game.MinSeconds(), "5 words × 3 s");
            Assert.AreEqual(20, game.MinSeconds(20));
            Assert.AreEqual(15, game.MinSeconds(10));
            var tooFast = ApiClient.ParseError(400, @"{ ""error"": { ""code"": ""PUZZLE_TOO_FAST"", ""message"": ""x"", ""details"": { ""minSeconds"": 21 } } }");
            Assert.AreEqual(21, tooFast.MinSeconds);
            Assert.AreEqual(PuzzleProblem.TooFast, PuzzleErrors.Of(tooFast));
            Assert.IsNull(ApiClient.ParseError(404, @"{ ""error"": { ""code"": ""PUZZLE_NOT_FOUND"", ""message"": ""x"" } }").MinSeconds);

            var screen = Source("Scripts/UI/Screens/WordSearchScreen" + ".cs");
            StringAssert.Contains("if (clock.Seconds < play.MinSeconds(serverMinSeconds))", screen, "complete waits for the minimum");
            StringAssert.Contains("play.ToRequest(seconds)", screen);
            StringAssert.Contains("int seconds = clock.Seconds;", screen, "durationSeconds = the play clock (pauses excluded)");
        }

        // ---- Errors ----

        [TestCase(0, "NETWORK", PuzzleProblem.Offline, true)]
        [TestCase(429, "RATE_LIMITED", PuzzleProblem.RateLimited, true)]
        [TestCase(500, "INTERNAL", PuzzleProblem.Server, true)]
        [TestCase(503, "ERROR", PuzzleProblem.Server, true)]
        [TestCase(401, "UNAUTHORIZED", PuzzleProblem.SignedOut, false)]
        [TestCase(401, "TOKEN_INVALID", PuzzleProblem.SignedOut, false)]
        [TestCase(401, "TOKEN_REVOKED", PuzzleProblem.SignedOut, false)]
        [TestCase(401, "SESSION_ENDED", PuzzleProblem.SignedOut, false)]
        [TestCase(401, "ACCOUNT_DELETED", PuzzleProblem.SignedOut, false)]
        [TestCase(403, "EMAIL_NOT_VERIFIED", PuzzleProblem.Other, false)]
        [TestCase(403, "PROFILE_NOT_ACTIVE", PuzzleProblem.ChooseProfile, false)]
        [TestCase(404, "PROFILE_NOT_FOUND", PuzzleProblem.ChooseProfile, false)]
        [TestCase(400, "VALIDATION_ERROR", PuzzleProblem.Other, false)]
        [TestCase(400, "BAD_JSON", PuzzleProblem.Other, false)]
        [TestCase(404, "PUZZLE_NOT_FOUND", PuzzleProblem.NotAvailable, false)]
        [TestCase(404, "PUZZLE_SESSION_NOT_FOUND", PuzzleProblem.TimesUp, false)]
        [TestCase(409, "PUZZLE_SESSION_EXPIRED", PuzzleProblem.TimesUp, false)]
        [TestCase(409, "PUZZLE_ALREADY_COMPLETED", PuzzleProblem.AlreadyCompleted, false)]
        [TestCase(400, "PUZZLE_TOO_FAST", PuzzleProblem.TooFast, false)]
        [TestCase(400, "PUZZLE_NOT_COMPLETE", PuzzleProblem.NotComplete, false)]
        [TestCase(400, "WORD_NOT_IN_PUZZLE", PuzzleProblem.NotComplete, false)]
        public void ErrorCodes(int status, string code, PuzzleProblem expected, bool retry)
        {
            var e = status == 0
                ? new ApiException(0, code, "x")
                : ApiClient.ParseError(status, "{\"error\":{\"code\":\"" + code + "\",\"message\":\"x\"}}");
            var problem = PuzzleErrors.Of(e);
            Assert.AreEqual(expected, problem);
            Assert.AreEqual(retry, PuzzleErrors.CanRetry(problem));
            Assert.AreEqual(problem == PuzzleProblem.TooFast || problem == PuzzleProblem.NotComplete, PuzzleErrors.KeepsSession(problem));
            foreach (var lang in new[] { "en", "gu" }) Assert.IsNotEmpty(Strings(lang)[PuzzleErrors.KeyFor(problem)], problem + " " + lang);
        }

        [Test]
        public void ErrorMessages_AsAgreed()
        {
            var en = Strings("en");
            Assert.AreEqual("Take your time and find every word!", en[PuzzleErrors.KeyFor(PuzzleProblem.TooFast)]);
            Assert.AreEqual("Time's up", en["puzzle.times_up_title"]);
            Assert.AreEqual("This puzzle is not available", en[PuzzleErrors.KeyFor(PuzzleProblem.NotAvailable)]);
            Assert.AreEqual("Puzzle complete!", en[PuzzleErrors.KeyFor(PuzzleProblem.AlreadyCompleted)]);
            Assert.AreEqual("Play again", en["puzzle.play_again"]);

            var screen = Source("Scripts/UI/Screens/WordSearchScreen" + ".cs");
            StringAssert.Contains("case PuzzleProblem.AlreadyCompleted: ShowResult(null, seconds); break;", screen);
            StringAssert.Contains("void TimesUp() => ShowMessage(Stage.Ended, \"puzzle.times_up_title\", \"puzzle.times_up\", \"puzzle.play_again\", StartPuzzle);", screen);
            StringAssert.Contains("case PuzzleProblem.ChooseProfile: PuzzlesScreen.ChooseProfile(App); break;", screen);
            StringAssert.Contains("case PuzzleProblem.NotAvailable: NotAvailable(); break;", screen);
            StringAssert.Contains("_ = App.RefreshSparks();", Source("Scripts/UI/Screens/PuzzleResultScreen" + ".cs"), "already completed: a fresh balance");
        }

        [TestCase("ALREADY_EARNED_TODAY", "puzzle.reason_earned_today")]
        [TestCase("NO_REWARD_SET", "puzzle.reason_no_reward")]
        [TestCase("SOMETHING_NEW", "puzzle.reason_no_reward")]
        [TestCase(null, "puzzle.reason_no_reward")]
        public void Reason_HasAFriendlyMessage_InBothLanguages(string reason, string key)
        {
            Assert.AreEqual(key, PuzzleRules.ReasonKey(reason));
            foreach (var lang in new[] { "en", "gu" }) Assert.IsNotEmpty(Strings(lang)[key], lang);
            StringAssert.Contains("come back tomorrow", Strings("en")["puzzle.reason_earned_today"]);
        }

        // ---- The service ----

        sealed class FakeApi : IPuzzleApi
        {
            public Func<PuzzleSession> OnStart = English;
            public Func<PuzzleResult> OnComplete = () => ApiClient.Deserialize<PuzzleResult>(EarnedJson);
            public PuzzleCompleteRequest Sent;
            public string SentSession;

            public Task<PuzzleHub> GetPuzzles() => Task.FromResult(ApiClient.Deserialize<PuzzleHub>(HubJson));
            public Task<PuzzleSession> StartPuzzle(long puzzleId) => Task.FromResult(OnStart());
            public Task<PuzzleResult> CompletePuzzle(string sessionId, PuzzleCompleteRequest request)
            {
                SentSession = sessionId;
                Sent = request;
                try { return Task.FromResult(OnComplete()); }
                catch (ApiException e) { return Task.FromException<PuzzleResult>(e); }
            }
            public Task<DifferenceTapResult> TapDifference(string sessionId, DifferenceTapRequest request) => Task.FromResult<DifferenceTapResult>(null);
            public Task<DifferenceHint> HintDifference(string sessionId) => Task.FromResult<DifferenceHint>(null);
        }

        [Test]
        public void Complete_PassesTheServersBalanceOn_ForTheProfileThatPlayed()
        {
            var api = new FakeApi();
            var service = new PuzzleService(api);
            SparksBalance seen = null;
            service.BalanceChanged += b => seen = b;
            var game = new WordSearchGame(English(), "Vadil", new System.Random(1));
            var result = service.Complete(42, game.Session.sessionId, game.ToRequest(30)).GetAwaiter().GetResult();
            Assert.AreEqual(15, result.sparksEarned);
            Assert.AreEqual(game.Session.sessionId, api.SentSession);
            Assert.AreEqual(42, seen.profileId, "the response has no profileId");
            Assert.AreEqual(240, seen.balance);

            var sparks = new SparksService(null, new SparksCache(new MemoryStore()));
            sparks.Accept(seen);
            Assert.AreEqual(240, sparks.Cached(42).balance, "Home's balance");
        }

        [Test]
        public void Complete_Failed_ChangesNoBalance()
        {
            var service = new PuzzleService(new FakeApi { OnComplete = () => throw new ApiException(409, "PUZZLE_ALREADY_COMPLETED", "x") });
            int raised = 0;
            service.BalanceChanged += _ => raised++;
            var e = Assert.Throws<ApiException>(() => service.Complete(42, "s", new PuzzleCompleteRequest()).GetAwaiter().GetResult());
            Assert.AreEqual(PuzzleProblem.AlreadyCompleted, PuzzleErrors.Of(e));
            Assert.AreEqual(0, raised);
        }

        [Test]
        public void Start_WithoutWords_IsAServerProblem()
        {
            var service = new PuzzleService(new FakeApi
            {
                OnStart = () => new PuzzleSession { sessionId = "s", content = new PuzzleContent { words = new List<PuzzleWord>() } },
            });
            var e = Assert.Throws<ApiException>(() => service.Start(3).GetAwaiter().GetResult());
            Assert.AreEqual(PuzzleProblem.Server, PuzzleErrors.Of(e));
            Assert.AreEqual(5, new PuzzleService(new FakeApi()).Start(3).GetAwaiter().GetResult().content.words.Count);
        }

        [Test]
        public void Bootstrap_PassesTheBalanceToHome()
        {
            var code = Source("Scripts/Core/AppBootstrap" + ".cs");
            StringAssert.Contains("Context.Puzzles = new PuzzleService(auth);", code);
            StringAssert.Contains("Context.Puzzles.BalanceChanged += b =>", code);
            var api = Source("Scripts/Networking/AuthService" + ".cs");
            StringAssert.Contains("api.Get<SatsangSpark.Core.PuzzleHub>(\"/puzzles\")", api);
            StringAssert.Contains("$\"/puzzles/{puzzleId}/start\"", api);
            StringAssert.Contains("\"/puzzle-sessions/\" + Uri.EscapeDataString(sessionId) + \"/complete\"", api);
        }

        // ---- Home and the screens ----

        [Test]
        public void Home_PuzzlesIsOpen_ForGuestsToo()
        {
            Assert.IsFalse(HomeIcons.Ring.Single(i => i.Name == HomeIcons.PuzzlesName).ComingSoon);
            Assert.IsFalse(ExploreHomeRules.NeedsAccount(HomeIcons.PuzzlesName), "guests see the hub; playing asks to sign up");
            StringAssert.Contains("case HomeIcons.PuzzlesName: App.Screens.Push(new PuzzlesScreen(guest: IsExplore)); break;",
                Source("Scripts/UI/Screens/HomeScreen" + ".cs"));
        }

        [TestCase("Puzzles", "loading error error-text retry-button signup signup-button featured featured-title featured-bonus featured-done empty sections")]
        [TestCase("WordSearch", "page pause-button puzzle-title timer loading message message-title message-text message-button message-back game panel panel-title progress board grid pause-icon hint-icon shuffle-icon hint-button shuffle-button word-hint words-scroll words pause-overlay resume-button exit-button")]
        [TestCase("PuzzleResult", "puzzle-title time sparks bonus reason again-button list-button")]
        public void Screens_HaveTheirElements(string screen, string names)
        {
            var root = Resources.Load<VisualTreeAsset>("Screens/" + screen).Instantiate();
            foreach (var name in names.Split(' ')) Assert.IsNotNull(root.Q(name), screen + ": " + name);
        }

        [Test]
        public void WordSearch_PageNeverScrolls_OnlyTheWordList()
        {
            var root = Resources.Load<VisualTreeAsset>("Screens/WordSearch").Instantiate();
            var scrolls = root.Query<ScrollView>().ToList();
            Assert.AreEqual(1, scrolls.Count, "a drag on the grid must never scroll the page");
            Assert.AreEqual("words-scroll", scrolls[0].name);
            Assert.IsNull(root.Q("grid").GetFirstAncestorOfType<ScrollView>());
        }

        [Test]
        public void WordSearch_Music_Pause_Celebration()
        {
            var code = Source("Scripts/UI/Screens/WordSearchScreen" + ".cs");
            StringAssert.Contains("App.Audio?.PlayGameMusic();", code);
            StringAssert.Contains("App.Audio?.StopGameMusic();", code);
            StringAssert.Contains("Application.focusChanged += OnFocusChanged;", code, "time away never counts");
            StringAssert.Contains("Motion.Celebrate(grid);", code);
            StringAssert.Contains("grid.RegisterCallback<PointerMoveEvent>(OnPointerMove);", code, "touch and mouse");
            StringAssert.Contains("new Label(play.Grid[r, c])", code, "the cell shows its item as it is");
            Assert.IsFalse(code.Contains("Input."), "Input System only (CLAUDE.md)");
        }

        [Test]
        public void FoundColours_ThemeVariables_MatchAnimationConfig()
        {
            var theme = Source("UI/Styles/Theme.uss");
            Assert.AreEqual(8, AnimationConfig.WordSearchColors.Length);
            for (int i = 0; i < AnimationConfig.WordSearchColors.Length; i++)
            {
                var variable = "--color-wordsearch-" + (i + 1);
                var m = Regex.Match(theme, Regex.Escape(variable) + @":\s*(#[0-9A-Fa-f]{6});");
                Assert.IsTrue(m.Success, variable);
                Assert.AreEqual(m.Groups[1].Value.ToUpperInvariant(), "#" + ColorUtility.ToHtmlStringRGB(AnimationConfig.WordSearchColors[i]), variable);
            }
            Assert.AreEqual(WordSearchScreen.ColourOf(0), WordSearchScreen.ColourOf(8), "cycled");
            Assert.AreNotEqual(WordSearchScreen.ColourOf(0), WordSearchScreen.ColourOf(1));
            var uss = Regex.Replace(Source("UI/Resources/Screens/Puzzles.uss"), @"/\*.*?\*/", "", RegexOptions.Singleline);
            Assert.IsFalse(Regex.IsMatch(uss, @"#[0-9A-Fa-f]{3,8}\b|rgba?\("), "colours only from Theme.uss variables");
        }

        /// <summary>Every puzzle text was written by us in Gujarati: for the client's review (MILESTONES.md).</summary>
        [Test]
        public void Texts_InEnglishAndGujarati()
        {
            var en = Strings("en").Keys.Where(k => k.StartsWith("puzzle.")).ToList();
            var gu = Strings("gu");
            Assert.Greater(en.Count, 40);
            foreach (var key in en) Assert.IsTrue(gu[key].Any(c => c >= '઀' && c <= '૿'), key);
        }

        // ---- Redesign (classic word search look, 10 Dec 2026) ----

        /// <summary>Page sizes (dp) after the safe area: short 360 × 640 phone, 18:9, 20:9, a landscape tablet.</summary>
        [TestCase(360f, 568f)]
        [TestCase(360f, 640f)]
        [TestCase(393f, 800f)]
        [TestCase(412f, 860f)]
        [TestCase(900f, 560f)]
        public void Layout_FitsThePage_NothingOverlaps(float width, float height)
        {
            var plan = WordSearchLayout.For(width, height);
            float inner = width - WordSearchLayout.SideMargin * 2f;
            Assert.LessOrEqual(plan.GridSide, inner, "the grid is never wider than the screen");
            Assert.GreaterOrEqual(plan.GridSide, WordSearchLayout.MinGrid);
            Assert.GreaterOrEqual(plan.PanelMax, WordSearchLayout.PanelMin, "two rows of words always show");
            Assert.LessOrEqual(WordSearchLayout.Fixed + plan.PanelMax + plan.GridSide, height + 0.01f, "everything fits: no overlap");
            Assert.LessOrEqual(plan.PanelWidth, Math.Min(inner, WordSearchLayout.ContentMax));
            int n = 10;
            float cell = WordSearchLayout.CellSize(plan.GridSide, n);
            Assert.LessOrEqual(cell * n + WordSearchLayout.BoardPad * 2f, plan.GridSide, "the board stays inside its side");
        }

        [TestCase(360f, 800f)]
        [TestCase(393f, 873f)]
        [TestCase(412f, 915f)]
        public void Layout_TallPhones_GridFillsTheWidth(float width, float height)
        {
            var plan = WordSearchLayout.For(width, height);
            Assert.AreEqual(Mathf.Floor(width - WordSearchLayout.SideMargin * 2f), plan.GridSide, 0.01f, "small side margin only");
            Assert.Greater(plan.PanelMax, WordSearchLayout.PanelMin, "the rest goes to the word panel");
        }

        [Test]
        public void Layout_ShortPhone_GridShrinks_PanelKeepsTwoRows()
        {
            var plan = WordSearchLayout.For(360f, 568f);
            Assert.Less(plan.GridSide, 344f, "the height decides on a 360 × 640 phone");
            Assert.AreEqual(WordSearchLayout.PanelMin, plan.PanelMax, 1f);
            Assert.GreaterOrEqual(WordSearchLayout.CellSize(plan.GridSide, 8), 28f, "8 × 8 cells stay big enough to drag");
        }

        [Test]
        public void WordList_Columns_NeverCutOrOverlap()
        {
            var shortWords = new[] { "Ram", "Sita", "Om", "Gita", "Diya" };
            Assert.AreEqual(3, WordSearchLayout.Columns(344f, shortWords));
            Assert.AreEqual(2, WordSearchLayout.Columns(344f, new[] { "Ram", "Sita" }), "never more columns than words");
            Assert.AreEqual(1, WordSearchLayout.Columns(344f, new[] { "Om" }));
            var mixed = new[] { "Lakshman", "Hanuman", "Ayodhya", "Navratri", "Ram" };
            int c = WordSearchLayout.Columns(344f, mixed);
            Assert.That(c, Is.InRange(2, 3), "2-3 columns on a phone");
            float inner = 344f - WordSearchLayout.PanelPadX * 2f;
            var plan = WordSearchLayout.PlanWords(344f, mixed);
            foreach (var w in mixed) Assert.IsTrue(plan.Fits(WordSearchLayout.TextWidth(w)), w + ": fits its column");
            Assert.LessOrEqual(plan.CellWidth * plan.Columns, inner, "the columns fit the panel");
            var gu = new[] { "હનુમાન", "લક્ષ્મણ", "અયોધ્યા", "દિવાળી", "રામ", "સીતા" };
            var g = WordSearchLayout.PlanWords(344f, gu);
            foreach (var w in gu) Assert.IsTrue(g.Fits(WordSearchLayout.TextWidth(w)), w);
            Assert.AreEqual(2, WordSearchLayout.Rows(5, 3));
            Assert.AreEqual(5, WordSearchLayout.Rows(5, 1));
        }

        [Test]
        public void WordList_WordWidth_OneLine_VowelSignsTakeNoWidth()
        {
            Assert.Greater(WordSearchLayout.WordWidth("Ram Navami"), WordSearchLayout.WordWidth("RamNavami"), "one line: the space takes room too");
            Assert.AreEqual(WordSearchLayout.WordWidth("સત"), WordSearchLayout.WordWidth("સીતા"), 0.01f, "vowel signs take no width");
            Assert.AreEqual(2f, WordSearchRules.TextUnits("રામ"), 0.01f);
            Assert.AreEqual(1.5f, WordSearchRules.TextUnits("ન્મ"), 0.01f, "a letter after the virama counts half");
        }

        [Test]
        public void Capsule_FollowsTheFinger_AlongTheLine()
        {
            var a = WordSearchCapsules.Centre(new GridCell(0, 0), 40f, 0f);
            var b = WordSearchCapsules.Centre(new GridCell(0, 4), 40f, 0f);
            Assert.AreEqual(new Vector2(20f, 20f), a);
            Assert.AreEqual(new Vector2(180f, 20f), b);
            Assert.AreEqual(new Vector2(100f, 20f), WordSearchCapsules.DragEnd(a, b, new Vector2(100f, 35f)), "projected on the line");
            Assert.AreEqual(b, WordSearchCapsules.DragEnd(a, b, new Vector2(400f, 20f)), "never past the last cell");
            Assert.AreEqual(a, WordSearchCapsules.DragEnd(a, b, new Vector2(-50f, 20f)), "never before the first");
            var d = WordSearchCapsules.Centre(new GridCell(3, 3), 40f, 0f);
            var mid = WordSearchCapsules.DragEnd(a, d, new Vector2(80f, 80f));
            Assert.AreEqual(mid.x, mid.y, 0.01f, "a diagonal stays diagonal");
            Assert.AreEqual(a, WordSearchCapsules.DragEnd(a, a, new Vector2(90f, 90f)), "one cell: a dot");
            var c = WordSearchCapsules.SeeThrough(AnimationConfig.WordSearchColors[0], AnimationConfig.WordSearchCapsuleAlpha);
            Assert.Less(c.a, 1f, "see-through: the letters stay readable");
        }

        [Test]
        public void Screen_CapsulesBehindLetters_NoCellBorders_RoundTools()
        {
            var code = Source("Scripts/UI/Screens/WordSearchScreen" + ".cs");
            StringAssert.Contains("capsules = new WordSearchCapsules();", code);
            Assert.Less(code.IndexOf("grid.Add(capsules);", StringComparison.Ordinal), code.IndexOf("grid.Add(cell);", StringComparison.Ordinal), "behind the cells");
            StringAssert.Contains("capsules.AddFound(", code);
            StringAssert.Contains("WordSearchLayout.For(", code);
            StringAssert.Contains("page.RegisterCallback<GeometryChangedEvent>(_ => ApplyLayout());", code, "the page's size only");
            var uss = Regex.Replace(Source("UI/Resources/Screens/Puzzles.uss"), @"/\*.*?\*/", "", RegexOptions.Singleline);
            StringAssert.Contains("border-width: 0;", Block(uss, ".ws-cell"), "no thick cell borders");
            var root = Resources.Load<VisualTreeAsset>("Screens/WordSearch").Instantiate();
            var panel = root.Q("panel");
            Assert.AreSame(panel, root.Q("words").GetFirstAncestorOfType<ScrollView>().parent, "the words scroll inside the panel");
            Assert.Less(Index(root, "panel"), Index(root, "progress"));
            Assert.Less(Index(root, "progress"), Index(root, "board"), "panel, found count, grid, tools");
            Assert.AreEqual(string.Empty, root.Q<Button>("hint-button").text, "icon buttons: the label is below the circle");
        }

        // ---- Word panel fix (Play mode, 10 Dec 2026): words were drawn one letter per line ----

        static readonly string[] FiveEnglish = { "Diwali", "Holi", "Navratri", "Janmashtami", "Uttarayan" };
        static readonly string[] FiveGujarati = { "દિવાળી", "હોળી", "નવરાત્રી", "જન્માષ્ટમી", "ઉત્તરાયણ" };

        /// <summary>
        /// Every word label is at least as wide as its text (at the plan's font, with its padding), on one line, in
        /// 2-3 real columns: never collapsed to a sliver where each letter wraps. 360 × 640 and 412 × 915, en + gu.
        /// </summary>
        [TestCase(360f, 640f, false)]
        [TestCase(360f, 640f, true)]
        [TestCase(412f, 915f, false)]
        [TestCase(412f, 915f, true)]
        public void WordLabels_AtLeastTheirTextWidth_NeverOneLetterPerLine(float width, float height, bool gujarati)
        {
            var words = gujarati ? FiveGujarati : FiveEnglish;
            var page = WordSearchLayout.For(width, height);
            var list = WordSearchLayout.PlanWords(page.PanelWidth, words);
            float inner = page.PanelWidth - WordSearchLayout.PanelPadX * 2f;
            Assert.That(list.Columns, Is.InRange(2, 3), "2-3 columns");
            Assert.GreaterOrEqual(list.Font, WordSearchLayout.MinWordFont, "readable");
            Assert.LessOrEqual(list.CellWidth * list.Columns, inner + 0.01f, "the columns fit the panel");
            foreach (var w in words)
            {
                float text = WordSearchLayout.TextWidth(w) * list.Font / WordSearchLayout.WordFont;
                float label = list.CellWidth - WordSearchLayout.WordPadX * 2f;
                Assert.GreaterOrEqual(label, text, w + ": the label is at least as wide as its text (one line)");
                Assert.IsTrue(list.Fits(WordSearchLayout.TextWidth(w)), w);
                float letter = WordSearchLayout.TextWidth("W", list.Font);
                Assert.Greater(label, letter * 3f, w + ": never a sliver one letter wide");
            }
        }

        [Test]
        public void WordList_ThreeColumns_ThenTwo_ThenSmallerFont_ThenOne()
        {
            Assert.AreEqual(3, WordSearchLayout.PlanWords(344f, new[] { "Diwali", "Holi", "Navratri" }).Columns);
            var two = WordSearchLayout.PlanWords(344f, FiveEnglish);
            Assert.AreEqual(2, two.Columns, "Janmashtami needs more than a third");
            Assert.AreEqual(WordSearchLayout.WordFont, two.Font, "2 columns before a smaller font");
            var longWord = new[] { "Ram", "Mahashivaratri", "Holi" };
            var smaller = WordSearchLayout.PlanWords(344f, longWord);
            Assert.AreEqual(2, smaller.Columns);
            Assert.Less(smaller.Font, WordSearchLayout.WordFont, "then a smaller font");
            Assert.GreaterOrEqual(smaller.Font, WordSearchLayout.MinWordFont);
            foreach (var w in longWord) Assert.IsTrue(smaller.Fits(WordSearchLayout.TextWidth(w)), w);
            var one = WordSearchLayout.PlanWords(344f, new[] { "Om", "Shri Swaminarayan Bhagwan Ni Jay" });
            Assert.AreEqual(1, one.Columns, "then one column");
            Assert.IsTrue(one.Fits(WordSearchLayout.TextWidth("Shri Swaminarayan Bhagwan Ni Jay")), "still one line");
            Assert.Greater(WordSearchLayout.PlanWords(344f, new string[0]).CellWidth, 0f, "never a width of 0");
        }

        [Test]
        public void WordLabels_OneLine_RealWidths_HintBelowTheList()
        {
            var uss = Regex.Replace(Source("UI/Resources/Screens/Puzzles.uss"), @"/\*.*?\*/", "", RegexOptions.Singleline);
            var word = Block(uss, ".unity-button.ws-word,\n.unity-button.ws-word:hover,\n.unity-button.ws-word:focus,\n.unity-button.ws-word:hover:focus");
            StringAssert.Contains("white-space: nowrap;", word, "no wrapping inside a word");
            StringAssert.DoesNotContain("max-width", word);
            StringAssert.Contains("flex-shrink: 0;", Block(uss, ".ws-word-cell"), "a column is never squeezed");
            var code = Source("Scripts/UI/Screens/WordSearchScreen" + ".cs");
            Assert.IsFalse(code.Contains("Length.Percent"), "column widths in dp, never %");
            StringAssert.Contains("wordCells[i].style.width = list.CellWidth;", code);
            var afterLayout = Regex.Match(code, @"words\.RegisterCallback<GeometryChangedEvent>\(_ =>\s*\{(?<body>[^}]*)\}\);");
            Assert.IsTrue(afterLayout.Success, "the word list has a GeometryChangedEvent callback");
            StringAssert.Contains("ApplyColumns();", afterLayout.Groups["body"].Value, "the columns are measured again after layout");
            StringAssert.Contains("PlaceStrikes();", afterLayout.Groups["body"].Value, "and the strike lines placed again");
            StringAssert.Contains("button.AddToClassList(TextFit.OptOutClass);", code, "its size comes from the plan");
            var root = Resources.Load<VisualTreeAsset>("Screens/WordSearch").Instantiate();
            var hint = root.Q("word-hint");
            Assert.IsNull(hint.GetFirstAncestorOfType<ScrollView>(), "the hint is not inside the list");
            Assert.AreSame(root.Q("panel"), hint.parent);
            Assert.Greater(Index(root, "word-hint"), Index(root, "words-scroll"), "its own row below the word list");
            StringAssert.Contains("min-height: 20px;", Block(uss, ".ws__word-hint"));
            Assert.AreEqual(WordSearchLayout.HintRow, 20f + 4f);
        }

        // ---- Strike line (fix 10 Dec 2026: in Gujarati it looked like an underline) ----

        /// <summary>
        /// The strike's centre is between 40 % and 60 % of the base-letter band (Latin x-height, Gujarati base letters,
        /// vowel-sign room ignored) for en and gu, for several text-box heights and both word font sizes.
        /// </summary>
        [TestCase("Aarti", 16f, 1.362f)]
        [TestCase("Diwali", 12f, 1.362f)]
        [TestCase("દિવાળી", 16f, 1.30f)]
        [TestCase("જન્માષ્ટમી", 16f, 1.48f)]
        [TestCase("હોળી", 12f, 1.36f)]
        public void Strike_CrossesTheMiddleOfTheBaseLetters(string word, float font, float boxEm)
        {
            var script = StrikeLine.ScriptOf(word);
            float boxTop = 3f, box = boxEm * font;
            var band = StrikeLine.Band(script, boxTop, box, font);
            float centre = StrikeLine.Top(script, boxTop, box, font) + StrikeLine.Thickness / 2f;
            float share = (centre - band.Top) / (band.Bottom - band.Top);
            Assert.That(share, Is.InRange(0.4f, 0.6f), word + ": through the middle of the base letters");
            Assert.Less(centre, band.Bottom - 0.3f * (band.Bottom - band.Top), word + ": not at the bottom (no underline)");
            Assert.Greater(band.Top, boxTop - 0.01f, word + ": the band is inside the text box");
            Assert.LessOrEqual(band.Bottom, boxTop + box + 0.01f, word);
        }

        [Test]
        public void Strike_PerScript_GujaratiHigherThanTheOldMiddle_EnglishUnchangedLook()
        {
            Assert.AreEqual(StrikeLine.Script.Gujarati, StrikeLine.ScriptOf("દિવાળી"));
            Assert.AreEqual(StrikeLine.Script.Gujarati, StrikeLine.ScriptOf("જન્માષ્ટમી"));
            Assert.AreEqual(StrikeLine.Script.Latin, StrikeLine.ScriptOf("Aarti"));
            float font = 16f, box = 1.362f * font;
            float gu = StrikeLine.Top(StrikeLine.Script.Gujarati, 0f, box, font) + StrikeLine.Thickness / 2f;
            Assert.Less(gu, box / 2f - 0.2f * StrikeLine.GujaratiBandEm * font, "above the old line at the box's middle (which sat on the baseline)");
            float en = StrikeLine.Top(StrikeLine.Script.Latin, 0f, box, font) + StrikeLine.Thickness / 2f;
            Assert.That(en / box, Is.InRange(0.45f, 0.65f), "English stays near the middle, as it looked right");
            Assert.AreNotEqual(StrikeLine.BaselineShare(StrikeLine.Script.Latin), StrikeLine.BaselineShare(StrikeLine.Script.Gujarati),
                "one offset per script, not one for all");
            Assert.AreEqual(StrikeLine.FallbackBoxEm, 1.069f + 0.293f, 1e-4, "the Noto Sans line box");
        }

        [Test]
        public void Strike_SameLineBothLanguages_PlacedFromTheLaidOutLabel()
        {
            var uss = Regex.Replace(Source("UI/Resources/Screens/Puzzles.uss"), @"/\*.*?\*/", "", RegexOptions.Singleline);
            var strike = Block(uss, ".ws-word__strike");
            StringAssert.Contains("height: " + StrikeLine.Thickness + "px;", strike, "one thickness");
            StringAssert.DoesNotContain("50%", strike, "no fixed offset for every script");
            StringAssert.Contains("background-color: var(--color-text-secondary);", strike, "one colour");
            var code = Source("Scripts/UI/Screens/WordSearchScreen" + ".cs");
            StringAssert.Contains("button.RegisterCallback<GeometryChangedEvent>(_ => PlaceStrike(button));", code, "after layout");
            StringAssert.Contains("StrikeLine.Top(script, StrikeLine.BoxTop(content.y, content.height, box), box, font)", code, "from the real text box");
            StringAssert.Contains("strike.style.left = strike.style.right = inset;", code, "the text width only");
        }

        static int Index(VisualElement root, string name)
        {
            var e = root.Q(name);
            return e.parent.IndexOf(e);
        }

        static string Block(string uss, string selector)
        {
            uss = uss.Replace("\r\n", "\n");   // the checkout may use CRLF
            var m = Regex.Match(uss, "(^|\\n)" + Regex.Escape(selector) + "\\s*\\{([^}]*)\\}");
            Assert.IsTrue(m.Success, selector);
            return m.Groups[2].Value;
        }

        /// <summary>WordSearchLayout computes the page from these sizes: they must be the stylesheet's.</summary>
        [TestCase(".ws__top", "height", WordSearchLayout.TopBar)]
        [TestCase(".ws__progress", "height", WordSearchLayout.Progress)]
        [TestCase(".ws__progress", "margin-top", WordSearchLayout.Gap)]
        [TestCase(".ws__panel", "margin-top", WordSearchLayout.Gap)]
        [TestCase(".ws__board", "margin-top", WordSearchLayout.Gap)]
        [TestCase(".ws__board", "padding", WordSearchLayout.BoardPad)]
        [TestCase(".ws__tools", "height", WordSearchLayout.Tools)]
        [TestCase(".ws__tools", "margin-top", WordSearchLayout.Gap)]
        [TestCase(".ws-tool__circle", "width", WordSearchLayout.ToolCircle)]
        [TestCase(".ws__panel-title", "height", WordSearchLayout.PanelHeader)]
        public void Layout_ComputedSizes_MatchTheStylesheet(string selector, string property, float dp)
        {
            var uss = Regex.Replace(Source("UI/Resources/Screens/Puzzles.uss"), @"/\*.*?\*/", "", RegexOptions.Singleline);
            var m = Regex.Match(Block(uss, selector), "(^|\\s)" + Regex.Escape(property) + ":\\s*([0-9.]+)px");
            Assert.IsTrue(m.Success, selector + " " + property);
            Assert.AreEqual(dp, float.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture), selector + " " + property);
            StringAssert.Contains("--font-wordsearch-word: " + WordSearchLayout.WordFont + "px;", Source("UI/Styles/Theme.uss"));
            Assert.AreEqual(WordSearchLayout.Tools, WordSearchLayout.ToolCircle + 4f + 20f, "circle + gap + label");
        }
    }
}
