using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Change password (Settings): current, new and confirm, with the same rules as Register (8–72 characters, a
    /// letter and a number). POST /me/password logs out every other device (contract 3.5); this one stays logged in.
    /// Success: a "Password changed" toast and back to Settings. Passwords are never kept or logged.
    /// </summary>
    public class ChangePasswordScreen : AppScreen, IParentAreaScreen
    {
        FormField current, password, confirm;
        Button save;
        Label formError;
        bool isParent;

        public bool ClosesWhenLocked => isParent;

        protected override string UxmlPath => "Screens/ChangePassword";

        protected override void OnCreate()
        {
            isParent = App.Settings.IsParent;
            current = new FormField(Root, "current", FieldKind.Password, ChangePasswordRules.Current);
            password = new FormField(Root, "password", FieldKind.Password, v => ChangePasswordRules.New(current.Value, v));
            confirm = new FormField(Root, "confirm", FieldKind.Password, v => AuthValidation.PasswordsMatch(password.Value, v));
            current.Next = password;
            password.Next = confirm;
            confirm.Submit = Save;
            formError = Q<Label>("form-error");
            save = OnClick("save-button", Save);
            OnClick("cancel", () => App.Screens.PopWithoutAsking(this));
            foreach (var f in new[] { current, password, confirm }) f.Changed += UpdateState;
            KeyboardAvoider.Attach(Q<ScrollView>("scroll"));
            UpdateState();
        }

        protected override void OnShow() => SoftKeyboard.FocusIfShown(current.Field);

        bool FormValid => ChangePasswordRules.FormValid(current.Value, password.Value, confirm.Value);

        void UpdateState()
        {
            ShowFormError(null);
            save.SetEnabled(FormValid);
        }

        void ShowFormError(string key)
        {
            formError.text = key == null ? "" : Loc.Get(key);
            formError.style.display = key == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (key != null) Motion.GentleShake(formError);
        }

        void Save()
        {
            foreach (var f in new[] { current, password, confirm }) f.Touch();
            if (!FormValid || IsSubmitting) return;
            string oldSecret = current.Value, newSecret = password.Value;
            Submit(save, async () =>
            {
                await App.Auth.ChangePassword(oldSecret, newSecret);
                App.Shell.Toast(Loc.Get("change_password.done"));
                App.Screens.PopWithoutAsking(this);
            }, e =>
            {
                if (e.Code == "INVALID_CREDENTIALS")
                {
                    current.SetValue("");
                    current.ShowServerError("change_password.current_wrong");
                    SoftKeyboard.FocusIfShown(current.Field);
                }
                else if (AuthErrors.FieldOf(e) == "password") password.ShowServerError(AuthErrors.MessageKey(e));
                else ShowFormError(AuthErrors.MessageKey(e));   // no internet, server trouble, too many tries
            });
        }
    }
}
