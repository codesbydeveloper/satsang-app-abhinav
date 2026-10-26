using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Delete account (contract 3.4: Settings → Delete Account → warning → Delete): what is lost (for a parent: "All 3
    /// child profiles will also be deleted"), "cannot be undone", the password, then the red "Delete permanently".
    /// DELETE /me deletes at once and ends every session; this device is then cleared (tokens, cached account, queued
    /// time, unsent choices) and the farewell screen opens, then Welcome. The password is never kept or logged.
    /// </summary>
    public class DeleteAccountScreen : AppScreen, IParentAreaScreen
    {
        FormField password;
        Button delete;
        Label formError;
        bool isParent;

        public bool ClosesWhenLocked => isParent;

        protected override string UxmlPath => "Screens/DeleteAccount";

        protected override void OnCreate()
        {
            isParent = App.Settings.IsParent;
            var children = ParentService.Children(App.Auth.Current).Count;
            var warning = Q<Label>("children-warning");
            var key = isParent ? DeleteRules.ChildrenWarningKey(children) : null;
            if (key == null) warning.style.display = DisplayStyle.None;
            else SetText(warning, key, children);

            password = new FormField(Root, "password", FieldKind.Password, v => string.IsNullOrEmpty(v) ? "validation.password_required" : null);
            password.Submit = Delete;
            password.Changed += UpdateState;
            formError = Q<Label>("form-error");
            delete = OnClick("delete-button", Delete);
            OnClick("cancel", () => App.Screens.PopWithoutAsking(this));
            KeyboardAvoider.Attach(Q<ScrollView>("scroll"));
            UpdateState();
        }

        void UpdateState()
        {
            ShowFormError(null);
            delete.SetEnabled(password.IsValid);
        }

        void ShowFormError(string key)
        {
            formError.text = key == null ? "" : Loc.Get(key);
            formError.style.display = key == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (key != null) Motion.GentleShake(formError);
        }

        void Delete()
        {
            password.Touch();
            if (!password.IsValid || IsSubmitting) return;
            var secret = password.Value;
            Submit(delete, async () =>
            {
                using (App.Shell.Loading()) await App.Auth.DeleteAccount(secret);
                App.Screens.ResetTo(new FarewellScreen(alreadyDeleted: false));
                App.ForgetAccountOnDevice();   // after the farewell is showing (see ForgetAccountOnDevice)
            }, e =>
            {
                var problem = DeleteErrors.Of(e);
                switch (problem)
                {
                    case DeleteProblem.WrongPassword:
                        password.SetValue("");
                        password.ShowServerError(DeleteErrors.MessageKey(problem));
                        SoftKeyboard.FocusIfShown(password.Field);
                        break;
                    case DeleteProblem.Offline:
                        ShowFormError(DeleteErrors.MessageKey(problem));   // "No internet. Nothing was deleted."
                        break;
                    default:
                        ShowFormError(e.IsRateLimited ? "auth.error.rate_limited" : DeleteErrors.MessageKey(problem));
                        break;
                }
            });
        }
    }
}
