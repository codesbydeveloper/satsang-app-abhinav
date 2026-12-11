using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Newtonsoft.Json;
using SatsangSpark.Localization;
using SatsangSpark.Networking;

namespace SatsangSpark.Core
{
    // ---- API models (backend chunk 2.1: GET /profiles/{id}/sparks and /sparks/history; see /api-docs.json) ----

    /// <summary>GET /profiles/{id}/sparks. Per playable profile, never pooled; the server is authoritative.</summary>
    public class SparksBalance
    {
        public long profileId;
        public int balance;          // spendable now (verified)
        public int lifetimeEarned;   // all verified Sparks earned (leaderboards)
        public int lifetimeSpent;    // all verified spending (purchases)
        public int pending;          // waiting for verification, not spendable
    }

    /// <summary>One entry of GET /profiles/{id}/sparks/history (the app view: no admin ids or notes).</summary>
    public class SparksTransaction
    {
        public long id;
        public string transactionId;
        public int amount;           // + earned / − spent or deducted
        public string type;          // SparksText.Types
        public string status;        // verified | pending | reversed
        public string reference;
        public string createdAt;
        public string verifiedAt;
        public string reversedAt;
    }

    /// <summary>GET /profiles/{id}/sparks/history?page=&amp;pageSize= (newest first).</summary>
    public class SparksHistoryPage
    {
        public long profileId;
        public int page;
        public int pageSize;
        public int total;
        public List<SparksTransaction> items;
    }

    public interface ISparksApi
    {
        Task<SparksBalance> GetSparks(long profileId);
        Task<SparksHistoryPage> GetSparksHistory(long profileId, int page, int pageSize);
    }

    // ---- Texts ----

    /// <summary>What the Sparks chip, My Sparks and the history rows show (pure; Loc keys in en + gu).</summary>
    public static class SparksText
    {
        /// <summary>The ledger types of the backend (services/sparks.js TYPES). Each has "sparks.type.&lt;type&gt;".</summary>
        public static readonly string[] Types =
        {
            "signup_bonus", "student_verified", "student_interest", "referral", "explore_import", "daily_spin", "streak",
            "streak_milestone",
            "quiz", "game", "puzzle", "learn", "purchase", "admin_adjust",
        };

        public const string OtherTypeKey = "sparks.type.other";

        /// <summary>"+10 Sparks added" (celebration cards: the reward is in the ledger).</summary>
        public const string AddedKey = "sparks.added_plus";

        /// <summary>"120 Sparks" (parent-area child cards: that child's own balance).</summary>
        public const string CountKey = "sparks.count";

        /// <summary>
        /// What is known about a profile's balance: the device cache (last GET /sparks, kept in step with profile
        /// responses), else the profile's own sparksBalance, else nothing (older server, never loaded).
        /// </summary>
        public static SparksBalance Known(SparksBalance cached, ProfileView profile)
        {
            if (cached != null) return cached;
            if (profile?.sparksBalance == null) return null;
            return new SparksBalance { profileId = profile.id, balance = profile.sparksBalance.Value };
        }

        /// <summary>The row title; a type the app does not know yet (newer server) → "Sparks".</summary>
        public static string TitleKey(string type) =>
            type != null && Array.IndexOf(Types, type) >= 0 ? "sparks.type." + type : OtherTypeKey;

        /// <summary>The art slot of a history row (white icons in a navy circle).</summary>
        public static string IconKey(string type)
        {
            switch (type)
            {
                case "student_verified":
                case "student_interest": return "lotus";
                case "referral": return "signup";
                case "explore_import": return "compass";
                case "daily_spin":
                case "streak":
                case "streak_milestone":
                case "quiz":
                case "game":
                case "puzzle":
                case "learn": return "trophy";
                default: return "spark-white";   // sign-up bonus, purchase, admin adjustment, unknown
            }
        }

        public const string Minus = "−";   // a real minus sign (Noto Sans has it), not a hyphen

        /// <summary>A whole number with thousands separators, Latin digits in both languages ("1,250").</summary>
        public static string Number(int n) => n.ToString("#,0", CultureInfo.InvariantCulture);

        /// <summary>"+10" / "−5" (0 → "0").</summary>
        public static string Amount(int amount) =>
            amount > 0 ? "+" + Number(amount) : amount < 0 ? Minus + Number(-amount) : "0";

        /// <summary>Green (credit) or red (debit) row amount.</summary>
        public static bool IsCredit(int amount) => amount >= 0;

        /// <summary>The chip / big number: unknown (never loaded, offline) → "–".</summary>
        public static string Balance(SparksBalance b) => b == null ? "–" : Number(Math.Max(0, b.balance));

        /// <summary>"Pending" row only when something waits for verification.</summary>
        public static bool ShowsPending(SparksBalance b) => b != null && b.pending > 0;

        /// <summary>The small note under a row title: pending / reversed, else none.</summary>
        public static string StatusKey(string status)
        {
            switch (status)
            {
                case "pending": return "sparks.status_pending";
                case "reversed": return "sparks.status_reversed";
                default: return null;
            }
        }

        /// <summary>"5 May 2026, 14:05" in the device's local time, month in the app language; "" if unreadable.</summary>
        public static string Date(string serverTime) => Date(ApiTime.ToLocal(serverTime));

        public static string Date(DateTime? local)
        {
            if (local == null) return "";
            var d = local.Value;
            return SatsangSpark.UI.DatePicker.Format(d) + ", " + d.ToString("HH:mm", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// "2 Dec 2026, 17:22" (short month in English; Gujarati has no common short forms, so its full month) in the
        /// device's local time; "" if unreadable. The Previous Shangars rows (one line, 5 Dec 2026).
        /// </summary>
        public static string ShortDate(string serverTime) => ShortDate(ApiTime.ToLocal(serverTime));

        public static string ShortDate(DateTime? local)
        {
            if (local == null) return "";
            var d = local.Value;
            return d.Day.ToString(CultureInfo.InvariantCulture) + " " + Loc.Get(ShortMonthKeys[d.Month - 1]) + " "
                + d.Year.ToString(CultureInfo.InvariantCulture) + ", " + d.ToString("HH:mm", CultureInfo.InvariantCulture);
        }

        /// <summary>Full literal keys (LocalizationTests checks that every key in code exists in en + gu).</summary>
        public static readonly string[] ShortMonthKeys =
        {
            "month_short.1", "month_short.2", "month_short.3", "month_short.4", "month_short.5", "month_short.6",
            "month_short.7", "month_short.8", "month_short.9", "month_short.10", "month_short.11", "month_short.12",
        };
    }

    // ---- Cache (shown first; offline = cached) ----

    /// <summary>
    /// The last known balance per profile on this device, in secure storage (game data, but kept off plain prefs like
    /// every account cache). Cleared at log out / account deletion (<see cref="Clear"/>).
    /// </summary>
    public sealed class SparksCache
    {
        public const string Key = "ss_sparks_cache";

        readonly IKeyValueStore store;
        Dictionary<long, SparksBalance> map;

        public SparksCache(IKeyValueStore store) { this.store = store; }

        Dictionary<long, SparksBalance> Map
        {
            get
            {
                if (map != null) return map;
                try { map = JsonConvert.DeserializeObject<Dictionary<long, SparksBalance>>(store?.Get(Key) ?? ""); }
                catch (Exception) { map = null; }   // unreadable: start empty
                return map ??= new Dictionary<long, SparksBalance>();
            }
        }

        public SparksBalance Get(long profileId) => Map.TryGetValue(profileId, out var b) ? b : null;

        public void Put(SparksBalance b)
        {
            if (b == null || b.profileId <= 0) return;
            Map[b.profileId] = b;
            Save();
        }

        /// <summary>A profile response's sparksBalance: only the balance changes (the other totals stay as known).</summary>
        public bool PutBalance(long profileId, int balance)
        {
            if (profileId <= 0) return false;
            var b = Get(profileId);
            if (b != null && b.balance == balance) return false;
            if (b == null) b = new SparksBalance { profileId = profileId };
            b.balance = balance;
            Map[profileId] = b;
            Save();
            return true;
        }

        public void Clear()
        {
            map = new Dictionary<long, SparksBalance>();
            store?.Delete(Key);
        }

        void Save() => store?.Set(Key, JsonConvert.SerializeObject(Map));
    }

    // ---- Service ----

    /// <summary>
    /// Sparks of the playable profiles (read only: Sparks change only through the server's ledger). The cached value is
    /// shown first, then <see cref="Refresh"/> brings the server's; offline keeps the cached value and marks it
    /// (<see cref="IsOffline"/>). Refreshed when Home opens, when the app returns to the foreground and after a reward.
    /// </summary>
    public sealed class SparksService
    {
        public const int PageSize = 25;

        readonly ISparksApi api;
        readonly HashSet<long> offline = new HashSet<long>();
        readonly HashSet<long> failed = new HashSet<long>();
        readonly Dictionary<long, Task<SparksBalance>> running = new Dictionary<long, Task<SparksBalance>>();

        public SparksCache Cache { get; }

        /// <summary>A profile's balance (or its offline flag) changed: screens showing it update.</summary>
        public event Action<long> Changed;

        public SparksService(ISparksApi api, SparksCache cache)
        {
            this.api = api;
            Cache = cache;
        }

        public SparksBalance Cached(long profileId) => Cache.Get(profileId);

        /// <summary>The last refresh of this profile could not reach the server (the cached value is shown).</summary>
        public bool IsOffline(long profileId) => offline.Contains(profileId);

        /// <summary>
        /// The last refresh reached the server but it answered with an error (HTTP 4xx / 5xx): not "offline"; the cached
        /// value stays and My Sparks shows the error state with "Try again".
        /// </summary>
        public bool HasError(long profileId) => failed.Contains(profileId);

        /// <summary>
        /// GET /profiles/{id}/sparks → cache → <see cref="Changed"/>. Calls for the same profile while one runs share
        /// it. Never throws: offline / errors return null and keep the cached value.
        /// </summary>
        public Task<SparksBalance> Refresh(long profileId)
        {
            if (profileId <= 0) return Task.FromResult<SparksBalance>(null);
            if (running.TryGetValue(profileId, out var r)) return r;
            var run = DoRefresh(profileId);
            if (!run.IsCompleted) running[profileId] = run;
            return run;
        }

        async Task<SparksBalance> DoRefresh(long profileId)
        {
            try
            {
                var b = await api.GetSparks(profileId);
                if (b != null)
                {
                    if (b.profileId <= 0) b.profileId = profileId;
                    Cache.Put(b);
                }
                offline.Remove(profileId);
                failed.Remove(profileId);
                Changed?.Invoke(profileId);
                return b;
            }
            catch (ApiException e)
            {
                // Only a network failure (no connection / timeout: status 0) is "offline"; a server answer (4xx / 5xx) is
                // an error: the cached value stays, the offline note goes, "Try again" is offered.
                if (e.IsNetwork) { offline.Add(profileId); failed.Remove(profileId); }
                else { offline.Remove(profileId); failed.Add(profileId); }
                Changed?.Invoke(profileId);
                return null;
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogException(e);
                return null;
            }
            finally { running.Remove(profileId); }
        }

        /// <summary>The profiles of GET /me / login carry sparksBalance: take it into the cache.</summary>
        public void TakeFrom(IEnumerable<ProfileView> profiles)
        {
            if (profiles == null) return;
            foreach (var p in profiles)
                if (p?.sparksBalance != null && Cache.PutBalance(p.id, p.sparksBalance.Value)) Changed?.Invoke(p.id);
        }

        /// <summary>
        /// A reward answer carried the new balance (Daily Spin, Streak Bonus): cache it and tell the screens at once
        /// (a fresh GET follows).
        /// </summary>
        public void Accept(SparksBalance b)
        {
            if (b == null || b.profileId <= 0) return;
            Cache.Put(b);
            offline.Remove(b.profileId);
            failed.Remove(b.profileId);
            Changed?.Invoke(b.profileId);
        }

        /// <summary>One page of the history (throws ApiException: My Sparks shows "Try again").</summary>
        public Task<SparksHistoryPage> History(long profileId, int page) => api.GetSparksHistory(profileId, page, PageSize);

        /// <summary>Log out / account deleted: nothing of the old account stays.</summary>
        public void Clear()
        {
            Cache.Clear();
            offline.Clear();
            failed.Clear();
        }
    }

    /// <summary>The loaded history rows of My Sparks: pages appended in order, the same entry never twice.</summary>
    public sealed class SparksHistoryList
    {
        readonly List<SparksTransaction> items = new List<SparksTransaction>();
        readonly HashSet<long> ids = new HashSet<long>();

        public IReadOnlyList<SparksTransaction> Items => items;
        public int LoadedPages { get; private set; }
        public int Total { get; private set; }
        public bool Loaded => LoadedPages > 0;
        public bool IsEmpty => Loaded && items.Count == 0;

        /// <summary>"Load more": the server has more than what is shown.</summary>
        public bool HasMore => Loaded && items.Count < Total && lastPageCount > 0;

        public int NextPage => LoadedPages + 1;

        int lastPageCount;

        /// <summary>Adds a page; returns the new rows (to append without rebuilding the list).</summary>
        public List<SparksTransaction> Add(SparksHistoryPage page)
        {
            var added = new List<SparksTransaction>();
            if (page == null) return added;
            LoadedPages = Math.Max(LoadedPages, page.page > 0 ? page.page : LoadedPages + 1);
            Total = Math.Max(0, page.total);
            lastPageCount = page.items?.Count ?? 0;
            if (page.items != null)
                foreach (var t in page.items)
                    if (t != null && ids.Add(t.id)) { items.Add(t); added.Add(t); }
            return added;
        }

        public void Reset()
        {
            items.Clear();
            ids.Clear();
            LoadedPages = 0;
            Total = 0;
            lastPageCount = 0;
        }
    }
}
