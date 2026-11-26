using System;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// "Enter referral code" from Settings (client, 30 Oct 2026) while the account may still apply one (within 48 h;
    /// Back returns to Settings). During Sign Up the code is entered on step 4, Avatar &amp; Finish (ProfileSetupScreen,
    /// 3 Nov 2026). "Apply code" → POST /me/referral/apply → "+25 Sparks reserved".
    /// The code is checked on the device first (6 characters, no 0 / O / 1 / I) and never logged.
    /// </summary>
    public class ReferralScreen : AppScreen
    {
        FormField code;
        Button apply;
        VisualElement stepEnter, stepDone;
        bool done;

        ReferralScreen() { }

        /// <summary>Settings "Enter referral code".</summary>
        public static ReferralScreen FromSettings() => new ReferralScreen();

        public override bool ShowsBackArrow => true;   // the same as Android Back (client, 30 Oct 2026)

        protected override string UxmlPath => "Screens/Referral";

        protected override void OnCreate()
        {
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
                SetText(Q<Label>("done-amount"), ReferralRules.SuccessKey(r?.applied?.status), (r?.applied?.sparks ?? 0).ToString(System.Globalization.CultureInfo.InvariantCulture));
                _ = App.RefreshSparks();   // a reward: the balance changed on the server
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

        /// <summary>Skip or Continue: back to Settings.</summary>
        void Leave() => App.Screens.Back();
    }
}
