using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Settings in Explore mode (gear on Explore Home): Language, Path, Music &amp; sounds (device choices), Privacy Policy and Terms (behind the parental
    /// gate), Open-source notices, "Create account" (the existing sign-up flow) and "Leave Explore mode" (asks first,
    /// then deletes the Explore profile from this device and returns to Welcome). No account, so no password, PIN, log
    /// out or delete-account items.
    /// </summary>
    public class ExploreSettingsScreen : AppScreen
    {
        Label languageValue, pathValue, musicValue;

        protected override string UxmlPath => "Screens/ExploreSettings";

        protected override ScreenLook Look => ScreenLook.Light;

        protected override void OnCreate()
        {
            languageValue = Q<Label>("language-value");
            pathValue = Q<Label>("path-value");
            OnClick("language-row", () => App.Screens.Push(new LanguageScreen(firstLaunch: false)));
            OnClick("path-row", () => App.Screens.Push(ModeScreen.ForExplore()));
            musicValue = Q<Label>("music-value");
            OnClick("music-row", () => App.Screens.Push(new MusicScreen()));   // Music & sounds (chunk 2.4B)
            OnClick("privacy-row", () => App.Screens.Push(new ParentalGateScreen(() => OpenLink(AppLinks.PrivacyPolicy))));
            OnClick("terms-row", () => App.Screens.Push(new ParentalGateScreen(() => OpenLink(AppLinks.Terms))));
            OnClick("licenses-row", () => App.Screens.Push(new OpenSourceScreen()));
            OnClick("create-account", () => App.Screens.Push(new AboutYouScreen()));
            OnClick("leave-explore", Leave);
            Loc.LanguageChanged += Refresh;
            App.Explore.Changed += Refresh;
        }

        protected override void OnDestroy()
        {
            Loc.LanguageChanged -= Refresh;
            App.Explore.Changed -= Refresh;
        }

        protected override void OnShow() => Refresh();

        void Refresh()
        {
            SetText(languageValue, Loc.Language == Loc.Gujarati ? "language.name_gu" : "language.name_en");
            var mode = App.Explore.Current?.mode;
            SetText(pathValue, UserSettings.IsValidMode(mode) ? HomeScreen.ModeNameKey(mode) : "settings.path_none");
            musicValue.text = MusicScreen.Summary(App.Audio);
        }

        void OpenLink(string url)
        {
            if (!AppLinks.Open(url)) App.Shell.Toast(Loc.Get("legal.unavailable"));
        }

        async void Leave()
        {
            if (!await App.Shell.Confirm(Loc.Get("explore.leave_title"), Loc.Get("explore.leave_message"),
                    Loc.Get("explore.leave_confirm"), Loc.Get("common.cancel"))) return;
            App.Explore.Clear();
            App.Screens.ResetTo(new WelcomeScreen());
        }
    }
}
