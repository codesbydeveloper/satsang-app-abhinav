using System;
using System.Collections.Generic;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Add child (parent accounts), one screen in 4 steps (3 until 21 Nov 2026, when step 3 "Loyadham Online Classes"
    /// was added for each child: <see cref="StudentQuestionView"/> with the child wording, saved for the new child right
    /// after POST /profiles with <see cref="StudentStatusSaver"/>; step 4 is Avatar &amp; finish) with a soft transition, like the 4-step Sign Up (client,
    /// 3 Nov 2026): 1 About your child — username (live check) + birthday (date picker, neutral wording);
    /// 2 Preferences — country / region (pre-selected from the device region, searchable list, private), the child's
    /// Content Language (questions, games, PDFs, learning content; pre-selected from the parent's app language; the
    /// parent's app does not switch) and the path; 3 Avatar &amp; finish — avatar + parental consent → POST /profiles →
    /// the festive Congratulations page for every new child (client, 18 Nov 2026): the child's username and the age
    /// group the server worked out; "Let's start" → Set Parent PIN after the first child, else back to the parent area.
    /// Each step's Continue stays disabled until that step's answers are valid.
    /// Before Congratulations the parent is offered the child's own login (optional, 28 Dec 2026:
    /// <see cref="ChildLoginOfferScreen"/>). Children have no email or phone. The birthday is kept in memory only until it is sent; it is never shown
    /// again or logged. After the first child the parent sets the Parent PIN straight away.
    /// Back: one step back (everything entered stays); on step 1 "Leave setup?" (Cancel / Leave) → back to where Add
    /// child was opened.
    /// From Explore (a parent's "Yes" to "Use your Explore progress for your first child?"): the nickname is pre-filled
    /// as the username (live-checked, editable), the Explore avatar and path are selected; after POST /profiles the
    /// Explore record goes into the new child (POST /me/explore-import) and is deleted from the device only on success.
    /// </summary>
    public class AddChildScreen : AppScreen, IParentAreaScreen
    {
        public const int Steps = 4;
        const int AboutStep = 1, PreferencesStep = 2, StudentStep = 3, FinishStep = 4;

        UsernameField username;
        AvatarPicker avatars;
        AvatarImage preview;
        readonly ChoiceGroup path = new ChoiceGroup();
        readonly ChoiceGroup language = new ChoiceGroup();
        CountryField country;
        SwitchControl consent;
        readonly Dictionary<int, VisualElement> steps = new Dictionary<int, VisualElement>();
        Button next1, next2, next3, create;
        StudentQuestionView student;
        Label birthdayValue, birthdayError, createError, previewName;
        Button birthdayField;
        VisualElement avatarLoading, avatarError;
        ScrollView scroll;
        DateTime? dob;            // never shown after this screen, never logged
        ProfileView created;
        bool firstChild, loadingAvatars;
        string acceptedUsername;   // the name step 1 was left with (a re-check of it keeps the later steps enabled)
        string childLanguage;      // step 2's Content Language answer, stored on the tap (never re-read from the cards)

        public int Step { get; private set; } = 1;

        /// <summary>The Explore record going into this child, or null.</summary>
        public ExploreHandover Handover { get; }

        public AddChildScreen(ExploreHandover handover = null) { Handover = handover; }

        // Opened from the parent area (PIN set): it closes with the area's lock. The very first child (no PIN yet) does not.
        public bool ClosesWhenLocked => App?.Auth.Current?.account?.parentPinSet == true;

        protected override string UxmlPath => "Screens/AddChild";

        public override bool ShowsBackArrow => true;   // the same as Android Back (client, 30 Oct 2026)

        protected override string BackArrowLabelKey => "setup.back";

        public override bool FestiveBackground => true;   // the client's festive picture with the Mandir (client, 16 / 18 Nov 2026)
        public override OnboardingSound Onboarding => OnboardingSound.On;   // the onboarding loop plays softly (30 Nov 2026)

        protected override void OnCreate()
        {
            scroll = Q<ScrollView>("scroll");
            for (int i = 1; i <= Steps; i++)
            {
                steps[i] = Q<VisualElement>("step-" + i);
                ShowProgress(Q<Label>("step-label-" + i), i, SignupProgress.Count(SignupFlow.AddChild));
            }
            firstChild = ParentService.Children(App.Auth.Current).Count == 0;

            username = new UsernameField(Root, "username", App.Auth.CheckUsername);
            username.Changed += UpdateState;
            username.Submit = () => { if (dob.HasValue) Go(PreferencesStep); else PickBirthday(); };   // "Next": the birthday
            next1 = OnClick("next-1", () => Go(PreferencesStep));
            OnClick("cancel", () => App.Screens.PopWithoutAsking(this));

            birthdayField = OnClick("birthday-field", PickBirthday);
            birthdayValue = Q<Label>("birthday-value");
            birthdayError = Q<Label>("birthday-error");
            Loc.LanguageChanged += ShowBirthday;   // month names follow the language
            Loc.LanguageChanged += OnLanguageChanged;   // the texts were rebuilt: the buttons keep their state

            country = new CountryField(Root, "country-field", DeviceRegion.Country());   // the parent can change it
            country.Open = () => App.Screens.Push(new CountryPickerScreen(country.Value, code =>
            {
                country.Set(code);
                return System.Threading.Tasks.Task.CompletedTask;
            }, inParentArea: ClosesWhenLocked));
            country.Changed += _ => UpdateState();

            preview = new AvatarImage();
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

            // The child's Content Language (questions, games, PDFs, learning content; client, 3 Nov 2026): a choice for the
            // profile only; the parent's app stays. The child's app language starts as the parent's (Edit child changes it).
            language.Add(Loc.English, Q<Button>("choice-en"));
            language.Add(Loc.Gujarati, Q<Button>("choice-gu"));
            childLanguage = App.Settings.Language;   // pre-selected: the app language is an answer
            language.Select(childLanguage, notify: false);
            language.Changed += lang =>
            {
                childLanguage = lang;
                UpdateState();
            };

            path.Add(UserSettings.Sanatan, Q<Button>("choice-sanatan"));
            path.Add(UserSettings.Satsang, Q<Button>("choice-satsang"));
            path.Changed += _ => UpdateState();
            next2 = OnClick("next-2", () => Go(StudentStep));

            // Step 3: Loyadham Online Classes for this child (stored on every tap; saved after the child is created).
            student = new StudentQuestionView(steps[StudentStep], StudentAudience.Child, StudentRewards.From(App.Config),
                () => StudentStatus.FormUrl(App.Config), SetText);
            student.Changed += UpdateState;
            next3 = OnClick("next-3", () => Go(FinishStep));

            consent = new SwitchControl(Root, "consent");
            consent.Changed += _ => UpdateState();
            OnClick("privacy-link", () => { if (!AppLinks.Open(AppLinks.PrivacyPolicy)) App.Shell.Toast(Loc.Get("legal.unavailable")); });
            createError = Q<Label>("create-error");
            create = OnClick("create-button", Create);

            KeyboardAvoider.Attach(scroll);
            var suggested = ExploreHandoverFlow.SuggestedUsername(Handover);
            username.Prefill(suggested);   // checked at once: "Checking…", then Continue as soon as it is available
            var explorePath = ExploreHandoverFlow.ModeToSelect(null, Handover);
            if (explorePath != null) path.Select(explorePath, notify: false);
            LoadAvatars();
            ShowBirthday();
            UpdateState();
        }

        protected override void OnDestroy()
        {
            Loc.LanguageChanged -= ShowBirthday;
            Loc.LanguageChanged -= OnLanguageChanged;
            country?.Dispose();
            dob = null;
        }

        protected override void OnShow()
        {
            if (Step == AboutStep) username.Focus();
            UpdateState();
        }

        // The parent's app language changed (texts re-localized): the buttons follow the stored answers, now and
        // once more on the next frame, after the re-layout.
        void OnLanguageChanged()
        {
            language.Select(childLanguage, notify: false);
            UpdateState();
            Root.schedule.Execute(UpdateState);
        }

        bool UsernameOk => ProfileSetupFlow.UsernameAnswered(username.CanContinue, username.Checker.State, acceptedUsername, username.Value);

        bool AboutDone => UsernameOk && dob.HasValue;

        bool PreferencesDone => Countries.IsValid(country.Value) && childLanguage != null && path.Selected != null;

        /// <summary>Step 3: Yes, or No + the follow-up.</summary>
        bool StudentDone => student != null && student.Answer.IsComplete;

        /// <summary>Every step's button, from the answers as they are now (pre-selected values count).</summary>
        void UpdateState()
        {
            next1.SetEnabled(AboutDone);
            next2.SetEnabled(PreferencesDone);   // pre-selected country and language count; a ticked card always means Continue
            next3?.SetEnabled(StudentDone);
            create.SetEnabled(AboutDone && PreferencesDone && StudentDone && avatars.Selected.HasValue && consent.Value);
        }

        // ---- Birthday ----

        async void PickBirthday()
        {
            SoftKeyboard.Dismiss(Root);   // the wheels open as a sheet; the username keyboard closes first
            var picked = await App.Shell.PickDate(AboutYouScreen.BirthdayOptions(AgeGate.Today(), dob));
            if (picked == null) return;
            dob = picked;
            birthdayError.style.display = DisplayStyle.None;
            birthdayField.RemoveFromClassList("date-field--error");
            ShowBirthday();
            UpdateState();
        }

        void ShowBirthday()
        {
            bool has = dob.HasValue;
            if (has) birthdayValue.text = DatePicker.Format(dob.Value);
            else SetText(birthdayValue, "add_child.birthday_placeholder");
            birthdayField.EnableInClassList("date-field--empty", !has);
        }

        void ShowBirthdayError(string key)
        {
            SetText(birthdayError, key);
            birthdayError.style.display = DisplayStyle.Flex;
            birthdayField.AddToClassList("date-field--error");
            Motion.GentleShake(birthdayField);
        }

        // ---- Avatars ----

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
                if (explore.HasValue)
                {
                    avatars.Select(explore.Value, notify: false);
                    preview.Set(explore.Value, avatars.KindOf(explore.Value));
                }
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"AddChildScreen: avatars failed ({e.Status} {e.Code})");
                if (!IsDestroyed) avatarError.style.display = DisplayStyle.Flex;
            }
            finally
            {
                loadingAvatars = false;
                if (!IsDestroyed) avatarLoading.style.display = DisplayStyle.None;
            }
            UpdateState();
        }

        // ---- Steps ----

        void Go(int step)
        {
            switch (step)
            {
                case PreferencesStep when !AboutDone: return;
                case PreferencesStep when AgeGate.AgeOn(dob.Value, AgeGate.Today()) > 18:
                    ShowBirthdayError("add_child.too_old");
                    return;
                case StudentStep when !AboutDone || !PreferencesDone: return;
                case FinishStep when !AboutDone || !PreferencesDone || !StudentDone: return;
            }
            if (step == PreferencesStep && Step == AboutStep) acceptedUsername = username.Value;
            if (step == FinishStep) previewName.text = username.Value;   // the child's own name
            ShowStep(step);
        }

        void ShowStep(int step)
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
                if (step == AboutStep) username.Focus();
                UpdateState();   // again once the step is on screen (an answer may have arrived meanwhile)
            }, to: new Vector2(0, forward ? -slide / 2f : slide));
            UpdateState();
        }

        public override bool OnBack()
        {
            if (Step > AboutStep) { ShowStep(Step - 1); return true; }   // everything entered stays
            if (IsSubmitting) return true;
            AskToLeave();   // step 1: "Leave setup?" → back to where Add child was opened
            return true;
        }

        async void AskToLeave()
        {
            if (!await ConfirmLeaveSetup() || IsDestroyed || IsSubmitting) return;
            App.Screens.PopWithoutAsking(this);
            if (App.Screens.Current == this) App.Screens.ResetTo(new ParentHomeScreen());   // opened as the root
        }

        // ---- Create ----

        void Create()
        {
            if (!create.enabledSelf || IsSubmitting) return;
            createError.style.display = DisplayStyle.None;
            var request = new AddChildRequest
            {
                username = username.Value,
                avatarId = avatars.Selected ?? 0,
                dob = AgeGate.ToIso(dob.Value),
                mode = path.Selected,
                contentLanguage = childLanguage ?? App.Settings.Language,
                country = country.Value,   // always sent (private)
                parentalConsent = consent.Value,
            };
            Submit(create, async () =>
            {
                created = await App.Parent.AddChild(request);
                dob = null;   // sent; not kept
                // Step 3's answer for this child only (offline / server error: Try again / Later; the child exists either way).
                if (created != null) await StudentStatusSaver.Save(App, created.id, student.Answer);
                if (Handover != null && created != null)
                {
                    // Into this child; deleted from the device only on success (else retried at the next launch).
                    try { await App.ImportExplore(created.id); }
                    catch (Exception ex) { Debug.LogException(ex); }
                }
                if (created != null)
                {
                    // Optional, after the numbered steps (28 Dec 2026): "Let your child log in by themselves" (can be skipped;
                    // later: Parent area → Child's own login). The child exists either way; then Congratulations as before.
                    request.dob = null;   // the request lives on in the callback: never the birthday
                    App.Screens.Replace(new ChildLoginOfferScreen(created, () => AfterOwnLogin(request)));
                    return;
                }
                Finish();
            }, OnCreateFailed);
        }

        /// <summary>The own-login offer was answered or skipped (it is the screen on top now; this one is gone).</summary>
        void AfterOwnLogin(AddChildRequest request)
        {
            if (created != null && App.Congratulations.TryClaim(created.id))
            {
                // Every new child (client, 18 Nov 2026): "Congratulations, {child}!" with the age group (no Sparks:
                // the sign-up bonus belongs to the account, not to a child profile).
                ShowCongratulations(created.username ?? request.username, created.ageGroup);
                return;
            }
            if (firstChild) AfterFirstChild(App);
            else if (App.Screens.Count > 1) App.Screens.PopWithoutAsking(App.Screens.Current);
            else App.Screens.ResetTo(new ParentHomeScreen());
        }

        /// <summary>
        /// The festive Congratulations page replaces Add child. "Let's start": after the first child the Parent PIN (as
        /// before), later children back to where Add child was opened (the parent area, the new child in the list).
        /// </summary>
        void ShowCongratulations(string childName, string ageGroup)
        {
            var app = App;
            bool first = firstChild;
            CongratulationsScreen congrats = null;
            congrats = new CongratulationsScreen(childName, () =>
            {
                if (first) AfterFirstChild(app);
                else
                {
                    app.Screens.PopWithoutAsking(congrats);
                    if (app.Screens.Current == congrats) app.Screens.ResetTo(new ParentHomeScreen());   // Add child was the root
                }
            }, ageGroup);
            App.Screens.Replace(congrats);
        }

        void OnCreateFailed(ApiException e)
        {
            var nameState = ProfileCreateErrors.UsernameStateOf(e);
            if (nameState != null)
            {
                username.ShowServerError(nameState.Value, ProfileCreateErrors.UsernameKey(e));
                ShowStep(AboutStep);
                return;
            }
            switch (e.Code)
            {
                case "CHILD_TOO_OLD":
                    ShowStep(AboutStep);
                    ShowBirthdayError("add_child.too_old");
                    return;
                case "PIN_NOT_SET":
                    App.Screens.Replace(ParentPinScreen.Create(pin => App.Parent.SetPin(pin), () => App.Screens.ResetTo(new ParentHomeScreen())));
                    return;
            }
            var key = e.Code == "PARENT_MODE_REQUIRED" ? "add_child.parent_area_needed"
                : e.IsNetwork ? "profile_setup.offline" : AuthErrors.MessageKey(e);
            SetText(createError, key);
            createError.style.display = DisplayStyle.Flex;
            Motion.GentleShake(createError);
        }

        /// <summary>After the first child: set the Parent PIN now. Later children: back to where Add child was opened.</summary>
        void Finish()
        {
            bool pinSet = App.Auth.Current?.account?.parentPinSet == true;
            if (firstChild && !pinSet)
            {
                App.Screens.Replace(SetPinNow(App));
                return;
            }
            App.Screens.PopWithoutAsking(this);
        }

        /// <summary>"Let's start" on the first child's Congratulations screen (this screen is gone by then).</summary>
        static void AfterFirstChild(AppServices app)
        {
            if (app.Auth.Current?.account?.parentPinSet == true) app.Screens.ResetTo(new ParentHomeScreen());
            else app.Screens.Replace(SetPinNow(app));
        }

        static AppScreen SetPinNow(AppServices app) => ParentPinScreen.Create(pin => app.Parent.SetPin(pin), () =>
        {
            app.ParentLock.Unlock(DateTime.UtcNow);
            app.Screens.ResetTo(new ParentHomeScreen());
        });
    }
}
