using SatsangSpark.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>Placeholder for the logged-out start screen. Log in and registration come in the next part.</summary>
    public class WelcomeScreen : AppScreen
    {
        protected override string UxmlPath => "Screens/Welcome";

        protected override void OnCreate()
        {
            OnClick("language-button", ToggleLanguage);
            var preview = OnClick("preview-button", () => App.Screens.Push(new UiPreviewScreen()));
            preview.style.display = Debug.isDebugBuild ? DisplayStyle.Flex : DisplayStyle.None;
        }

        internal static void ToggleLanguage() =>
            Loc.SetLanguage(Loc.Language == Loc.English ? Loc.Gujarati : Loc.English);
    }
}
