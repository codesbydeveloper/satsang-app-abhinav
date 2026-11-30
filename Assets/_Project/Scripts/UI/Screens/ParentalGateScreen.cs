using System;
using SatsangSpark.Core;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// The parental gate in front of anything that leaves the app (Privacy Policy, Terms): "Ask a grown-up: what is
    /// 7 × 8?" (GateQuestion: both numbers 6–9). The right answer closes the gate and runs <c>onPass</c> (opens the
    /// page); a wrong one shakes gently and asks a new question. Nothing is stored.
    /// </summary>
    public class ParentalGateScreen : AppScreen, IParentAreaScreen
    {
        static readonly Random Random = new Random();

        readonly Action onPass;
        GateQuestion question;
        FormField answer;
        Label questionLabel;
        Button next;
        bool isParent;

        public ParentalGateScreen(Action onPass) { this.onPass = onPass; }

        public bool ClosesWhenLocked => isParent;

        protected override string UxmlPath => "Screens/ParentalGate";

        public override OnboardingSound Onboarding => OnboardingSound.Keep;   // opened from setup and from Settings: the onboarding loop stays as it was

        protected override ScreenLook Look => ScreenLook.Light;   // navy header card, light form (startup brand)

        protected override void OnCreate()
        {
            isParent = App.Settings.IsParent;
            questionLabel = Q<Label>("question");
            answer = new FormField(Root, "answer", FieldKind.Number);
            answer.Submit = Check;
            answer.Changed += () => next.SetEnabled(!string.IsNullOrWhiteSpace(answer.Value));
            next = OnClick("continue-button", Check);
            OnClick("cancel", () => App.Screens.PopWithoutAsking(this));
            next.SetEnabled(false);
            KeyboardAvoider.Attach(Q<ScrollView>("scroll"));
            Ask();
        }

        protected override void OnShow() => SoftKeyboard.FocusIfShown(answer.Field);

        void Ask()
        {
            question = GateQuestion.Next(Random);
            SetText(questionLabel, "gate.question", question.A, question.B);
        }

        void Check()
        {
            if (string.IsNullOrWhiteSpace(answer.Value)) return;
            if (question.IsCorrect(answer.Value))
            {
                SoftKeyboard.Dismiss(Root);
                App.Screens.PopWithoutAsking(this);
                onPass?.Invoke();
                return;
            }
            answer.SetValue("");
            answer.ShowServerError("gate.wrong");
            Motion.GentleShake(questionLabel);
            Ask();
        }
    }
}
