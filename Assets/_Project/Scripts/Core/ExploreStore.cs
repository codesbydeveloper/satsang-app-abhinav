using System;
using System.Globalization;
using Newtonsoft.Json;
using SatsangSpark.Localization;

namespace SatsangSpark.Core
{
    /// <summary>
    /// The Explore profile: someone trying the app without an account. Kept on this device only (nothing is sent to
    /// the server) and holds no personal data: a nickname (same format as a username, never checked with the server),
    /// one of the 16 avatars, the language, the path and when it was made. No email, birthday or real name.
    /// </summary>
    public sealed class ExploreProfile
    {
        public string nickname;
        public int avatarId;
        public string language;
        public string mode;
        public string createdAt;   // ISO 8601 UTC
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
    /// Moving Explore data into a new account at sign-up (startup flow decision, Oct 2026; changed 29 Oct 2026):
    ///   1. right after a successful login or email verification, <see cref="ExploreHandoverFlow.AfterSignIn"/> takes
    ///      the Explore data into memory (<see cref="Prepare"/>, only for an independent account without a profile)
    ///      and deletes the local Explore profile (<see cref="Complete"/>) in every case (AppServices.PendingExploreHandover);
    ///   2. Profile setup pre-fills the username with SuggestedUsername (live server check as usual) and selects AvatarId;
    ///      the Mode step pre-selects Mode (<see cref="ExploreHandoverFlow"/>);
    ///   3. once POST /me/profile succeeded (or the profile already existed) the hand-over in memory is dropped.
    /// Nothing is sent before the user has an account. A login to an existing account, or a parent account, simply
    /// deletes the Explore profile; the app never falls back to it (log out leads to Welcome).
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
        public static string SuggestedUsername(ExploreHandover h)
        {
            if (h == null) return null;
            var clean = UsernameRules.Clean(h.SuggestedUsername);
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
        /// After every successful login or sign-up on this device (decided 29 Oct 2026): the app must never fall back to
        /// an old Explore profile. A hand-over (an independent account that still has to set up its profile) takes the
        /// Explore data into memory for Profile setup; in every case the local Explore profile is deleted at once. So a
        /// restart opens Welcome (Remember me off) or Home (Remember me on), never Explore Home.
        /// </summary>
        /// <returns>The data to move into the new profile, or null.</returns>
        public static ExploreHandover AfterSignIn(IExploreHandover store, bool independentAccount, bool needsProfileSetup)
        {
            if (store == null) return null;
            var handover = independentAccount && needsProfileSetup ? store.Prepare() : null;
            store.Complete();
            return handover;
        }
    }

    /// <summary>The device store of the Explore profile (plain device storage: no personal data in it).</summary>
    public sealed class ExploreStore : IExploreHandover
    {
        public const string Key = "ss_explore_profile";

        readonly IKeyValueStore store;
        ExploreProfile current;
        bool loaded;

        /// <summary>Created, changed or deleted.</summary>
        public event Action Changed;

        public ExploreStore(IKeyValueStore store) { this.store = store; }

        /// <summary>The Explore profile on this device, or null.</summary>
        public ExploreProfile Current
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
        public ExploreProfile Create(string nickname, int avatarId, string language, DateTime utcNow, string mode = null)
        {
            var clean = UsernameRules.Clean(nickname);
            if (UsernameRules.Validate(clean) != null) throw new ArgumentException("Invalid nickname.", nameof(nickname));
            if (avatarId <= 0) throw new ArgumentException("Choose an avatar.", nameof(avatarId));
            Save(new ExploreProfile
            {
                nickname = clean,
                avatarId = avatarId,
                language = Loc.HasLanguage(language) ? language : Loc.English,
                mode = UserSettings.IsValidMode(mode) ? mode : UserSettings.Satsang,   // changeable in Explore Settings
                createdAt = utcNow.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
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

        void Save(ExploreProfile profile)
        {
            store.Set(Key, JsonConvert.SerializeObject(profile));
            current = profile;
            loaded = true;
            Changed?.Invoke();
        }

        ExploreProfile Load()
        {
            var json = store.Get(Key);
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                var p = JsonConvert.DeserializeObject<ExploreProfile>(json);
                return p != null && UsernameRules.Validate(p.nickname) == null && p.avatarId > 0 ? p : null;
            }
            catch (JsonException) { return null; }
        }
    }
}
