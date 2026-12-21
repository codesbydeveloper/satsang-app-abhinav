namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// The Learn tab (bottom bar on Home and Explore Home): the client's background (21 Dec 2026), the title and "Coming soon!"
    /// until the tab's content is built. All texts are UXML keys, so the page follows the app language by itself.
    /// </summary>
    public sealed class LearnScreen : AppScreen
    {
        protected override string UxmlPath => "Screens/Learn";

        protected override ScreenLook Look => ScreenLook.Navy;

        public override string TabPage => TabBackground.Learn;
    }
}
