using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Step 1: email → always "If an account exists for this email, we sent a code" (never reveals accounts). A username
    /// → 400 ASK_PARENT (the same for every username): "Ask your parent to reset your password…" (28 Dec 2026).
    /// Step 2: code + new password + confirm → "Password changed" → Login with the email filled.
    /// The backend signs out every device when the password changes (POST /auth/reset-password).
    /// </summary>
    public class ForgotPasswordScreen : AppScreen
    {
        readonly string initialEmail;
        FormField email, password, confirm;
        CodeInput code;
        Button sendButton, resetButton;
        VisualElement step1, step2;
        Label step1Error, step2Error, codeError;

        public ForgotPasswordScreen(string email = null) { initialEmail = email; }

        protected override string UxmlPath => "Screens/ForgotPassword";

        public override bool ShowsBackArrow => true;   // the same as Android Back (client, 30 Oct 2026)
        protected override ScreenLook Look => ScreenLook.Light;   // navy header card, light form on the light panel (startup brand, festive background)
        public override bool FestiveBackground => true;   // startup screens: the client's festive picture with the Mandir (client, 19 Nov 2026)
        public override OnboardingSound Onboarding => OnboardingSound.On;   // the onboarding loop plays softly (30 Nov 2026)

        protected override void OnCreate()
        {
            step1 = Q<VisualElement>("step-email");
            step2 = Q<VisualElement>("step-reset");
            step2.style.display = DisplayStyle.None;

            email = new FormField(Root, "email", FieldKind.Email, AuthValidation.ForgotEmail);
            email.SetValue(initialEmail);
            email.Submit = SendCode;
            sendButton = OnClick("send-button", SendCode);
            step1Error = Q<Label>("step1-error");
            email.Changed += () => { step1Error.style.display = DisplayStyle.None; sendButton.SetEnabled(email.IsValid); };
            sendButton.SetEnabled(email.IsValid);

            code = new CodeInput(Root, "code");
            codeError = Q<Label>("code-error");
            password = new FormField(Root, "password", FieldKind.Password, AuthValidation.Password);
            confirm = new FormField(Root, "confirm", FieldKind.Password, v => AuthValidation.PasswordsMatch(password.Value, v));
            password.Next = confirm;
            confirm.Submit = ResetPassword;
            code.Completed += _ => SoftKeyboard.FocusIfShown(password.Field);
            code.Changed += UpdateResetState;
            password.Changed += () => { confirm.Refresh(); UpdateResetState(); };
            confirm.Changed += UpdateResetState;
            resetButton = OnClick("reset-button", ResetPassword);
            step2Error = Q<Label>("step2-error");
            OnClick("other-email-button", () => ShowStep(1));
            KeyboardAvoider.Attach(Q<ScrollView>("scroll"));
            UpdateResetState();
        }

        void ShowStep(int step)
        {
            var show = step == 1 ? step1 : step2;
            var hide = step == 1 ? step2 : step1;
            SoftKeyboard.CloseIn(hide);   // a hidden step never keeps the keyboard open
            hide.style.display = DisplayStyle.None;
            show.style.display = DisplayStyle.Flex;
            Motion.SlideUp(show);
            if (step == 2) code.Focus();
        }

        static void ShowError(Label label, string key)
        {
            label.text = key == null ? "" : Loc.Get(key);
            label.style.display = key == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (key != null) Motion.GentleShake(label);
        }

        void SendCode()
        {
            email.Touch();
            if (!email.IsValid || IsSubmitting) return;
            Submit(sendButton, async () =>
            {
                await App.Auth.ForgotPassword(email.Trimmed);   // same answer whether or not the account exists
                SetText(Q<Label>("sent-message"), "forgot.sent");
                ShowStep(2);
            }, e => ShowError(step1Error, AuthErrors.MessageKey(e)));
        }

        bool ResetValid => AuthValidation.Code(code.Value) == null && password.IsValid && confirm.IsValid &&
                           AuthValidation.PasswordsMatch(password.Value, confirm.Value) == null;

        void UpdateResetState()
        {
            step2Error.style.display = DisplayStyle.None;
            code.SetError(false);
            codeError.style.display = DisplayStyle.None;
            resetButton.SetEnabled(ResetValid);
        }

        void ResetPassword()
        {
            password.Touch();
            confirm.Touch();
            if (!ResetValid || IsSubmitting) return;
            string address = email.Trimmed;
            Submit(resetButton, async () =>
            {
                await App.Auth.ResetPassword(address, code.Value, password.Value);
                password.SetValue("");
                confirm.SetValue("");
                App.Shell.Toast(Loc.Get("forgot.changed"));
                if (App.Screens.Previous is LoginScreen login)
                {
                    login.Prefill(address);
                    App.Screens.Back();
                }
                else App.Screens.Replace(new LoginScreen(address));
            }, e =>
            {
                var key = AuthErrors.MessageKey(e);
                switch (AuthErrors.FieldOf(e))
                {
                    case "code":
                        code.SetError(true);
                        ShowError(codeError, key);
                        Motion.GentleShake(code.Root);
                        code.Clear();
                        code.Focus();
                        break;
                    case "password": password.ShowServerError(key); break;
                    default: ShowError(step2Error, key); break;
                }
            });
        }
    }
}
