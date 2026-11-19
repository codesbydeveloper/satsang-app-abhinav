using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Log in with email + password. Wrong login → one message that never says which part was wrong (401).
    /// Email not verified (403) → a fresh code is sent and Verify email opens. Success → Profile setup / Mode / Home.
    /// "Remember me" (themed switch, on by default): on keeps the session after a restart; off keeps it only while the
    /// app runs (the refresh token is never written to storage), so the next start opens Welcome. Never the password.
    /// </summary>
    public class LoginScreen : AppScreen
    {
        /// <summary>Remember me starts on (client, Oct 2026).</summary>
        public const bool RememberByDefault = true;

        readonly string initialEmail;
        FormField email, password;
        SwitchControl remember;
        Button submit;
        Label formError;

        public LoginScreen(string email = null) { initialEmail = email; }

        protected override string UxmlPath => "Screens/Login";

        public override bool AutoBackArrow => false;   // a root / end screen: no back arrow (client, 16 Nov 2026)

        protected override ScreenLook Look => ScreenLook.Light;   // navy header card, light form (startup brand)
        public override bool FestiveBackground => true;   // startup screens: the client's festive picture with the Mandir (client, 19 Nov 2026)

        protected override void OnCreate()
        {
            email = new FormField(Root, "email", FieldKind.Email, AuthValidation.Email);
            password = new FormField(Root, "password", FieldKind.Password, p => string.IsNullOrEmpty(p) ? "validation.password_required" : null);
            email.Next = password;
            password.Submit = LogIn;
            email.SetValue(initialEmail);
            remember = new SwitchControl(Root, "remember-me", RememberByDefault);

            formError = Q<Label>("form-error");
            submit = OnClick("login-button", LogIn);
            OnClick("forgot-button", () => App.Screens.Push(new ForgotPasswordScreen(email.Trimmed)));
            OnClick("register-link", () => App.Screens.Replace(new AboutYouScreen()));
            email.Changed += UpdateState;
            password.Changed += UpdateState;
            KeyboardAvoider.Attach(Q<ScrollView>("scroll"));
            UpdateState();
        }

        /// <summary>Fills the email when coming back from Forgot password.</summary>
        public void Prefill(string value)
        {
            if (Root == null) return;
            email.SetValue(value);
            password.SetValue("");
            UpdateState();
        }

        void UpdateState()
        {
            ShowFormError(null);
            submit.SetEnabled(email.IsValid && password.IsValid);
        }

        void ShowFormError(string key)
        {
            formError.text = key == null ? "" : Loc.Get(key);
            formError.style.display = key == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (key != null) Motion.GentleShake(formError);
        }

        void LogIn()
        {
            email.Touch();
            password.Touch();
            if (!email.IsValid || !password.IsValid || IsSubmitting) return;
            string address = email.Trimmed;
            bool keep = remember.Value;
            Submit(submit, async () =>
            {
                await App.Auth.Login(address, password.Value, keep);
                password.SetValue("");
                App.ShowSignedInStart();
            }, async e =>
            {
                if (e.Code == "EMAIL_NOT_VERIFIED")
                {
                    try { await App.Auth.ResendCode(address); }
                    catch (ApiException) { /* the Verify screen can resend */ }
                    App.Screens.Push(new VerifyEmailScreen(address, remember: keep));   // keeps this login's "Remember me"
                    return;
                }
                ShowFormError(AuthErrors.MessageKey(e));
            });
        }
    }
}
