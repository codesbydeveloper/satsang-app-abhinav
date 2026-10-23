namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// "Please ask a parent to create a Parent account for you." Shown when the age gate (app or server) says the user
    /// is under the consent age. Nothing was stored. Back and the button both return to Welcome — never to the
    /// birthday step (App.AgeGateBlocked keeps it closed until the app is closed).
    /// </summary>
    public class AgeGateScreen : AppScreen
    {
        protected override string UxmlPath => "Screens/AgeGate";

        protected override void OnCreate() => OnClick("start-button", GoToStart);

        void GoToStart() => App.Screens.ResetTo(new WelcomeScreen());

        public override bool OnBack()
        {
            GoToStart();
            return true;
        }
    }
}
