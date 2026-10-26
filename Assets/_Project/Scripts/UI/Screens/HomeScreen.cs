using System;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Placeholder for the Home tab (Milestone 2). Shows the active profile (avatar, username, age group from the
    /// server, chosen path). Independent accounts also get Path, Language and Log out here until the Settings screen
    /// exists; a parent's child gets only "Switch player" (path and language are set in Edit child, behind the PIN).
    /// Everything else is "coming soon". A parent in parent mode has no active profile: the header is hidden.
    /// </summary>
    public class HomeScreen : AppScreen
    {
        VisualElement profileCard;
        AvatarImage avatar;
        AgeGroupBadge ageBadge;
        Label username, modePill, parentMode;
        Button modeButton, switchButton, languageButton, logoutButton;

        protected override string UxmlPath => "Screens/Home";

        protected override void OnCreate()
        {
            profileCard = Q<VisualElement>("profile-card");
            username = Q<Label>("username");
            modePill = Q<Label>("mode-pill");
            parentMode = Q<Label>("parent-mode");
            avatar = new AvatarImage();
            Q<VisualElement>("avatar-slot").Add(avatar);
            ageBadge = new AgeGroupBadge();
            Q<VisualElement>("badges").Insert(0, ageBadge);

            modeButton = OnClick("mode-button", () => App.Screens.Push(new ModeScreen(onboarding: false)));
            switchButton = OnClick("switch-button", () => App.Screens.Push(new ParentHomeScreen(asSwitcher: true)));
            languageButton = OnClick("language-button", () => App.Screens.Push(new LanguageScreen(firstLaunch: false)));
            logoutButton = OnClick("logout-button", LogOut);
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
            var profile = App.Settings.ActiveProfile;
            bool hasProfile = profile != null;
            var buttons = HomeButtons.For(App.Settings.IsParent, hasProfile);
            profileCard.style.display = hasProfile ? DisplayStyle.Flex : DisplayStyle.None;
            parentMode.style.display = hasProfile ? DisplayStyle.None : DisplayStyle.Flex;
            modeButton.style.display = buttons.Path ? DisplayStyle.Flex : DisplayStyle.None;
            languageButton.style.display = buttons.Language ? DisplayStyle.Flex : DisplayStyle.None;
            logoutButton.style.display = buttons.LogOut ? DisplayStyle.Flex : DisplayStyle.None;
            switchButton.style.display = buttons.Switch ? DisplayStyle.Flex : DisplayStyle.None;
            if (!hasProfile) return;

            username.text = profile.username;   // the user's own text, not a translation
            avatar.Set(profile.avatarId);
            ageBadge.SetGroup(profile.ageGroup);
            var mode = App.Settings.Mode;
            if (mode == null) SetText(modePill, "home.mode_none");
            else SetText(modePill, "home.mode_info", Loc.Get(ModeNameKey(mode)));
        }

        internal static string ModeNameKey(string mode) => mode == UserSettings.Satsang ? "mode.satsang" : "mode.sanatan";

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
