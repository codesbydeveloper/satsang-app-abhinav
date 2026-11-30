using System;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>The three ways in from Welcome (startup flow).</summary>
    public enum WelcomeChoice { Explore, SignUp, Login }

    /// <summary>
    /// Logged-out start screen (startup flow, navy brand): "English | ગુજરાતી" toggle at the top right, the breathing
    /// Spark, "Welcome to Satsang Spark" and three cards: Explore (try the app; device only), Sign Up (main call to
    /// action, orange: the existing sign-up flow, account type first) and Login. Developer UI preview in development
    /// builds only.
    /// </summary>
    public class WelcomeScreen : AppScreen
    {
        Button langEn, langGu;
        IDisposable breathing;

        protected override string UxmlPath => "Screens/Welcome";

        public override bool AutoBackArrow => false;   // a root / end screen: no back arrow (client, 16 Nov 2026)

        protected override ScreenLook Look => ScreenLook.Navy;
        public override bool FestiveBackground => true;   // startup screens: the client's festive picture with the Mandir (client, 19 Nov 2026)
        public override OnboardingSound Onboarding => OnboardingSound.On;   // the onboarding loop plays softly (30 Nov 2026)

        /// <summary>Where each card leads (Sign Up / Login: the existing screens for now).</summary>
        public static AppScreen ScreenFor(WelcomeChoice choice)
        {
            switch (choice)
            {
                case WelcomeChoice.Explore: return new ExploreSetupScreen();   // the info screen is its last step (18 Nov 2026)
                case WelcomeChoice.SignUp: return new AboutYouScreen();
                default: return new LoginScreen();
            }
        }

        protected override void OnCreate()
        {
            OnClick("explore-card", () => App.Screens.Push(ScreenFor(WelcomeChoice.Explore)));
            OnClick("signup-card", () => App.Screens.Push(ScreenFor(WelcomeChoice.SignUp)));
            OnClick("login-card", () => App.Screens.Push(ScreenFor(WelcomeChoice.Login)));
            langEn = OnClick("lang-en", () => ChooseLanguage(Loc.English));
            langGu = OnClick("lang-gu", () => ChooseLanguage(Loc.Gujarati));
            BuildMode.DevOnly(OnClick("preview-button", () => App.Screens.Push(new UiPreviewScreen())));   // removed in release builds
            Loc.LanguageChanged += RefreshToggle;
        }

        protected override void OnDestroy() => Loc.LanguageChanged -= RefreshToggle;

        protected override void OnShow()
        {
            RefreshToggle();
            breathing = Motion.Breathe(Q<VisualElement>("welcome-spark-art"));
        }

        protected override void OnHide() => breathing?.Dispose();

        /// <summary>Every text switches at once; saved on the device (UserSettings), like the Language screen.</summary>
        void ChooseLanguage(string language)
        {
            if (Loc.Language == language) return;
            Run(() => App.Settings.SetLanguage(language));
        }

        void RefreshToggle()
        {
            langEn.EnableInClassList(SelectedClass, Loc.Language == Loc.English);
            langGu.EnableInClassList(SelectedClass, Loc.Language == Loc.Gujarati);
            ApplyTitleOrder();
        }

        /// <summary>English "Welcome to / Satsang Spark"; Gujarati "સત્સંગ સ્પાર્કમાં / આપણું સ્વાગત છે" (client, 24 Nov 2026).</summary>
        public static bool BrandFirst(string language) => language == Loc.Gujarati;

        void ApplyTitleOrder()
        {
            bool brandFirst = BrandFirst(Loc.Language);
            Q<Label>("welcome-to-before").style.display = brandFirst ? DisplayStyle.None : DisplayStyle.Flex;
            Q<Label>("welcome-to-after").style.display = brandFirst ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public const string SelectedClass = "lang-toggle__option--selected";

        /// <summary>"English" / "ગુજરાતી" (the same in both files: each language is shown in its own script).</summary>
        internal static string LanguageNameKey(string language) =>
            language == Loc.Gujarati ? "language.name_gu" : "language.name_en";
    }
}
