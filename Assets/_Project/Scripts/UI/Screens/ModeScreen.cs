using System;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// "Choose your path": Sanatan or Satsang. Both are open to everyone (no code, no approval). After login it is the
    /// root screen when the profile has no mode yet (Continue → Home); opened from Settings it returns there.
    /// (A new profile's path is chosen in Sign Up step 3, Your Preferences, since 3 Nov 2026.)
    /// In Explore mode (<see cref="ForExplore"/>, from Explore Settings) the path is saved on the device only.
    /// Layout (client, 16 Nov 2026): title + short subtitle, the two large path cards (PathArt), and "Start" always at
    /// the bottom, greyed until a path is chosen.
    /// </summary>
    public class ModeScreen : AppScreen
    {
        readonly bool onboarding;
        bool explore;                             // Explore mode: the device-only Explore profile
        readonly ChoiceGroup choices = new ChoiceGroup();
        Button continueButton;

        public ModeScreen(bool onboarding) { this.onboarding = onboarding; }

        /// <summary>Explore Settings: the path of the Explore profile (device only, nothing sent).</summary>
        public static ModeScreen ForExplore() => new ModeScreen(onboarding: false) { explore = true };

        protected override string UxmlPath => "Screens/Mode";

        protected override ScreenLook Look => ScreenLook.Navy;   // a hub, like Explore Home / Language (brand)

        public override bool FestiveBackground => true;   // the client's festive picture with the Mandir (client, 16 / 18 Nov 2026)
        public override OnboardingSound Onboarding => onboarding ? OnboardingSound.On : OnboardingSound.Off;   // the path step after sign-up: the onboarding loop (from Settings: Off)

        protected override void OnCreate()
        {
            choices.Add(UserSettings.Sanatan, Q<Button>("choice-sanatan"));
            choices.Add(UserSettings.Satsang, Q<Button>("choice-satsang"));
            choices.Changed += _ => continueButton.SetEnabled(true);
            continueButton = OnClick("continue-button", () => Run(Continue));
        }

        protected override void OnShow()
        {
            var current = explore ? App.Explore.Current?.mode : App.Settings.Mode;
            if (current != null) choices.Select(current, notify: false);
            continueButton.SetEnabled(choices.Selected != null);
        }

        async System.Threading.Tasks.Task Continue()
        {
            if (choices.Selected == null) return;
            if (explore)
            {
                App.Explore.SetMode(choices.Selected);
                App.Screens.Back();
                return;
            }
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
