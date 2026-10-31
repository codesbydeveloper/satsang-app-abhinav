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

        public override bool ShowsBackArrow => true;   // the same as Android Back (client, 30 Oct 2026)

        protected override void OnCreate()
        {
            AddProgress(SignupFlowFor(null), SignupStep.AccountType);   // before the choice: counted as Just me
            type.Add("adult", Q<Button>("type-independent"));   // "adult" is the API's name for independent accounts
            type.Add("parent", Q<Button>("type-parent"));
            type.Changed += _ => next.SetEnabled(true);
            next = OnClick("continue-button", Continue);
            next.SetEnabled(false);
            OnClick("login-link", () => RegisterFlow.GoToLogin(App, null));
        }

        void Continue()
        {
            var next = RegisterFlow.AfterType(type.Selected, App.AgeGateBlocked);
            if (next is AgeGateScreen) App.Screens.ResetTo(next);   // same session: the date cannot be tried again
            else if (next != null) App.Screens.Push(next);
        }
    }

    /// <summary>Helpers shared by the sign-up steps.</summary>
    public static class RegisterFlow
    {
        /// <summary>After the account type: Parent → Your details; Just me → Birthday first (or "ask a parent" again
        /// if the age gate already stopped this session). Null without a choice.</summary>
        public static AppScreen AfterType(string accountType, bool ageGateBlocked)
        {
            if (accountType == "parent") return new DetailsScreen("parent", null);
            if (accountType != "adult") return null;
            return ageGateBlocked ? new AgeGateScreen() : (AppScreen)new BirthdayScreen();
        }

        /// <summary>After the birthday: under the consent age → "ask a parent" (no personal detail is asked); otherwise
        /// Your details.</summary>
        public static AppScreen AfterBirthday(System.DateTime dob, System.DateTime today, int consentAge) =>
            AgeGate.NeedsParentAccount(dob, today, consentAge) ? new AgeGateScreen() : (AppScreen)new DetailsScreen("adult", dob);

        public static bool IsStep(AppScreen s) => s is RegisterTypeScreen || s is BirthdayScreen || s is DetailsScreen || s is RegisterScreen;

        /// <summary>Leaves the sign-up steps for Login (Back from Login then returns to Welcome, not into the steps).</summary>
        public static void GoToLogin(AppServices app, string email) => app.Screens.ReplaceWhile(IsStep, new LoginScreen(email));
    }
}
