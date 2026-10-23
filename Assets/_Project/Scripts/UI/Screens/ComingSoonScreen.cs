using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>Placeholder for screens of a later part (Log in, Create account → Part 5).</summary>
    public class ComingSoonScreen : AppScreen
    {
        readonly string titleKey;

        public ComingSoonScreen(string titleKey) { this.titleKey = titleKey; }

        protected override string UxmlPath => "Screens/ComingSoon";

        protected override void OnCreate()
        {
            SetText(Q<Label>("title"), titleKey);
            OnClick("back-button", () => App.Screens.Back());
        }
    }
}
