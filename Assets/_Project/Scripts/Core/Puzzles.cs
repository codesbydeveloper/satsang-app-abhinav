using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using SatsangSpark.Localization;
using SatsangSpark.Networking;

namespace SatsangSpark.Core
{
    // ---- API models (Milestone 3, contract 6.6: GET /puzzles, POST /puzzles/{id}/start,
    //      POST /puzzle-sessions/{id}/complete, Guess the Difference: POST /puzzle-sessions/{id}/tap and /hint; see
    //      /api-docs.json). Every call is for the profile playing on this device. ----

    /// <summary>One row of a type's list (and the Featured puzzle). The title follows the content language.</summary>
    public class PuzzleItem
    {
        public long id;
        public string type;          // PuzzleTypes
        public string difficulty;    // PuzzleDifficulty; null from an older server (no pill)
        public QuizText title;       // { en, gu }; either can be null (PuzzleRules.Title picks)
        public bool doneToday;       // today's Sparks for this puzzle are earned; it can still be played for 0
        public bool featured;
        public int bonusSparks;      // GET /puzzles "featured" only (Admin setting puzzle_featured_bonus); PuzzleRules.ShareFeatured gives it to the puzzle's row too
    }

    public class PuzzleTypeSection
    {
        public string type;
        public bool comingSoon;
        public List<PuzzleItem> puzzles;
    }

    public class PuzzleHub
    {
        public long profileId;
        public string ageGroup;
        public string date;                  // the game day, America/New_York
        public PuzzleItem featured;          // null: no Featured puzzle today for this age group
        public List<PuzzleTypeSection> types;
    }

    /// <summary>One word of a session: <see cref="letters"/> = one grid cell each, exactly as sent (never split again).</summary>
    public class PuzzleWord
    {
        public string word;          // the plain string: sent back on complete
        public List<string> letters;
        public string hint;          // in the same language as the word, or null
    }

    /// <summary>A puzzle's picture (Guess the Difference, Jigsaw): a public URL (the file name is its hash), its version and pixel size.</summary>
    public class PuzzleImage
    {
        public string url;
        public string version;
        public int width;
        public int height;
    }

    /// <summary>
    /// The start's content. Word Search: <see cref="language"/> + <see cref="words"/>. Guess the Difference: pictures A
    /// (the original) and B, their size and how MANY differences there are (never where: every tap is checked by the server).
    /// Jigsaw: one picture, its size, the grid it is cut into (age group and difficulty) and whether pieces can be turned.
    /// </summary>
    public class PuzzleContent
    {
        public string language;      // en / gu: the profile's content language, or the other one when the puzzle has none
        public List<PuzzleWord> words;

        public PuzzleImage imageA;   // Guess the Difference
        public PuzzleImage imageB;
        public int width;            // the picture's size in pixels (A's; B has the same shape)
        public int height;
        public int differenceCount;

        public PuzzleImage image;    // Jigsaw
        public int rows;
        public int cols;
        public int pieces;           // rows × cols
        public bool rotation;
    }

    /// <summary>POST /puzzles/{id}/start (201): a new session, valid until expiresAt (30 minutes; Jigsaw 60, pauses included).</summary>
    public class PuzzleSession
    {
        public string sessionId;
        public string expiresAt;
        public PuzzleItem puzzle;
        public PuzzleContent content;
    }

    /// <summary>Complete. foundWords: Word Search only; moves: Jigsaw only (null is left out of the JSON).</summary>
    public class PuzzleCompleteRequest
    {
        public List<string> foundWords;
        public int durationSeconds;
        public int hintsUsed;
        public int? moves;
    }

    /// <summary>POST /puzzle-sessions/{id}/complete (200): the only source of Sparks (sparksEarned includes featuredBonus).</summary>
    public class PuzzleResult
    {
        public string sessionId;
        public long? puzzleId;
        public int sparksEarned;
        public int featuredBonus;
        public string reason;          // null, ALREADY_EARNED_TODAY or NO_REWARD_SET (PuzzleRules.ReasonKey)
        public SparksBalance balance;  // without a profileId: PuzzleService fills it in
    }

    /// <summary>POST /puzzle-sessions/{id}/tap body: the point in 0..1 of the picture (either picture).</summary>
    public class DifferenceTapRequest
    {
        public float x;
        public float y;
    }

    /// <summary>
    /// The tap's answer. Hit: { hit, index, found, total, alreadyFound }. Miss: { hit: false, found, total, wrongTapsLeft }.
    /// The server sends no area for a hit (the ring goes where the finger was, or on the hint's area when known).
    /// </summary>
    public class DifferenceTapResult
    {
        public bool hit;
        public int? index;
        public int found;
        public int total;
        public bool alreadyFound;
        public int? wrongTapsLeft;
        public float? x, y, r;   // not sent today; used when a later server adds the area
    }

    /// <summary>POST /puzzle-sessions/{id}/hint: ONE difference not found yet (x, y in 0..1; r of the shorter side).</summary>
    public class DifferenceHint
    {
        public int index;
        public float x;
        public float y;
        public float r;
        public int hintsUsed;
        public int found;
        public int total;
    }

    public interface IPuzzleApi
    {
        Task<PuzzleHub> GetPuzzles();
        Task<PuzzleSession> StartPuzzle(long puzzleId);
        Task<PuzzleResult> CompletePuzzle(string sessionId, PuzzleCompleteRequest request);
        Task<DifferenceTapResult> TapDifference(string sessionId, DifferenceTapRequest request);
        Task<DifferenceHint> HintDifference(string sessionId);
    }

    public static class PuzzleTypes
    {
        public const string WordSearch = "word_search", GuessDifference = "guess_difference", Jigsaw = "jigsaw",
            ConnectDots = "connect_dots", Coloring = "coloring", Crossword = "crossword";

        /// <summary>The hub's order, and what a guest (no account, no GET /puzzles) sees.</summary>
        public static readonly string[] All = { WordSearch, GuessDifference, Jigsaw, ConnectDots, Coloring, Crossword };

        /// <summary>Word Search, Guess the Difference and Jigsaw (17 Dec 2026) can be played in this version.</summary>
        public static bool Playable(string type) => type == WordSearch || type == GuessDifference || type == Jigsaw;
    }

    /// <summary>A puzzle's difficulty (backend migration 040): on GET /puzzles (rows and Featured) and in the start's puzzle.</summary>
    public static class PuzzleDifficulty
    {
        public const string Easy = "easy", Medium = "medium", Hard = "hard";

        public static readonly string[] All = { Easy, Medium, Hard };

        /// <summary>False for a missing value (older server) or one this version does not know: no pill.</summary>
        public static bool Known(string difficulty) => Array.IndexOf(All, difficulty) >= 0;

        public static string TextKey(string difficulty) => Known(difficulty) ? "puzzle.difficulty." + difficulty : null;
    }

    // ---- Rules (pure, EditMode-tested). No Sparks are computed here: the complete response has them. ----

    public static class PuzzleRules
    {
        /// <summary>A puzzle's title: the profile's content language, else the other one (as quiz texts).</summary>
        public static string Title(PuzzleItem p, string contentLanguage) => QuizRules.Text(p?.title, contentLanguage);

        /// <summary>The title as shown: a Jigsaw may have none, then its type's name (app language).</summary>
        public static string ShownTitle(PuzzleItem p, string contentLanguage)
        {
            var title = Title(p, contentLanguage);
            return title.Length > 0 || p?.type != PuzzleTypes.Jigsaw ? title : Loc.Get(TypeKey(p.type));
        }

        /// <summary>
        /// The server sends bonusSparks only on the hub's "featured": the same puzzle's row gets it too, so the game shows
        /// its Featured pill whichever of the two was tapped (and after "Play again").
        /// </summary>
        public static void ShareFeatured(PuzzleHub hub)
        {
            if (hub?.featured == null) return;
            hub.featured.featured = true;
            if (hub.types == null) return;
            foreach (var row in hub.types.Where(t => t?.puzzles != null).SelectMany(t => t.puzzles))
            {
                if (row == null || row.id != hub.featured.id) continue;
                row.featured = true;
                row.bonusSparks = hub.featured.bonusSparks;
            }
        }

        /// <summary>A game's Featured pill: the started puzzle is today's Featured, or it was opened as it from the hub.</summary>
        public static bool ShowsFeatured(PuzzleItem opened, PuzzleItem started) =>
            (started?.featured ?? false) || (opened?.featured ?? false);

        /// <summary>"Featured · +10"; just "Featured" while the bonus is not known or 0.</summary>
        public static string FeaturedKey(int bonusSparks) => bonusSparks > 0 ? "puzzle.featured_pill" : "puzzle.featured_pill_plain";

        /// <summary>The section heading of a type; null for a type this version does not know (not shown).</summary>
        public static string TypeKey(string type) =>
            Array.IndexOf(PuzzleTypes.All, type) < 0 ? null : "puzzle.type." + type;

        /// <summary>
        /// The hub's sections in our order: the server's known types (unknown ones are skipped). The puzzles of a type keep
        /// the server's order (mixed by difficulty, new every day): never sort them here. A guest gets every type
        /// with no puzzles (Connect the Dots, Coloring, Crossword Coming Soon, as on the server).
        /// </summary>
        public static List<PuzzleTypeSection> Sections(PuzzleHub hub)
        {
            var list = new List<PuzzleTypeSection>();
            foreach (var type in PuzzleTypes.All)
            {
                var s = hub?.types?.FirstOrDefault(t => t?.type == type);
                if (hub != null && s == null) continue;   // the server did not send it
                s ??= new PuzzleTypeSection { type = type, comingSoon = !PuzzleTypes.Playable(type), puzzles = new List<PuzzleItem>() };
                s.puzzles = s.puzzles?.Where(p => p != null).ToList() ?? new List<PuzzleItem>();
                list.Add(s);
            }
            return list;
        }

        /// <summary>A section shows "Coming soon" instead of rows: marked so, or nothing in it yet.</summary>
        public static bool ShowsComingSoon(PuzzleTypeSection s) => s == null || s.comingSoon || s.puzzles == null || s.puzzles.Count == 0;

        /// <summary>"1:05" (whole seconds; hours stay in minutes: "75:00").</summary>
        public static string Time(int seconds)
        {
            seconds = Math.Max(0, seconds);
            return (seconds / 60).ToString(CultureInfo.InvariantCulture) + ":" + (seconds % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>The friendly message when a completed puzzle earned no Sparks.</summary>
        public static string ReasonKey(string reason) =>
            reason == "ALREADY_EARNED_TODAY" ? "puzzle.reason_earned_today" : "puzzle.reason_no_reward";
    }

    /// <summary>What went wrong with a puzzle call, and what the screen offers.</summary>
    public enum PuzzleProblem
    {
        Offline, RateLimited, Server, ChooseProfile, NotAvailable, TimesUp, AlreadyCompleted, TooFast, NotComplete, SignedOut, Other,
        TooManyWrongTaps, AllFound,   // Guess the Difference: tap / hint
        TooFewMoves,                  // Jigsaw: complete
    }

    public static class PuzzleErrors
    {
        public static PuzzleProblem Of(ApiException e)
        {
            if (e == null) return PuzzleProblem.Other;
            if (e.IsNetwork) return PuzzleProblem.Offline;
            if (e.IsRateLimited) return PuzzleProblem.RateLimited;
            if (e.IsServerError) return PuzzleProblem.Server;
            switch (e.Code)
            {
                case "PROFILE_NOT_ACTIVE":
                case "PROFILE_NOT_FOUND": return PuzzleProblem.ChooseProfile;   // nobody / a profile that is gone is playing
                case "PUZZLE_NOT_FOUND": return PuzzleProblem.NotAvailable;
                case "PUZZLE_SESSION_EXPIRED":
                case "PUZZLE_SESSION_NOT_FOUND": return PuzzleProblem.TimesUp;
                case "PUZZLE_ALREADY_COMPLETED": return PuzzleProblem.AlreadyCompleted;
                case "PUZZLE_TOO_FAST": return PuzzleProblem.TooFast;
                case "PUZZLE_NOT_COMPLETE":
                case "WORD_NOT_IN_PUZZLE": return PuzzleProblem.NotComplete;
                case "TOO_MANY_WRONG_TAPS": return PuzzleProblem.TooManyWrongTaps;
                case "ALL_DIFFERENCES_FOUND": return PuzzleProblem.AllFound;
                case "TOO_FEW_MOVES": return PuzzleProblem.TooFewMoves;
            }
            return e.IsUnauthorized ? PuzzleProblem.SignedOut : PuzzleProblem.Other;
        }

        /// <summary>Sending the same request again can work (the retry button).</summary>
        public static bool CanRetry(PuzzleProblem p) =>
            p == PuzzleProblem.Offline || p == PuzzleProblem.RateLimited || p == PuzzleProblem.Server;

        /// <summary>The session stays open on the server: the child keeps playing it.</summary>
        public static bool KeepsSession(PuzzleProblem p) => p == PuzzleProblem.TooFast || p == PuzzleProblem.NotComplete;

        public static string KeyFor(PuzzleProblem p)
        {
            switch (p)
            {
                case PuzzleProblem.Offline: return "puzzle.error_offline";
                case PuzzleProblem.RateLimited: return "puzzle.error_rate";
                case PuzzleProblem.Server: return "puzzle.error_server";
                case PuzzleProblem.ChooseProfile: return "puzzle.choose_profile";
                case PuzzleProblem.NotAvailable: return "puzzle.error_not_available";
                case PuzzleProblem.TimesUp: return "puzzle.times_up";
                case PuzzleProblem.AlreadyCompleted: return "puzzle.complete_title";
                case PuzzleProblem.TooFast: return "puzzle.too_fast";
                case PuzzleProblem.NotComplete: return "puzzle.keep_playing";
                case PuzzleProblem.TooManyWrongTaps: return "puzzle.gd_too_many";
                case PuzzleProblem.TooFewMoves: return "puzzle.jg_too_few_moves";
                default: return "common.error";
            }
        }
    }

    /// <summary>
    /// The puzzle calls. Nothing is cached: the server picks the words, keeps where the differences are, checks every tap
    /// and the finish, and pays the Sparks.
    /// </summary>
    public sealed class PuzzleService
    {
        readonly IPuzzleApi api;

        /// <summary>A completed puzzle carried the profile's new balance (also when it earned nothing).</summary>
        public event Action<SparksBalance> BalanceChanged;

        public PuzzleService(IPuzzleApi api) { this.api = api; }

        public async Task<PuzzleHub> Load()
        {
            var hub = await api.GetPuzzles() ?? throw Unusable();
            hub.types = hub.types?.Where(t => t != null).ToList() ?? new List<PuzzleTypeSection>();
            PuzzleRules.ShareFeatured(hub);
            return hub;
        }

        /// <summary>
        /// A new session; one without usable words (Word Search), without both pictures and a difference (Guess the
        /// Difference) or without a picture and a grid (Jigsaw) is a server problem (never an empty game).
        /// </summary>
        public async Task<PuzzleSession> Start(long puzzleId)
        {
            var session = await api.StartPuzzle(puzzleId);
            if (session?.puzzle?.type == PuzzleTypes.GuessDifference || session?.content?.imageA != null)
            {
                if (string.IsNullOrEmpty(session.sessionId) || !DifferenceRules.Usable(session.content)) throw Unusable();
                return session;
            }
            if (session?.puzzle?.type == PuzzleTypes.Jigsaw || session?.content?.image != null)
            {
                if (string.IsNullOrEmpty(session.sessionId) || !JigsawRules.Usable(session.content)) throw Unusable();
                return session;
            }
            var words = session?.content?.words?.Where(WordSearchRules.Usable).ToList();
            if (string.IsNullOrEmpty(session?.sessionId) || words == null || words.Count == 0) throw Unusable();
            session.content.words = words;
            return session;
        }

        /// <param name="profileId">The profile that played (the balance in the answer is its).</param>
        public async Task<PuzzleResult> Complete(long profileId, string sessionId, PuzzleCompleteRequest request)
        {
            var result = await api.CompletePuzzle(sessionId, request) ?? throw Unusable();
            if (result.balance != null)
            {
                if (result.balance.profileId <= 0) result.balance.profileId = profileId;
                BalanceChanged?.Invoke(result.balance);
            }
            return result;
        }

        /// <summary>One tap (Guess the Difference). The point is clamped to 0..1 (the server refuses anything else).</summary>
        public async Task<DifferenceTapResult> Tap(string sessionId, float x, float y) =>
            await api.TapDifference(sessionId, new DifferenceTapRequest { x = DifferenceRules.Clamp01(x), y = DifferenceRules.Clamp01(y) })
            ?? throw Unusable();

        /// <summary>The area of one difference not found yet (the same one until it is found).</summary>
        public async Task<DifferenceHint> Hint(string sessionId) => await api.HintDifference(sessionId) ?? throw Unusable();

        static ApiException Unusable() => new ApiException(500, "ERROR", "Empty answer from the server");
    }
}
