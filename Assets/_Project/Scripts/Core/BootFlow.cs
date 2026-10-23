using System;
using System.Threading.Tasks;
using SatsangSpark.Networking;

namespace SatsangSpark.Core
{
    public enum BootOutcome { UpdateRequired, LoggedIn, LoggedOut, Offline }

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
        public static async Task<BootResult> Run(string appVersion, Func<Task<AppConfig>> getConfig, Func<Task<AuthResponse>> tryResume)
        {
            AppConfig config;
            try { config = await getConfig(); }
            catch (ApiException) { return new BootResult(BootOutcome.Offline, null); }
            if (config == null) return new BootResult(BootOutcome.Offline, null);

            if (AuthService.IsUpdateRequired(appVersion, config.minAppVersion))
                return new BootResult(BootOutcome.UpdateRequired, config);

            try
            {
                var session = await tryResume();
                return new BootResult(session != null ? BootOutcome.LoggedIn : BootOutcome.LoggedOut, config);
            }
            catch (ApiException) { return new BootResult(BootOutcome.Offline, config); }
        }
    }
}
