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
    /// 1 username (live check) → 2 birthday (date picker, neutral wording) → 3 avatar → 4 path + parental consent →
    /// POST /profiles → 5 "Welcome" with the age group the server worked out (soft celebration).
    /// Children have no email, phone or login. The birthday is kept in memory only until it is sent; it is never shown
    /// again or logged. After the first child the parent sets the Parent PIN straight away.
    /// Back: one step back; on step 1 back to where Add child was opened.
    /// </summary>
    public class AddChildScreen : AppScreen, IParentAreaScreen
    {
        public const int Steps = 4;
        const int DoneStep = 5;

        UsernameField username;
        AvatarPicker avatars;
        AvatarImage preview;
        readonly ChoiceGroup path = new ChoiceGroup();
        SwitchControl consent;
        readonly Dictionary<int, VisualElement> steps = new Dictionary<int, VisualElement>();
        Button next1, next2, next3, create;
        Label birthdayValue, birthdayError, createError, previewName;
        Button birthdayField;
        VisualElement avatarLoading, avatarError;
        ScrollView scroll;
        DateTime? dob;            // never shown after this screen, never logged
        ProfileView created;
        bool firstChild, loadingAvatars;

        public int Step { get; private set; } = 1;

        // Opened from the parent area (PIN set): it closes with the area's lock. The very first child (no PIN yet) does not.
        public bool ClosesWhenLocked => App?.Auth.Current?.account?.parentPinSet == true;

        protected override string UxmlPath => "Screens/AddChild";

        protected override void OnCreate()
        {
            scroll = Q<ScrollView>("scroll");
            for (int i = 1; i <= DoneStep; i++)
            {
                steps[i] = Q<VisualElement>("step-" + i);
                if (i <= Steps) SetText(Q<Label>("step-label-" + i), "profile_setup.step", i, Steps);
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
            next2 = OnClick("next-2", () => Go(3));
            Loc.LanguageChanged += ShowBirthday;   // month names follow the language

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
            next3 = OnClick("next-3", () => Go(4));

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
            LoadAvatars();
            ShowBirthday();
            UpdateState();
        }

        protected override void OnDestroy()
        {
            Loc.LanguageChanged -= ShowBirthday;
            dob = null;
        }

        protected override void OnShow()
        {
            if (Step == 1) username.Focus();
        }

        void UpdateState()
        {
            next1.SetEnabled(username.CanContinue);
            next2.SetEnabled(dob.HasValue);
            next3.SetEnabled(avatars.Selected.HasValue);
            create.SetEnabled(path.Selected != null && consent.Value && username.CanContinue && dob.HasValue && avatars.Selected.HasValue);
        }

        // ---- Birthday ----

        async void PickBirthday()
        {
            var picked = await App.Shell.PickDate(BirthdayScreen.BirthdayOptions(AgeGate.Today(), dob));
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
                avatars.SetAvatars(list?.avatars ?? new List<AvatarView>());
                if (avatars.Count == 0) avatarError.style.display = DisplayStyle.Flex;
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
                case 2 when !username.CanContinue: return;
                case 3 when !dob.HasValue: return;
                case 3 when AgeGate.AgeOn(dob.Value, AgeGate.Today()) > 18:
                    ShowBirthdayError("add_child.too_old");
                    return;
                case 4 when !avatars.Selected.HasValue: return;
            }
            if (step == 3) previewName.text = username.Value;   // the child's own name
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
                language = App.Settings.Language,
                parentalConsent = consent.Value,
            };
            Submit(create, async () =>
            {
                created = await App.Parent.AddChild(request);
                dob = null;   // sent; not kept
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
                App.Screens.Replace(ParentPinScreen.Create(pin => App.Parent.SetPin(pin), () =>
                {
                    App.ParentLock.Unlock(DateTime.UtcNow);
                    App.Screens.ResetTo(new ParentHomeScreen());
                }));
                return;
            }
            App.Screens.PopWithoutAsking(this);
        }
    }
}
