using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using SatsangSpark.Networking;

namespace SatsangSpark.Core
{
    // ---- API models (backend chunk 2.3A, docs/postman-home.md; see /api-docs.json) ----

    /// <summary>One wheel segment of GET /profiles/{id}/spin (no weights: the server picks).</summary>
    public class SpinSegment
    {
        public int index;
        public string label;   // the admin's English label; the app shows the number (both languages)
        public int sparks;
    }

    /// <summary>GET /profiles/{id}/spin: available 24 h after the last successful spin (rolling, server time).</summary>
    public class SpinStatus
    {
        public long profileId;
        public bool available;
        public string nextAvailableAt;
        public string lastSpinAt;
        public List<SpinSegment> segments;
    }

    /// <summary>
    /// GET /spin/winners/today: usernames only, of the profiles whose Daily Spin today (America/New_York game day) landed
    /// on the wheel's highest reward (topReward), newest first, at most 5; [] when an admin switched the list off.
    /// </summary>
    public class SpinWinners
    {
        public int topReward;
        public List<string> winners;
    }

    /// <summary>
    /// The winners line under the countdown (3 Dec 2026): "Today's {topReward} Spark winners:" + usernames joined by
    /// " • ", on one line. The font shrinks first (down to <see cref="MinScale"/>); if that is not enough only the first
    /// <see cref="MaxShown"/> names + "+N" are shown (down to <see cref="MinScaleShort"/>). Hidden when nobody won.
    /// </summary>
    public static class SpinWinnersRules
    {
        public const string Separator = " • ";
        public const int MaxShown = 3;
        public const float MinScale = 0.8f, MinScaleShort = 0.7f, Step = 0.05f;

        /// <summary>The usable names (blank ones dropped, trimmed), in the server's order.</summary>
        public static List<string> Names(SpinWinners w) =>
            w?.winners == null ? new List<string>()
                : w.winners.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n.Trim()).ToList();

        /// <summary>Shown only with at least one name and a reward to name (a failed request = null = hidden).</summary>
        public static bool Visible(SpinWinners w) => w != null && w.topReward > 0 && Names(w).Count > 0;

        /// <summary>The names part: the first <paramref name="shown"/> names, then " +N" for the rest.</summary>
        public static string NamesText(IReadOnlyList<string> names, int shown)
        {
            if (names == null || names.Count == 0) return string.Empty;
            shown = Math.Max(1, Math.Min(shown, names.Count));
            var text = string.Join(Separator, names.Take(shown));
            int more = names.Count - shown;
            return more > 0 ? text + " +" + more.ToString(CultureInfo.InvariantCulture) : text;
        }

        /// <summary>
        /// The names text and font scale for one line in <paramref name="room"/> dp; <paramref name="width"/> measures
        /// the whole line (prefix + names) at a scale. All names at the largest scale that fits (≥ MinScale); else
        /// MaxShown, MaxShown − 1 … 1 names + "+N" (≥ MinScaleShort); else one name + "+N" at MinScaleShort.
        /// </summary>
        public static (string names, float scale) Fit(IReadOnlyList<string> names, float room, Func<string, float, float> width)
        {
            int count = names?.Count ?? 0;
            var all = NamesText(names, count);
            for (float k = 1f; k >= MinScale - 0.001f; k -= Step)
                if (width(all, k) <= room) return (all, k);
            for (int shown = Math.Min(MaxShown, count - 1); shown >= 1; shown--)
            {
                var text = NamesText(names, shown);
                for (float k = 1f; k >= MinScaleShort - 0.001f; k -= Step)
                    if (width(text, k) <= room) return (text, k);
            }
            return (NamesText(names, 1), MinScaleShort);
        }
    }

    /// <summary>POST /profiles/{id}/spin { transactionId } (201, or 200 with duplicate: true for the same id).</summary>
    public class SpinResult
    {
        public long profileId;
        public bool duplicate;
        public string transactionId;
        public int segmentIndex;
        public string label;
        public int reward;
        public string spunAt;
        public string nextAvailableAt;
        public SparksBalance balance;
    }

    /// <summary>
    /// A streak milestone of the server (day 30, 100, 365 …; changeable in the Admin Panel): the next one (with
    /// <see cref="daysLeft"/>), a reached one (with <see cref="awardedAt"/>), or the one to celebrate. Its Sparks are
    /// already credited by the server: the app never adds them.
    /// </summary>
    public class StreakMilestone
    {
        public int day;
        public int sparks;
        public int daysLeft;       // nextMilestone only
        public string awardedAt;   // milestonesReached / milestoneCelebrationPending / a reached one in milestones
        public bool reached;       // milestones only: the ONLY sign that it was paid (never compare day with the streak)
    }

    /// <summary>How a milestone badge looks: ticked, highlighted or dimmed.</summary>
    public enum MilestoneState { Later, Next, Reached }

    /// <summary>GET /profiles/{id}/streak, POST …/streak/check-in (counted, added), …/streak/claim (claimed) and
    /// …/streak/milestones/{day}/seen.</summary>
    public class StreakView
    {
        public long profileId;
        public int currentStreak;
        public int bestStreak;
        public int unclaimed;
        public string lastActiveDay;
        public bool checkedInToday;
        public int nextDayBonus;
        public int lostUnclaimed;
        public string gameDay;
        public string gameTimeZone;
        public List<int> amounts;
        public List<StreakMilestone> milestones;              // every active one by day, with reached; null: older server
        public StreakMilestone nextMilestone;                 // null: none left
        public List<StreakMilestone> milestonesReached;       // every one ever paid (kept when the streak breaks)
        public StreakMilestone milestoneCelebrationPending;   // paid, not celebrated yet (lowest day first); null: none
        // check-in / claim only
        public StreakMilestone milestoneAwarded;              // paid by this very call (also pending: celebrated from there)
        // check-in only
        public bool counted;
        public int added;
        // claim only
        public bool duplicate;
        public int claimed;
        public string transactionId;
        public SparksBalance balance;
    }

    /// <summary>A text in both languages; gu is null when Loyadham wrote none (the app then shows English).</summary>
    public class NewsText
    {
        public string en;
        public string gu;
    }

    public class NewsItem
    {
        public long id;
        public NewsText title;
        public NewsText body;
        public string imageUrl;
        public string publishAt;
        public bool pinned;
    }

    /// <summary>GET /news?page=&amp;pageSize= (public: also in Explore mode). Pinned first, then newest first.</summary>
    public class NewsPage
    {
        public int page;
        public int pageSize;
        public int total;
        public List<NewsItem> items;
    }

    /// <summary>POST /feedback. The message is the user's own text: never logged (ToString hides it).</summary>
    public class FeedbackRequest
    {
        public long profileId;
        public string category;
        public string message;
        public string appVersion;
        public string device;
        public override string ToString() => "FeedbackRequest";
    }

    public class FeedbackResponse
    {
        public long id;
        public bool received;
    }

    public interface IHomeApi
    {
        Task<SpinStatus> GetSpin(long profileId);
        Task<SpinResult> Spin(long profileId, string transactionId);
        Task<StreakView> GetStreak(long profileId);
        Task<StreakView> CheckInStreak(long profileId);
        Task<StreakView> ClaimStreak(long profileId, string transactionId);
        /// <summary>POST /profiles/{id}/streak/milestones/{day}/seen: the celebration was shown (safe to repeat).</summary>
        Task<StreakView> StreakMilestoneSeen(long profileId, int day);
        Task<NewsPage> GetNews(int page, int pageSize);
        Task<FeedbackResponse> SendFeedback(FeedbackRequest request);
        /// <summary>GET /spin/winners/today (public, no login: Explore mode too).</summary>
        Task<SpinWinners> GetSpinWinners();
    }

    // ---- Server time ----

    /// <summary>
    /// The server's clock as seen from this device: the offset taken from /meta/config serverTimeUtc (and each spin's
    /// spunAt). Only for the countdown on screen; whether a spin is available is always the server's answer.
    /// </summary>
    public sealed class ServerClock
    {
        public TimeSpan Offset { get; private set; }
        public bool Synced { get; private set; }

        /// <summary>Takes the server's "now" (ISO, UTC) seen at <paramref name="deviceUtc"/>. Unreadable: no change.</summary>
        public void Sync(string serverUtc, DateTime deviceUtc)
        {
            var server = ParseUtc(serverUtc);
            if (server == null) return;
            Offset = server.Value - deviceUtc;
            Synced = true;
        }

        public DateTime Now(DateTime deviceUtc) => deviceUtc + Offset;

        public static DateTime? ParseUtc(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            return DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var d)
                ? DateTime.SpecifyKind(d, DateTimeKind.Utc) : (DateTime?)null;
        }
    }

    // ---- Rules (pure, tested) ----

    /// <summary>Daily Spark Spin: wheel geometry, the countdown and the button state.</summary>
    public static class SpinRules
    {
        /// <summary>Degrees of one segment; segment 0 starts at the top (the pointer), clockwise.</summary>
        public static float SegmentAngle(int count) => count > 0 ? 360f / count : 360f;

        /// <summary>The middle of segment <paramref name="index"/>, clockwise from the top.</summary>
        public static float SegmentCentre(int index, int count) => (index + 0.5f) * SegmentAngle(count);

        /// <summary>
        /// Where the wheel stops (clockwise rotation in degrees): at least <paramref name="turns"/> full turns past
        /// <paramref name="current"/>, with the middle of the server's segment under the pointer at the top.
        /// </summary>
        public static float TargetRotation(int index, int count, float current, int turns)
        {
            return RotationTo(SegmentCentre(index, count), current, turns);
        }

        /// <summary>The rotation, at least <paramref name="turns"/> turns on, with wheel angle <paramref name="angle"/> under the pointer.</summary>
        static float RotationTo(float angle, float current, int turns)
        {
            float want = Mod(-angle, 360f);   // rotation r shows the segment at angle −r under the pointer
            float extra = Mod(want - Mod(current, 360f), 360f);
            return current + turns * 360f + extra;
        }

        // ---- The client's wheel picture (7 Dec 2026): fixed values, so the wheel is turned by value, not by index ----

        /// <summary>The Sparks on the wheel picture, clockwise from the top, 45 degrees each (5 = 0–45 … 100 = 315–360).</summary>
        public static readonly int[] WheelValues = { 5, 10, 15, 20, 25, 50, 75, 100 };

        /// <summary>The picture's segment for a reward, or −1 when the picture does not show that value.</summary>
        public static int WheelIndex(int reward) => Array.IndexOf(WheelValues, reward);

        /// <summary>True when the server's wheel has exactly the picture's values (an admin can change the server's).</summary>
        public static bool MatchesWheel(IReadOnlyList<SpinSegment> segments)
        {
            if (segments == null || segments.Count != WheelValues.Length) return false;
            var sparks = new List<int>();
            foreach (var s in segments) sparks.Add(s?.sparks ?? 0);
            sparks.Sort();
            for (int i = 0; i < WheelValues.Length; i++)
                if (sparks[i] != WheelValues[i]) return false;
            return true;
        }

        /// <summary>
        /// Where the wheel picture stops for the server's reward: the middle of its segment under the pointer. A value the
        /// picture does not show stops on the line between "100" and "5", so no wrong number is ever the winner.
        /// </summary>
        public static float WheelTarget(int reward, float current, int turns)
        {
            int index = WheelIndex(reward);
            return index >= 0 ? TargetRotation(index, WheelValues.Length, current, turns) : RotationTo(0f, current, turns);
        }

        /// <summary>The segment under the pointer for a rotation (the inverse of <see cref="TargetRotation"/>).</summary>
        public static int SegmentAt(float rotation, int count)
        {
            if (count <= 0) return -1;
            return (int)Math.Floor(Mod(-rotation, 360f) / SegmentAngle(count)) % count;
        }

        /// <summary>Time left until the server's nextAvailableAt, never negative; unknown → zero.</summary>
        public static TimeSpan Remaining(string nextAvailableAt, DateTime serverNowUtc)
        {
            var next = ServerClock.ParseUtc(nextAvailableAt);
            if (next == null) return TimeSpan.Zero;
            var left = next.Value - serverNowUtc;
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }

        /// <summary>"23:59:59" (Latin digits in both languages; hours can pass 24 only if the server says so).</summary>
        public static string Countdown(TimeSpan left)
        {
            if (left < TimeSpan.Zero) left = TimeSpan.Zero;
            int seconds = (int)Math.Ceiling(left.TotalSeconds);
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00}", seconds / 3600, seconds / 60 % 60, seconds % 60);
        }

        /// <summary>The Spin button: only when the server said available, online and nothing running.</summary>
        public static bool CanSpin(SpinStatus status, bool offline, bool spinning) =>
            status != null && status.available && status.segments != null && status.segments.Count >= 2 && !offline && !spinning;

        static float Mod(float a, float m) => ((a % m) + m) % m;
    }

    /// <summary>Streak Bonus: the day dots and the Claim button.</summary>
    public static class StreakRules
    {
        public const int Dots = 7;

        /// <summary>How many of the 7 dots are lit: the streak's place in its current week (day 8 → 1 again).</summary>
        public static int LitDots(int currentStreak) => currentStreak <= 0 ? 0 : (currentStreak - 1) % Dots + 1;

        public static bool CanClaim(StreakView s, bool offline, bool claiming) => s != null && s.unclaimed > 0 && !offline && !claiming;

        /// <summary>The gentle "a missed day starts again" note: always shown; the "lost" line only after a break.</summary>
        public static bool ShowsLost(StreakView s) => s != null && s.currentStreak == 0 && s.lostUnclaimed > 0;

        // ---- Milestones (client, Dec 2026) ----

        /// <summary>The progress bar towards a milestone: currentStreak / day, 0–1.</summary>
        public static float MilestoneProgress(int currentStreak, int day) =>
            day <= 0 ? 0f : Math.Max(0f, Math.Min(1f, currentStreak / (float)day));

        /// <summary>"All milestones reached!": none left and every one was paid (older server: at least one was paid). A
        /// milestone added later below the streak is not paid, so then it is not "all".</summary>
        public static bool AllMilestonesReached(StreakView s)
        {
            if (s == null || s.nextMilestone != null) return false;
            var list = s.milestones ?? s.milestonesReached;
            return list != null && list.Count > 0 && (s.milestones == null || list.TrueForAll(m => m != null && m.reached));
        }

        /// <summary>The milestone card: hidden while nothing is known (an older saved streak, no milestones set).</summary>
        public static bool ShowsMilestones(StreakView s) =>
            s != null && (s.nextMilestone != null || s.milestones?.Count > 0 || AllMilestonesReached(s));

        /// <summary>
        /// The badges by day: every milestone of the server's list with its Sparks (reached only by its flag, the next one
        /// = nextMilestone, all others "later", also one below the streak that was added afterwards). Older server without
        /// the list: the reached ones and the next one, without Sparks (0).
        /// </summary>
        public static List<(int day, int sparks, MilestoneState state)> MilestoneBadges(StreakView s)
        {
            var badges = new List<(int day, int sparks, MilestoneState state)>();
            if (s == null) return badges;
            if (s.milestones != null)
            {
                foreach (var m in s.milestones)
                    if (m != null)
                        badges.Add((m.day, m.sparks, m.reached ? MilestoneState.Reached
                            : m.day == s.nextMilestone?.day ? MilestoneState.Next : MilestoneState.Later));
            }
            else
            {
                if (s.milestonesReached != null)
                    foreach (var m in s.milestonesReached)
                        if (m != null) badges.Add((m.day, 0, MilestoneState.Reached));
                if (s.nextMilestone != null) badges.Add((s.nextMilestone.day, 0, MilestoneState.Next));
            }
            badges.Sort((a, b) => a.day.CompareTo(b.day));
            return badges;
        }

        /// <summary>"1 day to go" / "27 days to go".</summary>
        public static string DaysLeftKey(int daysLeft) => SatsangSpark.Localization.Plural.Key("streak.milestone_left", daysLeft);
    }

    /// <summary>
    /// Which streak milestone to celebrate (memory only): every streak answer of the server passes through
    /// <see cref="Answered"/>; Home takes the waiting one (<see cref="Take"/>) and shows it once per app session. When
    /// "seen" could not be sent (<see cref="SeenFailed"/>), the next answer that still has it pending says to send it again,
    /// without a second celebration.
    /// </summary>
    public sealed class MilestoneCelebrations
    {
        readonly Dictionary<long, StreakMilestone> waiting = new Dictionary<long, StreakMilestone>();
        readonly HashSet<(long profileId, int day)> shown = new HashSet<(long profileId, int day)>();
        readonly HashSet<(long profileId, int day)> unsent = new HashSet<(long profileId, int day)>();

        /// <summary>A server answer. Returns the day whose "seen" has to be sent again, else null.</summary>
        public int? Answered(long profileId, StreakMilestone pending)
        {
            if (pending == null)
            {
                waiting.Remove(profileId);
                return null;
            }
            var key = (profileId, pending.day);
            if (!shown.Contains(key))
            {
                waiting[profileId] = pending;
                return null;
            }
            return unsent.Remove(key) ? pending.day : (int?)null;   // removed: never sent twice at the same time
        }

        public bool IsWaiting(long profileId) => waiting.ContainsKey(profileId);

        /// <summary>The milestone to celebrate now (it counts as shown from here on), or null.</summary>
        public StreakMilestone Take(long profileId)
        {
            if (!waiting.TryGetValue(profileId, out var m)) return null;
            waiting.Remove(profileId);
            shown.Add((profileId, m.day));
            return m;
        }

        public void SeenFailed(long profileId, int day) => unsent.Add((profileId, day));

        /// <summary>Log out: nothing waits any more; what was shown this session stays shown.</summary>
        public void Clear() => waiting.Clear();
    }

    /// <summary>News & Updates: language fallback and order.</summary>
    public static class NewsRules
    {
        public const int PageSize = 20;

        /// <summary>Gujarati when the app (menu) language is Gujarati and Loyadham wrote it, else English (never empty
        /// when English exists). Callers pass the app language (<c>Loc.Language</c>), not the content language.</summary>
        public static string Text(NewsText t, string language)
        {
            if (t == null) return "";
            if (IsGujarati(language) && !string.IsNullOrWhiteSpace(t.gu)) return t.gu;
            return t.en ?? "";
        }

        static bool IsGujarati(string language) =>
            !string.IsNullOrEmpty(language) && language.Trim().StartsWith("gu", StringComparison.OrdinalIgnoreCase);

        /// <summary>Pinned first, then newest first (the server's order; kept when pages are joined).</summary>
        public static List<NewsItem> Ordered(IEnumerable<NewsItem> items)
        {
            var list = new List<NewsItem>();
            if (items != null) foreach (var i in items) if (i != null) list.Add(i);
            int Compare(NewsItem a, NewsItem b)
            {
                if (a.pinned != b.pinned) return a.pinned ? -1 : 1;
                var da = ServerClock.ParseUtc(a.publishAt) ?? DateTime.MinValue;
                var db = ServerClock.ParseUtc(b.publishAt) ?? DateTime.MinValue;
                int c = db.CompareTo(da);
                return c != 0 ? c : b.id.CompareTo(a.id);
            }
            list.Sort(Compare);
            return list;
        }

        /// <summary>The list shows a short preview of the body (one paragraph, about two lines).</summary>
        public static string Preview(string body, int max = 120)
        {
            if (string.IsNullOrEmpty(body)) return "";
            var flat = body.Replace("\r", " ").Replace("\n", " ").Trim();
            while (flat.Contains("  ")) flat = flat.Replace("  ", " ");
            if (flat.Length <= max) return flat;
            int cut = flat.LastIndexOf(' ', max);
            return flat.Substring(0, cut > max / 2 ? cut : max).TrimEnd() + "…";
        }
    }

    /// <summary>Feedback: categories, length, the child warning and the server's answers.</summary>
    public static class FeedbackRules
    {
        public const int MaxLength = 1000;
        public static readonly string[] Categories = { "bug", "idea", "other" };

        public static bool IsCategory(string c) => Array.IndexOf(Categories, c) >= 0;

        public static int Length(string message) => (message ?? "").Trim().Length;

        public static bool CanSend(string category, string message, bool sending) =>
            !sending && IsCategory(category) && Length(message) >= 1 && Length(message) <= MaxLength;

        /// <summary>"123 / 1000" (counts what is typed, as the field's maxLength does).</summary>
        public static string Counter(string message) =>
            (message ?? "").Length.ToString(CultureInfo.InvariantCulture) + " / " + MaxLength.ToString(CultureInfo.InvariantCulture);

        /// <summary>A child profile is playing (a parent account's profile): "Please don't write your name …".</summary>
        public static bool ShowsChildWarning(ProfileView active) => active != null && active.isChild;

        /// <summary>"Pixel 7, Android 15" (only the model and system, max 100: no ids).</summary>
        public static string Device(string model, string os)
        {
            var d = ((model ?? "").Trim() + ", " + (os ?? "").Trim()).Trim(' ', ',');
            return d.Length > 100 ? d.Substring(0, 100) : d;
        }

        public static string ErrorKey(ApiException e)
        {
            if (e == null) return "common.error";
            if (e.IsNetwork) return "home.connect";
            if (e.Code == "FEEDBACK_RATE_LIMITED" || e.IsRateLimited) return "feedback.rate_limited";
            return "feedback.error";
        }
    }

    /// <summary>Donate: only with a donateUrl (http/https); a child playing needs the Parent PIN first.</summary>
    public static class DonateRules
    {
        public static bool Shows(string url) =>
            !string.IsNullOrWhiteSpace(url) &&
            (url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("http://", StringComparison.OrdinalIgnoreCase));

        public static bool NeedsPin(bool isParentAccount, ProfileView active) => isParentAccount && active != null && active.isChild;
    }

    /// <summary>What a refused spin / claim says (toast).</summary>
    public static class HomeErrors
    {
        public static string KeyFor(ApiException e)
        {
            if (e == null) return "common.error";
            if (e.IsNetwork) return "home.connect";
            switch (e.Code)
            {
                case "PROFILE_NOT_ACTIVE": return "home.not_active";
                case "SPIN_NOT_AVAILABLE": return "spin.not_available";
                case "NOTHING_TO_CLAIM": return "streak.nothing";
                default: return "common.error";
            }
        }
    }

    // ---- Transaction ids (one per reward attempt; the same id again after a network error) ----

    /// <summary>
    /// The transactionId of a spin / claim that has not had a server answer yet, per action and profile, in secure
    /// storage (it survives a restart). A network failure keeps it, so the retry is the SAME request and the server
    /// pays once (duplicate: true). Any server answer (success or refusal) ends the attempt; the next one gets a new id.
    /// </summary>
    public sealed class RewardAttempts
    {
        public const string Key = "ss_reward_attempts";
        public const string SpinAction = "spin", ClaimAction = "streak_claim";

        readonly IKeyValueStore store;
        readonly Func<string> newId;
        Dictionary<string, string> map;

        public RewardAttempts(IKeyValueStore store, Func<string> newId = null)
        {
            this.store = store;
            this.newId = newId ?? (() => Guid.NewGuid().ToString());
        }

        static string Slot(string action, long profileId) => action + ":" + profileId.ToString(CultureInfo.InvariantCulture);

        Dictionary<string, string> Map
        {
            get
            {
                if (map != null) return map;
                try { map = JsonConvert.DeserializeObject<Dictionary<string, string>>(store?.Get(Key) ?? ""); }
                catch (Exception) { map = null; }
                return map ??= new Dictionary<string, string>();
            }
        }

        /// <summary>The pending id, or a new one (stored before it is sent).</summary>
        public string IdFor(string action, long profileId)
        {
            var slot = Slot(action, profileId);
            if (Map.TryGetValue(slot, out var id) && !string.IsNullOrEmpty(id)) return id;
            id = newId();
            Map[slot] = id;
            Save();
            return id;
        }

        public string Pending(string action, long profileId) => Map.TryGetValue(Slot(action, profileId), out var id) ? id : null;

        public void Done(string action, long profileId)
        {
            if (Map.Remove(Slot(action, profileId))) Save();
        }

        public void Clear()
        {
            map = new Dictionary<string, string>();
            store?.Delete(Key);
        }

        void Save() => store?.Set(Key, JsonConvert.SerializeObject(Map));
    }

    // ---- Cache (shown first; offline = cached) ----

    /// <summary>The last spin / streak per profile and the first news page, in secure storage. Cleared at log out.</summary>
    public sealed class HomeCache
    {
        public const string Key = "ss_home_cache";

        /// <summary>What is stored (public for the JSON reader on every platform).</summary>
        public sealed class Data
        {
            public Dictionary<long, SpinStatus> spin = new Dictionary<long, SpinStatus>();
            public Dictionary<long, StreakView> streak = new Dictionary<long, StreakView>();
            public NewsPage news;
        }

        readonly IKeyValueStore store;
        Data data;

        public HomeCache(IKeyValueStore store) { this.store = store; }

        Data D
        {
            get
            {
                if (data != null) return data;
                try { data = JsonConvert.DeserializeObject<Data>(store?.Get(Key) ?? ""); }
                catch (Exception) { data = null; }
                data ??= new Data();
                data.spin ??= new Dictionary<long, SpinStatus>();
                data.streak ??= new Dictionary<long, StreakView>();
                return data;
            }
        }

        public SpinStatus Spin(long profileId) => D.spin.TryGetValue(profileId, out var s) ? s : null;
        public StreakView Streak(long profileId) => D.streak.TryGetValue(profileId, out var s) ? s : null;
        public NewsPage News => D.news;

        public void Put(long profileId, SpinStatus s) { if (s != null) { D.spin[profileId] = s; Save(); } }
        public void Put(long profileId, StreakView s) { if (s != null) { D.streak[profileId] = s; Save(); } }
        public void PutNews(NewsPage p) { if (p != null) { D.news = p; Save(); } }

        /// <summary>Log out: the profiles' spin / streak go; the public news stays (Explore mode shows it too).</summary>
        public void ClearAccount()
        {
            var news = D.news;
            data = new Data { news = news };
            Save();
        }

        void Save() => store?.Set(Key, JsonConvert.SerializeObject(D));
    }

    // ---- Service ----

    /// <summary>
    /// The Home tab's server data (Milestone 2, chunk 2.3B): Daily Spin, Streak Bonus, News, Feedback. Refreshes never
    /// throw (offline / errors keep the cached value and set <see cref="IsOffline"/>); spinning and claiming throw
    /// <see cref="ApiException"/> for the screen to explain. Only the profile playing on this device can spin / claim
    /// (the server answers 403 PROFILE_NOT_ACTIVE otherwise).
    /// </summary>
    public sealed class HomeService
    {
        readonly IHomeApi api;
        readonly Func<DateTime> utcNow;
        readonly HashSet<long> offline = new HashSet<long>();
        readonly Dictionary<long, DateTime> lastCheckIn = new Dictionary<long, DateTime>();

        public HomeCache Cache { get; }
        public RewardAttempts Attempts { get; }
        public ServerClock Clock { get; } = new ServerClock();

        /// <summary>The streak milestones waiting for their celebration (Home shows them: StreakMilestoneScreen).</summary>
        public MilestoneCelebrations Milestones { get; } = new MilestoneCelebrations();

        /// <summary>A profile's spin or streak (or its offline flag) changed.</summary>
        public event Action<long> Changed;

        /// <summary>A reward was paid: the new balance (Sparks takes it; then a fresh GET).</summary>
        public event Action<SparksBalance> Rewarded;

        public event Action NewsChanged;

        public bool NewsOffline { get; private set; }

        /// <summary>A check-in within this time is not sent again (the server counts once per game day anyway).</summary>
        public static readonly TimeSpan CheckInGap = TimeSpan.FromMinutes(10);

        public HomeService(IHomeApi api, HomeCache cache, RewardAttempts attempts, Func<DateTime> utcNow = null)
        {
            this.api = api;
            Cache = cache;
            Attempts = attempts;
            this.utcNow = utcNow ?? (() => DateTime.UtcNow);
        }

        public SpinStatus CachedSpin(long profileId) => Cache.Spin(profileId);
        public StreakView CachedStreak(long profileId) => Cache.Streak(profileId);

        /// <summary>The last call for this profile could not reach the server: cached data, Spin / Claim disabled.</summary>
        public bool IsOffline(long profileId) => offline.Contains(profileId);

        public DateTime ServerNow => Clock.Now(utcNow());

        void Reached(long profileId) { if (offline.Remove(profileId)) Changed?.Invoke(profileId); }

        void Failed(long profileId, ApiException e)
        {
            if (e.IsNetwork && offline.Add(profileId)) Changed?.Invoke(profileId);
            if (!e.IsNetwork) Reached(profileId);
        }

        public async Task<SpinStatus> RefreshSpin(long profileId)
        {
            if (profileId <= 0) return null;
            try
            {
                var s = await api.GetSpin(profileId);
                Reached(profileId);
                if (s != null) { Cache.Put(profileId, s); Changed?.Invoke(profileId); }
                return s;
            }
            catch (ApiException e) { Failed(profileId, e); return null; }
            catch (Exception e) { UnityEngine.Debug.LogException(e); return null; }
        }

        /// <summary>Today's spin winners; null when the request fails (the line hides). Never throws, never marks offline.</summary>
        public async Task<SpinWinners> SpinWinnersToday()
        {
            try { return await api.GetSpinWinners(); }
            catch (ApiException) { return null; }
            catch (Exception e) { UnityEngine.Debug.LogException(e); return null; }
        }

        public async Task<StreakView> RefreshStreak(long profileId)
        {
            if (profileId <= 0) return null;
            try
            {
                var s = await api.GetStreak(profileId);
                Reached(profileId);
                Accept(profileId, s);
                return s;
            }
            catch (ApiException e) { Failed(profileId, e); return null; }
            catch (Exception e) { UnityEngine.Debug.LogException(e); return null; }
        }

        /// <summary>
        /// The app opened / came back for the playing profile: counts today (once per game day on the server). Skipped
        /// when one succeeded less than <see cref="CheckInGap"/> ago, unless <paramref name="force"/> (resume). Never throws.
        /// </summary>
        public async Task<StreakView> CheckIn(long profileId, bool force = false)
        {
            if (profileId <= 0) return null;
            var now = utcNow();
            if (!force && lastCheckIn.TryGetValue(profileId, out var last) && now - last < CheckInGap) return CachedStreak(profileId);
            try
            {
                var s = await api.CheckInStreak(profileId);
                lastCheckIn[profileId] = now;
                Reached(profileId);
                Accept(profileId, s);
                return s;
            }
            catch (ApiException e)
            {
                Failed(profileId, e);   // 403 PROFILE_NOT_ACTIVE (a parent in the parent area): nothing to count
                return null;
            }
            catch (Exception e) { UnityEngine.Debug.LogException(e); return null; }
        }

        /// <summary>
        /// POST /profiles/{id}/spin with the pending transactionId (a new one unless a network error left one). Throws
        /// ApiException; a network error keeps the id for the retry, any server answer ends the attempt.
        /// </summary>
        public async Task<SpinResult> Spin(long profileId)
        {
            var id = Attempts.IdFor(RewardAttempts.SpinAction, profileId);
            SpinResult r;
            try { r = await api.Spin(profileId, id); }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Attempts.Done(RewardAttempts.SpinAction, profileId);
                Failed(profileId, e);
                if (e.Code == "SPIN_NOT_AVAILABLE") _ = RefreshSpin(profileId);   // the server's nextAvailableAt
                throw;
            }
            Attempts.Done(RewardAttempts.SpinAction, profileId);
            Reached(profileId);
            Clock.Sync(r?.spunAt, utcNow());
            var cached = CachedSpin(profileId) ?? new SpinStatus { profileId = profileId };
            cached.available = false;
            cached.nextAvailableAt = r?.nextAvailableAt;
            cached.lastSpinAt = r?.spunAt;
            Cache.Put(profileId, cached);
            Changed?.Invoke(profileId);
            if (r?.balance != null) { if (r.balance.profileId <= 0) r.balance.profileId = profileId; Rewarded?.Invoke(r.balance); }
            return r;
        }

        /// <summary>POST /profiles/{id}/streak/claim (same transactionId rules as <see cref="Spin"/>). Throws ApiException.</summary>
        public async Task<StreakView> Claim(long profileId)
        {
            var id = Attempts.IdFor(RewardAttempts.ClaimAction, profileId);
            StreakView r;
            try { r = await api.ClaimStreak(profileId, id); }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Attempts.Done(RewardAttempts.ClaimAction, profileId);
                Failed(profileId, e);
                if (e.Code == "NOTHING_TO_CLAIM") _ = RefreshStreak(profileId);
                throw;
            }
            Attempts.Done(RewardAttempts.ClaimAction, profileId);
            Reached(profileId);
            Accept(profileId, r);
            if (r?.balance != null) { if (r.balance.profileId <= 0) r.balance.profileId = profileId; Rewarded?.Invoke(r.balance); }
            return r;
        }

        /// <summary>Every streak answer: cached, its pending milestone kept for the celebration, the screens told. A milestone
        /// already celebrated whose "seen" did not arrive is confirmed again (<paramref name="resend"/>).</summary>
        void Accept(long profileId, StreakView s, bool resend = true)
        {
            if (s == null) return;
            Cache.Put(profileId, s);
            var unsent = Milestones.Answered(profileId, s.milestoneCelebrationPending);
            Changed?.Invoke(profileId);
            if (unsent == null) return;
            if (resend) _ = SendSeen(profileId, unsent.Value);
            else Milestones.SeenFailed(profileId, unsent.Value);
        }

        /// <summary>
        /// The celebration of <paramref name="day"/> was shown: POST …/seen. Returns the next milestone to celebrate (it
        /// then counts as shown), or null when none is left or the server could not be reached (sent again later). Never throws.
        /// </summary>
        public async Task<StreakMilestone> MilestoneSeen(long profileId, int day)
        {
            await SendSeen(profileId, day);
            return Milestones.Take(profileId);
        }

        async Task SendSeen(long profileId, int day)
        {
            try
            {
                var s = await api.StreakMilestoneSeen(profileId, day);
                Reached(profileId);
                Accept(profileId, s, resend: false);
            }
            catch (ApiException e)
            {
                if (e.Code != "MILESTONE_NOT_REACHED") Milestones.SeenFailed(profileId, day);   // the server does not know it: nothing to confirm
                Failed(profileId, e);
            }
            catch (Exception e)
            {
                Milestones.SeenFailed(profileId, day);
                UnityEngine.Debug.LogException(e);
            }
        }

        /// <summary>One page of News (page 1 is cached for offline / Explore). Throws ApiException (the list says why).</summary>
        public async Task<NewsPage> News(int page)
        {
            try
            {
                var p = await api.GetNews(page, NewsRules.PageSize);
                NewsOffline = false;
                if (page == 1 && p != null) Cache.PutNews(p);
                NewsChanged?.Invoke();
                return p;
            }
            catch (ApiException e)
            {
                NewsOffline = e.IsNetwork;
                NewsChanged?.Invoke();
                throw;
            }
        }

        public Task<FeedbackResponse> SendFeedback(FeedbackRequest request) => api.SendFeedback(request);

        /// <summary>Log out / account deleted: nothing of the old account stays (the public news may).</summary>
        public void Clear()
        {
            Cache.ClearAccount();
            Attempts.Clear();
            offline.Clear();
            lastCheckIn.Clear();
            Milestones.Clear();
        }
    }
}
