using System;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Add child, after the child was created (28 Dec 2026): the optional "Let your child log in by themselves". The parent
    /// chooses a password (typed twice), agrees to the consent text and turns the login on, or skips it ("Skip for now" /
    /// Back; later: Parent area → Child's own login). Either way Add child goes on as before (Congratulations → …). No PIN:
    /// the parent is in Add child already, and the first child is added before a PIN exists. The password is never kept.
    /// </summary>
    public class ChildLoginOfferScreen : AppScreen, IParentAreaScreen
    {
        readonly ProfileView child;
        readonly Action next;
        FormField password, confirm;
        SwitchControl consent;
        Button turnOn;
        Label formError;
        int minLength;
        bool finished;

        public ChildLoginOfferScreen(ProfileView child, Action next)
        {
            this.child = child;
            this.next = next;
        }

        // Like Add child: with a PIN it closes with the parent area's lock; the very first child has none yet.
        public bool ClosesWhenLocked => App?.Auth.Current?.account?.parentPinSet == true;

        protected override string UxmlPath => "Screens/ChildLoginOffer";

        public override bool AutoBackArrow => false;   // the child exists already: nothing to go back to, "Skip for now" goes on
        public override bool FestiveBackground => true;   // like the Add child steps before it
        public override OnboardingSound Onboarding => OnboardingSound.On;

        protected override void OnCreate()
        {
            minLength = ChildLoginRules.MinLength(App.Config);
            SetText(Q<Label>("offer-text"), "child_login.offer_text", child.username);
            SetText(Q<Label>("password-hint"), "child_login.password_hint", minLength);
            password = new FormField(Root, "password", FieldKind.Password, v => ChildLoginRules.Password(v, minLength));
            confirm = new FormField(Root, "confirm", FieldKind.Password, v => AuthValidation.PasswordsMatch(password.Value, v));
            password.Next = confirm;
            consent = new SwitchControl(Root, "consent");
            formError = Q<Label>("form-error");
            password.Changed += () => { confirm.Refresh(); UpdateState(); };
            confirm.Changed += UpdateState;
            consent.Changed += _ => UpdateState();
            OnClick("privacy-link", () => { if (!AppLinks.Open(AppLinks.PrivacyPolicy)) App.Shell.Toast(Loc.Get("legal.unavailable")); });
            turnOn = OnClick("turn-on", TurnOn);
            OnClick("skip", Skip);
            KeyboardAvoider.Attach(Q<ScrollView>("scroll"));
            UpdateState();
        }

        /// <summary>Android Back = "Skip for now".</summary>
        public override bool OnBack()
        {
            Skip();
            return true;
        }

        void Skip()
        {
            if (!IsSubmitting) Finish();
        }

        void Finish()
        {
            if (finished || IsDestroyed) return;   // once; locked meanwhile: "Who is playing?" is open already
            finished = true;
            next?.Invoke();
        }

        void UpdateState()
        {
            ShowFormError(null);
            turnOn.SetEnabled(ChildLoginRules.OfferValid(password.Value, confirm.Value, consent.Value, minLength));
        }

        void ShowFormError(string key)
        {
            formError.text = key == null ? "" : Loc.Get(key);
            formError.style.display = key == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (key != null) Motion.GentleShake(formError);
        }

        void TurnOn()
        {
            if (IsSubmitting || !ChildLoginRules.OfferValid(password.Value, confirm.Value, consent.Value, minLength)) return;
            string secret = password.Value;
            bool agreed = consent.Value;
            Submit(turnOn, async () =>
            {
                // Both can be sent again after an error: the same password and state, nothing is added twice.
                await App.Parent.SetChildPassword(child.id, secret);
                await App.Parent.SetChildLogin(child.id, true, agreed);
                App.Shell.Toast(Loc.Get("child_login.turned_on"));
                Finish();
            }, e => ShowFormError(ChildLoginRules.ErrorKey(e)));
        }
    }
}
