using System;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Sign Up step 2 of 4, "Create Your Account" (client, 3 Nov 2026): email, password (+ confirm), the username (Just
    /// me only: live check, the Explore nickname pre-filled; it is public and becomes the profile's name in step 4) and
    /// the Privacy Policy / Terms switch. "I am 18 or older" was answered in step 1 (About You); the date of birth and
    /// the details are sent with POST /auth/register and nowhere else. The button stays disabled until everything is
    /// valid. Sends the app language. Success → the email code, still step 2 (<see cref="VerifyEmailScreen"/>).
    /// A server error for a details field goes Back to About You and shows it there.
    /// (No phone field: the client's Sign Up has none; the API still accepts an optional phone.)
    /// </summary>
    public class RegisterScreen : AppScreen
    {
        readonly string accountType;   // "adult" (independent) | "parent"
        DateTime? dob;                 // independent only; never shown or logged
        SignupDetails details;         // "Your details"; never shown or logged
        readonly Action<string, string> detailsError;   // (field, message key) on the details step
        FormField email, password, confirm;
        UsernameField username;   // Just me only
        SwitchControl policy;
        Button submit, loginInstead;
        Label formError;

        public RegisterScreen(string accountType, DateTime? dob, SignupDetails details, Action<string, string> detailsError = null)
        {
            this.accountType = accountType;
            this.dob = dob;
            this.details = details;
            this.detailsError = detailsError;
        }

        bool IsParent => accountType == "parent";

        protected override string UxmlPath => "Screens/Register";

        protected override ScreenLook Look => ScreenLook.Light;   // navy header card, light form (startup brand)
        public override bool FestiveBackground => true;   // startup screens: the client's festive picture with the Mandir (client, 19 Nov 2026)
        public override OnboardingSound Onboarding => OnboardingSound.On;   // the onboarding loop plays softly (30 Nov 2026)

        public override bool ShowsBackArrow => true;   // the same as Android Back (client, 30 Oct 2026)

        protected override void OnCreate()
        {
            AddProgress(SignupFlowFor(accountType), SignupStep.Account);
            SetText(Q<Label>("subtitle"), IsParent ? "register.parent_subtitle" : "register.independent_subtitle");
            email = new FormField(Root, "email", FieldKind.Email, AuthValidation.Email);
            password = new FormField(Root, "password", FieldKind.Password, AuthValidation.Password);
            confirm = new FormField(Root, "confirm", FieldKind.Password, v => AuthValidation.PasswordsMatch(password.Value, v));
            email.Next = password;
            password.Next = confirm;
            confirm.Submit = () => Q<ScrollView>("scroll").ScrollTo(submit);

            username = new UsernameField(Root, "username", App.Auth.CheckUsername);
            username.Changed += UpdateState;
            username.Submit = () => SoftKeyboard.Dismiss(Root);
            Q<VisualElement>("username-section").style.display = IsParent ? DisplayStyle.None : DisplayStyle.Flex;
            if (!IsParent) username.Prefill(ExploreHandoverFlow.SuggestedUsername(App.Explore?.Current?.nickname));   // from Explore
            policy = new SwitchControl(Root, "accept-policy");

            formError = Q<Label>("form-error");
            loginInstead = OnClick("login-instead", () => RegisterFlow.GoToLogin(App, email.Trimmed));
            loginInstead.style.display = DisplayStyle.None;
            OnClick("privacy-link", () => OpenLink(AppLinks.PrivacyPolicy));
            OnClick("terms-link", () => OpenLink(AppLinks.Terms));
            OnClick("login-link", () => RegisterFlow.GoToLogin(App, email.Trimmed));
            submit = OnClick("register-button", CreateAccount);

            email.Changed += () => { loginInstead.style.display = DisplayStyle.None; UpdateState(); };
            password.Changed += () => { confirm.Refresh(); UpdateState(); };
            confirm.Changed += UpdateState;
            policy.Changed += _ => UpdateState();
            KeyboardAvoider.Attach(Q<ScrollView>("scroll"));
            UpdateState();
        }

        void OpenLink(string url)
        {
            if (!AppLinks.Open(url)) App.Shell.Toast(Loc.Get("legal.unavailable"));
        }

        // A parent confirmed "I am 18 or older" in step 1 (required there); Just me also needs an available username.
        bool FormValid => AuthValidation.DetailsValid(details) && (IsParent || username.CanContinue) &&
            AuthValidation.RegisterFormValid(email.Value, password.Value, confirm.Value, "", accountType, IsParent, policy.Value, dob.HasValue);

        void UpdateState()
        {
            formError.style.display = DisplayStyle.None;
            submit.SetEnabled(FormValid);
        }

        void CreateAccount()
        {
            foreach (var f in new[] { email, password, confirm }) f.Touch();
            if (!FormValid || IsSubmitting) return;

            var address = email.Trimmed;
            var request = new RegisterRequest
            {
                email = address,
                password = password.Value,
                accountType = accountType,
                language = App.Settings.Language,                         // the app language (first screen)
                acceptPrivacyPolicy = policy.Value,
                confirmAdult = IsParent ? true : (bool?)null,             // parents: "I am 18 or older"
                dob = IsParent || !dob.HasValue ? null : AgeGate.ToIso(dob.Value),
                firstName = details.FirstName,
                lastName = details.LastName,
                gender = details.Gender,
            };
            Submit(submit, async () =>
            {
                var result = await App.Auth.Register(request);
                dob = null;   // sent; not kept
                details = null;
                App.RememberSignupUsername(result?.email ?? address, IsParent ? null : username.Value);   // step 4 creates the profile with it
                App.Screens.Push(new VerifyEmailScreen(result?.email ?? address, SignupFlowFor(accountType)));
            }, e =>
            {
                if (e.Code == "PARENT_ACCOUNT_REQUIRED")
                {
                    // The server's age check (e.g. the consent age changed): same friendly screen, nothing stored.
                    dob = null;
                    App.AgeGateBlocked = true;
                    App.Screens.ResetTo(new AgeGateScreen());
                    return;
                }
                var key = AuthErrors.MessageKey(e);
                var field = AuthErrors.FieldOf(e);
                if (Array.IndexOf(AuthErrors.DetailFields, field) >= 0 && detailsError != null)
                {
                    App.Screens.Back();          // About You again, with the message under the field
                    detailsError(field, key);
                    return;
                }
                switch (field)
                {
                    case "email":
                        email.ShowServerError(key);
                        if (e.Code == "EMAIL_TAKEN") loginInstead.style.display = DisplayStyle.Flex;
                        Q<ScrollView>("scroll").ScrollTo(email.Field);
                        break;
                    case "password": password.ShowServerError(key); break;
                    default:
                        formError.text = Loc.Get(key);
                        formError.style.display = DisplayStyle.Flex;
                        Motion.GentleShake(formError);
                        break;
                }
            });
        }
    }
}
