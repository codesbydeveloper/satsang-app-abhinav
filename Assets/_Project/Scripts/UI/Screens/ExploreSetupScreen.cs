using System;
using System.Collections.Generic;
using System.Linq;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Explore setup (from "Continue Exploring"): 1. nickname (username format, checked on the device only, "Only this
    /// nickname is shown"); 2. avatar (the 16 fixed avatars, no server needed) → Start saves the Explore profile on this
    /// device (ExploreStore) and opens Explore Home as the new root. Nothing personal is asked and nothing is sent.
    /// Back: step 2 → step 1; step 1 → the previous screen (nothing was saved).
    /// </summary>
    public class ExploreSetupScreen : AppScreen
    {
        public const int Steps = 2;

        FormField nickname;
        AvatarPicker avatars;
        AvatarImage preview;
        VisualElement stepNickname, stepAvatar;
        Label previewName;
        Button next, start;
        ScrollView scroll;

        public int Step { get; private set; } = 1;

        protected override string UxmlPath => "Screens/ExploreSetup";

        protected override ScreenLook Look => ScreenLook.Navy;

        /// <summary>The 16 fixed avatars (1–10 animal, 11–16 human), as GET /avatars lists them; Explore works offline.</summary>
        public static List<AvatarView> LocalAvatars() =>
            Enumerable.Range(1, AvatarImage.Count).Select(id => new AvatarView { id = id, kind = AvatarImage.KindOf(id) }).ToList();

        protected override void OnCreate()
        {
            scroll = Q<ScrollView>("scroll");
            stepNickname = Q<VisualElement>("step-nickname");
            stepAvatar = Q<VisualElement>("step-avatar");
            SetText(Q<Label>("step-label-1"), "profile_setup.step", 1, Steps);
            SetText(Q<Label>("step-label-2"), "profile_setup.step", 2, Steps);

            nickname = new FormField(Root, "nickname", FieldKind.Text, UsernameRules.Validate);
            nickname.Field.textEdition.autoCorrection = false;   // names are not words
            nickname.Field.textEdition.maxLength = UsernameRules.Max;
            nickname.Changed += UpdateState;
            nickname.Submit = GoToAvatar;
            next = OnClick("next-button", GoToAvatar);

            preview = new AvatarImage();
            preview.AddToClassList("profile-setup__preview-image");
            Q<VisualElement>("preview-slot").Add(preview);
            previewName = Q<Label>("preview-name");
            avatars = new AvatarPicker(Q<VisualElement>("avatar-grid"));
            avatars.SetAvatars(LocalAvatars());
            avatars.Changed += id =>
            {
                preview.Set(id, avatars.KindOf(id));
                Motion.Bloom(preview);
                UpdateState();
            };
            start = OnClick("start-button", Start);
            OnClick("change-nickname", () => ShowStep(1));

            KeyboardAvoider.Attach(scroll);
            Loc.LanguageChanged += OnLanguageChanged;   // the texts were rebuilt: the buttons keep their state
            UpdateState();
        }

        protected override void OnDestroy() => Loc.LanguageChanged -= OnLanguageChanged;

        // Recomputed now and once more on the next frame, after the re-layout of the new texts.
        void OnLanguageChanged()
        {
            UpdateState();
            Root.schedule.Execute(UpdateState);
        }

        protected override void OnShow()
        {
            if (Step == 1) SoftKeyboard.FocusIfShown(nickname.Field);
            UpdateState();
        }

        string Nickname => UsernameRules.Clean(nickname.Value);

        void UpdateState()
        {
            next.SetEnabled(nickname.IsValid);
            start.SetEnabled(nickname.IsValid && avatars.Selected.HasValue);
        }

        void GoToAvatar()
        {
            nickname.Touch();
            if (!nickname.IsValid) return;
            previewName.text = Nickname;   // the user's own text, not a translation
            ShowStep(2);
        }

        void Start()
        {
            if (!nickname.IsValid || !avatars.Selected.HasValue) return;
            App.Explore.Create(Nickname, avatars.Selected.Value, Loc.Language, DateTime.UtcNow);
            Motion.Celebrate(preview);
            App.Screens.ResetTo(new ExploreHomeScreen());
        }

        /// <summary>Soft step change, as in Profile setup.</summary>
        void ShowStep(int step)
        {
            if (step == Step) return;
            SoftKeyboard.Dismiss(Root);   // the avatar step has no text field
            bool forward = step > Step;
            Step = step;
            var from = step == 1 ? stepAvatar : stepNickname;
            var to = step == 1 ? stepNickname : stepAvatar;
            float slide = AnimationConfig.ScreenSlide;
            from.pickingMode = PickingMode.Ignore;
            UiFade.Out(from, AnimationConfig.ScreenOut, () =>
            {
                scroll.scrollOffset = Vector2.zero;
                to.pickingMode = PickingMode.Position;
                UiFade.In(to, AnimationConfig.ScreenIn, from: new Vector2(0, forward ? slide : -slide / 2f));
                if (step == 1) SoftKeyboard.FocusIfShown(nickname.Field);
                UpdateState();   // again once the step is on screen
            }, to: new Vector2(0, forward ? -slide / 2f : slide));
            UpdateState();
        }

        public override bool OnBack()
        {
            if (Step != 2) return false;
            ShowStep(1);
            return true;
        }
    }
}
