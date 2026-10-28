using System;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Create account, last step: email, password (+ confirm), optional phone (support only, never a login),
    /// Privacy Policy / Terms, and for parents "I am 18 or older". Independent accounts arrive here only after the
    /// birthday step; their date of birth is sent with the request and nowhere else. The button stays disabled until
    /// everything is valid. Sends the language chosen on the Language screen. Success → Verify email.
    /// </summary>
    public class RegisterScreen : AppScreen
    {
        readonly string accountType;   // "adult" (independent) | "parent"
        DateTime? dob;                 // independent only; never shown or logged
        FormField email, password, confirm, phone;
        SwitchControl adult, policy;
        Button submit, loginInstead;
        Label formError;

        public RegisterScreen(string accountType, DateTime? dob)
        {
            this.accountType = accountType;
            this.dob = dob;
        }

        bool IsParent => accountType == "parent";

        protected override string UxmlPath => "Screens/Register";

        protected override ScreenLook Look => ScreenLook.Light;   // navy header card, light form (startup brand)

        protected override void OnCreate()
        {
            SetText(Q<Label>("subtitle"), IsParent ? "register.parent_subtitle" : "register.independent_subtitle");
            email = new FormField(Root, "email", FieldKind.Email, AuthValidation.Email);
            password = new FormField(Root, "password", FieldKind.Password, AuthValidation.Password);
            confirm = new FormField(Root, "confirm", FieldKind.Password, v => AuthValidation.PasswordsMatch(password.Value, v));
            phone = new FormField(Root, "phone", FieldKind.Phone, AuthValidation.Phone);
            email.Next = password;
            password.Next = confirm;
            confirm.Next = phone;
            phone.Submit = () => Q<ScrollView>("scroll").ScrollTo(submit);

            adult = new SwitchControl(Root, "confirm-adult");
            adult.Button.style.display = IsParent ? DisplayStyle.Flex : DisplayStyle.None;   // parents only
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
            phone.Changed += UpdateState;
            adult.Changed += _ => UpdateState();
            policy.Changed += _ => UpdateState();
            KeyboardAvoider.Attach(Q<ScrollView>("scroll"));
            UpdateState();
        }

        void OpenLink(string url)
        {
            if (!AppLinks.Open(url)) App.Shell.Toast(Loc.Get("legal.unavailable"));
        }

        bool FormValid => AuthValidation.RegisterFormValid(email.Value, password.Value, confirm.Value, phone.Value,
            accountType, adult.Value, policy.Value, dob.HasValue);

        void UpdateState()
        {
            formError.style.display = DisplayStyle.None;
            submit.SetEnabled(FormValid);
        }

        void CreateAccount()
        {
            foreach (var f in new[] { email, password, confirm, phone }) f.Touch();
            if (!FormValid || IsSubmitting) return;

            var address = email.Trimmed;
            var request = new RegisterRequest
            {
                email = address,
                password = password.Value,
                accountType = accountType,
                language = App.Settings.Language,                         // chosen on the Language screen
                acceptPrivacyPolicy = policy.Value,
                confirmAdult = IsParent ? true : (bool?)null,             // parents: "I am 18 or older"
                dob = IsParent || !dob.HasValue ? null : AgeGate.ToIso(dob.Value),
                phone = string.IsNullOrEmpty(phone.Trimmed) ? null : phone.Trimmed,
            };
            Submit(submit, async () =>
            {
                var result = await App.Auth.Register(request);
                dob = null;   // sent; not kept
                App.Screens.Push(new VerifyEmailScreen(result?.email ?? address));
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
                switch (AuthErrors.FieldOf(e))
                {
                    case "email":
                        email.ShowServerError(key);
                        if (e.Code == "EMAIL_TAKEN") loginInstead.style.display = DisplayStyle.Flex;
                        Q<ScrollView>("scroll").ScrollTo(email.Field);
                        break;
                    case "password": password.ShowServerError(key); break;
                    case "phone": phone.ShowServerError(key); break;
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
