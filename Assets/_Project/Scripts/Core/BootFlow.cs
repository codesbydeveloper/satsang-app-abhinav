using System;
using System.Threading.Tasks;
using SatsangSpark.Networking;

namespace SatsangSpark.Core
{
    public enum BootOutcome { UpdateRequired, LoggedIn, LoggedOut, Offline }

    public enum StartScreen { UpdateRequired, Offline, Language, Welcome, Mode, Home }

    /// <summary>
    /// Which screen follows the splash. First launch: Language → Welcome. Logged in: Mode (if the profile has none yet)
    /// → Home. Logged out with a saved language: Welcome.
    /// </summary>
    public static class StartRoute
    {
        public static StartScreen For(BootOutcome outcome, bool hasChosenLanguage, bool needsMode)
        {
            switch (outcome)
            {
                case BootOutcome.UpdateRequired: return StartScreen.UpdateRequired;
                case BootOutcome.Offline: return StartScreen.Offline;
                case BootOutcome.LoggedIn: return needsMode ? StartScreen.Mode : StartScreen.Home;
                default: return hasChosenLanguage ? StartScreen.Welcome : StartScreen.Language;
            }
        }

        /// <summary>After login / registration (Part 5): Mode if the active profile has none yet, else Home.</summary>
        public static StartScreen AfterLogin(bool needsMode) => needsMode ? StartScreen.Mode : StartScreen.Home;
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
