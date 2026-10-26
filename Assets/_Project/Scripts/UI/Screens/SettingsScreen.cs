using System;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Settings (Part 8; gear on Home, "Settings" in the parent area): Language, Path (independent accounts only),
    /// Change password, Privacy Policy and Terms (behind the parental gate), Open-source notices, Log out and, red at
    /// the bottom, Delete account. Open it with <see cref="Open"/>: a parent account needs the Parent PIN first while a
    /// child plays (or the parent area is locked), and then it runs in the parent area (it closes when that locks).
    /// </summary>
    public class SettingsScreen : AppScreen, IParentAreaScreen
    {
        Label languageValue, pathValue;
        bool isParent;

        public bool ClosesWhenLocked => isParent;

        protected override string UxmlPath => "Screens/Settings";

        /// <summary>Opens Settings, with the Parent PIN first when needed (SettingsAccess).</summary>
        public static void Open(AppServices app)
        {
            var entry = SettingsAccess.For(app.Settings.IsParent, app.Auth.Current?.activeProfileId, app.ParentLock.IsUnlocked);
            if (entry == SettingsEntry.Open)
            {
                app.Screens.Push(new SettingsScreen());
                return;
            }
            app.Screens.Push(ParentPinScreen.Ask("pin.title_settings", async pin =>
            {
                if (app.Auth.Current?.activeProfileId == null)
                {
                    await app.Parent.VerifyPin(pin);
                    app.ParentLock.Unlock(DateTime.UtcNow);
                }
                else await app.SwitchTo(null, pin);   // a child was playing: the parent area (in the parent's language)
            }, () =>
            {
                // Back from Settings leads to "Who is playing?", never back into the child's session.
                app.Screens.ResetTo(new ParentHomeScreen());
                app.Screens.Push(new SettingsScreen());
            }));
        }

        protected override void OnCreate()
        {
            isParent = App.Settings.IsParent;
            languageValue = Q<Label>("language-value");
            pathValue = Q<Label>("path-value");
            OnClick("language-row", () => App.Screens.Push(new LanguageScreen(firstLaunch: false)));
            var path = OnClick("path-row", () => App.Screens.Push(new ModeScreen(onboarding: false)));
            if (!SettingsAccess.ShowsPath(isParent))
            {
                path.style.display = DisplayStyle.None;
                Q<Button>("language-row").AddToClassList("settings-row--last");
            }
            OnClick("password-row", () => App.Screens.Push(new ChangePasswordScreen()));
            OnClick("privacy-row", () => App.Screens.Push(new ParentalGateScreen(() => OpenLink(AppLinks.PrivacyPolicy))));
            OnClick("terms-row", () => App.Screens.Push(new ParentalGateScreen(() => OpenLink(AppLinks.Terms))));
            OnClick("licenses-row", () => App.Screens.Push(new OpenSourceScreen()));
            OnClick("logout", LogOut);
            OnClick("delete-account", () => App.Screens.Push(new DeleteAccountScreen()));
            Loc.LanguageChanged += Refresh;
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
            SetText(languageValue, Loc.Language == Loc.Gujarati ? "language.name_gu" : "language.name_en");
            var mode = App.Settings.Mode;
            SetText(pathValue, mode == null ? "settings.path_none" : HomeScreen.ModeNameKey(mode));
        }

        void OpenLink(string url)
        {
            if (!AppLinks.Open(url)) App.Shell.Toast(Loc.Get("legal.unavailable"));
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
            App.ParentLock.Lock();
            App.Screens.ResetTo(new WelcomeScreen());
        }
    }
}
