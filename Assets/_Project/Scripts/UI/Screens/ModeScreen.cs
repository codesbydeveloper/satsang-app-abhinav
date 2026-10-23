using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// "Choose your path": Sanatan or Satsang. Both are open to everyone (no code, no approval). After login it is the
    /// root screen when the profile has no mode yet (Continue → Home); opened from Home it returns there.
    /// </summary>
    public class ModeScreen : AppScreen
    {
        readonly bool onboarding;
        readonly ChoiceGroup choices = new ChoiceGroup();
        Button continueButton;

        public ModeScreen(bool onboarding) { this.onboarding = onboarding; }

        protected override string UxmlPath => "Screens/Mode";

        protected override void OnCreate()
        {
            choices.Add(UserSettings.Sanatan, Q<Button>("choice-sanatan"));
            choices.Add(UserSettings.Satsang, Q<Button>("choice-satsang"));
            choices.Changed += _ => continueButton.SetEnabled(true);
            continueButton = OnClick("continue-button", () => Run(Continue));
        }

        protected override void OnShow()
        {
            var current = App.Settings.Mode;
            if (current != null) choices.Select(current, notify: false);
            continueButton.SetEnabled(choices.Selected != null);
        }

        async System.Threading.Tasks.Task Continue()
        {
            if (choices.Selected == null) return;
            SaveResult result;
            using (App.Shell.Loading()) result = await App.Settings.SetMode(choices.Selected);

            if (result == SaveResult.NoProfile)
            {
                App.Shell.Toast(Loc.Get("mode.no_profile"));
                return;
            }
            if (result == SaveResult.SavedOnDevice) App.Shell.Toast(Loc.Get("mode.saved_offline"));

            if (onboarding) App.Screens.ResetTo(new HomeScreen());
            else App.Screens.Back();
        }
    }
}
