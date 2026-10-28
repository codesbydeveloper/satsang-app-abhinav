using System;
using System.Threading.Tasks;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Profile setup for independent accounts (after login / email verification, when the account has no profile yet).
    /// One screen, two steps with a soft transition: 1. username (live check, rules, "the only name other people will
    /// see"); 2. avatar (grid from GET /avatars, big preview with the username, "Customize avatar – Coming soon").
    /// Continue → Mode screen, which creates the profile with username, avatar and mode in one request
    /// (POST /me/profile) and comes back here with a message if the username was refused.
    /// Back: step 2 → step 1; step 1 → "Log out and come back later?" (nothing is created yet).
    /// Signed up from Explore (<see cref="IExploreHandover"/>): the nickname is suggested as the username (still checked
    /// live), the Explore avatar is selected and the Mode step pre-selects the Explore path; once the profile exists the
    /// local Explore profile is deleted.
    /// </summary>
    public class ProfileSetupScreen : AppScreen
    {
        public const int Steps = 2;

        UsernameField username;
        AvatarPicker avatars;
        AvatarImage preview;
        VisualElement stepUsername, stepAvatar, avatarLoading, avatarError;
        Label previewName;
        Button next, continueButton;
        ScrollView scroll;
        bool loadingAvatars;

        public int Step { get; private set; } = 1;

        /// <summary>The chosen name, cleaned as the server stores it.</summary>
        public string Username => username.Value;

        public int AvatarId => avatars.Selected ?? 0;

        /// <summary>What an Explore profile on this device brings in (null without one).</summary>
        public ExploreHandover Handover { get; private set; }

        protected override string UxmlPath => "Screens/ProfileSetup";

        protected override void OnCreate()
        {
            scroll = Q<ScrollView>("scroll");
            stepUsername = Q<VisualElement>("step-username");
            stepAvatar = Q<VisualElement>("step-avatar");
            SetText(Q<Label>("step-label-1"), "profile_setup.step", 1, Steps);
            SetText(Q<Label>("step-label-2"), "profile_setup.step", 2, Steps);

            username = new UsernameField(Root, "username", App.Auth.CheckUsername);
            username.Changed += UpdateState;
            username.Submit = GoToAvatar;
            next = OnClick("next-button", GoToAvatar);

            preview = new AvatarImage();
            preview.AddToClassList("profile-setup__preview-image");
            Q<VisualElement>("preview-slot").Add(preview);
            previewName = Q<Label>("preview-name");
            avatars = new AvatarPicker(Q<VisualElement>("avatar-grid"));
            avatars.Changed += id =>
            {
                preview.Set(id, avatars.KindOf(id));
                Motion.Bloom(preview);
                UpdateState();
            };
            avatarLoading = Q<VisualElement>("avatar-loading");
            avatarError = Q<VisualElement>("avatar-error");
            OnClick("avatar-retry", LoadAvatars);
            continueButton = OnClick("continue-button", GoToMode);
            OnClick("change-username", () => ShowStep(1));

            KeyboardAvoider.Attach(scroll);
            Handover = App.Explore?.Prepare();
            var suggested = ExploreHandoverFlow.SuggestedUsername(Handover);
            if (suggested != null) TextEditing.SetText(username.Field, suggested, suggested.Length);   // live check starts
            LoadAvatars();   // while the user types the username
            UpdateState();
        }

        protected override void OnShow()
        {
            if (Step == 1) username.Focus();
        }

        void UpdateState()
        {
            next.SetEnabled(username.CanContinue);
            continueButton.SetEnabled(avatars.Selected.HasValue && username.CanContinue);
        }

        async void LoadAvatars()
        {
            if (loadingAvatars) return;
            loadingAvatars = true;
            avatarError.style.display = DisplayStyle.None;
            avatarLoading.style.display = DisplayStyle.Flex;
            try
            {
                var list = await App.Auth.GetAvatars();
                if (IsDestroyed) return;
                var available = list?.avatars ?? new System.Collections.Generic.List<AvatarView>();
                avatars.SetAvatars(available);
                if (avatars.Count == 0) avatarError.style.display = DisplayStyle.Flex;
                var explore = ExploreHandoverFlow.AvatarToSelect(Handover, available.ConvertAll(a => a.id), avatars.Selected);
                if (explore.HasValue) avatars.Select(explore.Value, notify: false);
                if (avatars.Selected.HasValue) preview.Set(avatars.Selected.Value, avatars.KindOf(avatars.Selected.Value));
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"ProfileSetupScreen: avatars failed ({e.Status} {e.Code})");
                if (!IsDestroyed) avatarError.style.display = DisplayStyle.Flex;
            }
            finally
            {
                loadingAvatars = false;
                if (!IsDestroyed) avatarLoading.style.display = DisplayStyle.None;
            }
            UpdateState();
        }

        void GoToAvatar()
        {
            if (!username.CanContinue) return;
            previewName.text = Username;   // the user's own text, not a translation
            ShowStep(2);
        }

        void GoToMode()
        {
            if (!avatars.Selected.HasValue || !username.CanContinue) return;
            App.Screens.Push(ModeScreen.ForNewProfile(this));
        }

        /// <summary>Soft step change: the current step fades out, the other rises in (falls in when going back).</summary>
        void ShowStep(int step)
        {
            if (step == Step) return;
            SoftKeyboard.Dismiss(Root);   // the avatar step has no text field: close the keyboard
            bool forward = step > Step;
            Step = step;
            var from = step == 1 ? stepAvatar : stepUsername;
            var to = step == 1 ? stepUsername : stepAvatar;
            float slide = AnimationConfig.ScreenSlide;
            from.pickingMode = PickingMode.Ignore;
            UiFade.Out(from, AnimationConfig.ScreenOut, () =>
            {
                scroll.scrollOffset = Vector2.zero;
                to.pickingMode = PickingMode.Position;
                UiFade.In(to, AnimationConfig.ScreenIn, from: new Vector2(0, forward ? slide : -slide / 2f));
                if (step == 1) username.Focus();
            }, to: new Vector2(0, forward ? -slide / 2f : slide));
            UpdateState();
        }

        /// <summary>
        /// Called by the Mode screen when POST /me/profile refused the username (taken a moment ago, blocked word …):
        /// back to step 1 with the message under the field.
        /// </summary>
        public void ShowUsernameError(UsernameState state, string key)
        {
            username.ShowServerError(state, key);
            ShowStep(1);
        }

        public override bool OnBack()
        {
            if (Step == 2)
            {
                ShowStep(1);
                return true;
            }
            AskToLogOut();
            return true;   // root screen: never the exit prompt here
        }

        async void AskToLogOut()
        {
            var shell = App.Shell;
            if (!await shell.Confirm(Loc.Get("profile_setup.leave_title"), Loc.Get("profile_setup.leave_message"),
                    Loc.Get("home.log_out"), Loc.Get("profile_setup.stay"))) return;
            try
            {
                using (shell.Loading()) await App.Auth.Logout();
            }
            catch (Exception e) { Debug.LogException(e); }
            App.Screens.ResetTo(new WelcomeScreen());
        }
    }
}
