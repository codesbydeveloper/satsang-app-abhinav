using System;
using System.Linq;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Placeholder for the Home tab (Milestone 2). Shows who is logged in and the chosen path, and opens the Mode and
    /// Language screens for testing until the Settings screen exists.
    /// </summary>
    public class HomeScreen : AppScreen
    {
        Label signedIn, modeInfo;
        Button modeButton;

        protected override string UxmlPath => "Screens/Home";

        protected override void OnCreate()
        {
            signedIn = Q<Label>("signed-in");
            modeInfo = Q<Label>("mode-info");
            modeButton = OnClick("mode-button", () => App.Screens.Push(new ModeScreen(onboarding: false)));
            OnClick("language-button", () => App.Screens.Push(new LanguageScreen(firstLaunch: false)));
            OnClick("logout-button", LogOut);
            var preview = OnClick("preview-button", () => App.Screens.Push(new UiPreviewScreen()));
            preview.style.display = Debug.isDebugBuild ? DisplayStyle.Flex : DisplayStyle.None;

            Loc.LanguageChanged += Refresh;          // the mode name is an argument: re-translate it
            App.Settings.ModeChanged += Refresh;
        }

        protected override void OnDestroy()
        {
            Loc.LanguageChanged -= Refresh;
            App.Settings.ModeChanged -= Refresh;
        }

        protected override void OnShow() => Refresh();

        void Refresh()
        {
            SetText(signedIn, "home.signed_in_as", ActiveUsername(App.Auth.Current) ?? "—");
            var mode = App.Settings.Mode;
            if (mode == null) SetText(modeInfo, "home.mode_none");
            else SetText(modeInfo, "home.mode_info", Loc.Get(ModeNameKey(mode)));
            // A parent in parent mode has no playable profile, so there is no mode to choose.
            modeButton.style.display = App.Settings.ActiveProfile != null ? DisplayStyle.Flex : DisplayStyle.None;
        }

        internal static string ModeNameKey(string mode) => mode == UserSettings.Satsang ? "mode.satsang" : "mode.sanatan";

        static string ActiveUsername(AuthResponse session)
        {
            var profiles = session?.profiles;
            if (profiles == null || profiles.Count == 0) return null;
            var active = profiles.FirstOrDefault(p => p.id == session.activeProfileId) ?? profiles[0];
            return active.username;
        }

        async void LogOut()
        {
            var shell = App.Shell;
            if (!await shell.Confirm(Loc.Get("home.log_out_title"), Loc.Get("home.log_out_message"), Loc.Get("home.log_out"))) return;
            try
            {
                using (shell.Loading()) await App.Auth.Logout();
            }
            catch (Exception e) { Debug.LogException(e); }
            App.Screens.ResetTo(new WelcomeScreen());
        }
    }
}
