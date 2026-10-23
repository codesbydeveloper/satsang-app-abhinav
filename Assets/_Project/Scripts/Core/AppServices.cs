using System;
using SatsangSpark.Networking;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;

namespace SatsangSpark.Core
{
    /// <summary>The app-wide services, created once by AppBootstrap and handed to every screen.</summary>
    public sealed class AppServices
    {
        public ApiClient Api { get; }
        public AuthService Auth { get; }
        public AppShell Shell { get; }
        public ScreenManager Screens { get; internal set; }

        /// <summary>Language and mode (Sanatan / Satsang): read and change them only through this.</summary>
        public UserSettings Settings { get; }

        /// <summary>Runs the start-up flow again (config, version check, resume) from the splash screen.</summary>
        public Action Restart { get; }

        /// <summary>Store page for the "Please update" button; null when not known yet (iOS before App Store Connect).</summary>
        public string StoreUrl { get; }

        public AppServices(ApiClient api, AuthService auth, AppShell shell, UserSettings settings, Action restart, string storeUrl)
        {
            Api = api;
            Auth = auth;
            Shell = shell;
            Settings = settings;
            Restart = restart;
            StoreUrl = storeUrl;
        }

        /// <summary>Opens the first screen for a start route as the new root (no Back to the splash).</summary>
        public void ShowStart(StartScreen start, BootResult boot = default)
        {
            AppScreen screen;
            switch (start)
            {
                case StartScreen.UpdateRequired: screen = new UpdateRequiredScreen(UnityEngine.Application.version, boot.Config?.minAppVersion); break;
                case StartScreen.Language: screen = new LanguageScreen(firstLaunch: true); break;
                case StartScreen.Welcome: screen = new WelcomeScreen(); break;
                case StartScreen.Mode: screen = new ModeScreen(onboarding: true); break;
                case StartScreen.Home: screen = new HomeScreen(); break;
                default: screen = new OfflineScreen(); break;
            }
            Screens.ResetTo(screen);
        }

        /// <summary>After login / registration (Part 5): Mode if the profile has none yet, else Home.</summary>
        public void ShowSignedInStart() => ShowStart(StartRoute.AfterLogin(Settings.NeedsMode));
    }
}
