using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using SatsangSpark.Localization;
using SatsangSpark.Networking;

namespace SatsangSpark.Core
{
    // ---- Server models (backend docs/postman-parent-report.md, 29 Dec 2026): parent area only, own children only ----

    /// <summary>GET /parent/children/{id}/summary: today and the 6 days before (America/New_York game days).</summary>
    public class ChildSummary
    {
        public long profileId;
        public string from, to;
        public int activeSeconds, activeMinutes;
        public int quizzesCompleted, puzzlesCompleted, learnItemsFinished, sparksEarned;
        public int currentStreak;   // 0 when the streak is broken
    }

    public class ChildQuizScore { public int correct, total, percent; }

    public class ChildQuizResult
    {
        public string sessionId;
        public QuizGroup quizGroup;   // null when the group was deleted later
        public string day;            // game day, YYYY-MM-DD
        public string submittedAt;
        public ChildQuizScore score;
        public int sparksEarned;
    }

    /// <summary>GET /parent/children/{id}/quizzes: newest first, without practice.</summary>
    public class ChildQuizPage
    {
        public int missedQuestions;   // My Missed Questions now
        public int page, pageSize, total;
        public List<ChildQuizResult> items;
    }

    public class ChildLearnCounts { public int opened, finished; }

    public class ChildLearnItem
    {
        public string type;           // pdf | sabha
        public long id;
        public int? sabhaNumber;      // only for a Sabha
        public LearnText title;
        public string openedAt;       // UTC
        public bool finished;
        public string finishedAt;     // UTC, null while not finished
        public string lastOpenedAt;
        public int sparksEarned;
    }

    /// <summary>GET /parent/children/{id}/learn: last used first; the counts and Sparks are for everything, not the page.</summary>
    public class ChildLearnPage
    {
        public ChildLearnCounts pdfs, sabhas;
        public int sparksEarned;
        public int page, pageSize, total;
        public List<ChildLearnItem> items;
    }

    public class ChildPuzzleLevels { public int easy, medium, hard, unknown; }

    public class ChildPuzzleType
    {
        public string type;           // word_search | guess_difference | jigsaw
        public int total;
        public ChildPuzzleLevels byDifficulty;
    }

    /// <summary>GET /parent/children/{id}/puzzles: every completed puzzle so far.</summary>
    public class ChildPuzzles
    {
        public int total;
        public string lastCompletedAt;
        public List<ChildPuzzleType> types;
    }

    /// <summary>What the Child Progress screen reads (ParentService; a fake in tests).</summary>
    public interface IChildProgressApi
    {
        Task<ChildSummary> GetChildSummary(long profileId);
        Task<ChildActivity> GetActivity(long profileId, int days);
        Task<ChildQuizPage> GetChildQuizzes(long profileId, int page, int pageSize);
        Task<ChildLearnPage> GetChildLearn(long profileId, int page, int pageSize);
        Task<ChildPuzzles> GetChildPuzzles(long profileId);
    }

    // ---- Rules (pure, EditMode-tested). Nothing is counted here except pages: all numbers are the server's. ----

    /// <summary>The rows of a paged list: pages are added in order, a row that moved to the next page is not shown twice.</summary>
    public sealed class PagedRows<T> where T : class
    {
        readonly Func<T, string> keyOf;
        readonly HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
        readonly List<T> items = new List<T>();
        int lastPageCount;

        public PagedRows(Func<T, string> keyOf) { this.keyOf = keyOf; }

        public IReadOnlyList<T> Items => items;
        public int LoadedPages { get; private set; }
        public int Total { get; private set; }
        public int NextPage => LoadedPages + 1;
        public bool HasMore => LoadedPages > 0 && lastPageCount > 0 && items.Count < Total;

        public void Add(int page, int total, IList<T> rows)
        {
            LoadedPages = Math.Max(LoadedPages, page > 0 ? page : NextPage);
            Total = Math.Max(0, total);
            lastPageCount = rows?.Count ?? 0;
            if (rows == null) return;
            foreach (var row in rows)
                if (row != null && keys.Add(keyOf(row))) items.Add(row);
        }
    }

    /// <summary>Which parts of a section are on screen.</summary>
    public struct ProgressView
    {
        public bool Loading, Error, Empty, Content, More;
    }

    public static class ChildProgressRules
    {
        public const int Days = 7, PageSize = 20;

        /// <summary>
        /// Only in the parent area of a parent's session and only for a child profile: never while a child plays, never in
        /// a child's own login, never for an independent account (the server refuses all of them too).
        /// </summary>
        public static bool CanOpen(UserSettings settings, ProfileView child) =>
            settings != null && child != null && child.isChild && settings.IsParent && !settings.IsChildSession && settings.IsInParentArea;

        /// <summary>
        /// Loading only before the first answer; an error keeps what is already on screen (a failed "Load more"); "Load
        /// more" only while the server has more and nothing failed (then the error's Try again asks for the same page).
        /// </summary>
        public static ProgressView ViewOf(bool loaded, bool failed, bool isEmpty, bool hasMore = false) => new ProgressView
        {
            Loading = !loaded && !failed,
            Error = failed,
            Empty = loaded && isEmpty && !failed,
            Content = loaded && !isEmpty,
            More = loaded && hasMore && !failed,
        };

        public static string ErrorKey(ApiException e) =>
            e != null && e.IsNetwork ? "child_progress.offline" : "child_progress.error";

        /// <summary>True when nothing at all happened on these days.</summary>
        public static bool NothingOn(IEnumerable<ActivityDay> days) =>
            days == null || days.All(d => d == null || (d.minutes <= 0 && d.seconds <= 0 && d.learnItemsDone <= 0 && d.quizzesCompleted <= 0 && d.gamesPlayed <= 0 && d.sparksEarned <= 0));

        /// <summary>"45 min", from one hour "1 h 5 min".</summary>
        public static string TimeText(int minutes)
        {
            minutes = Math.Max(0, minutes);
            return minutes < 60 ? Loc.Get("child_progress.time_min", minutes) : Loc.Get("child_progress.time_hours", minutes / 60, minutes % 60);
        }

        /// <summary>The group's name in the child's content language (else English); null when the group was deleted.</summary>
        public static string QuizTitle(ChildQuizResult r, string contentLanguage)
        {
            var name = QuizRules.Text(r?.quizGroup?.name, contentLanguage);
            return string.IsNullOrEmpty(name) ? null : name;
        }

        /// <summary>The PDF's or Sabha's title in the child's content language, else English.</summary>
        public static string LearnTitle(ChildLearnItem item, string contentLanguage) => LearnRules.Text(item?.title, contentLanguage) ?? string.Empty;

        // ---- Days: always the game day (America/New_York), written in the app language ----

        /// <summary>"29 December 2026" for the server's game day (YYYY-MM-DD, never shifted); "" if unreadable.</summary>
        public static string DayText(string day) =>
            ApiTime.TryParseDate(day, out var date) ? SatsangSpark.UI.DatePicker.Format(date) : "";

        /// <summary>The game day of a UTC time, written like <see cref="DayText"/>; "" if unreadable.</summary>
        public static string DayTextOf(string utcTime) =>
            ApiTime.TryParseUtc(utcTime, out var utc) ? SatsangSpark.UI.DatePicker.Format(ToNewYork(utc)) : "";

        /// <summary>
        /// UTC → New York clock time: UTC-4 from the second Sunday of March 2:00 to the first Sunday of November 2:00, else
        /// UTC-5 (written out: phones do not all have the time zone's name).
        /// </summary>
        public static DateTime ToNewYork(DateTime utc)
        {
            var start = Sunday(utc.Year, 3, 2).AddHours(7);    // 2:00 at UTC-5
            var end = Sunday(utc.Year, 11, 1).AddHours(6);     // 2:00 at UTC-4
            return DateTime.SpecifyKind(utc.AddHours(utc >= start && utc < end ? -4 : -5), DateTimeKind.Unspecified);
        }

        static DateTime Sunday(int year, int month, int nth)
        {
            var first = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc);
            return first.AddDays((7 - (int)first.DayOfWeek) % 7 + 7 * (nth - 1));
        }
    }
}
