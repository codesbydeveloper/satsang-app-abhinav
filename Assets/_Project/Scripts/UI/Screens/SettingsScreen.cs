using System;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Settings (Part 8; gear on Home, "Settings" in the parent area): App language (menus), and Content language
    /// (client, 3 Nov 2026), Path and Country / region (independent accounts only; a parent changes a child's country in Edit child, behind the PIN),
    /// Change password, Privacy Policy and Terms (behind the parental gate), Open-source notices, Log out and, red at
    /// the bottom, Delete account. Open it with <see cref="Open"/>: a parent account needs the Parent PIN first while a
    /// child plays (or the parent area is locked), and then it runs in the parent area (it closes when that locks).
    /// </summary>
    public class SettingsScreen : AppScreen, IParentAreaScreen
    {
        Label languageValue, contentLanguageValue, pathValue, countryValue;
        Button myReferral, enterReferral;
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
            contentLanguageValue = Q<Label>("content-language-value");
            pathValue = Q<Label>("path-value");
            countryValue = Q<Label>("country-value");
            OnClick("language-row", () => App.Screens.Push(new LanguageScreen(firstLaunch: false)));
            var contentLanguage = OnClick("content-language-row", () => App.Screens.Push(new ContentLanguageScreen()));
            var path = OnClick("path-row", () => App.Screens.Push(new ModeScreen(onboarding: false)));
            // The country is the active profile's and changes on the server at once (private: never queued offline).
            var country = OnClick("country-row", () => App.Screens.Push(new CountryPickerScreen(App.Settings.Country, async code =>
            {
                await App.Settings.SetCountry(code);
                App.Shell.Toast(Loc.Get("country.saved"));
            })));
            if (!SettingsAccess.ShowsPath(isParent))
            {
                path.style.display = DisplayStyle.None;
                contentLanguage.style.display = DisplayStyle.None;   // a parent sets each child's in Edit child
                Q<Button>("language-row").AddToClassList("settings-row--last");
            }
            if (!SettingsAccess.ShowsCountry(isParent)) country.style.display = DisplayStyle.None;
            OnClick("password-row", () => App.Screens.Push(new ChangePasswordScreen()));
            OnClick("privacy-row", () => App.Screens.Push(new ParentalGateScreen(() => OpenLink(AppLinks.PrivacyPolicy))));
            OnClick("terms-row", () => App.Screens.Push(new ParentalGateScreen(() => OpenLink(AppLinks.Terms))));
            OnClick("licenses-row", () => App.Screens.Push(new OpenSourceScreen()));
            myReferral = OnClick("my-referral-row", () => App.Screens.Push(new MyReferralScreen()));
            enterReferral = OnClick("enter-referral-row", () => App.Screens.Push(ReferralScreen.FromSettings()));
            OnClick("logout", LogOut);
            OnClick("delete-account", () => App.Screens.Push(new DeleteAccountScreen()));
            Loc.LanguageChanged += Refresh;
            App.Settings.ModeChanged += Refresh;
            App.Settings.ContentLanguageChanged += Refresh;
        }

        protected override void OnDestroy()
        {
            Loc.LanguageChanged -= Refresh;
            App.Settings.ModeChanged -= Refresh;
            App.Settings.ContentLanguageChanged -= Refresh;
        }

        protected override void OnShow()
        {
            Refresh();
            RefreshReferral();
        }

        /// <summary>"Enter referral code" only while the account may still apply one (GET /me/referral; hidden offline).</summary>
        async void RefreshReferral()
        {
            ReferralView view = null;
            try { view = await App.Auth.GetReferral(); }
            catch (SatsangSpark.Networking.ApiException) { /* offline: the row stays hidden */ }
            if (IsDestroyed) return;
            bool show = ReferralRules.ShowsEnterRow(view);
            enterReferral.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            myReferral.EnableInClassList("settings-row--last", !show);
        }

        void Refresh()
        {
            SetText(languageValue, Loc.Language == Loc.Gujarati ? "language.name_gu" : "language.name_en");
            SetText(contentLanguageValue, App.Settings.ContentLanguage == Loc.Gujarati ? "language.name_gu" : "language.name_en");
            var mode = App.Settings.Mode;
            SetText(pathValue, mode == null ? "settings.path_none" : HomeScreen.ModeNameKey(mode));
            var country = App.Settings.Country;
            SetText(countryValue, country == null ? "settings.country_none" : Countries.NameKey(country));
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
