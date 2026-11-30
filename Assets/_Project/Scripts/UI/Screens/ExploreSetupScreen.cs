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
    /// Explore setup (from Welcome → Explore), 3 steps: 1. nickname and avatar on one step (client point 11, 18 Nov 2026):
    /// the nickname field at the top (username format, checked on the device only, "Only this nickname is shown"), the
    /// chosen avatar large above it once picked, the 16 fixed avatars below (scroll down; no server needed); Next needs a
    /// valid nickname and an avatar; 2. path (Sanatan / Satsang, the same cards as the Path screen; client, 30 Oct) → Next
    /// saves the Explore profile with the path on this device (ExploreStore) and opens step 3, the Explore mode info
    /// (<see cref="ExploreInfoScreen"/>; the last step since 18 Nov 2026): "Continue Exploring" → Explore Home (the new
    /// root), "Sign Up &amp; Get 100 Sparks" → Sign Up. Nothing personal is asked and nothing is sent.
    /// Back: one step back (everything entered stays; from the info screen back to the path); step 1 → "Leave setup?"
    /// (Cancel / Leave) → the previous screen, and an Explore profile this setup saved is deleted again.
    /// </summary>
    public class ExploreSetupScreen : AppScreen
    {
        /// <summary>The steps on this screen (nickname + avatar, path); the Explore info is the flow's last step.</summary>
        public const int Steps = 2;

        FormField nickname;
        AvatarPicker avatars;
        AvatarImage preview;
        VisualElement previewBlock;
        VisualElement[] steps;
        readonly ChoiceGroup paths = new ChoiceGroup();
        Label previewName;
        bool savedProfile;   // this setup saved the Explore profile (Next on the path step)
        Button next, start;
        ScrollView scroll;

        public int Step { get; private set; } = 1;

        protected override string UxmlPath => "Screens/ExploreSetup";

        protected override ScreenLook Look => ScreenLook.Navy;

        public override bool ShowsBackArrow => true;   // the same as Android Back (client, 30 Oct 2026)

        protected override string BackArrowLabelKey => "setup.back";

        public override bool FestiveBackground => true;   // the client's festive picture with the Mandir (client, 16 / 18 Nov 2026)
        public override OnboardingSound Onboarding => OnboardingSound.On;   // the onboarding loop plays softly (30 Nov 2026)

        /// <summary>The 16 fixed avatars (1–10 animal, 11–16 human), as GET /avatars lists them; Explore works offline.</summary>
        public static List<AvatarView> LocalAvatars() =>
            Enumerable.Range(1, AvatarImage.Count).Select(id => new AvatarView { id = id, kind = AvatarImage.KindOf(id) }).ToList();

        protected override void OnCreate()
        {
            scroll = Q<ScrollView>("scroll");
            steps = new[] { Q<VisualElement>("step-nickname"), Q<VisualElement>("step-path") };
            for (int i = 1; i <= Steps; i++) ShowProgress(Q<Label>("step-label-" + i), i, SignupProgress.Count(SignupFlow.ExploreSetup));

            nickname = new FormField(Root, "nickname", FieldKind.Text, UsernameRules.Validate);
            nickname.Field.textEdition.autoCorrection = false;   // names are not words
            nickname.Field.textEdition.maxLength = UsernameRules.Max;
            nickname.Changed += () =>
            {
                ShowPreviewName();
                UpdateState();
            };
            nickname.Submit = AfterNickname;   // the keyboard's "Next"
            next = OnClick("next-button", GoToPath);

            previewBlock = Q<VisualElement>("preview");
            preview = new AvatarImage();
            preview.AddToClassList("profile-setup__preview-image");
            Q<VisualElement>("preview-slot").Add(preview);
            previewName = Q<Label>("preview-name");
            avatars = new AvatarPicker(Q<VisualElement>("avatar-grid"));
            avatars.SetAvatars(LocalAvatars());
            avatars.Changed += id =>
            {
                preview.Set(id, avatars.KindOf(id));
                previewBlock.style.display = DisplayStyle.Flex;   // the chosen avatar, large, above the field
                ShowPreviewName();
                Motion.Bloom(preview);
                UpdateState();
            };

            paths.Add(UserSettings.Sanatan, Q<Button>("choice-sanatan"));
            paths.Add(UserSettings.Satsang, Q<Button>("choice-satsang"));
            paths.Changed += _ => UpdateState();
            start = OnClick("start-button", GoToInfo);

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
            next.SetEnabled(ExploreSetupRules.ProfileDone(nickname.IsValid, avatars.Selected));
            start.SetEnabled(ExploreSetupRules.CanStart(nickname.IsValid, avatars.Selected, paths.Selected));
        }

        /// <summary>The nickname under the large avatar: the user's own text (not a translation), only when it is valid.</summary>
        void ShowPreviewName() => previewName.text = nickname.IsValid ? Nickname : "";

        /// <summary>
        /// The keyboard's "Next" on the nickname: on to the path when an avatar is chosen too; otherwise the keyboard
        /// closes and the view scrolls down to the avatars.
        /// </summary>
        void AfterNickname()
        {
            nickname.Touch();
            if (!nickname.IsValid) return;
            if (avatars.Selected.HasValue)
            {
                GoToPath();
                return;
            }
            SoftKeyboard.Dismiss(Root);
            var title = Q<Label>("avatar-title");
            Root.schedule.Execute(() => scroll.ScrollTo(title)).ExecuteLater(AnimationConfig.ScreenIn);   // after the keyboard padding is gone
        }

        void GoToPath()
        {
            nickname.Touch();
            if (!ExploreSetupRules.ProfileDone(nickname.IsValid, avatars.Selected)) return;
            ShowStep(2);
        }

        /// <summary>
        /// Next on the path step: the Explore profile is saved on this device (so "Sign Up" on the info screen carries
        /// the nickname, avatar and path over), then step 3, the Explore mode info. Back from it returns here; Next again
        /// saves the answers again.
        /// </summary>
        void GoToInfo()
        {
            if (!ExploreSetupRules.CanStart(nickname.IsValid, avatars.Selected, paths.Selected)) return;
            App.Explore.Create(Nickname, avatars.Selected.Value, Loc.Language, DateTime.UtcNow, paths.Selected);
            savedProfile = true;
            App.Screens.Push(new ExploreInfoScreen());
        }

        /// <summary>Soft step change, as in Profile setup.</summary>
        void ShowStep(int step)
        {
            if (step == Step) return;
            SoftKeyboard.Dismiss(Root);   // only step 1 has a text field
            bool forward = step > Step;
            var from = steps[Step - 1];
            var to = steps[step - 1];
            Step = step;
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
            if (Step > 1)
            {
                ShowStep(Step - 1);   // everything entered stays (same screen, same fields)
                return true;
            }
            AskToLeave();   // step 1: "Leave setup?" → the screen before setup
            return true;
        }

        async void AskToLeave()
        {
            if (!await ConfirmLeaveSetup() || IsDestroyed) return;
            if (savedProfile) App.Explore.Clear();   // left before entering Explore: nothing stays on the device
            App.Screens.PopWithoutAsking(this);
            if (App.Screens.Current == this) App.Screens.ResetTo(new WelcomeScreen());   // opened as the root
        }
    }

    /// <summary>Pure Explore setup rules (tests: ExplorePathTests).</summary>
    public static class ExploreSetupRules
    {
        /// <summary>Step 1 (nickname + avatar, 18 Nov 2026): Next needs a valid nickname and an avatar.</summary>
        public static bool ProfileDone(bool nicknameValid, int? avatarId) => nicknameValid && avatarId.HasValue;

        /// <summary>The path step's Next (saves the profile) needs a valid nickname, an avatar and a path.</summary>
        public static bool CanStart(bool nicknameValid, int? avatarId, string path) =>
            nicknameValid && avatarId.HasValue && UserSettings.IsValidMode(path);
    }
}
