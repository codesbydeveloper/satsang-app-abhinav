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
    /// one request (POST /me/profile), celebrates softly and opens Home.
    /// In Explore mode (<see cref="ForExplore"/>, from Explore Settings) the path is saved on the device only.
    /// </summary>
    public class ModeScreen : AppScreen
    {
        const int CelebrateMs = 900;

        readonly bool onboarding;
        readonly ProfileSetupScreen newProfile;   // set when the profile is created together with the mode
        bool explore;                             // Explore mode: the device-only Explore profile
        readonly ChoiceGroup choices = new ChoiceGroup();
        Button continueButton;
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

        protected override ScreenLook Look => ScreenLook.Navy;   // a hub, like Explore Home / Language (brand)

        protected override void OnCreate()
        {
            choices.Add(UserSettings.Sanatan, Q<Button>("choice-sanatan"));
            choices.Add(UserSettings.Satsang, Q<Button>("choice-satsang"));
            choices.Changed += _ => continueButton.SetEnabled(true);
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
                var profile = await App.Auth.CreateOwnProfile(newProfile.Username, newProfile.AvatarId, mode, newProfile.Country);
                done = true;
                FinishExploreHandover();
                continueButton.SetEnabled(false);
                Motion.Celebrate(choices.Selected == UserSettings.Satsang ? Q<Button>("choice-satsang") : Q<Button>("choice-sanatan"));
                ShowCongratulations(profile, newProfile.Username);
            }, OnCreateFailed);
        }

        /// <summary>
        /// The new profile is ready: after the short celebration here, "Congratulations, {first name}!" (once per
        /// profile), then Home. GET /me (the first name) runs meanwhile; without an answer in time, the username.
        /// </summary>
        async void ShowCongratulations(ProfileView profile, string username)
        {
            var firstName = FirstName();
            await Wait(AnimationConfig.ReduceMotion ? 200 : CelebrateMs);
            if (IsDestroyed) return;
            if (profile == null || !App.Congratulations.TryClaim(profile.id))
            {
                App.ShowSignedInStart();
                return;
            }
            await System.Threading.Tasks.Task.WhenAny(firstName, System.Threading.Tasks.Task.Delay(Congratulations.FirstNameWaitMs));
            var name = Congratulations.NameFor(firstName.IsCompleted ? firstName.Result : null, profile.username ?? username);
            App.Screens.ResetTo(new CongratulationsScreen(name, App.ShowSignedInStart));
        }

        async System.Threading.Tasks.Task<string> FirstName()
        {
            try { return (await App.Auth.GetMe())?.account?.firstName; }
            catch (Exception) { return null; }   // offline / server: the username is shown instead
        }

        System.Threading.Tasks.Task Wait(int ms)
        {
            var elapsed = new System.Threading.Tasks.TaskCompletionSource<bool>();
            Root.schedule.Execute(() => elapsed.TrySetResult(true)).ExecuteLater(ms);
            return elapsed.Task;
        }

        /// <summary>
        /// The profile exists: the hand-over in memory is dropped (the local Explore profile was deleted at sign-in).
        /// Its language is not applied here: Profile setup's "Language preference" step already set it.
        /// </summary>
        void FinishExploreHandover()
        {
            if (newProfile?.Handover == null) return;
            App.FinishExploreHandover();
        }

        async void OnCreateFailed(ApiException e)
        {
            switch (ProfileCreateErrors.Classify(e))
            {
                case ProfileCreateOutcome.Username:
                    // Taken a moment ago, blocked word …: back to the username step with the message.
                    newProfile.ShowUsernameError(ProfileCreateErrors.UsernameStateOf(e) ?? UsernameState.Invalid,
                        ProfileCreateErrors.UsernameKey(e));
                    App.Screens.PopWithoutAsking(this);
                    break;
                case ProfileCreateOutcome.ProfileExists:
                    // Created already (another device, or an earlier try whose answer was lost): load it and go on.
                    AuthResponse session;
                    try
                    {
                        using (App.Shell.Loading()) session = await App.Auth.TryResume();
                    }
                    catch (ApiException)
                    {
                        App.Shell.Toast(Loc.Get("profile_setup.offline"));   // network / server: try again
                        break;
                    }
                    if (session != null)
                    {
                        FinishExploreHandover();
                        App.ShowSignedInStart();
                    }
                    else
                    {
                        App.Screens.ResetTo(new WelcomeScreen());   // the session had ended
                        App.Shell.Toast(Loc.Get("session.expired"));
                    }
                    break;
                case ProfileCreateOutcome.ParentRequired:
                    // The server's age check (e.g. the consent age changed): same friendly screen as at sign-up.
                    try { await App.Auth.Logout(); } catch (Exception ex) { Debug.LogException(ex); }
                    App.AgeGateBlocked = true;
                    App.Screens.ResetTo(new AgeGateScreen());
                    break;
                case ProfileCreateOutcome.Network:
                    App.Shell.Toast(Loc.Get("profile_setup.offline"));   // choices are kept: tap Continue again
                    break;
                default:
                    App.Shell.Toast(Loc.Get(AuthErrors.MessageKey(e)));
                    break;
            }
        }
    }
}
