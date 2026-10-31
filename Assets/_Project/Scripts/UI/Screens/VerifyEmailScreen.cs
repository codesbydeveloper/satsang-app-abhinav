using System;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// "We sent a code to …": six code boxes (auto-advance, paste, numeric keyboard), sent automatically when
    /// complete. Resend with a 60-second countdown. Wrong code → gentle shake + message. Success → a short
    /// celebration, then the signed-in start (the API logs in directly). Back asks "Leave without verifying?".
    /// </summary>
    public class VerifyEmailScreen : AppScreen
    {
        public const int ResendSeconds = 60;
        const int CelebrateMs = 900;

        readonly string email;
        CodeInput code;
        Label message, codeError;
        Button resend;
        int secondsLeft;
        IVisualElementScheduledItem countdown;
        bool done, verifying, leavePromptOpen;

        readonly SignupFlow? flow;   // set during sign-up ("Step X of N"); null after a login that needs verification

        readonly bool remember;   // sign-up: always; after a login: that login's "Remember me"

        public VerifyEmailScreen(string email, SignupFlow? flow = null, bool remember = true)
        {
            this.email = email;
            this.flow = flow;
            this.remember = remember;
        }

        public bool Remember => remember;

        public override bool ShowsBackArrow => true;   // the same as Android Back (client, 30 Oct 2026)


        protected override string UxmlPath => "Screens/VerifyEmail";

        protected override void OnCreate()
        {
            if (flow.HasValue) AddProgress(flow.Value, SignupStep.Verify);
            SetText(Q<Label>("sent-to"), "verify.sent_to", email);
            code = new CodeInput(Root, "code");
            code.Completed += Verify;
            code.Changed += () => ShowCodeError(null);
            codeError = Q<Label>("code-error");
            message = Q<Label>("message");
            resend = OnClick("resend-button", Resend);
            OnClick("change-email-button", () => App.Screens.PopWithoutAsking(this));   // back to Register / Login, no prompt
            StartCountdown();
        }

        protected override void OnShow() => code.Focus();

        protected override void OnDestroy() => countdown?.Pause();

        /// <summary>Sent automatically when the 6th digit is entered (no button, so the loading overlay shows instead).</summary>
        async void Verify(string value)
        {
            if (done || verifying) return;
            verifying = true;
            try
            {
                AuthResponse session;
                using (App.Shell.Loading()) session = await App.Auth.VerifyEmail(email, value, remember);
                done = true;
                SetText(message, "verify.success");
                message.style.display = DisplayStyle.Flex;
                Motion.Celebrate(code.Root);
                Root.schedule.Execute(() =>
                {
                    if (string.IsNullOrEmpty(session?.accessToken))
                        App.Screens.Replace(new LoginScreen(email));   // no tokens: log in with the email filled
                    else
                        App.Screens.ResetTo(new SparksRewardScreen());   // "You've earned 100 Sparks!" → signed-in start
                }).ExecuteLater(AnimationConfig.ReduceMotion ? 200 : CelebrateMs);
            }
            catch (ApiException e)
            {
                ShowCodeError(AuthErrors.MessageKey(e));
                Motion.GentleShake(code.Root);
                code.Clear();
                code.Focus();
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogException(e);
                ShowCodeError("common.error");
            }
            finally { verifying = false; }
        }

        void ShowCodeError(string key)
        {
            code.SetError(key != null);
            codeError.text = key == null ? "" : Loc.Get(key);
            codeError.style.display = key == null ? DisplayStyle.None : DisplayStyle.Flex;
        }

        void Resend()
        {
            if (secondsLeft > 0 || done || verifying) return;
            Submit(resend, async () =>
            {
                await App.Auth.ResendCode(email);   // always { ok: true }
                App.Shell.Toast(Loc.Get("verify.resent"));
                code.Clear();
                ShowCodeError(null);
                StartCountdown();
            }, e => ShowCodeError(AuthErrors.MessageKey(e)));
        }

        void StartCountdown()
        {
            secondsLeft = ResendSeconds;
            UpdateResend();
            countdown?.Pause();
            countdown = resend.schedule.Execute(() =>
            {
                secondsLeft = Math.Max(0, secondsLeft - 1);
                UpdateResend();
                if (secondsLeft == 0) countdown.Pause();
            }).Every(1000);
            countdown.ExecuteLater(1000);
        }

        void UpdateResend()
        {
            if (secondsLeft > 0) SetText(resend, "verify.resend_in", secondsLeft);
            else SetText(resend, "verify.resend");
            resend.SetEnabled(secondsLeft == 0);
        }

        /// <summary>Back: confirm before leaving an unverified account.</summary>
        public override bool OnBack()
        {
            if (done) return true;
            if (leavePromptOpen) return true;
            AskToLeave();
            return true;
        }

        async void AskToLeave()
        {
            leavePromptOpen = true;
            bool leave = await App.Shell.Confirm(Loc.Get("verify.leave_title"), Loc.Get("verify.leave_message"),
                Loc.Get("verify.leave_confirm"), Loc.Get("common.cancel"));
            leavePromptOpen = false;
            if (leave) App.Screens.PopWithoutAsking(this);
        }
    }
}
