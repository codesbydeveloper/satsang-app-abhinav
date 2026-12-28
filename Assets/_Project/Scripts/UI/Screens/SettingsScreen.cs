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
    /// Settings (Part 8; gear on Home, "Settings" in the parent area): App language (menus), and Content language
    /// (client, 3 Nov 2026), Path and Country / region (independent accounts only; a parent changes a child's country in Edit child, behind the PIN).
    /// A parent sees a note "Each child's content language is set in Parent area → Edit child" with a link; opened while
    /// a child was playing (after the PIN) it also shows that child's Content language row (saved to the child's profile).
    /// Change password, Privacy Policy and Terms (behind the parental gate), Open-source notices, Log out and, red at
    /// the bottom, Delete account. Open it with <see cref="Open"/>: a parent account needs the Parent PIN first while a
    /// child plays (or the parent area is locked), and then it runs in the parent area (it closes when that locks).
    /// A child logged in with its own login (28 Dec 2026) sees only Sound, About and Log out (ChildSession.HiddenSettings);
    /// a note says that the parent changes the rest.
    /// </summary>
    public class SettingsScreen : AppScreen, IParentAreaScreen
    {
        Label languageValue, contentLanguageValue, pathValue, countryValue, studentChip, musicValue;
        Button myReferral, enterReferral;
        bool isParent, childSession;
        readonly long? playingChildId;   // a parent: the child who was playing when Settings was opened (PIN), or null

        public SettingsScreen(long? playingChildId = null) { this.playingChildId = playingChildId; }

        ProfileView PlayingChild => playingChildId == null ? null
            : ParentService.Children(App.Auth.Current).FirstOrDefault(p => p.id == playingChildId);

        public bool ClosesWhenLocked => isParent;

        protected override string UxmlPath => "Screens/Settings";

        /// <summary>Opens Settings, with the Parent PIN first when needed (SettingsAccess).</summary>
        public static void Open(AppServices app)
        {
            var entry = SettingsAccess.For(app.Settings.IsParent, app.Auth.Current?.activeProfileId, app.ParentLock.IsUnlocked);
            var playing = SettingsAccess.PlayingChild(app.Settings.IsParent, app.Auth.Current?.activeProfileId);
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
                app.Screens.Push(new SettingsScreen(playing));
            }));
        }

        protected override void OnCreate()
        {
            isParent = App.Settings.IsParent;
            childSession = App.Settings.IsChildSession;
            if (childSession)
            {
                foreach (var name in ChildSession.HiddenSettings) Q<VisualElement>(name).style.display = DisplayStyle.None;
                Q<VisualElement>("child-session-note").style.display = DisplayStyle.Flex;
            }
            languageValue = Q<Label>("language-value");
            contentLanguageValue = Q<Label>("content-language-value");
            pathValue = Q<Label>("path-value");
            countryValue = Q<Label>("country-value");
            // A parent's Settings opened while a child played: the app language is that child's (and the parent area's).
            OnClick("language-row", () => App.Screens.Push(new LanguageScreen(firstLaunch: false) { ForProfile = PlayingChild?.id }));
            var contentLanguage = OnClick("content-language-row", () =>
                App.Screens.Push(PlayingChild != null ? new ContentLanguageScreen(PlayingChild.id) : new ContentLanguageScreen()));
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
                bool childRow = SettingsAccess.ShowsContentLanguage(isParent, PlayingChild?.id);
                contentLanguage.style.display = childRow ? DisplayStyle.Flex : DisplayStyle.None;
                (childRow ? contentLanguage : Q<Button>("language-row")).AddToClassList("settings-row--last");
            }
            if (SettingsAccess.ShowsChildLanguageNote(isParent))
            {
                Q<VisualElement>("child-language-note").style.display = DisplayStyle.Flex;
                OnClick("child-language-link", OpenParentArea);
            }
            if (!SettingsAccess.ShowsCountry(isParent)) country.style.display = DisplayStyle.None;
            // Loyadham Online Classes (21 Nov 2026): the own profile's status; verified / confirmed is read-only.
            studentChip = Q<Label>("student-chip");
            OnClick("student-row", OpenStudentStatus);
            if (!SettingsAccess.ShowsStudentStatus(isParent)) Q<VisualElement>("student-group").style.display = DisplayStyle.None;
            musicValue = Q<Label>("music-value");
            OnClick("music-row", () => App.Screens.Push(new MusicScreen()));   // Music & sounds (chunk 2.4B, device choices)
            OnClick("password-row", () => App.Screens.Push(new ChangePasswordScreen()));
            OnClick("privacy-row", () => App.Screens.Push(new ParentalGateScreen(() => OpenLink(AppLinks.PrivacyPolicy))));
            OnClick("terms-row", () => App.Screens.Push(new ParentalGateScreen(() => OpenLink(AppLinks.Terms))));
            OnClick("licenses-row", () => App.Screens.Push(new OpenSourceScreen()));
            myReferral = OnClick("my-referral-row", () => App.Screens.Push(new MyReferralScreen()));
            enterReferral = OnClick("enter-referral-row", () => App.Screens.Push(ReferralScreen.FromSettings()));
            OnClick("logout", LogOut);
            OnClick("delete-account", () => App.Screens.Push(new DeleteAccountScreen()));
            App.Settings.ModeChanged += Refresh;
            App.Settings.ContentLanguageChanged += Refresh;
            App.ProfilesRefreshed += OnProfilesRefreshed;
        }

        protected override void OnDestroy()
        {
            App.Settings.ModeChanged -= Refresh;
            App.Settings.ContentLanguageChanged -= Refresh;
            App.ProfilesRefreshed -= OnProfilesRefreshed;
        }

        protected override void RefreshLanguage() => Refresh();

        protected override void OnShow()
        {
            Refresh();
            if (!childSession) RefreshReferral();   // the account's: not for a child's own session
            _ = App.RefreshProfiles();   // the student status may have been confirmed meanwhile (21 Nov 2026)
        }

        void OnProfilesRefreshed()
        {
            if (!IsDestroyed && Root?.panel != null) Refresh();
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
            var child = PlayingChild;
            // One line each (phone test 5 Nov 2026): "Content language" stays the title, the child's name is the hint below.
            var hint = Q<Label>("content-language-hint");
            hint.style.display = child != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (child != null) SetText(hint, "settings.content_language_for", child.username);
            SetText(contentLanguageValue, ParentAreaScreen.LanguageNameKey(child != null ? UserSettings.ContentLanguageOf(child) : App.Settings.ContentLanguage));
            var mode = App.Settings.Mode;
            SetText(pathValue, mode == null ? "settings.path_none" : HomeScreen.ModeNameKey(mode));
            var country = App.Settings.Country;
            SetText(countryValue, country == null ? "settings.country_none" : Countries.NameKey(country));
            musicValue.text = MusicScreen.Summary(App.Audio);   // already translated (or the admin's track title)
            var status = OwnStudentStatus;
            StudentChip.Apply(studentChip, SetText, status);
            Q<VisualElement>("student-chevron").style.display = StudentStatus.IsLocked(status) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        /// <summary>The own profile's Loyadham Online Classes status (independent accounts).</summary>
        string OwnStudentStatus => StudentStatus.Normalize(App.Settings.ActiveProfile?.studentStatus);

        /// <summary>The question again (not answered / change the answer); verified / confirmed: read-only, nothing opens.</summary>
        void OpenStudentStatus()
        {
            var own = App.Settings.ActiveProfile;
            if (own == null) return;
            if (StudentStatus.IsLocked(own.studentStatus))
            {
                App.Shell.Toast(Loc.Get("student.locked_note"));
                return;
            }
            App.Screens.Push(new StudentStatusScreen(own.id, StudentAudience.Self));
        }

        /// <summary>The note's link: the parent area (Settings runs in it, so it is unlocked); Back from it → "Who is playing?".</summary>
        void OpenParentArea() =>
            App.Screens.ReplaceWhile(s => s is SettingsScreen || s is ParentAreaScreen, new ParentAreaScreen());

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
