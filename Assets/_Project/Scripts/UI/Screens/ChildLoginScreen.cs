using System;
using System.Threading.Tasks;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// "Child's own login" (28 Dec 2026; parent area → a child's card → Manage → Parent PIN, <see cref="Start"/>): the state,
    /// the on / off switch (turning it on shows the consent text, which the server records), set / reset the password
    /// (at least 6 characters, typed twice) and "Log out all the child's devices". The server decides; every answer is the
    /// new state. A new password logs the child out on its own devices only. Passwords are never kept or logged.
    /// </summary>
    public class ChildLoginScreen : AppScreen, IParentAreaScreen
    {
        static readonly string[] StateModifiers = { "student-chip--done", "student-chip--waiting", "student-chip--neutral" };

        readonly ProfileView child;
        ChildLoginStatus status;
        SwitchControl login, consent;
        FormField password, confirm;
        Button turnOn, save, logoutAll;
        Label state, devices, passwordTitle, passwordError, stateError;
        VisualElement loading, loadError, content, consentBlock, resetNote;
        int minLength;
        bool busy;

        ChildLoginScreen(ProfileView child) { this.child = child; }

        public bool ClosesWhenLocked => true;

        protected override string UxmlPath => "Screens/ChildLogin";

        /// <summary>The Parent PIN first (a parent without a PIN yet chooses one); then this screen replaces the PIN screen.</summary>
        public static void Start(AppServices app, ProfileView child)
        {
            void Open() => app.Screens.Replace(new ChildLoginScreen(child));
            app.Screens.Push(app.Auth.Current?.account?.parentPinSet == true
                ? ParentPinScreen.Ask("pin.title_child_login", pin => app.Parent.VerifyPin(pin), Open, child.username)
                : ParentPinScreen.Create(pin => app.Parent.SetPin(pin), Open));
        }

        /// <summary>The state chip (On / Off / No password yet), here and on the parent area's child cards.</summary>
        public static void ShowState(Label chip, TextSetter setText, ChildLoginState state)
        {
            chip.AddToClassList(StudentChip.ClassName);
            foreach (var m in StateModifiers) chip.RemoveFromClassList(m);
            chip.AddToClassList(state == ChildLoginState.On ? "student-chip--done" : "student-chip--neutral");
            setText(chip, ChildLoginRules.StateKey(state));
        }

        protected override void OnCreate()
        {
            minLength = ChildLoginRules.MinLength(App.Config);
            SetText(Q<Label>("child-name"), "child_login.for_child", child.username);
            loading = Q<VisualElement>("loading");
            loadError = Q<VisualElement>("load-error");
            content = Q<VisualElement>("content");
            OnClick("retry", Load);

            state = Q<Label>("state");
            devices = Q<Label>("devices");
            stateError = Q<Label>("state-error");
            login = new SwitchControl(Root, "login-switch");
            login.Changed += OnSwitch;
            consentBlock = Q<VisualElement>("consent-block");
            consent = new SwitchControl(Root, "consent");
            consent.Changed += _ => UpdateButtons();
            OnClick("privacy-link", () => { if (!AppLinks.Open(AppLinks.PrivacyPolicy)) App.Shell.Toast(Loc.Get("legal.unavailable")); });
            turnOn = OnClick("turn-on", TurnOn);

            passwordTitle = Q<Label>("password-title");
            resetNote = Q<Label>("reset-note");
            password = new FormField(Root, "password", FieldKind.Password, v => ChildLoginRules.Password(v, minLength));
            confirm = new FormField(Root, "confirm", FieldKind.Password, v => AuthValidation.PasswordsMatch(password.Value, v));
            SetText(Q<Label>("password-hint"), "child_login.password_hint", minLength);
            passwordError = Q<Label>("password-form-error");
            password.Next = confirm;
            confirm.Submit = SavePassword;
            password.Changed += () => { confirm.Refresh(); ShowError(passwordError, null); UpdateButtons(); };
            confirm.Changed += () => { ShowError(passwordError, null); UpdateButtons(); };
            save = OnClick("save-password", SavePassword);

            logoutAll = OnClick("logout-all", LogOutAll);
            KeyboardAvoider.Attach(Q<ScrollView>("scroll"));
            ShowError(stateError, null);
            ShowError(passwordError, null);
            Render();
            Load();
        }

        // ---- The current state ----

        async void Load()
        {
            if (busy) return;
            busy = true;
            Show(loading, true);
            Show(loadError, false);
            Show(content, false);
            try
            {
                status = await App.Parent.GetChildLogin(child.id);
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"ChildLoginScreen: loading failed ({e.Status} {e.Code})");
                if (!IsDestroyed) SetText(Q<Label>("load-error-text"), ChildLoginRules.ErrorKey(e));
            }
            catch (Exception e) { Debug.LogException(e); }
            finally
            {
                busy = false;
                if (!IsDestroyed)
                {
                    Show(loading, false);
                    Show(loadError, status == null);
                    Show(content, status != null);
                    login.Set(status?.loginEnabled == true, notify: false);
                    Render();
                }
            }
        }

        static void Show(VisualElement element, bool on) => element.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        void Render()
        {
            ShowState(state, SetText, ChildLoginRules.StateOf(status));
            int count = status?.activeDevices ?? 0;
            SetText(devices, Plural.Key("child_login.devices", count), count);
            Show(consentBlock, ChildLoginRules.AsksConsent(status, login.Value));
            bool reset = status?.passwordSet == true;
            SetText(passwordTitle, reset ? "child_login.reset_password" : "child_login.set_password");
            Show(resetNote, reset);
            UpdateButtons();
        }

        void UpdateButtons()
        {
            turnOn.SetEnabled(ChildLoginRules.CanTurnOn(status, consent.Value));
            save.SetEnabled(ChildLoginRules.PasswordFormValid(password.Value, confirm.Value, minLength));
            logoutAll.SetEnabled(status != null && status.activeDevices > 0);
        }

        static void ShowError(Label label, string key)
        {
            label.text = key == null ? "" : Loc.Get(key);
            label.style.display = key == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (key != null) Motion.GentleShake(label);
        }

        // ---- On / off ----

        void OnSwitch(bool on)
        {
            ShowError(stateError, null);
            if (status == null || busy || IsSubmitting)
            {
                login.Set(!on, notify: false);   // a call is running: the switch stays as it was
                return;
            }
            if (!on && status.loginEnabled)
            {
                TurnOff();
                return;
            }
            if (on && !status.passwordSet)
            {
                login.Set(false, notify: false);
                ShowError(stateError, "child_login.password_first");
                SoftKeyboard.FocusIfShown(password.Field);
                return;
            }
            consent.Set(false, notify: false);   // asked again every time it is turned on
            Render();
        }

        void TurnOn()
        {
            if (busy || !ChildLoginRules.CanTurnOn(status, consent.Value)) return;
            ShowError(stateError, null);
            Submit(turnOn, async () => Accept(await App.Parent.SetChildLogin(child.id, true, consent.Value), "child_login.turned_on"),
                e => ShowError(stateError, ChildLoginRules.ErrorKey(e)));
        }

        async void TurnOff()
        {
            bool sure = await App.Shell.Confirm(Loc.Get("child_login.off_title"), Loc.Get("child_login.off_message", child.username),
                Loc.Get("child_login.off_confirm"));
            if (IsDestroyed) return;
            if (sure) await Change(() => App.Parent.SetChildLogin(child.id, false), "child_login.turned_off");
            if (IsDestroyed) return;
            login.Set(status.loginEnabled, notify: false);   // cancelled or refused: still on
            Render();
        }

        // ---- Password ----

        void SavePassword()
        {
            password.Touch();
            confirm.Touch();
            if (busy || IsSubmitting || !ChildLoginRules.PasswordFormValid(password.Value, confirm.Value, minLength)) return;
            string secret = password.Value;
            Submit(save, async () =>
            {
                var answer = await App.Parent.SetChildPassword(child.id, secret);
                if (IsDestroyed) return;
                password.SetValue("");
                confirm.SetValue("");
                Accept(answer, "child_login.password_saved");
            }, e => ShowError(passwordError, ChildLoginRules.ErrorKey(e)));
        }

        // ---- All the child's devices ----

        async void LogOutAll()
        {
            if (busy || IsSubmitting) return;
            if (!await App.Shell.Confirm(Loc.Get("child_login.logout_all_title"), Loc.Get("child_login.logout_all_message", child.username),
                    Loc.Get("child_login.logout_all_confirm"))) return;
            if (!IsDestroyed) await Change(() => App.Parent.LogoutChildDevices(child.id), "child_login.logged_out_all");
        }

        /// <summary>A confirmed change without a form: loading over the screen, then the new state or the error.</summary>
        async Task Change(Func<Task<ChildLoginStatus>> call, string doneKey)
        {
            if (busy) return;
            busy = true;
            ShowError(stateError, null);
            try
            {
                ChildLoginStatus answer;
                using (App.Shell.Loading()) answer = await call();
                Accept(answer, doneKey);
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"ChildLoginScreen: a change failed ({e.Status} {e.Code})");
                if (!IsDestroyed) ShowError(stateError, ChildLoginRules.ErrorKey(e));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                App.Shell.Toast(Loc.Get("common.error"));
            }
            finally { busy = false; }
        }

        /// <summary>The server's new state; the toast says what was done.</summary>
        void Accept(ChildLoginStatus answer, string doneKey)
        {
            if (IsDestroyed) return;
            status = answer ?? status;
            consent.Set(false, notify: false);
            login.Set(status.loginEnabled, notify: false);
            App.Shell.Toast(Loc.Get(doneKey));
            Render();
        }
    }
}
