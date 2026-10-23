using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// English / ગુજરાતી. On first launch it is the root screen (Back asks to exit) and Continue goes to Welcome;
    /// opened again later it returns to the previous screen. Tapping a card previews the language at once;
    /// Continue saves it (UserSettings), Back without Continue restores the previous language.
    /// </summary>
    public class LanguageScreen : AppScreen
    {
        readonly bool firstLaunch;
        readonly ChoiceGroup choices = new ChoiceGroup();
        string languageWhenOpened;
        Button continueButton;

        public LanguageScreen(bool firstLaunch) { this.firstLaunch = firstLaunch; }

        protected override string UxmlPath => "Screens/Language";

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
                Loc.SetLanguage(lang);   // preview only; saved on Continue
                continueButton.SetEnabled(true);
            };
            continueButton = OnClick("continue-button", Continue);
        }

        protected override void OnShow()
        {
            languageWhenOpened = Loc.Language;
            // First launch: nothing chosen yet, so Continue waits for a tap. Later: the current language is selected.
            if (firstLaunch && !App.Settings.HasChosenLanguage)
                continueButton.SetEnabled(false);
            else
                choices.Select(Loc.Language, notify: false);
        }

        void Continue()
        {
            if (choices.Selected == null) return;
            languageWhenOpened = choices.Selected;
            // Switches and saves on the device at once; the account/profile update (when logged in) finishes in the background.
            Run(() => App.Settings.SetLanguage(choices.Selected));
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
