using SatsangSpark.Core;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Create account, step 1: "Independent (just me)" or "Parent (I will add children)".
    /// Independent → Birthday (neutral age gate, before any personal detail) → Your details → email/password.
    /// Parent → Your details → email/password with "I am 18 or older".
    /// </summary>
    public class RegisterTypeScreen : AppScreen
    {
        readonly ChoiceGroup type = new ChoiceGroup();
        Button next;

        protected override string UxmlPath => "Screens/RegisterType";

        protected override ScreenLook Look => ScreenLook.Light;   // navy header card, light form (startup brand)

        protected override void OnCreate()
        {
            type.Add("adult", Q<Button>("type-independent"));   // "adult" is the API's name for independent accounts
            type.Add("parent", Q<Button>("type-parent"));
            type.Changed += _ => next.SetEnabled(true);
            next = OnClick("continue-button", Continue);
            next.SetEnabled(false);
            OnClick("login-link", () => RegisterFlow.GoToLogin(App, null));
        }

        void Continue()
        {
            if (type.Selected == "parent")
                App.Screens.Push(new DetailsScreen("parent", null));
            else if (App.AgeGateBlocked)
                App.Screens.ResetTo(new AgeGateScreen());   // same session: the date cannot be tried again
            else
                App.Screens.Push(new BirthdayScreen());
        }
    }

    /// <summary>Helpers shared by the sign-up steps.</summary>
    public static class RegisterFlow
    {
        public static bool IsStep(AppScreen s) => s is RegisterTypeScreen || s is BirthdayScreen || s is DetailsScreen || s is RegisterScreen;

        /// <summary>Leaves the sign-up steps for Login (Back from Login then returns to Welcome, not into the steps).</summary>
        public static void GoToLogin(AppServices app, string email) => app.Screens.ReplaceWhile(IsStep, new LoginScreen(email));
    }
}
