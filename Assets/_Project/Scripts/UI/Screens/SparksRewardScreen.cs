using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine.UIElements;
using Motion = SatsangSpark.UI.Motion;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// "You've earned 100 Sparks!" — shown once, right after the email is verified (the server reserves the sign-up
    /// bonus then; it is credited when Sparks launch in Milestone 2). Navy brand: a big glowing, breathing Spark, the
    /// amount counting up, a gentle celebration. The root screen (Back = Continue): Continue → "Have a referral code?"
    /// while the account may still apply one (<see cref="ReferralRules.OfferAfterReward"/>; client, 30 Oct 2026), then
    /// the signed-in start (Profile setup for an independent account, "Who is playing?" for a parent). Offline or a
    /// server error: straight to the signed-in start (a code can still be entered in Settings within 48 h).
    /// </summary>
    public class SparksRewardScreen : AppScreen
    {
        System.IDisposable breathing;
        Label amount;
        bool celebrated, leaving;

        protected override string UxmlPath => "Screens/SparksReward";

        protected override ScreenLook Look => ScreenLook.Navy;

        protected override void OnCreate()
        {
            amount = Q<Label>("reward-amount");
            SetText(Q<Label>("reward-title"), "reward.title", SignupBonus.Sparks.ToString());
            SetText(amount, "reward.amount", Amount(SignupBonus.Sparks));   // "+100" (also after a language change)
            OnClick("continue-button", Continue);
        }

        protected override void OnShow()
        {
            breathing = Motion.Breathe(Q<VisualElement>("reward-spark-art"));
            if (celebrated) return;
            celebrated = true;
            Motion.CountUp(amount, 0, SignupBonus.Sparks, n => Loc.Get("reward.amount", Amount(n)));
            Motion.Celebrate(Q<VisualElement>("reward-spark"));
        }

        protected override void OnHide() => breathing?.Dispose();

        public override bool OnBack()
        {
            Continue();
            return true;
        }

        async void Continue()
        {
            if (leaving) return;
            leaving = true;
            ReferralView view = null;
            try
            {
                using (App.Shell.Loading()) view = await App.Auth.GetReferral();
            }
            catch (SatsangSpark.Networking.ApiException) { /* offline / server: no referral step now */ }
            if (IsDestroyed) return;
            if (ReferralRules.OfferAfterReward(view)) App.Screens.ResetTo(ReferralScreen.AfterReward());
            else App.ShowSignedInStart();
        }

        /// <summary>The number as the argument of "reward.amount" (culture-independent digits).</summary>
        static string Amount(int n) => n.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
