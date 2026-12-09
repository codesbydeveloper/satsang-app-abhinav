using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Log in with email or username + password ({ identifier, password }, 9 Dec 2026). Wrong login → one message that
    /// never says which part was wrong (401); too many attempts → "wait a few minutes" (429).
    /// Email not verified (403) → a fresh code is sent and Verify email opens. Success → Profile setup / Mode / Home.
    /// "Remember me" (themed switch, on by default, its state remembered: <see cref="LoginMemory"/>): on keeps the
    /// session after a restart and pre-fills the email next time; off keeps it only while the app runs (the refresh
    /// token is never written to storage), so the next start opens Login with an empty email. Never the password.
    /// </summary>
    public class LoginScreen : AppScreen
    {
        /// <summary>Remember me starts on (client, Oct 2026).</summary>
        public const bool RememberByDefault = LoginMemory.RememberByDefault;

        readonly string initialEmail;
        FormField identifier, password;
        SwitchControl remember;
        Button submit;
        Label formError;

        public LoginScreen(string email = null) { initialEmail = email; }

        protected override string UxmlPath => "Screens/Login";

        public override bool AutoBackArrow => false;   // a root / end screen: no back arrow (client, 16 Nov 2026)

        protected override ScreenLook Look => ScreenLook.Light;   // navy header card, light form (startup brand)
        public override bool FestiveBackground => true;   // startup screens: the client's festive picture with the Mandir (client, 19 Nov 2026)
        public override OnboardingSound Onboarding => OnboardingSound.On;   // the onboarding loop plays softly (30 Nov 2026)

        protected override void OnCreate()
        {
            identifier = new FormField(Root, "identifier", FieldKind.Identifier, AuthValidation.Identifier);
            password = new FormField(Root, "password", FieldKind.Password, p => string.IsNullOrEmpty(p) ? "validation.password_required" : null);
            identifier.Next = password;
            password.Submit = LogIn;
            // "Remember me" as the user last left it (default on); on: the last remembered email is pre-filled.
            var memory = App.LoginMemory;
            identifier.SetValue(string.IsNullOrEmpty(initialEmail) ? memory?.Email : initialEmail);
            remember = new SwitchControl(Root, "remember-me", memory?.RememberMe ?? RememberByDefault);
            remember.Changed += on => App.LoginMemory?.SetRememberMe(on);   // saved at once (off forgets the email)

            formError = Q<Label>("form-error");
            submit = OnClick("login-button", LogIn);
            // Forgot password always asks for the email: pre-filled only when an email was typed here.
            OnClick("forgot-button", () => App.Screens.Push(new ForgotPasswordScreen(AuthValidation.LooksLikeEmail(identifier.Trimmed) ? identifier.Trimmed : null)));
            OnClick("register-link", () => App.Screens.Replace(new AboutYouScreen()));
            identifier.Changed += UpdateState;
            password.Changed += UpdateState;
            KeyboardAvoider.Attach(Q<ScrollView>("scroll"));
            UpdateState();
        }

        /// <summary>Fills the email when coming back from Forgot password.</summary>
        public void Prefill(string value)
        {
            if (Root == null) return;
            identifier.SetValue(value);
            password.SetValue("");
            UpdateState();
        }

        void UpdateState()
        {
            ShowFormError(null);
            submit.SetEnabled(identifier.IsValid && password.IsValid);
        }

        void ShowFormError(string key)
        {
            formError.text = key == null ? "" : Loc.Get(key);
            formError.style.display = key == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (key != null) Motion.GentleShake(formError);
        }

        void LogIn()
        {
            identifier.Touch();
            password.Touch();
            if (!identifier.IsValid || !password.IsValid || IsSubmitting) return;
            string address = identifier.Trimmed;   // the email or the username
            bool keep = remember.Value;
            Submit(submit, async () =>
            {
                await App.Auth.Login(address, password.Value, keep);
                password.SetValue("");
                App.ShowSignedInStart();
            }, async e =>
            {
                if (e.Code == "EMAIL_NOT_VERIFIED" && AuthValidation.LooksLikeEmail(address))   // a code goes to an email only
                {
                    try { await App.Auth.ResendCode(address); }
                    catch (ApiException) { /* the Verify screen can resend */ }
                    App.Screens.Push(new VerifyEmailScreen(address, remember: keep));   // keeps this login's "Remember me"
                    return;
                }
                ShowFormError(AuthErrors.LoginMessageKey(e));
            });
        }
    }
}
