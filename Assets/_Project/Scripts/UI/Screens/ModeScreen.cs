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
    /// root screen when the profile has no mode yet (Continue → Home); opened from Home it returns there.
    /// After Profile setup (<see cref="ForNewProfile"/>) Continue creates the profile with username, avatar and mode in
    /// one request (POST /me/profile, <see cref="NewProfile"/>), celebrates softly and opens Home.
    /// In Explore mode (<see cref="ForExplore"/>, from Explore Settings) the path is saved on the device only.
    /// </summary>
    public class ModeScreen : AppScreen
    {
        readonly bool onboarding;
        readonly ProfileSetupScreen newProfile;   // set when the profile is created together with the mode
        bool explore;                             // Explore mode: the device-only Explore profile
        readonly ChoiceGroup choices = new ChoiceGroup();
        Button continueButton;
        NewProfile creator;
        bool done;

        public ModeScreen(bool onboarding) { this.onboarding = onboarding; }

        ModeScreen(ProfileSetupScreen newProfile)
        {
            onboarding = true;
            this.newProfile = newProfile;
        }

        /// <summary>Last step of Profile setup: the profile does not exist yet; Continue creates it.</summary>
        public static ModeScreen ForNewProfile(ProfileSetupScreen setup) => new ModeScreen(setup);

        /// <summary>Explore Settings: the path of the Explore profile (device only, nothing sent).</summary>
        public static ModeScreen ForExplore() => new ModeScreen(onboarding: false) { explore = true };

        protected override string UxmlPath => "Screens/Mode";

        public override bool ShowsBackArrow => newProfile != null;   // the last Profile setup step (Back = the Language step)

        protected override ScreenLook Look => ScreenLook.Navy;   // a hub, like Explore Home / Language (brand)

        protected override void OnCreate()
        {
            choices.Add(UserSettings.Sanatan, Q<Button>("choice-sanatan"));
            choices.Add(UserSettings.Satsang, Q<Button>("choice-satsang"));
            choices.Changed += _ => continueButton.SetEnabled(true);
            if (newProfile != null)
            {
                creator = new NewProfile(App, newProfile, this);
                AddProgress(newProfile.FromExplore ? SignupFlow.JustMeFromExplore : SignupFlow.JustMe, SignupStep.Path);
            }
            continueButton = newProfile != null
                ? OnClick("continue-button", CreateProfile)
                : OnClick("continue-button", () => Run(Continue));
        }

        protected override void OnShow()
        {
            var current = explore ? App.Explore.Current?.mode
                : ExploreHandoverFlow.ModeToSelect(App.Settings.Mode, newProfile?.Handover);   // new profile from Explore: its path
            if (current != null) choices.Select(current, notify: false);
            continueButton.SetEnabled(choices.Selected != null && !done);
        }

        public override bool OnBack() => done;   // the profile is being opened: Back does nothing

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

        void CreateProfile()
        {
            var mode = choices.Selected;
            if (mode == null || done || IsSubmitting) return;
            Submit(continueButton, async () =>
            {
                var profile = await creator.Create(mode);   // from Explore: imported too
                done = true;
                continueButton.SetEnabled(false);
                Motion.Celebrate(choices.Selected == UserSettings.Satsang ? Q<Button>("choice-satsang") : Q<Button>("choice-sanatan"));
                creator.Congratulate(profile);
            }, e => creator.Failed(e, () => App.Screens.PopWithoutAsking(this)));
        }
    }
}
