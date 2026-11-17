namespace SatsangSpark.UI.Screens
{
    /// <summary>The server could not be reached at start-up. "Try again" reruns the start-up flow.</summary>
    public class OfflineScreen : AppScreen
    {
        protected override string UxmlPath => "Screens/Offline";

        public override bool AutoBackArrow => false;   // a root / end screen: no back arrow (client, 16 Nov 2026)

        protected override void OnCreate() => OnClick("retry-button", () => App.Restart());
    }
}
