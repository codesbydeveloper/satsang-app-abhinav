using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// "Forgot PIN?": the parent proves it is them with the account password, then chooses a new PIN (new → confirm)
    /// on the keypad. POST /parent/pin/reset sends both at once; a wrong password brings them back here with the
    /// message under the field. Afterwards: "Who is playing?" (and the parent area is open if the session is there).
    /// </summary>
    public class ForgotPinScreen : AppScreen
    {
        FormField password;
        Button next;

        protected override string UxmlPath => "Screens/ForgotPin";

        protected override void OnCreate()
        {
            password = new FormField(Root, "password", FieldKind.Password, v => string.IsNullOrEmpty(v) ? "pin.password_required" : null);
            password.Submit = Continue;
            next = OnClick("continue-button", Continue);
            OnClick("cancel", () => App.Screens.PopWithoutAsking(this));
            password.Changed += () => next.SetEnabled(password.IsValid);
            next.SetEnabled(false);
            KeyboardAvoider.Attach(Q<ScrollView>("scroll"));
        }

        protected override void OnShow() => SoftKeyboard.FocusIfShown(password.Field);

        void Continue()
        {
            password.Touch();
            if (!password.IsValid) return;
            SoftKeyboard.Dismiss(Root);
            var secret = password.Value;
            ParentPinScreen pin = null;
            pin = ParentPinScreen.Create(newPin => App.Parent.ResetPin(secret, newPin), () =>
            {
                if (App.Settings.IsInParentArea) App.ParentLock.Unlock(System.DateTime.UtcNow);   // the password proved it
                App.Screens.ResetTo(new ParentHomeScreen());
            });
            pin.HandleError = e =>
            {
                if (e.Code != "INVALID_CREDENTIALS") return false;
                App.Screens.PopWithoutAsking(pin);
                password.SetValue("");
                password.ShowServerError("pin.password_wrong");
                return true;
            };
            App.Screens.Push(pin);
        }
    }
}
