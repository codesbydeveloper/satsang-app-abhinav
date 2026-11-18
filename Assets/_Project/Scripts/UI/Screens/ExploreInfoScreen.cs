using SatsangSpark.Core;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Explore setup, last step (step 4 of 4; client, 18 Nov 2026 — it used to come first, from Welcome): what Explore
    /// mode means (progress only on this device, may be lost) and what a free account adds. Opened by
    /// <see cref="ExploreSetupScreen"/> after the path step, once the Explore profile is saved on this device.
    /// "Sign Up &amp; Get 100 Sparks" → the existing sign-up flow (it carries the Explore nickname, avatar and path over);
    /// "Continue Exploring" → Explore Home (the new root). Back → the path step (the back arrow is automatic).
    /// </summary>
    public class ExploreInfoScreen : AppScreen
    {
        protected override string UxmlPath => "Screens/ExploreInfo";

        protected override ScreenLook Look => ScreenLook.Navy;

        public override bool FestiveBackground => true;   // a profile setup step: the festive picture like steps 1–3

        protected override void OnCreate()
        {
            AddProgress(SignupFlow.ExploreSetup, SignupStep.ExploreInfo);   // "Step 4 of 4"
            OnClick("signup-button", () => App.Screens.Push(new AboutYouScreen()));
            OnClick("continue-button", () => App.Screens.ResetTo(new ExploreHomeScreen()));
        }
    }
}
