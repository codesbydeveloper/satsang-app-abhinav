namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Explore, step 0 (from Welcome): what Explore mode means (progress only on this device, may be lost) and what a
    /// free account adds. "Sign Up &amp; Get 100 Sparks" → the existing sign-up flow; "Continue Exploring" → Explore setup.
    /// </summary>
    public class ExploreInfoScreen : AppScreen
    {
        protected override string UxmlPath => "Screens/ExploreInfo";

        protected override ScreenLook Look => ScreenLook.Navy;

        protected override void OnCreate()
        {
            OnClick("signup-button", () => App.Screens.Push(new RegisterTypeScreen()));
            OnClick("continue-button", () => App.Screens.Push(new ExploreSetupScreen()));
        }
    }
}
