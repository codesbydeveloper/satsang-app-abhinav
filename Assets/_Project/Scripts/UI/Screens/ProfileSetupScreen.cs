using System;
using System.Collections.Generic;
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
    /// One screen, four steps with a soft transition (<see cref="ProfileSetupFlow"/>): 1. username (live check, rules,
    /// "the only name other people will see"); 2. country / region (pre-selected from the device region, searchable
    /// list, private); 3. avatar (grid from GET /avatars, big preview with the username, "Customize avatar – Coming
    /// soon"); 4. Content Language (English / ગુજરાતી for questions, games, PDFs and learning content, pre-selected from
    /// the app language; client, 3 Nov 2026: choosing it never changes the app / menu language). Continue → Mode screen, which creates the profile with username, avatar, mode and country in one request
    /// (POST /me/profile) and comes back here with a message if the username was refused.
    /// Back: one step back; step 1 → "Log out and come back later?" (nothing is created yet).
    /// Signed up from Explore (client, 30 Oct 2026; <see cref="IExploreHandover"/>): Username (the nickname pre-filled,
    /// live-checked, editable) → Country → Language; no Avatar step and no Path screen: the last Continue creates the
    /// profile with the Explore avatar and path (<see cref="NewProfile"/>), uploads the Explore record into it and
    /// shows Congratulations. The local Explore record is deleted only after that upload succeeded.
    /// </summary>
    public class ProfileSetupScreen : AppScreen
    {
        public static int Steps => ProfileSetupFlow.Count;

        /// <summary>Steps in this flow (3 when signed up from Explore).</summary>
        public int StepCount => ProfileSetupFlow.CountFor(FromExplore);

        public bool FromExplore => Answers.FromExplore;

        UsernameField username;
        CountryField country;
        AvatarPicker avatars;
        AvatarImage preview;
        readonly ChoiceGroup language = new ChoiceGroup();
        readonly Dictionary<SetupStep, VisualElement> steps = new Dictionary<SetupStep, VisualElement>();
        readonly Dictionary<SetupStep, Button> nextButtons = new Dictionary<SetupStep, Button>();
        VisualElement avatarLoading, avatarError;
        Label previewName;
        ScrollView scroll;
        NewProfile creator;
        bool loadingAvatars, created;

        /// <summary>Every answer, stored when it is given; Continue on steps 2–4 reads only this (never the UI).</summary>
        public SetupAnswers Answers { get; } = new SetupAnswers();

        public SetupStep Step { get; private set; } = SetupStep.Username;

        /// <summary>The chosen name, cleaned as the server stores it (accepted when step 1 was left).</summary>
        public string Username => Answers.Username ?? username.Value;

        public int AvatarId => Answers.AvatarId ?? 0;

        /// <summary>The chosen country / region (ISO code). Private: sent only with POST /me/profile.</summary>
        public string Country => Answers.Country;

        /// <summary>The Content Language step's answer (questions, games, PDFs, learning content).</summary>
        public string ContentLanguage => Answers.Language;

        /// <summary>What an Explore profile on this device brings in (null without one).</summary>
        public ExploreHandover Handover { get; private set; }

        protected override string UxmlPath => "Screens/ProfileSetup";

        public override bool ShowsBackArrow => true;   // the same as Android Back (client, 30 Oct 2026)

        protected override void OnCreate()
        {
            scroll = Q<ScrollView>("scroll");
            steps[SetupStep.Username] = Q<VisualElement>("step-username");
            steps[SetupStep.Country] = Q<VisualElement>("step-country");
            steps[SetupStep.Avatar] = Q<VisualElement>("step-avatar");
            steps[SetupStep.Language] = Q<VisualElement>("step-language");
            Handover = App.ExploreHandoverForSetup();   // signed up from Explore: kept on the device until imported
            Answers.FromExplore = Handover != null;
            if (FromExplore) Answers.SetAvatar(Handover.AvatarId > 0 ? Handover.AvatarId : (int?)null);   // no Avatar step
            creator = new NewProfile(App, this, this);
            // Each step's label sits in its UXML step (named by the full order) and shows the step's number in the whole
            // sign-up flow ("Step 7 of 11"; from Explore "of 9"), with the progress dots.
            var flow = FromExplore ? SignupFlow.JustMeFromExplore : SignupFlow.JustMe;
            foreach (var step in ProfileSetupFlow.OrderFor(FromExplore))
                ShowProgress(Q<Label>("step-label-" + ProfileSetupFlow.Number(step)), SignupProgress.Number(flow, ToSignupStep(step)), SignupProgress.Count(flow));

            username = new UsernameField(Root, "username", App.Auth.CheckUsername);
            username.Changed += UpdateState;
            username.Submit = Next;
            nextButtons[SetupStep.Username] = OnClick("next-button", Next);

            country = new CountryField(Root, "country-field", DeviceRegion.Country());   // the user can change it
            country.Open = () => App.Screens.Push(new CountryPickerScreen(country.Value, code =>
            {
                country.Set(code);
                return Task.CompletedTask;
            }));
            Answers.SetCountry(country.Value);   // the device country is an answer
            country.Changed += code =>
            {
                Answers.SetCountry(code);
                UpdateState();
            };
            nextButtons[SetupStep.Country] = OnClick("country-next", Next);

            preview = new AvatarImage();
            preview.AddToClassList("profile-setup__preview-image");
            Q<VisualElement>("preview-slot").Add(preview);
            previewName = Q<Label>("preview-name");
            avatars = new AvatarPicker(Q<VisualElement>("avatar-grid"));
            avatars.Changed += id =>
            {
                Answers.SetAvatar(id);
                preview.Set(id, avatars.KindOf(id));
                Motion.Bloom(preview);
                UpdateState();
            };
            avatarLoading = Q<VisualElement>("avatar-loading");
            avatarError = Q<VisualElement>("avatar-error");
            OnClick("avatar-retry", LoadAvatars);
            nextButtons[SetupStep.Avatar] = OnClick("continue-button", Next);
            OnClick("change-username", () => ShowStep(SetupStep.Username));

            language.Add(Loc.English, Q<Button>("choice-en"));
            language.Add(Loc.Gujarati, Q<Button>("choice-gu"));
            Answers.SetLanguage(Loc.Language);   // pre-selected: the current app language is an answer
            language.Select(Answers.Language, notify: false);
            language.Changed += lang =>
            {
                // The content language only: stored for POST /me/profile (contentLanguage); the menus stay as they are.
                Answers.SetLanguage(lang);
                UpdateState();
            };
            nextButtons[SetupStep.Language] = OnClick("language-next", Next);

            KeyboardAvoider.Attach(scroll);
            var suggested = ExploreHandoverFlow.SuggestedUsername(Handover);
            username.Prefill(suggested);   // checked at once: "Checking…", then Continue as soon as it is available
            if (!FromExplore) LoadAvatars();   // while the user types the username (from Explore: the avatar is chosen)
            Loc.LanguageChanged += OnLanguageChanged;
            UpdateState();
        }

        protected override void OnDestroy()
        {
            Loc.LanguageChanged -= OnLanguageChanged;
            country?.Dispose();
        }

        // Every text was re-localized: the cards show the stored answer and Continue is recomputed now and once more
        // on the next frame, after the re-layout of the new texts has finished.
        void OnLanguageChanged()
        {
            language.Select(Answers.Language, notify: false);
            UpdateState();
            Root.schedule.Execute(UpdateState);
        }

        protected override void OnShow()
        {
            if (Step == SetupStep.Username) username.Focus();
            language.Select(Answers.Language, notify: false);   // the stored answer, never re-read from the UI
            UpdateState();
        }

        /// <summary>Every step's Continue, from the stored answers (pre-selected values count).</summary>
        void UpdateState() => ApplyContinue(nextButtons, Answers, username.CanContinue);

        /// <summary>Enables each step's Continue: step 1 by the live username check, steps 2–4 by the stored answers.</summary>
        public static void ApplyContinue(IReadOnlyDictionary<SetupStep, Button> buttons, SetupAnswers answers, bool usernameLiveOk)
        {
            foreach (var pair in buttons) pair.Value.SetEnabled(answers.CanContinue(pair.Key, usernameLiveOk));
        }

        bool CanContinue(SetupStep step) => Answers.CanContinue(step, username.CanContinue);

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
                var available = list?.avatars ?? new List<AvatarView>();
                avatars.SetAvatars(available);
                if (avatars.Count == 0) avatarError.style.display = DisplayStyle.Flex;
                var explore = ExploreHandoverFlow.AvatarToSelect(Handover, available.ConvertAll(a => a.id), avatars.Selected);
                if (explore.HasValue) avatars.Select(explore.Value, notify: false);
                Answers.SetAvatar(avatars.Selected);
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

        /// <summary>Continue on the current step: the next step, or after the last one the Path screen.</summary>
        void Next()
        {
            if (created || !CanContinue(Step)) return;
            if (Step == SetupStep.Username) Answers.AcceptUsername(username.Value);
            var next = ProfileSetupFlow.Next(Step, FromExplore);
            if (next == null)
            {
                if (FromExplore) CreateFromExplore();
                else App.Screens.Push(ModeScreen.ForNewProfile(this));
                return;
            }
            if (next == SetupStep.Avatar) previewName.text = Username;   // the user's own text, not a translation
            ShowStep(next.Value);
        }

        /// <summary>From Explore, after the Language step: the profile with the Explore avatar and path, then the import.</summary>
        void CreateFromExplore()
        {
            if (IsSubmitting || !Answers.ReadyToCreate) return;
            var mode = ExploreSetupPath(Handover);
            var button = nextButtons[SetupStep.Language];
            Submit(button, async () =>
            {
                var profile = await creator.Create(mode);
                created = true;
                button.SetEnabled(false);
                Motion.Celebrate(button);
                creator.Congratulate(profile);
            }, e => creator.Failed(e, null));
        }

        public static SignupStep ToSignupStep(SetupStep step) => step switch
        {
            SetupStep.Username => SignupStep.Username,
            SetupStep.Country => SignupStep.Country,
            SetupStep.Avatar => SignupStep.Avatar,
            _ => SignupStep.Language,
        };

        /// <summary>The path chosen in Explore setup (Satsang if the record has none).</summary>
        public static string ExploreSetupPath(ExploreHandover h) =>
            h != null && UserSettings.IsValidMode(h.Mode) ? h.Mode : UserSettings.Satsang;

        /// <summary>Soft step change: the current step fades out, the other rises in (falls in when going back).</summary>
        void ShowStep(SetupStep step)
        {
            if (step == Step) return;
            SoftKeyboard.Dismiss(Root);   // only the username step has a text field: close the keyboard
            bool forward = step > Step;
            var from = steps[Step];
            var to = steps[step];
            Step = step;
            float slide = AnimationConfig.ScreenSlide;
            from.pickingMode = PickingMode.Ignore;
            UiFade.Out(from, AnimationConfig.ScreenOut, () =>
            {
                scroll.scrollOffset = Vector2.zero;
                to.pickingMode = PickingMode.Position;
                UiFade.In(to, AnimationConfig.ScreenIn, from: new Vector2(0, forward ? slide : -slide / 2f));
                if (step == SetupStep.Username) username.Focus();
                UpdateState();   // again once the step is on screen (an answer may have arrived meanwhile)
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
            Answers.RejectUsername();
            ShowStep(SetupStep.Username);
        }

        public override bool OnBack()
        {
            if (created || IsSubmitting) return true;   // the profile is being opened
            var previous = ProfileSetupFlow.Previous(Step, FromExplore);
            if (previous != null)
            {
                ShowStep(previous.Value);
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
