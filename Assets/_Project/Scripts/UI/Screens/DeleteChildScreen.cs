using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Delete one child profile (contract 3.4): Edit child → "Delete this profile" → Parent PIN (<see cref="Start"/>) →
    /// this warning (what is lost; the parent and the other children are not affected; cannot be undone) → the parent
    /// types the child's username → "Delete permanently" → back to the parent area. The PIN is kept in memory only
    /// until this screen closes; nothing about the child is logged.
    /// </summary>
    public class DeleteChildScreen : AppScreen, IParentAreaScreen
    {
        readonly ProfileView child;
        string pin;
        FormField confirm;
        Button delete;
        Label formError;

        DeleteChildScreen(ProfileView child, string pin)
        {
            this.child = child;
            this.pin = pin;
        }

        public bool ClosesWhenLocked => true;

        protected override string UxmlPath => "Screens/DeleteChild";

        /// <summary>The Parent PIN first; when it is right this warning replaces the PIN screen (Back → Edit child).</summary>
        public static void Start(AppServices app, ProfileView child)
        {
            string checkedPin = null;
            app.Screens.Push(ParentPinScreen.Ask("pin.title_delete_child", async typed =>
            {
                await app.Parent.VerifyPin(typed);
                checkedPin = typed;
            }, () => app.Screens.Replace(new DeleteChildScreen(child, checkedPin)), child.username));
        }

        protected override void OnCreate()
        {
            SetText(Q<Label>("title"), "delete_child.title", child.username);
            SetText(Q<Label>("confirm-label"), "delete_child.type_name", child.username);
            confirm = new FormField(Root, "confirm", FieldKind.Text);
            confirm.Field.textEdition.autoCorrection = false;
            confirm.Submit = Delete;
            confirm.Changed += UpdateState;
            formError = Q<Label>("form-error");
            delete = OnClick("delete-button", Delete);
            OnClick("cancel", () => App.Screens.PopWithoutAsking(this));
            KeyboardAvoider.Attach(Q<ScrollView>("scroll"));
            UpdateState();
        }

        protected override void OnDestroy() => pin = null;

        bool Matches => DeleteRules.UsernameMatches(confirm.Value, child.username);

        void UpdateState()
        {
            ShowFormError(null);
            delete.SetEnabled(Matches);
        }

        void ShowFormError(string key, int number = 0)
        {
            formError.text = key == null ? "" : Loc.Get(key, number);
            formError.style.display = key == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (key != null) Motion.GentleShake(formError);
        }

        void Delete()
        {
            if (!Matches || IsSubmitting) return;
            Submit(delete, async () =>
            {
                await App.Parent.DeleteChild(child.id, pin);
                Done("delete_child.done");
            }, e =>
            {
                var problem = DeleteErrors.Of(e);
                switch (problem)
                {
                    case DeleteProblem.AlreadyDeleted:
                        ParentService.RemoveProfile(App.Auth.Current, child.id);
                        Done("delete.already_deleted");
                        break;
                    case DeleteProblem.WrongPin:
                    case DeleteProblem.PinLocked:
                        var feedback = PinFeedback.From(e);   // e.g. the PIN was changed on another device
                        ShowFormError(feedback.MessageKey, feedback.Number);
                        break;
                    default:
                        ShowFormError(DeleteErrors.MessageKey(problem));
                        break;
                }
            });
        }

        /// <summary>Back to the parent area (which no longer lists the child), with a toast.</summary>
        void Done(string toastKey)
        {
            pin = null;
            App.Shell.Toast(Loc.Get(toastKey, child.username));
            App.Screens.ResetTo(new ParentHomeScreen());
            App.Screens.Push(new ParentAreaScreen());
        }
    }
}
