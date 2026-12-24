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
    /// Sign Up steps 3 to 5 of 5 (Just me; a parent: 3 and 4 of 4), after the email is verified, on one screen with a soft
    /// transition (<see cref="ProfileSetupFlow"/>). Step 4 "Loyadham Online Classes" (client, 21 Nov 2026; Just me only):
    ///   <see cref="StudentQuestionView"/>; Next needs a complete answer; it is saved for the new profile right after
    ///   POST /me/profile (PUT /profiles/{id}/student-status, <see cref="StudentStatusSaver"/>: retry on errors).
    ///   3 "Your Preferences" — Just me: the path (Sanatan / Satsang), the Content Language (questions, games, PDFs,
    ///     learning content; never the menus) and the country / region (pre-selected from the device region, private).
    ///     A parent (<see cref="ForParent"/>): the app language (a tap switches the app and saves it to the account).
    ///   4 "Avatar &amp; Finish" — Just me: the avatar grid; the username from step 2 (<see cref="AppServices.PendingUsername"/>)
    ///     or, when it is not known (a restart after verification) or the server refused it, a username field here; an
    ///     optional "Referral code (optional)" field (only while the account may still apply one; a typed code is applied
    ///     on Finish with POST /me/referral/apply, a refusal shows under the field, empty never blocks). Finish creates the
    ///     profile with POST /me/profile (username, avatar, path, country, content language) → Explore import →
    ///     Congratulations (+100 Sparks) → Home. A parent: the referral code, Finish → Congratulations → "Add your first
    ///     child" (the parent area).
    /// From Explore (<see cref="IExploreHandover"/>): the Explore path and avatar are used (not asked again), the
    /// nickname was pre-filled in step 2. Back: step 4 → 3 (every answer kept); on step 3 "Leave setup?" (Cancel /
    /// Leave) → log out → Welcome (a parent: the parent area, the account is complete); never back to the email code.
    /// </summary>
    public class ProfileSetupScreen : AppScreen
    {
        public static int Steps => ProfileSetupFlow.Count;

        readonly bool parent;

        public ProfileSetupScreen() : this(false) { }

        ProfileSetupScreen(bool parent) { this.parent = parent; }

        /// <summary>A new parent account right after the email code: app language, referral code, Congratulations.</summary>
        public static ProfileSetupScreen ForParent() => new ProfileSetupScreen(true);

        public bool IsParentSetup => parent;

        public bool FromExplore => Answers.FromExplore;

        UsernameField username;
        CountryField country;
        AvatarPicker avatars;
        AvatarImage preview;
        FormField referralCode;
        readonly ChoiceGroup path = new ChoiceGroup();
        readonly ChoiceGroup contentLanguage = new ChoiceGroup();
        readonly ChoiceGroup appLanguage = new ChoiceGroup();
        readonly Dictionary<SetupStep, VisualElement> steps = new Dictionary<SetupStep, VisualElement>();
        Button preferencesNext, studentNext, finish;
        StudentQuestionView student;
        bool referralOffered, referralApplied;
        VisualElement avatarLoading, avatarError, usernameSection, referralSection, referralEntry, referralDone;
        Label previewName;
        ScrollView scroll;
        NewProfile creator;
        bool loadingAvatars, created, needsUsername;

        /// <summary>Every answer, stored when it is given; Continue and Finish read only this (never the UI).</summary>
        public SetupAnswers Answers { get; } = new SetupAnswers();

        public SetupStep Step { get; private set; } = SetupStep.Preferences;

        /// <summary>The profile's name: from step 2, or the Finish step's field (cleaned as the server stores it).</summary>
        public string Username => Answers.Username ?? username.Value;

        public int AvatarId => Answers.AvatarId ?? 0;

        /// <summary>The chosen country / region (ISO code). Private: sent only with POST /me/profile.</summary>
        public string Country => Answers.Country;

        /// <summary>The Content Language (questions, games, PDFs, learning content).</summary>
        public string ContentLanguage => Answers.Language;

        /// <summary>The chosen path (Sanatan / Satsang); from Explore the Explore path.</summary>
        public string Mode => Answers.Mode;

        /// <summary>The Finish step shows a username field (no name from step 2, or the server refused it).</summary>
        public bool AsksUsername => needsUsername;

        /// <summary>What an Explore profile on this device brings in (null without one).</summary>
        public ExploreHandover Handover { get; private set; }

        protected override string UxmlPath => "Screens/ProfileSetup";

        public override bool ShowsBackArrow => true;   // the same as Android Back (client, 30 Oct 2026)

        protected override string BackArrowLabelKey => "setup.back";

        public override bool FestiveBackground => true;   // the client's festive picture with the Mandir (client, 16 / 18 Nov 2026)
        public override OnboardingSound Onboarding => OnboardingSound.On;   // the onboarding loop plays softly (30 Nov 2026)

        protected override void OnCreate()
        {
            scroll = Q<ScrollView>("scroll");
            steps[SetupStep.Preferences] = Q<VisualElement>("step-preferences");
            steps[SetupStep.Student] = Q<VisualElement>("step-student");
            steps[SetupStep.Finish] = Q<VisualElement>("step-finish");
            Answers.Parent = parent;
            if (!parent)
            {
                Handover = App.ExploreHandoverForSetup();   // signed up from Explore: kept on the device until imported
                Answers.FromExplore = Handover != null;
            }
            if (FromExplore)
            {
                Answers.SetAvatar(Handover.AvatarId > 0 ? Handover.AvatarId : (int?)null);   // not asked again
                Answers.SetMode(ExploreSetupPath(Handover));
            }
            creator = new NewProfile(App, this, this);
            var flow = parent ? SignupFlow.Parent : FromExplore ? SignupFlow.JustMeFromExplore : SignupFlow.JustMe;
            foreach (var step in ProfileSetupFlow.Order)
                ShowProgress(Q<Label>("step-label-" + (int)step), SignupProgress.Number(flow, ProfileSetupFlow.ToSignupStep(step)), SignupProgress.Count(flow));

            Answers.AcceptUsername(parent ? null : App.PendingUsername);   // chosen and checked in step 2
            needsUsername = !parent && Answers.Username == null;

            SetText(Q<Label>("preferences-subtitle"), parent ? "signup.preferences_parent_subtitle" : "signup.preferences_subtitle");
            SetText(Q<Label>("finish-title"), parent ? "signup.finish_title_parent" : "signup.finish_title");
            Show(Q<VisualElement>("path-section"), !parent && !FromExplore);
            Show(Q<VisualElement>("content-language-section"), !parent);
            Show(Q<VisualElement>("country-section"), !parent);
            Show(Q<VisualElement>("app-language-section"), parent);
            Show(Q<VisualElement>("avatar-section"), !parent && !FromExplore);
            Show(Q<VisualElement>("preview"), !parent);
            Show(Q<VisualElement>("parent-ready"), parent);   // "You're all set! Next, add your first child."

            // ---- Step 3: Your Preferences ----
            path.Add(UserSettings.Sanatan, Q<Button>("choice-sanatan"));
            path.Add(UserSettings.Satsang, Q<Button>("choice-satsang"));
            path.Changed += mode =>
            {
                Answers.SetMode(mode);
                UpdateState();
            };
            contentLanguage.Add(Loc.English, Q<Button>("choice-en"));
            contentLanguage.Add(Loc.Gujarati, Q<Button>("choice-gu"));
            Answers.SetLanguage(Loc.Language);   // pre-selected: the current app language is an answer
            contentLanguage.Changed += lang =>
            {
                Answers.SetLanguage(lang);   // the content language only; the menus stay as they are
                UpdateState();
            };
            appLanguage.Add(Loc.English, Q<Button>("app-en"));
            appLanguage.Add(Loc.Gujarati, Q<Button>("app-gu"));
            appLanguage.Changed += lang => Run(() => App.Settings.SetLanguage(lang));   // a parent: switches at once, saved on the account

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
            preferencesNext = OnClick("preferences-next", Next);

            // ---- Step 4: Loyadham Online Classes (Just me; the answer lives in Answers.Student) ----
            student = new StudentQuestionView(steps[SetupStep.Student], StudentAudience.Self, StudentRewards.From(App.Config),
                () => StudentStatus.FormUrl(App.Config), SetText, Answers.Student);
            student.Changed += UpdateState;
            studentNext = OnClick("student-next", Next);

            // ---- Step 4: Avatar & Finish ----
            preview = new AvatarImage();
            preview.AddToClassList("profile-setup__preview-image");
            Q<VisualElement>("preview-slot").Add(preview);
            if (FromExplore && Handover.AvatarId > 0) preview.Set(Handover.AvatarId);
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

            usernameSection = Q<VisualElement>("username-section");
            username = new UsernameField(Root, "username", App.Auth.CheckUsername);
            username.Changed += UpdateState;
            username.Submit = Finish;
            Show(usernameSection, needsUsername);
            if (needsUsername) username.Prefill(ExploreHandoverFlow.SuggestedUsername(Handover));   // a restart from Explore

            referralSection = Q<VisualElement>("referral-section");
            referralEntry = Q<VisualElement>("referral-entry");
            referralDone = Q<VisualElement>("referral-done");
            referralCode = new FormField(Root, "referral-code", FieldKind.Text, ReferralRules.OptionalFieldError);
            referralCode.Field.textEdition.autoCorrection = false;   // codes are not words
            referralCode.Field.textEdition.keyboardType = TouchScreenKeyboardType.ASCIICapable;
            referralCode.Field.textEdition.maxLength = ReferralRules.FieldMaxLength;
            referralCode.Submit = Finish;
            referralCode.Changed += CleanReferralCode;

            finish = OnClick("finish-button", Finish);
            KeyboardAvoider.Attach(scroll);
            if (!parent && !FromExplore) LoadAvatars();   // while step 3 is answered
            LoadReferral();
            Loc.LanguageChanged += OnLanguageChanged;
            SelectStoredAnswers();
            UpdateState();
        }

        protected override void OnDestroy()
        {
            Loc.LanguageChanged -= OnLanguageChanged;
            country?.Dispose();
        }

        static void Show(VisualElement element, bool show) => element.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;

        // Every text was re-localized: the cards show the stored answers and the buttons are recomputed now and once more
        // on the next frame, after the re-layout of the new texts has finished.
        void OnLanguageChanged()
        {
            SelectStoredAnswers();
            UpdateState();
            Root.schedule.Execute(UpdateState);
        }

        protected override void OnShow()
        {
            if (Step == SetupStep.Finish && needsUsername) username.Focus();
            SelectStoredAnswers();   // the stored answers, never re-read from the UI
            UpdateState();
        }

        void SelectStoredAnswers()
        {
            if (Answers.Mode != null) path.Select(Answers.Mode, notify: false);
            if (Answers.Language != null) contentLanguage.Select(Answers.Language, notify: false);
            appLanguage.Select(Loc.Language, notify: false);
            student?.Refresh();
        }

        /// <summary>Continue (step 3) and Finish (step 4), from the stored answers; Finish also by the username field's live check.</summary>
        void UpdateState()
        {
            ApplyButtons(preferencesNext, finish, Answers, needsUsername && username.CanContinue, created);
            studentNext?.SetEnabled(!created && Answers.CanContinue(SetupStep.Student));   // Yes, or No + the follow-up
            previewName.text = needsUsername ? username.Value : Answers.Username;   // the user's own text, not a translation
        }

        /// <summary>Enables step 3's Continue and step 4's Finish from the stored answers (tests drive this too).</summary>
        public static void ApplyButtons(Button preferencesNext, Button finish, SetupAnswers answers, bool usernameLiveOk, bool created = false)
        {
            preferencesNext.SetEnabled(answers.CanContinue(SetupStep.Preferences));
            finish.SetEnabled(!created && answers.CanContinue(SetupStep.Finish, usernameLiveOk));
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
                var available = list?.avatars ?? new List<AvatarView>();
                avatars.SetAvatars(available);
                if (avatars.Count == 0) avatarError.style.display = DisplayStyle.Flex;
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

        // ---- Referral code (optional; the server decides, codes are never logged) ----

        /// <summary>The optional code field only while the account may still apply one (offline / server error: hidden).</summary>
        async void LoadReferral()
        {
            ReferralView view = null;
            try { view = await App.Auth.GetReferral(); }
            catch (ApiException) { /* offline: a code can still be entered in Settings within the window */ }
            if (IsDestroyed) return;
            referralOffered = ReferralRules.ShowsEnterRow(view);
            Show(referralSection, referralOffered);
        }

        /// <summary>Upper case, letters and digits only, at most 8 (typed or pasted).</summary>
        void CleanReferralCode()
        {
            var field = referralCode.Field;
            var raw = field.value ?? "";
            var clean = ReferralRules.CleanTyped(raw, field.cursorIndex, out int caret);
            if (clean != raw) TextEditing.SetText(field, clean, caret);
        }

        /// <summary>A code was typed and not applied yet (the section is shown only while one may be applied).</summary>
        bool ReferralPending =>
            referralOffered && !referralApplied
            && ReferralRules.Normalize(referralCode.Value).Length > 0;

        /// <summary>
        /// Finish with a typed code: POST /me/referral/apply first (POST /auth/register has no referral field). Applied
        /// once only (a later Finish retry after a profile error does not send it again).
        /// </summary>
        async Task ApplyReferral()
        {
            var r = await App.Auth.ApplyReferral(ReferralRules.Normalize(referralCode.Value), App.InstallId);
            referralApplied = true;
            SetText(Q<Label>("referral-done-text"), Plural.Key(ReferralRules.SuccessKey(r?.applied?.status), r?.applied?.sparks ?? 0), (r?.applied?.sparks ?? 0).ToString(System.Globalization.CultureInfo.InvariantCulture));
            Show(referralEntry, false);
            Show(referralDone, true);
        }

        // ---- Steps ----

        /// <summary>Next on step 3 → 4 (a parent: → Finish) and on step 4 → 5, once the step is complete.</summary>
        void Next()
        {
            var next = ProfileSetupFlow.Next(Step, parent);
            if (created || next == null || !Answers.CanContinue(Step)) return;
            ShowStep(next.Value);
        }

        /// <summary>Finish: Just me creates the profile; a parent goes to Congratulations.</summary>
        void Finish()
        {
            if (created || IsSubmitting || Step != SetupStep.Finish) return;
            if (!parent)
            {
                if (needsUsername)
                {
                    if (!username.CanContinue) return;
                    Answers.AcceptUsername(username.Value);
                }
                if (!Answers.ReadyToCreate) return;
            }
            bool withCode = ReferralPending;   // empty: Finish never waits for it
            if (withCode)
            {
                referralCode.Touch();
                if (!referralCode.IsValid) return;   // the format message shows under the field
            }
            if (parent && !withCode)
            {
                FinishParent();
                return;
            }
            bool codeRefused = false;
            Submit(finish, async () =>
            {
                if (withCode)
                {
                    codeRefused = true;
                    await ApplyReferral();
                    codeRefused = false;
                }
                if (parent)
                {
                    FinishParent();
                    return;
                }
                var profile = await creator.Create(Answers.Mode);   // from Explore: imported too
                created = true;
                App.PendingUsername = null;
                finish.SetEnabled(false);
                // Step 4's answer for the new profile (offline / server error: Try again / Later; never blocks the profile).
                if (profile != null) await StudentStatusSaver.Save(App, profile.id, Answers.Student);
                Motion.Celebrate(finish);
                creator.Congratulate(profile);
            }, e =>
            {
                if (codeRefused)
                {
                    // Invalid / own / expired code: shown under the field; Finish waits until it is fixed or cleared.
                    referralCode.ShowServerError(ReferralRules.ErrorKey(e));
                    return;
                }
                if (needsUsername) Answers.RejectUsername();   // typed here: checked again before the next try
                creator.Failed(e, null);
            });
        }

        /// <summary>A parent: "Congratulations, {first name}!" with the reserved +100 Sparks, then "Add your first child".</summary>
        async void FinishParent()
        {
            created = true;
            finish.SetEnabled(false);
            MeResponse me = null;
            try
            {
                using (App.Shell.Loading()) me = await App.Auth.GetMe();
            }
            catch (Exception) { /* offline / server: no name, no Sparks line */ }
            if (IsDestroyed) return;
            var name = Congratulations.NameFor(me?.account?.firstName, null);
            App.Screens.ResetTo(new CongratulationsScreen(name, App.ShowSignedInStart, sparks: Congratulations.SparksFor(me?.account?.signupBonus)));
        }

        /// <summary>The path chosen in Explore setup (Satsang if the record has none).</summary>
        public static string ExploreSetupPath(ExploreHandover h) =>
            h != null && UserSettings.IsValidMode(h.Mode) ? h.Mode : UserSettings.Satsang;

        /// <summary>Soft step change: the current step fades out, the other rises in (falls in when going back).</summary>
        void ShowStep(SetupStep step)
        {
            if (step == Step) return;
            SoftKeyboard.Dismiss(Root);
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
                if (step == SetupStep.Finish && needsUsername) username.Focus();
                UpdateState();   // again once the step is on screen (an answer may have arrived meanwhile)
            }, to: new Vector2(0, forward ? -slide / 2f : slide));
            UpdateState();
        }

        /// <summary>
        /// POST /me/profile refused the username (taken a moment ago, blocked word …): the Finish step shows the username
        /// field with the name and the message, and Finish waits for an available name.
        /// </summary>
        public void ShowUsernameError(UsernameState state, string key)
        {
            var refused = Answers.Username ?? username.Value;
            Answers.RejectUsername();
            App.PendingUsername = null;
            needsUsername = true;
            Show(usernameSection, true);
            if (!string.IsNullOrEmpty(refused) && username.Value != refused) TextEditing.SetText(username.Field, refused, refused.Length);
            username.ShowServerError(state, key);
            if (Step != SetupStep.Finish) ShowStep(SetupStep.Finish);
            UpdateState();
            scroll.ScrollTo(username.Field);
        }

        public override bool OnBack()
        {
            if (created || IsSubmitting) return true;   // the profile is being opened
            var previous = ProfileSetupFlow.Previous(Step, parent);
            if (previous != null)
            {
                ShowStep(previous.Value);
                return true;
            }
            AskToLeave();
            return true;   // root screen: never the exit prompt here
        }

        /// <summary>
        /// Back on the first step (client, 16 Nov 2026): "Leave setup?" (Cancel / Leave). Leave never goes back to the email
        /// code (the email is verified): a parent → "Who is playing?" (the account is complete); Just me → log out →
        /// Welcome (the profile is not created; logging in again finishes it).
        /// </summary>
        async void AskToLeave()
        {
            var shell = App.Shell;
            if (!await ConfirmLeaveSetup() || IsDestroyed || created) return;
            if (parent)
            {
                App.ShowSignedInStart();
                return;
            }
            try
            {
                using (shell.Loading()) await App.Auth.Logout();
            }
            catch (Exception e) { Debug.LogException(e); }
            App.Screens.ResetTo(new WelcomeScreen());
        }
    }
}
