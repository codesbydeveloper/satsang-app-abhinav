using System;
using System.Linq;
using System.Threading.Tasks;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;

namespace SatsangSpark.Core
{
    public enum SaveResult
    {
        Saved,          // stored on the server
        SavedOnDevice,  // no connection: kept on this device, sent on the next start (SyncPending)
        NoProfile,      // no active playable profile (logged out, or a parent in parent mode)
    }

    /// <summary>
    /// The user's languages and mode (Sanatan / Satsang). Screens and the Settings screen change them only here.
    /// App language (menus, buttons, settings, account setup; <see cref="Language"/>; rule since 9 Dec 2026): PER PLAYABLE
    /// PROFILE, with the device remembering the last one used. Stored in three places: the device (<see cref="LanguageKey"/>,
    /// plain prefs: the language on screen now, also before login and at the next start), the account (PATCH /me: the
    /// parent area's / a new child's default) and each profile (PATCH /profiles/{id} language). Switching player loads
    /// that profile's language (<see cref="ApplyActiveLanguage"/>); the parent area ("Who is playing?") keeps the last one
    /// used. A choice not yet on the server waits on the device (<see cref="PendingProfileLanguagePrefix"/> + id) and wins
    /// over the server value until it is sent.
    /// Content language (questions, games, PDFs, learning content; client, 3 Nov 2026; <see cref="ContentLanguage"/>):
    /// the active profile's own setting (PATCH /profiles/{id} contentLanguage); changing it never changes the menus.
    /// Mode: belongs to the active profile (PATCH /profiles/{id}).
    /// All are written on the device first, so a missing connection never loses the choice.
    /// </summary>
    public sealed class UserSettings
    {
        public const string Sanatan = "sanatan";
        public const string Satsang = "satsang";

        public const string LanguageKey = "ss_lang";
        public const string PendingLanguageKey = "ss_pending_lang";
        public const string PendingProfileLanguagePrefix = "ss_pending_lang_";
        public const string PendingModePrefix = "ss_pending_mode_";
        public const string PendingContentLanguagePrefix = "ss_pending_content_lang_";

        readonly IKeyValueStore store;
        readonly IAccountApi account;

        public event Action ModeChanged;

        /// <summary>The active profile's content language changed (not the menus: those follow Loc.LanguageChanged).</summary>
        public event Action ContentLanguageChanged;

        /// <summary>A language was chosen and saved on the device (the Explore profile follows it).</summary>
        public event Action<string> LanguageSaved;

        public UserSettings(IKeyValueStore store, IAccountApi account)
        {
            this.store = store;
            this.account = account;
        }

        public static bool IsValidMode(string mode) => mode == Sanatan || mode == Satsang;

        // ---- Language ----

        /// <summary>False on first launch: the Language screen is shown before Welcome.</summary>
        public bool HasChosenLanguage => Loc.HasLanguage(store.Get(LanguageKey));

        public string Language => Loc.Language;

        /// <summary>At start-up: switch Loc to the language saved on this device (if any).</summary>
        public void ApplySavedLanguage()
        {
            var saved = store.Get(LanguageKey);
            if (Loc.HasLanguage(saved)) Loc.SetLanguage(saved);
        }

        /// <summary>
        /// After resuming a session on a device without a saved language (e.g. a reinstall): use the account's language.
        /// </summary>
        public void AdoptAccountLanguage()
        {
            if (HasChosenLanguage) return;
            var lang = account.Current?.account?.language;
            if (!Loc.HasLanguage(lang)) return;
            store.Set(LanguageKey, lang);
            Loc.SetLanguage(lang);
        }

        /// <summary>
        /// Saves the app language on the device and switches the UI at once (before the first await; every screen follows
        /// Loc.LanguageChanged). When logged in it also goes to the account and to a profile: <paramref name="profileId"/>
        /// (a parent's Settings opened while that child played), else the active profile. The cached profile shows it at
        /// once; the server calls finish in the background and wait on the device while offline or not allowed yet.
        /// </summary>
        public Task SetLanguage(string language, long? profileId = null)
        {
            if (!Loc.HasLanguage(language)) throw new ArgumentException($"Unknown language '{language}'.", nameof(language));
            store.Set(LanguageKey, language);
            Loc.SetLanguage(language);
            LanguageSaved?.Invoke(language);
            if (account.Current == null) return Task.CompletedTask;
            store.Set(PendingLanguageKey, language);
            var target = ProfileById(profileId ?? ActiveProfile?.id);
            if (target != null)
            {
                store.Set(PendingProfileLanguagePrefix + target.id, language);
                target.language = language;   // Who is playing?, Edit child and the next switch see it at once
            }
            return SyncLanguage();
        }

        ProfileView ProfileById(long? id) =>
            id == null ? null : account.Current?.profiles?.FirstOrDefault(p => p.id == id.Value);

        /// <summary>A profile's app language: a not-yet-synced choice on this device wins over the server value.</summary>
        public string AppLanguageOf(ProfileView profile)
        {
            if (profile == null) return null;
            var pending = store.Get(PendingProfileLanguagePrefix + profile.id);
            return Loc.HasLanguage(pending) ? pending : profile.language;
        }

        /// <summary>
        /// Who is playing changed (AppServices.SwitchTo): a profile shows its own app language; the parent area ("Who is
        /// playing?", no active profile) keeps the language used last, never the account's or English by default.
        /// </summary>
        public void ApplyActiveLanguage()
        {
            var profile = ActiveProfile;
            if (profile != null) ApplyLanguageOf(AppLanguageOf(profile));
        }

        /// <summary>The parent saved a child's app language in Edit child: an older choice waiting on this device is dropped.</summary>
        public void ForgetPendingLanguage(long profileId) => store.Delete(PendingProfileLanguagePrefix + profileId);

        /// <summary>Sends app languages waiting on this device (account, then profiles). False while any still waits.</summary>
        public async Task<bool> SyncLanguage()
        {
            if (account.Current == null) return true;
            // A parent's settings change only in the parent area (server: 403 PARENT_MODE_REQUIRED / PIN_REQUIRED from a
            // child's session): keep the choices queued until the parent area is active again.
            if (IsParent && ActiveProfile != null) return false;
            if (IsChildSession) return false;   // only the parent changes a child's languages (403 CHILD_SESSION_FORBIDDEN)
            bool done = true;
            var lang = store.Get(PendingLanguageKey);
            if (lang != null)
            {
                try
                {
                    await account.UpdateAccount(new AccountPatch { language = lang });
                    if (store.Get(PendingLanguageKey) == lang) store.Delete(PendingLanguageKey);
                }
                catch (ApiException e) when (WaitsForLater(e)) { done = false; }
                catch (ApiException e)
                {
                    store.Delete(PendingLanguageKey);   // rejected by the server: retrying would not help
                    Debug.LogWarning($"UserSettings: language not saved on the server: {e.Code} {e.Message}");
                    done = false;
                }
            }
            foreach (var profile in (account.Current?.profiles ?? new System.Collections.Generic.List<ProfileView>()).ToList())
            {
                var key = PendingProfileLanguagePrefix + profile.id;
                var language = store.Get(key);
                if (language == null) continue;
                try
                {
                    var updated = await account.UpdateProfile(profile.id, new ProfilePatch { language = language });
                    if (updated != null) updated.language = language;
                    var cached = ProfileById(profile.id);
                    if (cached != null) cached.language = language;
                    if (store.Get(key) == language) store.Delete(key);
                }
                catch (ApiException e) when (WaitsForLater(e)) { done = false; }
                catch (ApiException e)
                {
                    store.Delete(key);
                    Debug.LogWarning($"UserSettings: a profile's language not saved on the server: {e.Code} {e.Message}");
                    done = false;
                }
            }
            return done;
        }

        /// <summary>Offline, a server error, or a child's session (the parent area is needed): sent again later.</summary>
        static bool WaitsForLater(ApiException e) =>
            IsRetryable(e) || e.Code == "PARENT_MODE_REQUIRED" || e.Code == "PIN_REQUIRED";

        // ---- Mode ----

        public ProfileView ActiveProfile
        {
            get
            {
                var session = account.Current;
                if (session?.activeProfileId == null || session.profiles == null) return null;
                return session.profiles.FirstOrDefault(p => p.id == session.activeProfileId.Value);
            }
        }

        /// <summary>The active profile's mode: a not-yet-synced choice on this device wins over the server value.</summary>
        public string Mode
        {
            get
            {
                var profile = ActiveProfile;
                if (profile == null) return null;
                var pending = store.Get(PendingModePrefix + profile.id);
                return IsValidMode(pending) ? pending : (IsValidMode(profile.mode) ? profile.mode : null);
            }
        }

        /// <summary>
        /// Logged in but no playable profile yet: an adult without their own profile, or a parent without any child
        /// profile. Profile setup (Part 6) comes first.
        /// </summary>
        public bool NeedsProfileSetup
        {
            get
            {
                var session = account.Current;
                return session != null && !IsChildSession && (session.profiles == null || session.profiles.Count == 0);
            }
        }

        /// <summary>A parent account (adds child profiles; no playable profile of its own).</summary>
        public bool IsParent => account.Current?.account?.accountType == "parent";

        /// <summary>
        /// A child logged in with its own username + password (28 Dec 2026): exactly one profile, no parent area, no
        /// account settings (<see cref="ChildSession"/>). A child playing on a parent's device is a parent session.
        /// </summary>
        public bool IsChildSession => ChildSession.Is(account.Current);

        /// <summary>A parent session with no active child profile: "Who is playing?" / the parent area.</summary>
        public bool IsInParentArea => IsParent && ActiveProfile == null;

        /// <summary>The active profile's id when it is a child profile (daily time is tracked for these only).</summary>
        public long? ActiveChildId => ActiveProfile is { isChild: true } p ? p.id : (long?)null;

        /// <summary>
        /// Logged in with a playable profile that has no mode yet: show the Mode screen before Home. Never for a parent's
        /// child, also not in the child's own session: only the parent sets a child's path (Edit child, behind the PIN).
        /// </summary>
        public bool NeedsMode => ActiveProfile != null && Mode == null && !IsParent && !IsChildSession;

        /// <summary>Shows <paramref name="language"/> and remembers it on the device (nothing is sent to the server).</summary>
        public void ApplyLanguageOf(string language)
        {
            if (!Loc.HasLanguage(language)) return;
            store.Set(LanguageKey, language);
            if (Loc.Language != language) Loc.SetLanguage(language);
        }

        /// <summary>
        /// Saves the mode for the active profile. Network or server (5xx) errors keep it on the device
        /// (SavedOnDevice); a 4xx rejection throws ApiException and nothing is kept.
        /// </summary>
        public async Task<SaveResult> SetMode(string mode)
        {
            if (!IsValidMode(mode)) throw new ArgumentException($"Unknown mode '{mode}'.", nameof(mode));
            var profile = ActiveProfile;
            if (profile == null) return SaveResult.NoProfile;

            store.Set(PendingModePrefix + profile.id, mode);
            ModeChanged?.Invoke();
            return await SyncMode(profile.id, throwOnReject: true) ? SaveResult.Saved : SaveResult.SavedOnDevice;
        }

        async Task<bool> SyncMode(long profileId, bool throwOnReject)
        {
            var key = PendingModePrefix + profileId;
            var mode = store.Get(key);
            if (mode == null) return true;
            if (IsChildSession) return false;   // the parent sets it: nothing is sent from the child's own session
            try
            {
                await account.UpdateProfile(profileId, new ProfilePatch { mode = mode });
                if (store.Get(key) == mode) store.Delete(key);
                return true;
            }
            catch (ApiException e) when (IsRetryable(e)) { return false; }
            catch (ApiException e)
            {
                store.Delete(key);
                ModeChanged?.Invoke();
                if (throwOnReject) throw;
                Debug.LogWarning($"UserSettings: mode not saved on the server: {e.Code} {e.Message}");
                return false;
            }
        }

        // ---- Content language (questions, games, PDFs, learning content) ----

        /// <summary>A profile's content language: its own, else (older profiles / servers) its app language, else English.</summary>
        public static string ContentLanguageOf(ProfileView profile) =>
            IsValidLanguage(profile?.contentLanguage) ? profile.contentLanguage
            : IsValidLanguage(profile?.language) ? profile.language : "en";

        public static bool IsValidLanguage(string language) => language == "en" || language == "gu";

        /// <summary>
        /// The active profile's content language: a not-yet-synced choice on this device wins over the server value.
        /// No active profile (logged out, Explore, parent area): the app language.
        /// </summary>
        public string ContentLanguage
        {
            get
            {
                var profile = ActiveProfile;
                if (profile == null) return Language;
                var pending = store.Get(PendingContentLanguagePrefix + profile.id);
                return IsValidLanguage(pending) ? pending : ContentLanguageOf(profile);
            }
        }

        /// <summary>
        /// Saves the active profile's content language (Settings). The menus stay in the app language. An unknown
        /// language ("en" / "gu" only) throws <see cref="ArgumentException"/> at once, the same as
        /// <see cref="SetLanguage"/>. Network or server (5xx) errors keep it on the device (SavedOnDevice); a 4xx
        /// rejection throws ApiException and nothing is kept.
        /// </summary>
        public Task<SaveResult> SetContentLanguage(string language)
        {
            // Before the async method, so callers (and tests) see the exception immediately, as with SetLanguage.
            if (!IsValidLanguage(language)) throw new ArgumentException($"Unknown language '{language}'.", nameof(language));
            return SaveContentLanguage(language);
        }

        async Task<SaveResult> SaveContentLanguage(string language)
        {
            var profile = ActiveProfile;
            if (profile == null) return SaveResult.NoProfile;

            store.Set(PendingContentLanguagePrefix + profile.id, language);
            ContentLanguageChanged?.Invoke();
            return await SyncContentLanguage(profile.id, throwOnReject: true) ? SaveResult.Saved : SaveResult.SavedOnDevice;
        }

        async Task<bool> SyncContentLanguage(long profileId, bool throwOnReject)
        {
            var key = PendingContentLanguagePrefix + profileId;
            var language = store.Get(key);
            if (language == null) return true;
            if (IsChildSession) return false;   // the parent sets it: nothing is sent from the child's own session
            try
            {
                var updated = await account.UpdateProfile(profileId, new ProfilePatch { contentLanguage = language });
                var profile = account.Current?.profiles?.FirstOrDefault(p => p.id == profileId);
                if (profile != null) profile.contentLanguage = updated?.contentLanguage ?? language;
                if (store.Get(key) == language) store.Delete(key);
                return true;
            }
            catch (ApiException e) when (IsRetryable(e)) { return false; }
            catch (ApiException e)
            {
                store.Delete(key);
                ContentLanguageChanged?.Invoke();
                if (throwOnReject) throw;
                Debug.LogWarning($"UserSettings: content language not saved on the server: {e.Code} {e.Message}");
                return false;
            }
        }

        // ---- Country / region ----

        /// <summary>The active profile's country (ISO code), or null (none yet, or no active profile).</summary>
        public string Country => Countries.IsValid(ActiveProfile?.country) ? ActiveProfile.country : null;

        /// <summary>
        /// Changes the active profile's country (Settings, independent accounts) with PATCH /profiles/{id}. Online only:
        /// the country is private, so it is never queued in the device's plain storage; an ApiException (offline too)
        /// reaches the caller, which keeps the old value.
        /// </summary>
        public async Task<SaveResult> SetCountry(string country)
        {
            if (!Countries.IsValid(country)) throw new ArgumentException("Unknown country code.", nameof(country));
            var profile = ActiveProfile;
            if (profile == null) return SaveResult.NoProfile;
            await account.UpdateProfile(profile.id, new ProfilePatch { country = country });
            return SaveResult.Saved;
        }

        /// <summary>
        /// The account was deleted: choices still waiting to be sent for it are dropped. The device language stays (it
        /// is a device setting, not personal data), so the farewell and Welcome screens keep the user's language.
        /// </summary>
        public void ForgetAccount()
        {
            store.Delete(PendingLanguageKey);
            foreach (var p in account.Current?.profiles ?? Enumerable.Empty<ProfileView>())
            {
                store.Delete(PendingModePrefix + p.id);
                store.Delete(PendingContentLanguagePrefix + p.id);
                store.Delete(PendingProfileLanguagePrefix + p.id);
            }
        }

        /// <summary>Sends choices that were saved while offline. Called after the session is resumed at start-up.</summary>
        public async Task SyncPending()
        {
            if (account.Current == null) return;
            await SyncLanguage();
            var profile = ActiveProfile;
            if (profile != null) await SyncMode(profile.id, throwOnReject: false);
            if (profile != null) await SyncContentLanguage(profile.id, throwOnReject: false);
        }

        static bool IsRetryable(ApiException e) => e.IsNetwork || e.Status >= 500;
    }
}
