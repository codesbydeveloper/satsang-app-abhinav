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
    /// Add child (parent accounts), one screen in steps with a soft transition, like Profile setup:
    /// 1 username (live check) → 2 birthday (date picker, neutral wording) → 3 country / region (pre-selected from the
    /// device region, searchable list, private) → 4 the child's Content Language (questions, games, PDFs, learning
    /// content; pre-selected from the parent's app language; the parent's app does not switch) → 5 avatar → 6 path +
    /// parental consent → POST /profiles → 7 "Welcome" with the age group
    /// the server worked out (soft celebration).
    /// Children have no email, phone or login. The birthday is kept in memory only until it is sent; it is never shown
    /// again or logged. After the first child the parent sets the Parent PIN straight away.
    /// Back: one step back; on step 1 back to where Add child was opened.
    /// From Explore (a parent's "Yes" to "Use your Explore progress for your first child?"): the nickname is pre-filled
    /// as the username (live-checked, editable), the Explore avatar and path are selected; after POST /profiles the
    /// Explore record goes into the new child (POST /me/explore-import) and is deleted from the device only on success.
    /// </summary>
    public class AddChildScreen : AppScreen, IParentAreaScreen
    {
        public const int Steps = 6;
        const int DoneStep = 7;
        const int CountryStep = 3, LanguageStep = 4, AvatarStep = 5, PathStep = 6;

        UsernameField username;
        AvatarPicker avatars;
        AvatarImage preview;
        readonly ChoiceGroup path = new ChoiceGroup();
        readonly ChoiceGroup language = new ChoiceGroup();
        CountryField country;
        SwitchControl consent;
        readonly Dictionary<int, VisualElement> steps = new Dictionary<int, VisualElement>();
        Button next1, next2, next3, next4, next5, create;
        Label birthdayValue, birthdayError, createError, previewName;
        Button birthdayField;
        VisualElement avatarLoading, avatarError;
        ScrollView scroll;
        DateTime? dob;            // never shown after this screen, never logged
        ProfileView created;
        bool firstChild, loadingAvatars;
        string acceptedUsername;   // the name step 1 was left with (a re-check of it keeps the later steps enabled)
        string childLanguage;      // the language step's answer, stored on the tap (never re-read from the cards)

        public int Step { get; private set; } = 1;

        /// <summary>The Explore record going into this child, or null.</summary>
        public ExploreHandover Handover { get; }

        public AddChildScreen(ExploreHandover handover = null) { Handover = handover; }

        // Opened from the parent area (PIN set): it closes with the area's lock. The very first child (no PIN yet) does not.
        public bool ClosesWhenLocked => App?.Auth.Current?.account?.parentPinSet == true;

        protected override string UxmlPath => "Screens/AddChild";

        public override bool ShowsBackArrow => true;   // the same as Android Back (client, 30 Oct 2026)

        protected override void OnCreate()
        {
            scroll = Q<ScrollView>("scroll");
            for (int i = 1; i <= DoneStep; i++)
            {
                steps[i] = Q<VisualElement>("step-" + i);
                if (i <= Steps) ShowProgress(Q<Label>("step-label-" + i), i, SignupProgress.Count(SignupFlow.AddChild));
            }
            firstChild = ParentService.Children(App.Auth.Current).Count == 0;

            username = new UsernameField(Root, "username", App.Auth.CheckUsername);
            username.Changed += UpdateState;
            username.Submit = () => Go(2);
            next1 = OnClick("next-1", () => Go(2));
            OnClick("cancel", () => App.Screens.PopWithoutAsking(this));

            birthdayField = OnClick("birthday-field", PickBirthday);
            birthdayValue = Q<Label>("birthday-value");
            birthdayError = Q<Label>("birthday-error");
            next2 = OnClick("next-2", () => Go(CountryStep));
            Loc.LanguageChanged += ShowBirthday;   // month names follow the language
            Loc.LanguageChanged += OnLanguageChanged;   // the texts were rebuilt: the buttons keep their state

            country = new CountryField(Root, "country-field", DeviceRegion.Country());   // the parent can change it
            country.Open = () => App.Screens.Push(new CountryPickerScreen(country.Value, code =>
            {
                country.Set(code);
                return System.Threading.Tasks.Task.CompletedTask;
            }, inParentArea: ClosesWhenLocked));
            country.Changed += _ => UpdateState();
            next3 = OnClick("next-3", () => Go(LanguageStep));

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
            next5 = OnClick("next-5", () => Go(PathStep));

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
            next4 = OnClick("next-4", () => Go(AvatarStep));

            path.Add(UserSettings.Sanatan, Q<Button>("choice-sanatan"));
            path.Add(UserSettings.Satsang, Q<Button>("choice-satsang"));
            path.Changed += _ => UpdateState();
            consent = new SwitchControl(Root, "consent");
            consent.Changed += _ => UpdateState();
            OnClick("privacy-link", () => { if (!AppLinks.Open(AppLinks.PrivacyPolicy)) App.Shell.Toast(Loc.Get("legal.unavailable")); });
            createError = Q<Label>("create-error");
            create = OnClick("create-button", Create);
            OnClick("done-button", Finish);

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
            if (Step == 1) username.Focus();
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

        /// <summary>Every step's button, from the answers as they are now (pre-selected values count).</summary>
        void UpdateState()
        {
            next1.SetEnabled(UsernameOk);
            next2.SetEnabled(dob.HasValue);
            next3.SetEnabled(Countries.IsValid(country.Value));
            next4.SetEnabled(childLanguage != null);   // a ticked card always means Continue
            next5.SetEnabled(avatars.Selected.HasValue);
            create.SetEnabled(path.Selected != null && consent.Value && UsernameOk && dob.HasValue
                && Countries.IsValid(country.Value) && avatars.Selected.HasValue && childLanguage != null);
        }

        // ---- Birthday ----

        async void PickBirthday()
        {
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
                case 2 when !UsernameOk: return;
                case CountryStep when !dob.HasValue: return;
                case CountryStep when AgeGate.AgeOn(dob.Value, AgeGate.Today()) > 18:
                    ShowBirthdayError("add_child.too_old");
                    return;
                case LanguageStep when !Countries.IsValid(country.Value): return;
                case AvatarStep when childLanguage == null: return;
                case PathStep when !avatars.Selected.HasValue: return;
            }
            if (step == 2 && Step == 1) acceptedUsername = username.Value;
            if (step == AvatarStep) previewName.text = username.Value;   // the child's own name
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
                if (step == 1) username.Focus();
                if (step == DoneStep) Motion.Celebrate(Q<VisualElement>("done-slot"));
                UpdateState();   // again once the step is on screen (an answer may have arrived meanwhile)
            }, to: new Vector2(0, forward ? -slide / 2f : slide));
            UpdateState();
        }

        public override bool OnBack()
        {
            if (Step == DoneStep) { Finish(); return true; }   // the child exists now
            if (Step > 1) { ShowStep(Step - 1); return true; }
            return false;   // step 1: back to where Add child was opened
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
                if (Handover != null && created != null)
                {
                    // Into this child; deleted from the device only on success (else retried at the next launch).
                    try { await App.ImportExplore(created.id); }
                    catch (Exception ex) { Debug.LogException(ex); }
                }
                if (Congratulations.ForChild(firstChild) && created != null && App.Congratulations.TryClaim(created.id))
                {
                    // The first child: "Congratulations, {child}!" with the age group, then Set Parent PIN as before.
                    var app = App;
                    App.Screens.Replace(new CongratulationsScreen(created.username ?? request.username, () => AfterFirstChild(app), created.ageGroup));
                    return;
                }
                ShowDone();
            }, OnCreateFailed);
        }

        void ShowDone()
        {
            var image = new AvatarImage();
            image.Set(created?.avatarId ?? avatars.Selected ?? 0);
            Q<VisualElement>("done-slot").Add(image);
            SetText(Q<Label>("done-title"), "add_child.done_title", created?.username ?? username.Value);
            var badge = new AgeGroupBadge();
            badge.SetGroup(created?.ageGroup);   // worked out by the server from the birthday
            Q<VisualElement>("done-badge-slot").Add(badge);
            ShowStep(DoneStep);
        }

        void OnCreateFailed(ApiException e)
        {
            var nameState = ProfileCreateErrors.UsernameStateOf(e);
            if (nameState != null)
            {
                username.ShowServerError(nameState.Value, ProfileCreateErrors.UsernameKey(e));
                ShowStep(1);
                return;
            }
            switch (e.Code)
            {
                case "CHILD_TOO_OLD":
                    ShowStep(2);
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
