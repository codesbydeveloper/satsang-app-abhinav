using SatsangSpark.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>Logged-out start screen: Log in / Create account (Part 5), language link, developer UI preview.</summary>
    public class WelcomeScreen : AppScreen
    {
        Button languageLink;

        protected override string UxmlPath => "Screens/Welcome";

        protected override void OnCreate()
        {
            OnClick("login-button", () => App.Screens.Push(new ComingSoonScreen("welcome.log_in")));
            OnClick("register-button", () => App.Screens.Push(new ComingSoonScreen("welcome.create_account")));
            languageLink = OnClick("language-button", () => App.Screens.Push(new LanguageScreen(firstLaunch: false)));

            // Development builds (and the editor) only.
            var preview = OnClick("preview-button", () => App.Screens.Push(new UiPreviewScreen()));
            preview.style.display = Debug.isDebugBuild ? DisplayStyle.Flex : DisplayStyle.None;
        }

        protected override void OnShow() =>
            SetText(languageLink, "welcome.language_link", Loc.Get(LanguageNameKey(Loc.Language)));

        /// <summary>"English" / "ગુજરાતી" (the same in both files: each language is shown in its own script).</summary>
        internal static string LanguageNameKey(string language) =>
            language == Loc.Gujarati ? "language.name_gu" : "language.name_en";
    }
}
