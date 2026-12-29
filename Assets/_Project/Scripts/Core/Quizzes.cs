using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using SatsangSpark.Networking;

namespace SatsangSpark.Core
{
    // ---- API models (Milestone 3, backend chunk 3.2: GET /quizzes, POST /quizzes/{groupId}/start,
    //      POST /quiz-sessions/{id}/submit; see /api-docs.json) ----

    /// <summary>A text in both languages; either one can be null (<see cref="QuizRules.Text"/> picks).</summary>
    public class QuizText
    {
        public string en;
        public string gu;
    }

    /// <summary>A quiz group: a Sabha range (Satsang) or a topic (Sanatan).</summary>
    public class QuizGroup
    {
        public long id;
        public string mode;          // sanatan | satsang
        public QuizText name;
        public string type;          // sabha_range | topic
    }

    /// <summary>One row of GET /quizzes.</summary>
    public class QuizListItem : QuizGroup
    {
        public int questionCount;
        public bool doneToday;       // today's Sparks limit for this group is reached; it can still be played
    }

    public class QuizList
    {
        public long profileId;
        public string ageGroup;
        public List<QuizListItem> quizzes;
    }

    public class QuizImage
    {
        public string url;
        public string version;
        public int width;
        public int height;
    }

    /// <summary>An answer option. The app never knows which one is right before the server graded the quiz.</summary>
    public class QuizOption
    {
        public long id;
        public QuizText text;
    }

    public class QuizQuestion
    {
        public long id;
        public string type;          // QuizTypes
        public string difficulty;    // easy | medium | hard
        public QuizText text;
        public QuizImage image;      // null = no picture
        public List<QuizOption> options;
    }

    /// <summary>
    /// POST /quizzes/{groupId}/start: the questions without answers, valid for 30 minutes. How many is the server's
    /// quizRules.questionsPerQuiz (default 20, 5–50; fewer when the group has fewer): never a number in the app.
    /// </summary>
    public class QuizSession
    {
        public string sessionId;
        public bool practice;          // POST /me/missed-questions/practice/start: true, and quizGroup is null
        public QuizGroup quizGroup;
        public string expiresAt;
        public int total;
        public List<QuizQuestion> questions;
    }

    public class QuizAnswer
    {
        public long questionId;
        public List<long> optionIds;   // [] = not answered
    }

    public class QuizSubmitRequest
    {
        public List<QuizAnswer> answers;
    }

    public class QuizScore
    {
        public int correct;
        public int total;
        public int percent;
    }

    public class QuizQuestionResult
    {
        public long questionId;
        public string type;
        public bool correct;
        public List<long> yourOptionIds;
        public List<long> correctOptionIds;
        public List<QuizText> correctAnswer;
        public QuizText explanation;
    }

    /// <summary>The graded quiz: shown once on the result screen, never stored on the device.</summary>
    public class QuizResult
    {
        public string sessionId;
        public long? quizGroupId;
        public QuizScore score;
        public int sparksEarned;
        public string reason;          // FULL, REPEAT_REDUCED, ALREADY_EARNED_TODAY, LOW_SCORE, NO_REWARD_SET (QuizRules.Reward)
        public SparksBalance balance;  // without a profileId: QuizService fills it in
        public List<QuizQuestionResult> results;
        public bool practice;          // a practice session: no Sparks, reason null
        public int? removedFromMissed; // practice only: answered right, so removed from My Missed Questions
        public int? missedRemaining;   // practice only: what GET /me/missed-questions now gives as total
    }

    /// <summary>One entry of GET /me/missed-questions (the app shows only the count; the rest is not used).</summary>
    public class MissedQuestion
    {
        public long questionId;
        public string type;
        public string missedAt;
    }

    /// <summary>GET /me/missed-questions?page=&amp;pageSize=: the playing profile's missed questions, last missed first.</summary>
    public class MissedQuestionList
    {
        public long profileId;
        public int page;
        public int pageSize;
        public int total;
        public List<MissedQuestion> items;
    }

    public interface IQuizApi
    {
        /// <param name="mode">sanatan / satsang; null = both.</param>
        /// <param name="signedIn">False in Explore mode: sent without a token (never starts a token refresh).</param>
        Task<QuizList> GetQuizzes(string mode, bool signedIn);
        Task<QuizSession> StartQuiz(long groupId);
        Task<QuizResult> SubmitQuiz(string sessionId, QuizSubmitRequest request);

        /// <summary>GET /me/missed-questions: the playing profile's list (total = how many).</summary>
        Task<MissedQuestionList> GetMissedQuestions(int page, int pageSize);

        /// <summary>POST /me/missed-questions/practice/start: up to questionsPerQuiz missed questions, submitted like a quiz.</summary>
        Task<QuizSession> StartPractice();
    }

    public static class QuizTypes
    {
        public const string MultipleChoice = "multiple_choice", TrueFalse = "true_false",
            MultiSelect = "multi_select", ArrangeOrder = "arrange_order";
    }

    // ---- Rules (pure, EditMode-tested). No grading and no Sparks here: the server does both. ----

    public static class QuizRules
    {
        /// <summary>The small countdown shows only in the last minutes of the session.</summary>
        public static readonly TimeSpan CountdownFrom = TimeSpan.FromMinutes(5);

        /// <summary>A session lasts 30 minutes; more time than this left means the device's clock is not usable.</summary>
        static readonly TimeSpan LongestSession = TimeSpan.FromMinutes(32);

        /// <summary>The text in <paramref name="language"/>; when that one is missing, the other language.</summary>
        public static string Text(QuizText t, string language)
        {
            if (t == null) return string.Empty;
            bool gujarati = language != null && language.StartsWith("gu", StringComparison.OrdinalIgnoreCase);
            string first = gujarati ? t.gu : t.en, second = gujarati ? t.en : t.gu;
            return (!string.IsNullOrWhiteSpace(first) ? first : second ?? string.Empty).Trim();
        }

        /// <summary>The filter the list opens with: the player's own path, Satsang when it is not known.</summary>
        public static string StartMode(string path) => path == UserSettings.Sanatan ? UserSettings.Sanatan : UserSettings.Satsang;

        /// <summary>"3/5" (numbers only, no translation).</summary>
        public static string Fraction(int part, int whole) =>
            part.ToString(CultureInfo.InvariantCulture) + "/" + whole.ToString(CultureInfo.InvariantCulture);

        public static string Percent(int percent) => percent.ToString(CultureInfo.InvariantCulture) + "%";

        /// <summary>How full the progress bar is (0–100) at question <paramref name="number"/> of the server's <paramref name="total"/>.</summary>
        public static float ProgressPercent(int number, int total) =>
            total <= 0 ? 0f : Math.Max(0f, Math.Min(100f, 100f * number / total));

        /// <summary>The time left, or null when it is unknown (no or unreadable expiresAt).</summary>
        public static TimeSpan? Remaining(string expiresAt, DateTime serverNow) =>
            ApiTime.TryParseUtc(expiresAt, out var end) ? end - serverNow : (TimeSpan?)null;

        /// <summary>
        /// Checked once when the quiz starts: a fresh session with no time left or far too much means our idea of the
        /// server's time is wrong. Then there is no countdown and the server alone decides.
        /// </summary>
        public static bool ClockUsable(TimeSpan? atStart) => atStart > TimeSpan.Zero && atStart <= LongestSession;

        public static bool ShowsCountdown(TimeSpan? left) => left > TimeSpan.Zero && left <= CountdownFrom;

        /// <summary>"4:59" (the started second counts, so it reaches 0:00 only when the time is over).</summary>
        public static string Countdown(TimeSpan left)
        {
            int s = Math.Max(0, (int)Math.Ceiling(left.TotalSeconds));
            return (s / 60).ToString(CultureInfo.InvariantCulture) + ":" + (s % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>The picture inside the available width and the maximum height, never stretched (dp).</summary>
        public static (float width, float height) ImageSize(float available, float maxHeight, int width, int height)
        {
            if (!(available > 0) || !(maxHeight > 0) || width <= 0 || height <= 0) return (0, 0);
            float scale = Math.Min(available / width, maxHeight / height);
            return (width * scale, height * scale);
        }

        // ---- Long texts (client, 16 Dec 2026: questions up to 120 characters, options up to 75, en + gu; dp) ----

        /// <summary>The question: .heading in Theme.uss, smaller when it needs more than 4 lines (at the smallest size it may take 5).</summary>
        public const float QuestionFont = 24f, QuestionMinFont = 18f;
        public const int QuestionLines = 4;

        /// <summary>The options: .quiz-option__text in Quizzes.uss, smaller when one needs more than 3 lines.</summary>
        public const float OptionFont = 18f, OptionMinFont = 15f;
        public const int OptionLines = 3;

        /// <summary>The picture's height: it gives way first, so the options and Next stay near; below the minimum the page scrolls.</summary>
        public const float ImageMaxHeight = 220f, ImageMinHeight = 120f;

        const float LineFill = 0.9f;          // lines break at words, so they are never completely full
        const float LongWordMinFont = 12f;    // only for one word wider than the whole line

        /// <summary>
        /// The largest font (whole dp) at which a text takes at most <paramref name="lines"/> lines, never below
        /// <paramref name="min"/>: then it takes more lines and the page grows. Widths are measured at <paramref name="font"/>.
        /// </summary>
        public static float FitFont(float textWidth, float longestWord, float available, int lines, float font, float min)
        {
            if (!(available > 0)) return font;
            float size = font;
            while (size > min && (textWidth * size / font > available * lines * LineFill || longestWord * size / font > available)) size -= 1f;
            size = Math.Max(size, min);
            if (longestWord * size / font > available)   // never cut a word
                size = Math.Max(LongWordMinFont, (float)Math.Floor(font * available / longestWord));
            return size;
        }

        /// <summary>The height left for the picture when everything else on the page takes <paramref name="other"/>.</summary>
        public static float ImageHeightFor(float page, float other) =>
            !(page > 0) ? ImageMaxHeight : Math.Max(ImageMinHeight, Math.Min(ImageMaxHeight, (float)Math.Floor(page - other)));

        /// <summary>The picture's file on this device: a new version is a new file. Null without a picture.</summary>
        public static string ImageFile(QuizQuestion q)
        {
            if (q?.image == null || string.IsNullOrWhiteSpace(q.image.url)) return null;
            var version = new string((q.image.version ?? string.Empty).Where(char.IsLetterOrDigit).ToArray());
            return "question-" + q.id.ToString(CultureInfo.InvariantCulture) + "-" + version;
        }

        /// <summary>The submit response's reward reasons (backend migration 041: always one of these after a quiz).</summary>
        public const string ReasonFull = "FULL", ReasonRepeat = "REPEAT_REDUCED", ReasonEarnedToday = "ALREADY_EARNED_TODAY",
            ReasonLowScore = "LOW_SCORE", ReasonNoReward = "NO_REWARD_SET";

        /// <summary>
        /// The message for a reward reason; every one is formatted with the server's sparksEarned as {0} (only FULL and
        /// REPEAT_REDUCED show it). Null for a missing or unknown reason: then only the Sparks number shows.
        /// </summary>
        public static string ReasonKey(string reason)
        {
            switch (reason)
            {
                case ReasonFull: return "quiz.reason_full";
                case ReasonRepeat: return "quiz.reason_repeat";
                case ReasonEarnedToday: return "quiz.reason_earned_today";
                case ReasonLowScore: return "quiz.reason_low_score";
                case ReasonNoReward: return "quiz.reason_no_reward";
                default: return null;
            }
        }

        /// <summary>What the result card shows about Sparks: each key formatted with sparksEarned; null = that line hidden.</summary>
        public readonly struct RewardView
        {
            public readonly string SparksKey, MessageKey;
            public RewardView(string sparksKey, string messageKey) { SparksKey = sparksKey; MessageKey = messageKey; }
        }

        /// <summary>
        /// The Sparks lines of the result card, only from the submit response (the app never computes Sparks): the big
        /// "+N Sparks" when Sparks were earned, and the reason's message. A missing or unknown reason never leaves the card
        /// empty: the Sparks number shows (also "0 Sparks").
        /// </summary>
        public static RewardView Reward(int sparksEarned, string reason)
        {
            var message = ReasonKey(reason);
            string sparks = sparksEarned > 0 ? "quiz.sparks_earned" : message == null ? "quiz.sparks_number" : null;
            return new RewardView(sparks, message);
        }

        // ---- Review (result screen) ----

        /// <summary>The player's answer as text; null when the question was skipped.</summary>
        public static string YourAnswer(QuizQuestion q, QuizQuestionResult r, string language)
        {
            var ids = r?.yourOptionIds;
            if (ids == null || ids.Count == 0) return null;
            var texts = ids.Select(id => q?.options?.FirstOrDefault(o => o.id == id)?.text).Where(t => t != null);
            return Lines(texts, r.type ?? q?.type, language);
        }

        /// <summary>The right answer as text, from the server's graded response; null when there is none.</summary>
        public static string RightAnswer(QuizQuestionResult r, string language) =>
            Lines(r?.correctAnswer ?? new List<QuizText>(), r?.type, language);

        /// <summary>The explanation; null when Loyadham wrote none.</summary>
        public static string Explanation(QuizQuestionResult r, string language)
        {
            var text = Text(r?.explanation, language);
            return text.Length == 0 ? null : text;
        }

        /// <summary>One answer per line; numbered where the order is the answer.</summary>
        static string Lines(IEnumerable<QuizText> texts, string type, string language)
        {
            var lines = texts.Select(t => Text(t, language)).Where(t => t.Length > 0).ToList();
            if (lines.Count == 0) return null;
            if (type == QuizTypes.ArrangeOrder)
                for (int i = 0; i < lines.Count; i++) lines[i] = (i + 1).ToString(CultureInfo.InvariantCulture) + ". " + lines[i];
            return string.Join("\n", lines);
        }
    }

    /// <summary>What went wrong with a quiz call, and what the screen can offer.</summary>
    public enum QuizProblem { Offline, RateLimited, Server, ChooseProfile, TimesUp, AlreadySubmitted, NotAvailable, SignedOut, Other, NoMissed, SabhaNotFinished }

    public static class QuizErrors
    {
        public static QuizProblem Of(ApiException e)
        {
            if (e == null) return QuizProblem.Other;
            if (e.IsNetwork) return QuizProblem.Offline;
            if (e.IsRateLimited) return QuizProblem.RateLimited;
            if (e.IsServerError) return QuizProblem.Server;
            switch (e.Code)
            {
                case "PROFILE_NOT_ACTIVE": return QuizProblem.ChooseProfile;
                case "QUIZ_SESSION_EXPIRED": return QuizProblem.TimesUp;
                case "QUIZ_ALREADY_SUBMITTED": return QuizProblem.AlreadySubmitted;
                case "QUIZ_NOT_FOUND":
                case "QUIZ_SESSION_NOT_FOUND": return QuizProblem.NotAvailable;
                case "SABHA_NOT_FINISHED": return QuizProblem.SabhaNotFinished;   // the quiz of a Sabha not read to the end
                case "NO_MISSED_QUESTIONS": return QuizProblem.NoMissed;   // practice start: the list is empty
            }
            return e.IsUnauthorized ? QuizProblem.SignedOut : QuizProblem.Other;
        }

        /// <summary>Sending the same request again can work.</summary>
        public static bool CanRetry(QuizProblem p) =>
            p == QuizProblem.Offline || p == QuizProblem.RateLimited || p == QuizProblem.Server;

        public static string KeyFor(QuizProblem p)
        {
            switch (p)
            {
                case QuizProblem.Offline: return "quiz.error_offline";
                case QuizProblem.RateLimited: return "quiz.error_rate";
                case QuizProblem.Server: return "quiz.error_server";
                case QuizProblem.ChooseProfile: return "quiz.choose_profile";
                case QuizProblem.TimesUp: return "quiz.times_up";
                case QuizProblem.AlreadySubmitted: return "quiz.submitted";
                case QuizProblem.NotAvailable: return "quiz.error_not_available";
                case QuizProblem.NoMissed: return "missed.empty";
                case QuizProblem.SabhaNotFinished: return "learn.sabha_quiz_locked";
                default: return "common.error";
            }
        }
    }

    /// <summary>
    /// One quiz being played: the questions in order and the chosen options (memory only). multiple_choice / true_false:
    /// one option; multi_select: any number; arrange_order: the tap order, all of them. A skipped question sends [].
    /// </summary>
    public sealed class QuizPlay
    {
        readonly Dictionary<long, List<long>> chosen = new Dictionary<long, List<long>>();

        public QuizSession Session { get; }
        public int Index { get; private set; }

        public QuizPlay(QuizSession session)
        {
            if (session?.questions == null || session.questions.Count == 0) throw new ArgumentException("A quiz needs questions", nameof(session));
            Session = session;
        }

        public QuizQuestion Current => Session.questions[Index];
        public int Number => Index + 1;
        /// <summary>
        /// The quiz's length: the questions the server sent (its quizRules.questionsPerQuiz, 5–50, or fewer; the same as the
        /// start response's total). The progress text and bar use it; never a fixed number.
        /// </summary>
        public int Total => Session.questions.Count;
        public bool IsLast => Index >= Session.questions.Count - 1;

        List<long> Chosen => chosen.TryGetValue(Current.id, out var list) ? list : (chosen[Current.id] = new List<long>());

        public bool IsChosen(long optionId) => Chosen.Contains(optionId);

        /// <summary>arrange_order: 1, 2, 3 … in tap order; 0 = not tapped yet.</summary>
        public int Position(long optionId) => Chosen.IndexOf(optionId) + 1;

        /// <summary>A tap on an option of the current question.</summary>
        public void Tap(long optionId)
        {
            var list = Chosen;
            switch (Current.type)
            {
                case QuizTypes.MultiSelect:
                case QuizTypes.ArrangeOrder:
                    if (!list.Remove(optionId)) list.Add(optionId);   // again = undo (the later ones move up)
                    break;
                default:
                    list.Clear();
                    list.Add(optionId);
                    break;
            }
        }

        /// <summary>Next / Finish: something is chosen; arrange_order needs every option in the order.</summary>
        public bool CanGoOn => Current.type == QuizTypes.ArrangeOrder
            ? Chosen.Count > 0 && Chosen.Count == (Current.options?.Count ?? 0)
            : Chosen.Count > 0;

        /// <summary>The current question stays unanswered (a half-made order is not sent).</summary>
        public void ClearCurrent() => Chosen.Clear();

        /// <summary>The next question; false on the last one (time to submit).</summary>
        public bool Next()
        {
            if (IsLast) return false;
            Index++;
            return true;
        }

        /// <summary>Every question once, in the quiz's order.</summary>
        public QuizSubmitRequest ToRequest() => new QuizSubmitRequest
        {
            answers = Session.questions.Select(q => new QuizAnswer
            {
                questionId = q.id,
                optionIds = chosen.TryGetValue(q.id, out var ids) ? new List<long>(ids) : new List<long>(),
            }).ToList(),
        };
    }

    /// <summary>The quiz calls. Nothing is cached: the server picks the questions, grades and pays the Sparks.</summary>
    public sealed class QuizService
    {
        readonly IQuizApi api;

        /// <summary>A graded quiz carried the profile's new balance (also when it earned nothing).</summary>
        public event Action<SparksBalance> BalanceChanged;

        public QuizService(IQuizApi api) { this.api = api; }

        public async Task<QuizList> Load(string mode, bool guest)
        {
            var list = await api.GetQuizzes(mode, signedIn: !guest) ?? throw Unusable();
            list.quizzes = list.quizzes?.Where(q => q != null).ToList() ?? new List<QuizListItem>();
            return list;
        }

        public async Task<QuizSession> Start(long groupId)
        {
            var session = await api.StartQuiz(groupId);
            if (string.IsNullOrEmpty(session?.sessionId) || session.questions == null || session.questions.Count == 0) throw Unusable();
            return session;
        }

        /// <param name="profileId">The profile that played (the balance in the answer is its).</param>
        public async Task<QuizResult> Submit(long profileId, string sessionId, QuizSubmitRequest request)
        {
            var result = await api.SubmitQuiz(sessionId, request) ?? throw Unusable();
            if (result.balance != null)
            {
                if (result.balance.profileId <= 0) result.balance.profileId = profileId;
                BalanceChanged?.Invoke(result.balance);
            }
            return result;
        }

        /// <summary>How many missed questions the playing profile has: the server's total (one item asked for, never counted here).</summary>
        public async Task<int> MissedCount()
        {
            var list = await api.GetMissedQuestions(1, 1) ?? throw Unusable();
            return Math.Max(0, list.total);
        }

        /// <summary>A practice session from the missed questions (404 NO_MISSED_QUESTIONS when there are none).</summary>
        public async Task<QuizSession> StartPractice()
        {
            var session = await api.StartPractice();
            if (string.IsNullOrEmpty(session?.sessionId) || session.questions == null || session.questions.Count == 0) throw Unusable();
            session.practice = true;
            return session;
        }

        static ApiException Unusable() => new ApiException(500, "ERROR", "Empty answer from the server");
    }

    /// <summary>
    /// My Missed Questions and its practice (backend migration 041, 18 Dec 2026): what the entry card, the screen and the
    /// practice result show. Every number is the server's (total, removedFromMissed, missedRemaining); nothing is counted here.
    /// </summary>
    public static class MissedRules
    {
        /// <summary>The screen's states: loading, the request failed (Retry), no missed questions, or the count + Practice.</summary>
        public enum State { Loading, Error, Empty, Ready }

        /// <summary>The state for a known count (null = not loaded yet), after a failed request or not.</summary>
        public static State StateFor(int? total, bool failed) =>
            failed ? State.Error : total == null ? State.Loading : total.Value <= 0 ? State.Empty : State.Ready;

        /// <summary>The count text ("{0} questions"), the same as on the quiz group rows.</summary>
        public const string CountKey = "quiz.questions";

        /// <summary>What a practice result shows (each key formatted with its server number; null = that line hidden).</summary>
        public readonly struct PracticeView
        {
            public readonly string RemovedKey, LeftKey;
            public readonly int Removed, Left;
            public readonly bool PracticeAgain;

            public PracticeView(string removedKey, int removed, string leftKey, int left, bool practiceAgain)
            {
                RemovedKey = removedKey; Removed = removed; LeftKey = leftKey; Left = left; PracticeAgain = practiceAgain;
            }
        }

        /// <summary>
        /// The practice result lines: "{n} questions removed from your list" (removedFromMissed), "{m} left to practice"
        /// (missedRemaining) or "All done!" when none is left; Practice again only while some are left. A field the server
        /// did not send hides its line (and Practice again).
        /// </summary>
        public static PracticeView Practice(QuizResult result)
        {
            int? removed = result?.removedFromMissed, left = result?.missedRemaining;
            return new PracticeView(
                removed.HasValue ? "missed.removed" : null, Math.Max(0, removed ?? 0),
                left.HasValue ? (left.Value > 0 ? "missed.left" : "missed.all_done") : null, Math.Max(0, left ?? 0),
                left.HasValue && left.Value > 0);
        }
    }
}
