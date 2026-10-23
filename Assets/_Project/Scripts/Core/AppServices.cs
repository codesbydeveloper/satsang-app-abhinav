using System;
using SatsangSpark.Networking;
using SatsangSpark.UI;

namespace SatsangSpark.Core
{
    /// <summary>The app-wide services, created once by AppBootstrap and handed to every screen.</summary>
    public sealed class AppServices
    {
        public ApiClient Api { get; }
        public AuthService Auth { get; }
        public AppShell Shell { get; }
        public ScreenManager Screens { get; internal set; }

        /// <summary>Runs the start-up flow again (config, version check, resume) from the splash screen.</summary>
        public Action Restart { get; }

        /// <summary>Store page for the "Please update" button; null when not known yet (iOS before App Store Connect).</summary>
        public string StoreUrl { get; }

        public AppServices(ApiClient api, AuthService auth, AppShell shell, Action restart, string storeUrl)
        {
            Api = api;
            Auth = auth;
            Shell = shell;
            Restart = restart;
            StoreUrl = storeUrl;
        }
    }
}
