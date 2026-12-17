using System;
using System.Collections.Generic;
using System.Globalization;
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
    /// Jigsaw (Milestone 3, contract 6.6; backend 7573339, 77b6aa7, migration 040): the start's content, the cut (grid,
    /// sizes, places, tabs that fit, triangles), the page layout and tray, dragging, snapping, turning, move and hint
    /// counting, the complete body, the error codes, the hub rows without a title and the English / Gujarati texts.
    /// </summary>
    public class Jigsaw17DecTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative)).Replace("\r\n", "\n");
        static string ScreenCode => Source("Scripts/UI/Screens/JigsawScreen" + ".cs");
        static string Uss => Regex.Replace(Source("UI/Resources/Screens/Puzzles" + ".uss"), @"/\*.*?\*/", "", RegexOptions.Singleline);
        static Dictionary<string, string> Strings(string lang) => Loc.Parse(Source("Localization/" + lang + ".json"));

        static void LoadStrings()
        {
            foreach (var lang in new[] { Loc.English, Loc.Gujarati }) Loc.Load(lang, Source("Localization/" + lang + ".json"));
            Loc.SetLanguage(Loc.English);
        }

        [TearDown]
        public void TearDown() => Loc.Reset();

        static string StartJson(int rows = 3, int cols = 4, bool rotation = false, int width = 1200, int height = 1200) =>
            @"{ ""sessionId"": ""9b2f6c1e-3d4a-4f8e-9a51-0c7d2e6b1a55"", ""expiresAt"": ""2026-12-17T16:00:00.000Z"",
              ""puzzle"": { ""id"": 12, ""type"": ""jigsaw"", ""difficulty"": ""hard"", ""title"": { ""en"": null, ""gu"": null }, ""featured"": true },
              ""content"": { ""image"": { ""url"": ""https://media.test/media/puzzles/c3"", ""version"": ""c3"", ""width"": <w>, ""height"": <h> },
                ""width"": <w>, ""height"": <h>, ""rows"": <r>, ""cols"": <c>, ""pieces"": <p>, ""rotation"": <t> } }"
                .Replace("<w>", width.ToString()).Replace("<h>", height.ToString()).Replace("<r>", rows.ToString())
                .Replace("<c>", cols.ToString()).Replace("<p>", (rows * cols).ToString()).Replace("<t>", rotation ? "true" : "false");

        static PuzzleSession Session(int rows = 3, int cols = 4, bool rotation = false, int width = 1200, int height = 1200) =>
            ApiClient.Deserialize<PuzzleSession>(StartJson(rows, cols, rotation, width, height));

        static JigsawGame Game(int rows = 3, int cols = 4, bool rotation = false) =>
            new JigsawGame(Session(rows, cols, rotation), new System.Random(7));

        // ---- The start ----

        [Test]
        public void Start_Parses_PictureGridRotationDifficultyExpiry()
        {
            var s = Session(3, 4, true, 1200, 900);
            Assert.AreEqual("9b2f6c1e-3d4a-4f8e-9a51-0c7d2e6b1a55", s.sessionId);
            Assert.AreEqual(PuzzleTypes.Jigsaw, s.puzzle.type);
            Assert.AreEqual(PuzzleDifficulty.Hard, s.puzzle.difficulty);
            Assert.IsTrue(s.puzzle.featured);
            Assert.IsNotEmpty(s.expiresAt);
            Assert.AreEqual("https://media.test/media/puzzles/c3", s.content.image.url);
            Assert.AreEqual(1200, s.content.width);
            Assert.AreEqual(900, s.content.height);
            Assert.AreEqual(3, s.content.rows);
            Assert.AreEqual(4, s.content.cols);
            Assert.AreEqual(12, s.content.pieces);
            Assert.IsTrue(s.content.rotation);
            Assert.IsFalse(Session().content.rotation);
            Assert.AreEqual(1200f / 900f, JigsawRules.Aspect(s.content), 1e-5f);
            Assert.IsTrue(JigsawRules.Usable(s.content));
        }

        sealed class FakeApi : IPuzzleApi
        {
            public Func<PuzzleSession> OnStart = () => Session();
            public string Hub = @"{ ""featured"": null, ""types"": [] }";
            public PuzzleCompleteRequest Sent;

            public Task<PuzzleHub> GetPuzzles() => Task.FromResult(ApiClient.Deserialize<PuzzleHub>(Hub));
            public Task<PuzzleSession> StartPuzzle(long puzzleId) => Task.FromResult(OnStart());
            public Task<PuzzleResult> CompletePuzzle(string sessionId, PuzzleCompleteRequest request)
            {
                Sent = request;
                return Task.FromResult(new PuzzleResult { sessionId = sessionId, sparksEarned = 25, featuredBonus = 10 });
            }
            public Task<DifferenceTapResult> TapDifference(string sessionId, DifferenceTapRequest request) => Task.FromResult<DifferenceTapResult>(null);
            public Task<DifferenceHint> HintDifference(string sessionId) => Task.FromResult<DifferenceHint>(null);
        }

        [Test]
        public void Service_Start_NeedsAPictureAndAGrid()
        {
            Assert.AreEqual(12, new PuzzleService(new FakeApi()).Start(12).GetAwaiter().GetResult().content.pieces);
            foreach (var broken in new Action<PuzzleContent>[]
                     {
                         c => c.image = null,
                         c => c.image.url = " ",
                         c => c.rows = 0,
                         c => { c.rows = 1; c.cols = 1; },
                         c => { c.width = c.height = 0; c.image.width = 0; },
                     })
            {
                var service = new PuzzleService(new FakeApi { OnStart = () => { var s = Session(); broken(s.content); return s; } });
                var e = Assert.Throws<ApiException>(() => service.Start(12).GetAwaiter().GetResult());
                Assert.AreEqual(PuzzleProblem.Server, PuzzleErrors.Of(e), "never an empty game");
            }
        }

        // ---- The cut ----

        static float Area(JigsawPoint[] p)
        {
            double a = 0;
            for (int i = 0; i < p.Length; i++)
            {
                var n = p[(i + 1) % p.Length];
                a += (double)p[i].X * n.Y - (double)n.X * p[i].Y;
            }
            return (float)(a / 2);
        }

        [TestCase(2, 2, 1f)]
        [TestCase(2, 3, 1f)]
        [TestCase(3, 4, 4f / 3f)]
        [TestCase(7, 7, 0.75f)]
        [TestCase(10, 10, 1f)]
        public void Cut_GridSizesAndPlaces(int rows, int cols, float aspect)
        {
            var cut = new JigsawCut(rows, cols, aspect, new System.Random(1));
            Assert.AreEqual(rows * cols, cut.Pieces.Count);
            Assert.AreEqual(aspect / cols, cut.CellW, 1e-6f);
            Assert.AreEqual(1f / rows, cut.CellH, 1e-6f);
            for (int i = 0; i < cut.Pieces.Count; i++)
            {
                var p = cut.Pieces[i];
                Assert.AreEqual(i, p.Index);
                Assert.AreEqual(i / cols, p.Row);
                Assert.AreEqual(i % cols, p.Col);
                Assert.AreEqual((p.Col + 0.5f) * aspect / cols, p.CentreX, 1e-5f);
                Assert.AreEqual((p.Row + 0.5f) / rows, p.CentreY, 1e-5f);
            }
        }

        [TestCase(2, 3, 1f)]
        [TestCase(4, 5, 1.8f)]
        [TestCase(10, 10, 0.6f)]
        public void Cut_PiecesCoverThePicture_NeverOutsideIt(int rows, int cols, float aspect)
        {
            var cut = new JigsawCut(rows, cols, aspect, new System.Random(3));
            float total = 0f, tab = JigsawCut.TabDepth * Mathf.Min(cut.CellW, cut.CellH);
            foreach (var p in cut.Pieces)
            {
                float area = Area(p.Outline);
                Assert.Greater(area, 0f, "clockwise on screen");
                total += area;
                foreach (var o in p.Outline)
                {
                    Assert.That(p.CentreX + o.X, Is.InRange(-1e-5f, aspect + 1e-5f), "the picture's border is straight");
                    Assert.That(p.CentreY + o.Y, Is.InRange(-1e-5f, 1f + 1e-5f));
                    Assert.LessOrEqual(Mathf.Abs(o.X), cut.CellW / 2f + tab + 1e-5f, "a tab is never longer than TabDepth");
                    Assert.LessOrEqual(Mathf.Abs(o.Y), cut.CellH / 2f + tab + 1e-5f);
                }
            }
            Assert.AreEqual(aspect, total, 1e-3f, "together exactly the picture");
        }

        [Test]
        public void Cut_NeighboursShareTheSameEdge_TabIntoHole()
        {
            var cut = new JigsawCut(3, 4, 4f / 3f, new System.Random(5));
            foreach (var a in cut.Pieces)
            foreach (var b in cut.Pieces.Where(b => b.Row == a.Row && b.Col == a.Col + 1 || b.Col == a.Col && b.Row == a.Row + 1))
            {
                int shared = a.Outline.Count(p => b.Outline.Any(q =>
                    Mathf.Abs(a.CentreX + p.X - b.CentreX - q.X) < 1e-4f && Mathf.Abs(a.CentreY + p.Y - b.CentreY - q.Y) < 1e-4f));
                Assert.Greater(shared, 20, "every point of the round tab and the two corners");
            }
            var corner = cut.Pieces[0].Outline;
            Assert.AreEqual(-cut.CellW / 2f, corner[0].X, 1e-6f, "starts at its top left corner");
            Assert.AreEqual(corner[1].Y, corner[0].Y, 1e-6f, "the top border is straight");
            Assert.AreEqual(cut.CellW / 2f, corner[1].X, 1e-6f);
        }

        [Test]
        public void Cut_Triangles_FillEveryPiece_Clockwise()
        {
            foreach (var p in new JigsawCut(10, 10, 1f, new System.Random(11)).Pieces)
            {
                Assert.AreEqual(0, p.Triangles.Length % 3);
                double sum = 0;
                for (int i = 0; i < p.Triangles.Length; i += 3)
                {
                    float t = Area(new[] { p.Outline[p.Triangles[i]], p.Outline[p.Triangles[i + 1]], p.Outline[p.Triangles[i + 2]] });
                    Assert.GreaterOrEqual(t, 0f, "UI Toolkit draws clockwise triangles only");
                    sum += t;
                }
                Assert.AreEqual(Area(p.Outline), (float)sum, 1e-6f, "no gaps and no overlaps");
                var last = p.Outline[p.Outline.Length - 1];
                Assert.IsFalse(last.X == p.Outline[0].X && last.Y == p.Outline[0].Y, "the first point is not repeated (no zero-length closing edge)");
            }
        }

        [Test]
        public void Pieces_OnePictureForAll_CutOnce()
        {
            var art = Source("Scripts/UI/Art/JigsawArt" + ".cs");
            StringAssert.Contains("mgc.Allocate(outline.Length, Piece.Triangles.Length, picture)", art, "drawn from the one picture");
            StringAssert.DoesNotContain("new Texture2D", art, "no picture per piece");
            StringAssert.DoesNotContain("GetPixels", art);
            StringAssert.Contains("UsageHints.DynamicTransform", art, "dragging only moves a transform");
            Assert.AreEqual(1, Regex.Matches(ScreenCode, @"new JigsawGame\(").Count, "cut once per start, not per layout");
        }

        // ---- Snap, turns ----

        [Test]
        public void Snap_Distance()
        {
            Assert.AreEqual(30f, JigsawRules.SnapDistance(100f, 140f), 1e-4f, "30 % of the shorter side");
            Assert.AreEqual(JigsawRules.MinSnap, JigsawRules.SnapDistance(34f, 34f), "small pieces: a floor, easy for small hands");
            Assert.IsTrue(JigsawRules.Snaps(20f, -20f, 0, 100f, 100f));
            Assert.IsTrue(JigsawRules.Snaps(30f, 0f, 0, 100f, 100f));
            Assert.IsFalse(JigsawRules.Snaps(31f, 0f, 0, 100f, 100f));
            Assert.IsFalse(JigsawRules.Snaps(25f, 25f, 0, 100f, 100f), "the distance, not each side");
            Assert.IsTrue(JigsawRules.Snaps(0f, 0f, 4, 100f, 100f), "a whole turn is upright");
            for (int turns = 1; turns < 4; turns++) Assert.IsFalse(JigsawRules.Snaps(0f, 0f, turns, 100f, 100f), "turned " + turns);
        }

        const float W = 400f, H = 300f;   // a board of 4 × 3 cells of 100 dp

        [Test]
        public void Drop_NearItsPlace_LocksForGood()
        {
            var game = Game();
            var target = game.TargetOf(6, W, H);
            Assert.AreEqual(250f, target.X, 1e-3f, "row 1, column 2");
            Assert.AreEqual(150f, target.Y, 1e-3f);
            Assert.AreEqual(JigsawDrop.Locked, game.Drop(6, 262f, 141f, W, H, 0));
            Assert.AreEqual(JigsawPlace.Locked, game.PlaceOf(6));
            Assert.AreEqual(1, game.PlacedCount);
            Assert.IsFalse(game.Tray.Contains(6));
            Assert.AreEqual(250f, game.CentreOf(6, W, H).X, 1e-3f, "exactly in its place");
            Assert.AreEqual(JigsawDrop.None, game.Drop(6, 50f, 50f, W, H, 0), "a locked piece never moves");
            Assert.AreEqual(1, game.Moves);
        }

        [Test]
        public void Drop_Elsewhere_StaysLoose_WholeOnTheBoard_OrGoesBackToTheTray()
        {
            var game = Game();
            Assert.AreEqual(JigsawDrop.Loose, game.Drop(6, 10f, 290f, W, H, 0));
            CollectionAssert.AreEqual(new[] { 6 }, game.Loose);
            Assert.AreEqual(50f, game.CentreOf(6, W, H).X, 1e-3f, "never half outside");
            Assert.AreEqual(250f, game.CentreOf(6, W, H).Y, 1e-3f);
            Assert.AreEqual(25f, game.CentreOf(6, W / 2f, H / 2f).X, 1e-3f, "keeps its place when the board's size changes");

            Assert.AreEqual(JigsawDrop.Tray, game.Drop(6, 200f, 340f, W, H, 2));
            Assert.AreEqual(2, game.Tray.ToList().IndexOf(6), "back where it was let go");
            Assert.IsEmpty(game.Loose);
            Assert.AreEqual(JigsawDrop.Tray, game.Drop(6, 200f, 340f, W, H, 99));
            Assert.AreEqual(6, game.Tray.Last());
            Assert.AreEqual(12, game.Tray.Distinct().Count(), "no piece is lost");
            Assert.AreEqual(3, game.Moves, "every drop is a move, also back into the tray");
        }

        [Test]
        public void Rotation_On_RandomQuarters_ATapTurns_NeverAMove()
        {
            var game = Game(10, 10, rotation: true);
            var turns = Enumerable.Range(0, 100).Select(game.TurnsOf).ToList();
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3 }, turns.Distinct(), "0, 90, 180 and 270 degrees");

            int piece = turns.IndexOf(3);
            var target = game.TargetOf(piece, 1000f, 1000f);
            Assert.AreEqual(JigsawDrop.Loose, game.Drop(piece, target.X, target.Y, 1000f, 1000f, 0), "the right place, but turned");
            Assert.AreEqual(JigsawDrop.Locked, game.Turn(piece, 1000f, 1000f), "upright in its place now");
            Assert.AreEqual(1, game.Moves, "a turn is no move");
            Assert.AreEqual(JigsawDrop.None, game.Turn(piece, 1000f, 1000f), "locked");

            int other = turns.IndexOf(1);
            Assert.AreEqual(JigsawDrop.Tray, game.Turn(other, 1000f, 1000f), "pieces turn in the tray too");
            Assert.AreEqual(2, game.TurnsOf(other));
            for (int i = 0; i < 3; i++) game.Turn(other, 1000f, 1000f);
            Assert.AreEqual(1, game.TurnsOf(other), "four taps are a whole turn");
        }

        [Test]
        public void Rotation_Off_EveryPieceUpright_ATapDoesNothing()
        {
            var game = Game();
            Assert.IsTrue(Enumerable.Range(0, 12).All(i => game.TurnsOf(i) == 0));
            Assert.AreEqual(JigsawDrop.None, game.Turn(3, W, H));
            Assert.AreEqual(0, game.TurnsOf(3));
        }

        // ---- Moves, hints, complete ----

        [TestCase(2, 2)]
        [TestCase(10, 10)]
        public void AllPlaced_AlwaysEnoughMoves(int rows, int cols)
        {
            var game = Game(rows, cols);
            int drops = 0;
            while (game.Tray.Count > 0)
            {
                int piece = game.Tray[0];
                var t = game.TargetOf(piece, W, H);
                Assert.IsFalse(game.AllPlaced);
                Assert.AreEqual(JigsawDrop.Locked, game.Drop(piece, t.X, t.Y, W, H, 0));
                drops++;
            }
            Assert.IsTrue(game.AllPlaced);
            Assert.AreEqual(drops, game.Moves);
            Assert.AreEqual(rows * cols - 1, JigsawRules.MinMoves(game.Count));
            Assert.IsTrue(game.EnoughMoves, "the perfect game too");
        }

        [Test]
        public void Tray_StartsWithEveryPiece_Mixed()
        {
            var game = Game(10, 10);
            CollectionAssert.AreEquivalent(Enumerable.Range(0, 100), game.Tray);
            CollectionAssert.AreNotEqual(Enumerable.Range(0, 100), game.Tray);
        }

        [Test]
        public void Hint_TheLoosePieceFirst_ElseTheOneInView_Counted()
        {
            var game = Game();
            Assert.AreEqual(game.Tray[4], game.Hint(4), "the first piece the player sees");
            Assert.AreEqual(game.Tray[11], game.Hint(500));
            Assert.AreEqual(2, game.HintsUsed);
            game.Drop(0, 350f, 250f, W, H, 0);
            Assert.AreEqual(0, game.Hint(4), "the piece lying loose on the board");
            Assert.AreEqual(3, game.HintsUsed);
            Assert.AreEqual(1, game.Moves, "a hint is no move");
            StringAssert.Contains("if (!CanPlay || hinted >= 0 || finger != Finger.None) return;", ScreenCode, "nothing while a hint shows: not counted");
        }

        [Test]
        public void Complete_Body_DurationHintsMoves()
        {
            var game = Game();
            game.Hint(0);
            foreach (int piece in game.Tray.ToList())
            {
                var t = game.TargetOf(piece, W, H);
                game.Drop(piece, t.X, t.Y, W, H, 0);
            }
            var json = JObject.Parse(ApiClient.Serialize(game.ToRequest(120)));
            CollectionAssert.AreEquivalent(new[] { "durationSeconds", "hintsUsed", "moves" }, json.Properties().Select(p => p.Name), "no foundWords");
            Assert.AreEqual(120, (int)json["durationSeconds"]);
            Assert.AreEqual(1, (int)json["hintsUsed"]);
            Assert.AreEqual(12, (int)json["moves"]);
            Assert.AreEqual(0, game.ToRequest(-3).durationSeconds);

            var other = JObject.Parse(ApiClient.Serialize(new PuzzleCompleteRequest { durationSeconds = 30 }));
            Assert.IsFalse(other.ContainsKey("moves"), "the other games send no moves");

            var api = new FakeApi();
            var result = new PuzzleService(api).Complete(42, "s", game.ToRequest(120)).GetAwaiter().GetResult();
            Assert.AreEqual(25, result.sparksEarned, "Sparks only from the response");
            Assert.AreEqual(12, api.Sent.moves);
        }

        [Test]
        public void MinimumTime_TwoSecondsPerPiece_OrTheServers()
        {
            Assert.AreEqual(98, JigsawRules.MinSeconds(49));
            Assert.AreEqual(147, JigsawRules.MinSeconds(49, 147), "details.minSeconds");
            Assert.AreEqual(24, Game().MinSeconds(5));
            StringAssert.Contains("if (clock.Seconds < play.MinSeconds(serverMinSeconds))", ScreenCode);
        }

        // ---- Errors ----

        [TestCase(400, "PUZZLE_TOO_FAST", PuzzleProblem.TooFast)]
        [TestCase(400, "TOO_FEW_MOVES", PuzzleProblem.TooFewMoves)]
        [TestCase(409, "PUZZLE_SESSION_EXPIRED", PuzzleProblem.TimesUp)]
        [TestCase(404, "PUZZLE_SESSION_NOT_FOUND", PuzzleProblem.TimesUp)]
        [TestCase(409, "PUZZLE_ALREADY_COMPLETED", PuzzleProblem.AlreadyCompleted)]
        [TestCase(404, "PUZZLE_NOT_FOUND", PuzzleProblem.NotAvailable)]
        [TestCase(403, "PROFILE_NOT_ACTIVE", PuzzleProblem.ChooseProfile)]
        [TestCase(400, "VALIDATION_ERROR", PuzzleProblem.Other)]
        [TestCase(429, "RATE_LIMITED", PuzzleProblem.RateLimited)]
        [TestCase(0, "NETWORK", PuzzleProblem.Offline)]
        public void Errors_Map(int status, string code, PuzzleProblem expected)
        {
            var problem = PuzzleErrors.Of(new ApiException(status, code, "x"));
            Assert.AreEqual(expected, problem);
            foreach (var lang in new[] { "en", "gu" }) Assert.IsNotEmpty(Strings(lang)[PuzzleErrors.KeyFor(problem)], lang);
        }

        [Test]
        public void Errors_Details_MinSeconds_MinMoves()
        {
            var fast = ApiClient.ParseError(400, @"{ ""error"": { ""code"": ""PUZZLE_TOO_FAST"", ""message"": ""x"", ""details"": { ""minSeconds"": 24 } } }");
            Assert.AreEqual(24, fast.MinSeconds);
            Assert.IsNull(fast.MinMoves);
            var few = ApiClient.ParseError(400, @"{ ""error"": { ""code"": ""TOO_FEW_MOVES"", ""message"": ""x"", ""details"": { ""minMoves"": 11 } } }");
            Assert.AreEqual(11, few.MinMoves);
            Assert.AreEqual(PuzzleProblem.TooFewMoves, PuzzleErrors.Of(few));
            Assert.IsFalse(PuzzleErrors.CanRetry(PuzzleProblem.TooFewMoves), "the same moves again would be refused");
        }

        // ---- Layout: board and tray on one page, never a page scroll ----

        [TestCase(360f, 568f, 3, 4, 1f)]
        [TestCase(360f, 640f, 10, 10, 1f)]
        [TestCase(360f, 616f, 2, 3, 1f)]
        [TestCase(393f, 800f, 7, 7, 4f / 3f)]
        [TestCase(412f, 860f, 10, 10, 0.75f)]
        [TestCase(600f, 900f, 5, 6, 1f)]
        [TestCase(900f, 560f, 5, 6, 1f)]
        [TestCase(1200f, 700f, 10, 10, 4f / 3f)]
        public void Layout_FitsThePage(float width, float height, int rows, int cols, float aspect)
        {
            var plan = JigsawLayout.For(width, height, aspect, rows, cols);
            float inner = width - JigsawLayout.PagePad * 2f;
            Assert.AreEqual(plan.Board.W / aspect, plan.Board.H, 0.01f, "the picture's shape");
            Assert.AreEqual(plan.Board.W / cols, plan.CellW, 1e-3f);
            Assert.AreEqual(plan.Board.H / rows, plan.CellH, 1e-3f);
            Assert.LessOrEqual(plan.FieldH + JigsawLayout.Fixed, height + 0.5f, "everything on one page");
            foreach (var r in new[] { plan.Board, plan.Tray })
            {
                Assert.GreaterOrEqual(r.X, 0f);
                Assert.GreaterOrEqual(r.Y, 0f);
                Assert.LessOrEqual(r.X + r.W, inner + 0.01f);
                Assert.LessOrEqual(r.Y + r.H, plan.FieldH + 0.01f);
            }
            if (plan.TrayAtSide) Assert.GreaterOrEqual(plan.Tray.X, plan.Board.X + plan.Board.W + JigsawLayout.Gap - 0.01f);
            else Assert.GreaterOrEqual(plan.Tray.Y, plan.Board.Y + plan.Board.H + JigsawLayout.Gap - 0.01f, "the tray below the board");
            Assert.That(plan.TrayScale, Is.InRange(0.2f, 1f));
            Assert.GreaterOrEqual(plan.SlotAlong, JigsawLayout.SlotMin, "an easy tap target");
            Assert.GreaterOrEqual(plan.SlotAcross, JigsawLayout.SlotMin);
        }

        [Test]
        public void Layout_PhoneBelow_LandscapeTabletBeside()
        {
            var phone = JigsawLayout.For(412f, 860f, 1f, 3, 4);
            Assert.IsFalse(phone.TrayAtSide);
            Assert.AreEqual(412f - JigsawLayout.PagePad * 2f, phone.Board.W, 0.01f, "a tall phone: as wide as the screen");
            Assert.IsTrue(JigsawLayout.For(1200f, 700f, 1f, 5, 6).TrayAtSide);
        }

        [TestCase(360f, 640f, 10, 10)]
        [TestCase(412f, 860f, 3, 4)]
        [TestCase(1200f, 700f, 7, 7)]
        public void Tray_EverySlot_IsFoundUnderItsCentre_AndReachable(float width, float height, int rows, int cols)
        {
            var plan = JigsawLayout.For(width, height, 1f, rows, cols);
            int count = rows * cols;
            float most = plan.MaxScroll(count);
            for (int slot = 0; slot < count; slot++)
            {
                var c = plan.SlotCentre(slot, count);
                Assert.AreEqual(slot, plan.SlotAt(c.X, c.Y, count));
                float along = plan.TrayAtSide ? c.Y : c.X;
                Assert.GreaterOrEqual(along, plan.SlotAlong / 2f - 0.01f);
                Assert.LessOrEqual(along - most, plan.TrayLength - plan.SlotAlong / 2f + 0.01f, "scrolled to the end it is whole in the tray");
            }
            Assert.AreEqual(0f, plan.MaxScroll(1), "one piece: nothing to scroll");
        }

        [Test]
        public void Tray_Gesture_AlongScrolls_TowardsTheBoardPicksUp()
        {
            Assert.AreEqual(JigsawGesture.Wait, JigsawLayout.Decide(4f, -4f, true), "still a tap");
            Assert.AreEqual(JigsawGesture.Scroll, JigsawLayout.Decide(-20f, 3f, true));
            Assert.AreEqual(JigsawGesture.Drag, JigsawLayout.Decide(2f, -20f, true));
            Assert.AreEqual(JigsawGesture.Drag, JigsawLayout.Decide(15f, -15f, true), "diagonally up: the piece");
            Assert.AreEqual(JigsawGesture.Drag, JigsawLayout.Decide(20f, 0f, false), "nothing to scroll: always the piece");
        }

        static float Px(string selector, string property)
        {
            var m = Regex.Match(Uss, @"(?m)^" + Regex.Escape(selector) + @"\s*\{([^}]*)\}");
            Assert.IsTrue(m.Success, selector);
            var p = Regex.Match(m.Groups[1].Value, @"(?<![-\w])" + Regex.Escape(property) + @":\s*([0-9.]+)px");
            Assert.IsTrue(p.Success, selector + " " + property);
            return float.Parse(p.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        [Test]
        public void Layout_Constants_MatchTheStylesheet()
        {
            Assert.AreEqual(JigsawLayout.Top, Px(".ws__top", "height"));
            Assert.AreEqual(JigsawLayout.Progress, Px(".jg__progress", "height"));
            Assert.AreEqual(JigsawLayout.Gap, Px(".jg__progress", "margin-top"));
            Assert.AreEqual(JigsawLayout.Gap, Px(".jg__field", "margin-top"));
            Assert.AreEqual(JigsawLayout.Tools, Px(".ws__tools", "height"));
            Assert.AreEqual(JigsawLayout.Progress, Px(".gd__puzzle-title", "height") + Px(".gd__instruction", "height")
                + Px(".gd__count", "margin-top") + Px(".gd__count", "height"), "title + instruction + count");
        }

        // ---- The screen and the hub ----

        [Test]
        public void Screen_HasItsElements_AndNeverScrolls()
        {
            var root = Resources.Load<VisualTreeAsset>("Screens/Jigsaw").Instantiate();
            foreach (var name in ("page pause-button pause-icon heading difficulty featured-pill puzzle-title timer loading message message-title " +
                                  "message-text message-button message-back game panel-title instruction progress field board ghost placed tray " +
                                  "tray-content loose hints hint-button hint-icon ghost-button ghost-icon pause-overlay resume-button exit-button").Split(' '))
                Assert.IsNotNull(root.Q(name), name);
            Assert.AreEqual(0, root.Query<ScrollView>().ToList().Count, "a drag must never scroll the page");
            foreach (var name in new[] { "ghost", "placed", "loose", "hints", "tray-content" })
                Assert.AreEqual(PickingMode.Ignore, root.Q(name).pickingMode, name + " never takes the finger from the field");
        }

        [Test]
        public void Screen_PictureBeforeTheTimer_Pause_Celebration_Result()
        {
            var code = ScreenCode;
            int downloaded = code.IndexOf("await GuessDifferenceScreen.Download(", StringComparison.Ordinal);
            Assert.Greater(downloaded, 0);
            Assert.Greater(code.IndexOf("if (shown) clock.Resume();", downloaded, StringComparison.Ordinal), downloaded, "the timer starts after the picture is there");
            StringAssert.Contains("Application.focusChanged += OnFocusChanged;", code, "time away never counts");
            StringAssert.Contains("Motion.Celebrate(board);", code);
            StringAssert.Contains("App.Screens.Replace(new PuzzleResultScreen(item, ageGroup, result, seconds));", code);
            StringAssert.Contains("Loc.Get(\"puzzle.jg_exit_message\")", code, "Exit asks first");
            StringAssert.Contains("App.Audio?.PlayGameMusic();", code);
            StringAssert.Contains("case PuzzleProblem.TimesUp: TimesUp(); break;", code);
            StringAssert.Contains("case PuzzleProblem.AlreadyCompleted: ShowResult(null, seconds); break;", code);
            Assert.IsFalse(code.Contains("Input."), "Input System only (CLAUDE.md)");
        }

        [Test]
        public void Piece_SizeTurnAndPlace()
        {
            var cut = new JigsawCut(3, 4, 4f / 3f, new System.Random(1));
            var e = new JigsawPieceElement(cut, cut.Pieces[5], null, 1);
            Assert.AreEqual(90f, e.Degrees);
            e.Resize(300f);
            Assert.AreEqual(100f, e.style.width.value.value, 1e-2f);
            Assert.AreEqual(100f, e.style.height.value.value, 1e-2f);
            e.MoveTo(new Vector2(150f, 120f));
            Assert.AreEqual(100f, e.style.translate.value.x.value, 1e-2f, "by its centre");
            Assert.AreEqual(70f, e.style.translate.value.y.value, 1e-2f);
            Assert.AreEqual(PickingMode.Ignore, e.pickingMode);
            Assert.IsNotNull(e.ShowGlow(true));
            Assert.AreEqual(1, e.childCount);
            e.ShowGlow(false);
            Assert.AreEqual(0, e.childCount);
        }

        const string HubJson = @"{ ""profileId"": 42, ""ageGroup"": ""Shishu"", ""date"": ""2026-12-17"",
            ""featured"": { ""id"": 12, ""type"": ""jigsaw"", ""difficulty"": ""hard"", ""title"": { ""en"": null, ""gu"": null }, ""bonusSparks"": 10 },
            ""types"": [ { ""type"": ""jigsaw"", ""comingSoon"": false, ""puzzles"": [
                { ""id"": 12, ""type"": ""jigsaw"", ""difficulty"": ""hard"", ""title"": { ""en"": null, ""gu"": null } },
                { ""id"": 13, ""type"": ""jigsaw"", ""difficulty"": ""easy"", ""title"": { ""en"": ""Peacock"", ""gu"": ""મોર"" } } ] } ] }";

        [Test]
        public void Title_None_ShowsTheTypesName_InTheAppLanguage()
        {
            LoadStrings();
            var hub = ApiClient.Deserialize<PuzzleHub>(HubJson);
            Assert.AreEqual("Jigsaw", PuzzleRules.ShownTitle(hub.featured, "gu"));
            Assert.AreEqual("મોર", PuzzleRules.ShownTitle(hub.types[0].puzzles[1], "gu"), "a real title: the content language");
            Loc.SetLanguage(Loc.Gujarati);
            Assert.AreEqual("જિગ્સૉ પઝલ", PuzzleRules.ShownTitle(hub.featured, "en"));
            Assert.AreEqual("Peacock", PuzzleRules.ShownTitle(hub.types[0].puzzles[1], "en"));
            Assert.AreEqual("", PuzzleRules.ShownTitle(null, "en"));
        }

        [Test]
        public void Hub_JigsawRows_WithPillAndName_FeaturedToo()
        {
            LoadStrings();
            var root = ShowHub(new FakeApi { Hub = HubJson });
            var rows = root.Query<Button>(className: "puzzle-row").ToList();
            Assert.AreEqual(2, rows.Count);
            CollectionAssert.AreEqual(new[] { "Jigsaw", "Peacock" }, rows.Select(r => r.Q<Label>(className: "puzzle-row__name").text));
            CollectionAssert.AreEqual(new[] { "Hard", "Easy" }, rows.Select(r => r.Q<Label>(className: DifficultyPill.ClassName).text));
            Assert.AreEqual("Jigsaw", root.Q<Label>("featured-title").text);
            Assert.AreEqual(DisplayStyle.Flex, root.Q("featured").style.display.value);
            var hub = Source("Scripts/UI/Screens/PuzzlesScreen" + ".cs");
            StringAssert.Contains(": item?.type == PuzzleTypes.Jigsaw\n                    ? new JigsawScreen(item, ageGroup)", hub, "rows, Featured and Play again go through GameFor");
        }

        [Test]
        public void Hub_Guest_JigsawAsksToSignUp()
        {
            Assert.IsTrue(PuzzleTypes.Playable(PuzzleTypes.Jigsaw));
            var hub = Source("Scripts/UI/Screens/PuzzlesScreen" + ".cs");
            StringAssert.Contains("if (guest && PuzzleTypes.Playable(s.type))", hub, "a sign-up row for every playable type");
            StringAssert.Contains("if (guest) { AskSignUp(); return; }", hub, "never a start");
        }

        /// <summary>The real hub screen with this server answer.</summary>
        static VisualElement ShowHub(IPuzzleApi puzzles)
        {
            var client = new ApiClient(new MemoryTokenStore());
            var auth = new AuthService(client);
            var app = new AppServices(client, auth, null, new UserSettings(new MemoryStore(), auth), null, null);
            typeof(AppServices).GetProperty(nameof(AppServices.Puzzles)).GetSetMethod(true).Invoke(app, new object[] { new PuzzleService(puzzles) });
            var screen = new PuzzlesScreen();
            new ScreenManager(new VisualElement(), app).Push(screen);
            return screen.Root;
        }

        // ---- Texts ----

        static readonly string[] Keys =
        {
            "puzzle.type.jigsaw", "puzzle.jg_placed", "puzzle.jg_instruction", "puzzle.jg_instruction_turn", "puzzle.jg_picture",
            "puzzle.jg_picture_failed", "puzzle.jg_well_done", "puzzle.jg_exit_message", "puzzle.jg_progress_kept", "puzzle.jg_too_fast",
            "puzzle.jg_too_few_moves", "puzzle.hint", "puzzle.pause", "puzzle.paused", "puzzle.resume", "puzzle.exit",
        };

        /// <summary>Written by us in Gujarati: for the client's review (MILESTONES).</summary>
        public static readonly string[] GujaratiNeedsClientReview = Keys.Where(k => k.StartsWith("puzzle.jg_")).ToArray();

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
            Assert.AreEqual("5 of 12 pieces placed", string.Format(en["puzzle.jg_placed"], 5, 12));
            StringAssert.StartsWith("12 માંથી 5", string.Format(gu["puzzle.jg_placed"], 5, 12));
            CollectionAssert.AreEquivalent(en.Keys.Where(k => k.StartsWith("puzzle.jg_")), GujaratiNeedsClientReview, "every text is listed");
            CollectionAssert.AreEquivalent(en.Keys.Where(k => k.StartsWith("puzzle.jg_")), gu.Keys.Where(k => k.StartsWith("puzzle.jg_")));
        }
    }
}
