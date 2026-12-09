using System;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// English / ગુજરાતી. On first launch it is the root screen (Back asks to exit) and Continue goes to Welcome;
    /// opened again later it returns to the previous screen. Tapping a card previews the language at once;
    /// Continue saves it (UserSettings), Back without Continue restores the previous language.
    /// Navy brand look (startup flow): two large cards with an orange selection glow, orange Continue.
    /// </summary>
    public class LanguageScreen : AppScreen
    {
        readonly bool firstLaunch;
        readonly ChoiceGroup choices = new ChoiceGroup();
        string languageWhenOpened;
        string chosen;   // the ticked card, stored on the tap (never re-read from the cards)
        Button continueButton;
        IDisposable breathing;

        public LanguageScreen(bool firstLaunch) { this.firstLaunch = firstLaunch; }

        /// <summary>The profile that gets the language (a parent's Settings opened while that child played); null = the active one.</summary>
        public long? ForProfile { get; set; }

        protected override string UxmlPath => "Screens/Language";

        protected override ScreenLook Look => ScreenLook.Navy;
        public override bool FestiveBackground => firstLaunch;   // first launch only: a startup screen (never from Settings; client, 19 Nov 2026)
        public override OnboardingSound Onboarding => firstLaunch ? OnboardingSound.On : OnboardingSound.Off;   // the onboarding loop: first launch only (from Settings: Off)

        protected override void OnCreate()
        {
            // The title and hints are shown in both languages at once, whatever the current one is.
            Q<Label>("title-en").text = Loc.GetIn(Loc.English, "language.title");
            Q<Label>("title-gu").text = Loc.GetIn(Loc.Gujarati, "language.title");
            Q<Label>("hint-en").text = Loc.GetIn(Loc.English, "language.hint");
            Q<Label>("hint-gu").text = Loc.GetIn(Loc.Gujarati, "language.hint");

            choices.Add(Loc.English, Q<Button>("choice-en"));
            choices.Add(Loc.Gujarati, Q<Button>("choice-gu"));
            choices.Changed += lang =>
            {
                chosen = lang;
                UpdateContinue();
                Loc.SetLanguage(lang);   // preview only; saved on Continue
            };
            continueButton = OnClick("continue-button", Continue);
            Loc.LanguageChanged += OnLanguageChanged;
        }

        protected override void OnDestroy() => Loc.LanguageChanged -= OnLanguageChanged;

        protected override void OnShow()
        {
            breathing = Motion.Breathe(Q<VisualElement>("language-spark"));
            languageWhenOpened = Loc.Language;
            // First launch: nothing chosen yet, so Continue waits for a tap. Later: the current language is selected.
            if (chosen == null && !(firstLaunch && !App.Settings.HasChosenLanguage)) chosen = Loc.Language;
            if (chosen != null) choices.Select(chosen, notify: false);
            UpdateContinue();
        }

        // The preview re-localized every text: Continue follows the stored choice, now and on the next frame.
        void OnLanguageChanged()
        {
            if (chosen != null) choices.Select(chosen, notify: false);
            UpdateContinue();
            Root.schedule.Execute(UpdateContinue);
        }

        /// <summary>A ticked card always means Continue is enabled.</summary>
        void UpdateContinue() => continueButton.SetEnabled(chosen != null);

        protected override void OnHide() => breathing?.Dispose();

        void Continue()
        {
            if (chosen == null) return;
            languageWhenOpened = chosen;
            // Switches and saves on the device at once; the account/profile update (when logged in) finishes in the background.
            var language = chosen;
            Run(() => App.Settings.SetLanguage(language, ForProfile));
            if (firstLaunch) App.Screens.ResetTo(new WelcomeScreen());
            else App.Screens.Back();
        }

        public override bool OnBack()
        {
            // First launch: this is the root, so Back opens the exit prompt (in the language being previewed).
            // Opened later: undo the preview and return to the previous screen.
            if (!firstLaunch && Loc.Language != languageWhenOpened) Loc.SetLanguage(languageWhenOpened);
            return false;
        }
    }
}
