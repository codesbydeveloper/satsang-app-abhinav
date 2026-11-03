using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using SatsangSpark.Localization;

namespace SatsangSpark.Core
{
    /// <summary>
    /// The Explore record (client, 30 Oct 2026): someone trying the app without an account. Kept on this device only
    /// (nothing is sent before an account exists) and holds no personal data: a nickname (same format as a username,
    /// never checked with the server), one of the 16 avatars, the language, the path (<c>mode</c>, as in the API) and
    /// when it was made, plus what they earned and did while exploring. No email, birthday or real name.
    /// Every earned / bought / played / learned entry has its own unique transaction id, so the server imports each
    /// one exactly once (POST /me/explore-import) and verifies it; the server stays the final authority.
    /// Versioned (<see cref="CurrentVersion"/>); an older record (no version: the 29 Oct build) is upgraded on load.
    /// </summary>
    public sealed class ExploreProgress
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public string nickname;
        public int avatarId;
        public string language;
        public string mode;        // the path: "sanatan" | "satsang"
        public string createdAt;   // ISO 8601 UTC
        public List<ExploreSparks> sparks = new List<ExploreSparks>();
        public List<ExplorePurchase> purchases = new List<ExplorePurchase>();
        public List<ExploreScore> scores = new List<ExploreScore>();
        public List<ExploreStep> progress = new List<ExploreStep>();

        // Explore → account (set only after a sign-in on this device; ids only, nothing personal):
        /// <summary>The account this record is being imported into (POST /me/explore-import); retried until it succeeds.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public long? importAccountId;
        /// <summary>The parent's child receiving it (null: an independent account's own profile).</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public long? importProfileId;
        /// <summary>A parent who answered "No" to "Use your Explore progress for your first child?": not asked again, and
        /// the record stays on the device until they leave Explore.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public long? declinedAccountId;

        /// <summary>Anything earned, bought, played or learned that the server has not imported yet.</summary>
        [JsonIgnore]
        public bool HasActivity => sparks.Count + purchases.Count + scores.Count + progress.Count > 0;
    }

    /// <summary>Sparks earned while exploring (Milestone 2 writes these; the server credits them after verification).</summary>
    public sealed class ExploreSparks
    {
        public string txId;
        public int amount;      // > 0
        public string reason;   // a code such as "quiz_correct" (never free text)
        public string at;       // ISO 8601 UTC
    }

    /// <summary>A Dress Up item bought with Explore Sparks (Milestone 2).</summary>
    public sealed class ExplorePurchase
    {
        public string txId;
        public string itemId;
        public int sparks;      // the price paid (≥ 0)
        public string at;
    }

    /// <summary>A game score (Milestone 3: quizzes, puzzles, Bhakti Blast); re-verified on import.</summary>
    public sealed class ExploreScore
    {
        public string txId;
        public string game;     // a code such as "quiz", "jigsaw", "bhakti_blast"
        public string itemId;   // which quiz / puzzle / level (optional)
        public int score;       // ≥ 0
        public string at;
    }

    /// <summary>Learn / Quiz progress (Milestone 3): an item finished or advanced.</summary>
    public sealed class ExploreStep
    {
        public string txId;
        public string area;     // a code such as "learn", "quiz"
        public string itemId;
        public int value;       // e.g. percent or stars (≥ 0)
        public string at;
    }

    /// <summary>
    /// How Milestone 2–3 features record Explore activity: one entry per event, each with a new transaction id.
    /// Every call returns the transaction id, or null when nothing was recorded (no Explore profile, an invalid value,
    /// or the list is full). reason / game / area / itemId are short lowercase codes, never free text.
    /// </summary>
    public interface IExploreProgressWriter
    {
        string AddSparks(int amount, string reason, DateTime utcNow);
        string AddPurchase(string itemId, int sparks, DateTime utcNow);
        string AddScore(string game, string itemId, int score, DateTime utcNow);
        string AddProgress(string area, string itemId, int value, DateTime utcNow);
    }

    /// <summary>Rules for Explore activity entries (tests: ClientOct30Tests).</summary>
    public static class ExploreProgressRules
    {
        /// <summary>At most this many entries per list on the device (the record stays small; the server has the same cap).</summary>
        public const int MaxPerList = 500;
        public const int MaxAmount = 100000;

        static readonly Regex Code = new Regex("^[a-z0-9][a-z0-9_.-]{0,39}$");

        /// <summary>A short lowercase code (reason, game, area, item id): never a name or other free text.</summary>
        public static bool IsCode(string value) => value != null && Code.IsMatch(value);

        /// <summary>A new unique transaction id (UUID v4, 36 characters).</summary>
        public static string NewTransactionId() => Guid.NewGuid().ToString("D");

        public static string Timestamp(DateTime utcNow) =>
            utcNow.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

        /// <summary>Brings an older record up to <see cref="ExploreProgress.CurrentVersion"/> (missing lists → empty).</summary>
        public static ExploreProgress Upgrade(ExploreProgress p)
        {
            if (p == null) return null;
            p.sparks = p.sparks ?? new List<ExploreSparks>();
            p.purchases = p.purchases ?? new List<ExplorePurchase>();
            p.scores = p.scores ?? new List<ExploreScore>();
            p.progress = p.progress ?? new List<ExploreStep>();
            if (p.version < ExploreProgress.CurrentVersion) p.version = ExploreProgress.CurrentVersion;
            return p;
        }
    }

    /// <summary>What an Explore user brings into a new account (see <see cref="IExploreHandover"/>).</summary>
    public sealed class ExploreHandover
    {
        public string SuggestedUsername;   // the nickname; still checked with the server in Profile setup
        public int AvatarId;
        public string Language;
        public string Mode;
    }

    /// <summary>
    /// Moving Explore data into a new account (client, 30 Oct 2026: Sign Up from Explore must not start over):
    ///   1. right after a successful login or email verification, <see cref="ExploreHandoverFlow.AfterSignIn"/> decides:
    ///      an independent account without a profile takes the Explore data (<see cref="Prepare"/>); a parent without
    ///      children is offered it for the first child; both keep the local record. A login to an existing account
    ///      deletes it (<see cref="Complete"/>), unless it is waiting to be imported or a parent chose to keep it;
    ///   2. Profile setup pre-fills the username with SuggestedUsername (live-checked, editable) and skips Avatar and
    ///      Path (the Explore ones are used); Add child pre-fills nickname, avatar and path;
    ///   3. once the profile exists, POST /me/explore-import uploads it (<see cref="ExploreImporter"/>); the local
    ///      record is deleted only after that succeeded, otherwise it is retried on the next launch.
    /// Nothing is sent before the user has an account.
    /// </summary>
    public interface IExploreHandover
    {
        ExploreHandover Prepare();
        void Complete();
    }

    /// <summary>Pure hand-over rules used by Profile setup and the Mode step (tests: StartupFlowTests).</summary>
    public static class ExploreHandoverFlow
    {
        /// <summary>The nickname as the username to suggest, if it still follows the username rules (else empty field).</summary>
        public static string SuggestedUsername(ExploreHandover h) => h == null ? null : SuggestedUsername(h.SuggestedUsername);

        /// <summary>Sign Up step 2 (before the account exists): the Explore nickname on this device, if it is a valid username.</summary>
        public static string SuggestedUsername(string nickname)
        {
            if (string.IsNullOrEmpty(nickname)) return null;
            var clean = UsernameRules.Clean(nickname);
            return UsernameRules.Validate(clean) == null ? clean : null;
        }

        /// <summary>The Explore avatar, once the avatar list has it, unless the user already picked one.</summary>
        public static int? AvatarToSelect(ExploreHandover h, System.Collections.Generic.ICollection<int> available, int? current)
        {
            if (h == null || current.HasValue || h.AvatarId <= 0) return null;
            return available != null && available.Contains(h.AvatarId) ? h.AvatarId : (int?)null;
        }

        /// <summary>The path to pre-select on the Mode step: the profile's own, else the Explore path.</summary>
        public static string ModeToSelect(string current, ExploreHandover h) =>
            current ?? (h != null && UserSettings.IsValidMode(h.Mode) ? h.Mode : null);

        /// <summary>The Explore language to give the new account, when it differs from the current one.</summary>
        public static string LanguageToApply(ExploreHandover h, string current) =>
            h != null && Loc.HasLanguage(h.Language) && h.Language != current ? h.Language : null;

        /// <summary>The profile exists now: the local Explore profile is deleted (once).</summary>
        public static void Finish(IExploreHandover store, ExploreHandover h)
        {
            if (h != null) store?.Complete();
        }

        /// <summary>
        /// After every successful login or sign-up on this device. Kept (never deleted here):
        ///   - an independent account that still has to set up its profile: the hand-over is returned (Profile setup);
        ///   - a parent account without children: offered for the first child (<see cref="OfferToParent"/>);
        ///   - a record waiting to be imported (any account: it is retried), or one a parent chose to keep.
        /// Otherwise (a login to an existing account) the Explore record is deleted at once, as decided on 29 Oct 2026.
        /// </summary>
        /// <returns>The data to move into the new profile, or null.</returns>
        public static ExploreHandover AfterSignIn(ExploreStore store, long? accountId, bool independentAccount,
            bool needsProfileSetup, bool parentWithoutChildren)
        {
            var p = store?.Current;
            if (p == null) return null;
            if (independentAccount && needsProfileSetup) return store.Prepare();
            if (p.importAccountId != null) return null;                                   // waiting to be imported
            if (!independentAccount && (parentWithoutChildren || (accountId.HasValue && p.declinedAccountId == accountId))) return null;
            store.Complete();
            return null;
        }

        /// <summary>"Use your Explore progress for your first child?": a parent with no children yet, an Explore record
        /// on the device that is not being imported, and no "No" from this account before.</summary>
        public static bool OfferToParent(ExploreProgress p, long? accountId, int children) =>
            p != null && accountId.HasValue && children == 0 && p.importAccountId == null && p.declinedAccountId != accountId;
    }

    /// <summary>The device store of the Explore profile (plain device storage: no personal data in it).</summary>
    public sealed class ExploreStore : IExploreHandover, IExploreProgressWriter
    {
        public const string Key = "ss_explore_profile";

        readonly IKeyValueStore store;
        ExploreProgress current;
        bool loaded;

        /// <summary>Created, changed or deleted.</summary>
        public event Action Changed;

        public ExploreStore(IKeyValueStore store) { this.store = store; }

        /// <summary>The Explore profile on this device, or null.</summary>
        public ExploreProgress Current
        {
            get
            {
                if (!loaded)
                {
                    current = Load();
                    loaded = true;
                }
                return current;
            }
        }

        public bool Exists => Current != null;

        /// <summary>Saves a new Explore profile. The nickname follows the username rules (checked on the device only);
        /// <paramref name="mode"/> is the path chosen in Explore setup (Satsang when missing).</summary>
        public ExploreProgress Create(string nickname, int avatarId, string language, DateTime utcNow, string mode = null)
        {
            var clean = UsernameRules.Clean(nickname);
            if (UsernameRules.Validate(clean) != null) throw new ArgumentException("Invalid nickname.", nameof(nickname));
            if (avatarId <= 0) throw new ArgumentException("Choose an avatar.", nameof(avatarId));
            Save(new ExploreProgress
            {
                nickname = clean,
                avatarId = avatarId,
                language = Loc.HasLanguage(language) ? language : Loc.English,
                mode = UserSettings.IsValidMode(mode) ? mode : UserSettings.Satsang,   // changeable in Explore Settings
                createdAt = ExploreProgressRules.Timestamp(utcNow),
            });
            return current;
        }

        public void SetMode(string mode)
        {
            if (Current == null || !UserSettings.IsValidMode(mode) || Current.mode == mode) return;
            Current.mode = mode;
            Save(Current);
        }

        public void SetLanguage(string language)
        {
            if (Current == null || !Loc.HasLanguage(language) || Current.language == language) return;
            Current.language = language;
            Save(Current);
        }

        /// <summary>"Leave Explore mode": everything of the Explore profile is deleted from this device.</summary>
        public void Clear()
        {
            store.Delete(Key);
            current = null;
            loaded = true;
            Changed?.Invoke();
        }

        public ExploreHandover Prepare()
        {
            var p = Current;
            if (p == null) return null;
            return new ExploreHandover { SuggestedUsername = p.nickname, AvatarId = p.avatarId, Language = p.language, Mode = p.mode };
        }

        public void Complete() => Clear();

        /// <summary>The import target, stored before anything is sent (so a failed import is retried on the next launch).</summary>
        public void MarkImport(long accountId, long? profileId)
        {
            var p = Current;
            if (p == null || (p.importAccountId == accountId && p.importProfileId == profileId)) return;
            p.importAccountId = accountId;
            p.importProfileId = profileId;
            Save(p);
        }

        /// <summary>The server refused the import for good: a plain Explore record again.</summary>
        public void ClearImport()
        {
            var p = Current;
            if (p == null || (p.importAccountId == null && p.importProfileId == null)) return;
            p.importAccountId = null;
            p.importProfileId = null;
            Save(p);
        }

        /// <summary>A parent said "No" to using it for the first child: kept on the device, not asked again.</summary>
        public void DeclineFor(long accountId)
        {
            var p = Current;
            if (p == null || p.declinedAccountId == accountId) return;
            p.declinedAccountId = accountId;
            Save(p);
        }

        // ---- Activity (Milestone 2–3 features call these through IExploreProgressWriter) ----

        public string AddSparks(int amount, string reason, DateTime utcNow)
        {
            if (amount <= 0 || amount > ExploreProgressRules.MaxAmount || !ExploreProgressRules.IsCode(reason)) return null;
            return Append(p => p.sparks, id => new ExploreSparks { txId = id, amount = amount, reason = reason, at = ExploreProgressRules.Timestamp(utcNow) });
        }

        public string AddPurchase(string itemId, int sparks, DateTime utcNow)
        {
            if (sparks < 0 || sparks > ExploreProgressRules.MaxAmount || !ExploreProgressRules.IsCode(itemId)) return null;
            return Append(p => p.purchases, id => new ExplorePurchase { txId = id, itemId = itemId, sparks = sparks, at = ExploreProgressRules.Timestamp(utcNow) });
        }

        public string AddScore(string game, string itemId, int score, DateTime utcNow)
        {
            if (score < 0 || !ExploreProgressRules.IsCode(game) || (itemId != null && !ExploreProgressRules.IsCode(itemId))) return null;
            return Append(p => p.scores, id => new ExploreScore { txId = id, game = game, itemId = itemId, score = score, at = ExploreProgressRules.Timestamp(utcNow) });
        }

        public string AddProgress(string area, string itemId, int value, DateTime utcNow)
        {
            if (value < 0 || !ExploreProgressRules.IsCode(area) || !ExploreProgressRules.IsCode(itemId)) return null;
            return Append(p => p.progress, id => new ExploreStep { txId = id, area = area, itemId = itemId, value = value, at = ExploreProgressRules.Timestamp(utcNow) });
        }

        string Append<T>(Func<ExploreProgress, List<T>> list, Func<string, T> make)
        {
            var p = Current;
            if (p == null || list(p).Count >= ExploreProgressRules.MaxPerList) return null;
            var id = ExploreProgressRules.NewTransactionId();
            list(p).Add(make(id));
            Save(p);
            return id;
        }

        void Save(ExploreProgress profile)
        {
            store.Set(Key, JsonConvert.SerializeObject(profile));
            current = profile;
            loaded = true;
            Changed?.Invoke();
        }

        ExploreProgress Load()
        {
            var json = store.Get(Key);
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                var p = JsonConvert.DeserializeObject<ExploreProgress>(json);
                if (p == null || UsernameRules.Validate(p.nickname) != null || p.avatarId <= 0) return null;
                return ExploreProgressRules.Upgrade(p);
            }
            catch (JsonException) { return null; }
        }
    }
}
