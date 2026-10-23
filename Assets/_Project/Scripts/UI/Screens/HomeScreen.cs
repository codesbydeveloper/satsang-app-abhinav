using System;
using System.Linq;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>Placeholder for the Home tab (Milestone 2). Shows who is logged in and offers Log out.</summary>
    public class HomeScreen : AppScreen
    {
        protected override string UxmlPath => "Screens/Home";

        protected override void OnCreate()
        {
            OnClick("language-button", WelcomeScreen.ToggleLanguage);
            OnClick("logout-button", LogOut);
            var preview = OnClick("preview-button", () => App.Screens.Push(new UiPreviewScreen()));
            preview.style.display = Debug.isDebugBuild ? DisplayStyle.Flex : DisplayStyle.None;
        }

        protected override void OnShow()
        {
            SetText(Q<Label>("signed-in"), "home.signed_in_as", ActiveUsername(App.Auth.Current) ?? "—");
        }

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
