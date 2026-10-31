using System;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// "Have a referral code?" (client, 30 Oct 2026). After "You've earned 100 Sparks" (<see cref="AfterReward"/>, the
    /// root: Skip / Back / Continue → the signed-in start) and from Settings while the account may still apply one
    /// (within 48 h; Back returns to Settings). "Apply code" → POST /me/referral/apply → "+25 Sparks reserved".
    /// The code is checked on the device first (6 characters, no 0 / O / 1 / I) and never logged.
    /// </summary>
    public class ReferralScreen : AppScreen
    {
        readonly bool afterReward;
        FormField code;
        Button apply;
        VisualElement stepEnter, stepDone;
        bool done;

        ReferralScreen(bool afterReward) { this.afterReward = afterReward; }

        /// <summary>Right after the Sparks reward (sign-up): then Profile setup / "Who is playing?".</summary>
        public static ReferralScreen AfterReward() => new ReferralScreen(true);

        /// <summary>Settings "Enter referral code".</summary>
        public static ReferralScreen FromSettings() => new ReferralScreen(false);

        public bool IsAfterReward => afterReward;

        public override bool ShowsBackArrow => true;   // the same as Android Back (client, 30 Oct 2026)

        protected override string UxmlPath => "Screens/Referral";

        protected override void OnCreate()
        {
            if (afterReward) AddProgress(SignupFlowFor(App.Auth.Current?.account?.accountType), SignupStep.Referral);
            stepEnter = Q<VisualElement>("step-enter");
            stepDone = Q<VisualElement>("step-done");
            code = new FormField(Root, "code", FieldKind.Text, v => ReferralRules.IsWellFormed(v) ? null : "referral.error.format");
            code.Field.textEdition.autoCorrection = false;   // codes are not words
            code.Field.textEdition.maxLength = 12;           // room for spaces or a dash between groups
            code.Submit = Apply;
            apply = OnClick("apply-button", Apply);
            code.Changed += () => apply.SetEnabled(code.IsValid);
            apply.SetEnabled(false);
            OnClick("skip-button", Leave);
            OnClick("done-button", Leave);
            KeyboardAvoider.Attach(Q<ScrollView>("scroll"));
        }

        protected override void OnShow()
        {
            if (!done) SoftKeyboard.FocusIfShown(code.Field);
        }

        void Apply()
        {
            code.Touch();
            if (done || !code.IsValid || IsSubmitting) return;
            Submit(apply, async () =>
            {
                var r = await App.Auth.ApplyReferral(ReferralRules.Normalize(code.Value), App.InstallId);
                done = true;
                SetText(Q<Label>("done-amount"), "referral.success", (r?.applied?.sparks ?? 0).ToString(System.Globalization.CultureInfo.InvariantCulture));
                SoftKeyboard.Dismiss(Root);
                stepEnter.style.display = DisplayStyle.None;
                stepDone.style.display = DisplayStyle.Flex;
                Motion.SlideUp(stepDone);
                Motion.Celebrate(Q<VisualElement>("done-amount"));
            }, OnFailed);
        }

        void OnFailed(ApiException e)
        {
            code.ShowServerError(ReferralRules.ErrorKey(e));
            if (ReferralRules.ClosesTheOffer(e)) apply.SetEnabled(false);   // nothing more to enter: Skip remains
        }

        /// <summary>Skip, Continue or Back.</summary>
        void Leave()
        {
            if (afterReward) App.ShowSignedInStart();
            else App.Screens.Back();
        }

        public override bool OnBack()
        {
            if (!afterReward) return false;
            Leave();
            return true;
        }
    }
}
