using System;
using System.Threading.Tasks;
using SatsangSpark.Networking;

namespace SatsangSpark.Core
{
    public enum BootOutcome { UpdateRequired, LoggedIn, LoggedOut, Offline }

    public enum StartScreen { UpdateRequired, Offline, Language, Welcome, ProfileSetup, ParentHome, Mode, Home, ExploreHome, Login }

    /// <summary>
    /// Which screen follows the splash, login or email verification. First launch: Language → Welcome.
    /// Logged in: Profile setup (independent account without its profile) → Mode (profile has no mode yet) → Home.
    /// Profile comes before Mode because the mode belongs to the profile. A parent session without an active profile
    /// (the parent area: right after login, or a parent who left the children's profiles) opens "Who is playing?"
    /// (ParentHome); a parent session playing as a child follows the child's route (Mode → Home).
    /// Explore (startup flow): without an account session, an Explore profile on this device opens Explore Home, also
    /// offline (Explore lives on the device only). An account session always wins; an update is always required first.
    /// </summary>
    public static class StartRoute
    {
        public static StartScreen For(BootOutcome outcome, bool hasChosenLanguage, bool needsProfileSetup, bool needsMode,
            bool isParentArea = false, bool hasExploreProfile = false, bool loginAtStart = false)
        {
            switch (outcome)
            {
                case BootOutcome.UpdateRequired: return StartScreen.UpdateRequired;
                case BootOutcome.Offline: return hasExploreProfile ? StartScreen.ExploreHome : StartScreen.Offline;
                case BootOutcome.LoggedIn: return SignedIn(needsProfileSetup, needsMode, isParentArea);
                // loginAtStart: the last sign-in had "Remember me" off (LoginMemory), so the session ended with the app: Login.
                default: return hasExploreProfile ? StartScreen.ExploreHome : !hasChosenLanguage ? StartScreen.Language
                    : loginAtStart ? StartScreen.Login : StartScreen.Welcome;
            }
        }

        /// <summary>After login, email verification or a resumed session.</summary>
        public static StartScreen SignedIn(bool needsProfileSetup, bool needsMode, bool isParentArea = false) =>
            isParentArea ? StartScreen.ParentHome : needsProfileSetup ? StartScreen.ProfileSetup
            : needsMode ? StartScreen.Mode : StartScreen.Home;
    }

    public readonly struct BootResult
    {
        public readonly BootOutcome Outcome;
        public readonly AppConfig Config;   // null when Offline

        public BootResult(BootOutcome outcome, AppConfig config)
        {
            Outcome = outcome;
            Config = config;
        }
    }

    /// <summary>
    /// App start: fetch /meta/config, block if this build is older than minAppVersion, then try to resume the stored
    /// session. Any server or network failure ends in Offline (the "No internet / Try again" screen).
    /// </summary>
    public static class BootFlow
    {
        public static async Task<BootResult> Run(string appVersion, Func<Task<AppConfig>> getConfig, Func<Task<AuthResponse>> tryResume,
            Action<string> log = null)
        {
            AppConfig config;
            log?.Invoke("Step 1/3: GET /meta/config …");
            try { config = await getConfig(); }
            catch (ApiException e)
            {
                log?.Invoke($"Step 1/3 failed: {e.Status} {e.Code} – {e.Message} → Offline");
                return new BootResult(BootOutcome.Offline, null);
            }
            if (config == null)
            {
                log?.Invoke("Step 1/3 failed: empty config → Offline");
                return new BootResult(BootOutcome.Offline, null);
            }

            bool updateRequired = AuthService.IsUpdateRequired(appVersion, config.minAppVersion);
            log?.Invoke($"Step 2/3: version check: app {appVersion}, minimum {config.minAppVersion ?? "(none)"} → " +
                        (updateRequired ? "update required" : "OK"));
            if (updateRequired) return new BootResult(BootOutcome.UpdateRequired, config);

            log?.Invoke("Step 3/3: resume stored session …");
            try
            {
                var session = await tryResume();
                log?.Invoke(session != null ? "Step 3/3: session resumed → Home" : "Step 3/3: no stored session → Welcome");
                return new BootResult(session != null ? BootOutcome.LoggedIn : BootOutcome.LoggedOut, config);
            }
            catch (ApiException e)
            {
                log?.Invoke($"Step 3/3 failed: {e.Status} {e.Code} – {e.Message} → Offline");
                return new BootResult(BootOutcome.Offline, config);
            }
        }
    }
}
