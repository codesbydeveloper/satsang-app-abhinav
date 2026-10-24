using System;
using System.Threading.Tasks;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>Screens of the parent area: they close (back to "Who is playing?") when the parent area locks.</summary>
    public interface IParentAreaScreen
    {
        bool ClosesWhenLocked { get; }
    }

    /// <summary>
    /// The Parent PIN on our own round keypad (PinPad; the system keyboard never opens).
    /// Ask: one PIN for an action (open the parent area, switch profile); wrong → gentle shake + tries left; locked →
    /// "Try again in X minutes" + "Forgot PIN?". Create (first PIN, or after Forgot PIN): new → confirm (a different
    /// confirm shakes and starts again). Change (parent area): current → new → confirm.
    /// The PIN lives only in memory while it is typed; it is never stored, shown or logged.
    /// </summary>
    public class ParentPinScreen : AppScreen, IParentAreaScreen
    {
        enum Kind { Ask, Create, Change }

        readonly Kind kind;
        readonly PinFlow flow;
        readonly string askTitleKey;
        readonly object[] askTitleArgs;
        readonly Func<string, Task> action;   // Ask: check the PIN; Create: save it
        readonly Action onSuccess;

        PinPad pad;
        Label title, hint, message;
        Button forgot;
        bool locked;

        /// <summary>Forgot-PIN flow: lets the caller handle an error (e.g. wrong password) itself. True = handled.</summary>
        public Func<ApiException, bool> HandleError { get; set; }

        public bool ClosesWhenLocked => kind == Kind.Change;

        ParentPinScreen(Kind kind, PinFlow flow, Func<string, Task> action, Action onSuccess, string askTitleKey = null, object[] args = null)
        {
            this.kind = kind;
            this.flow = flow;
            this.action = action;
            this.onSuccess = onSuccess;
            this.askTitleKey = askTitleKey ?? "pin.title_ask";
            askTitleArgs = args ?? Array.Empty<object>();
        }

        /// <param name="check">Uses the PIN (verify, or switch with it); throws ApiException when refused.</param>
        public static ParentPinScreen Ask(string titleKey, Func<string, Task> check, Action onSuccess, params object[] titleArgs) =>
            new ParentPinScreen(Kind.Ask, PinFlow.Ask(), check, onSuccess, titleKey, titleArgs);

        /// <param name="save">Stores the new PIN (set, or reset with the password).</param>
        public static ParentPinScreen Create(Func<string, Task> save, Action onSuccess) =>
            new ParentPinScreen(Kind.Create, PinFlow.Create(), save, onSuccess);

        public static ParentPinScreen Change(Action onSuccess) =>
            new ParentPinScreen(Kind.Change, PinFlow.Change(), null, onSuccess);

        protected override string UxmlPath => "Screens/ParentPin";

        protected override void OnCreate()
        {
            title = Q<Label>("title");
            hint = Q<Label>("hint");
            message = Q<Label>("message");
            pad = new PinPad(Q<VisualElement>("pin-dots"), Q<VisualElement>("keypad"));
            pad.Completed += Finish;
            forgot = OnClick("forgot", () => App.Screens.Push(new ForgotPinScreen()));
            forgot.style.display = kind == Kind.Create ? DisplayStyle.None : DisplayStyle.Flex;
            OnClick("cancel", () => App.Screens.PopWithoutAsking(this));
            ShowMessage(null);
            RenderStage();
        }

        void RenderStage()
        {
            SetText(title, flow.TitleKey(askTitleKey), askTitleArgs);
            SetText(hint, flow.Stage switch
            {
                PinStage.Current => kind == Kind.Change ? "pin.hint_current" : "pin.hint_ask",
                PinStage.New => "pin.hint_new",
                _ => "pin.hint_confirm",
            });
        }

        void ShowMessage(string key, bool error = false, int number = 0)
        {
            message.EnableInClassList("pin__message--error", error);
            if (key == null) message.text = string.Empty;
            else SetText(message, key, number);
        }

        async void Finish(string pin)
        {
            var step = flow.Submit(pin);
            if (step == PinStep.Next)
            {
                ShowMessage(null);
                pad.Clear();
                RenderStage();
                Motion.FadeIn(title);
                return;
            }
            if (step == PinStep.Mismatch)
            {
                ShowMessage("pin.mismatch", error: true);
                pad.Reject();
                RenderStage();
                return;
            }

            pad.Enabled = false;
            try
            {
                using (App.Shell.Loading())
                {
                    switch (kind)
                    {
                        case Kind.Ask: await action(flow.CurrentPin); break;
                        case Kind.Create: await action(flow.NewPin); break;
                        default: await App.Parent.ChangePin(flow.CurrentPin, flow.NewPin); break;
                    }
                }
                if (kind != Kind.Ask)
                {
                    Motion.Celebrate(Q<VisualElement>("pin-dots"));
                    App.Shell.Toast(Loc.Get("pin.saved"));
                }
                onSuccess?.Invoke();
            }
            catch (ApiException e)
            {
                if (HandleError != null && HandleError(e)) return;
                var feedback = PinFeedback.From(e);
                ShowMessage(feedback.MessageKey, error: true, feedback.Number);
                pad.Reject();
                if (kind != Kind.Ask) flow.RestartAtCurrent();   // Change: ask the current PIN again; Create: start over
                RenderStage();
                if (feedback.Problem == PinProblem.Locked)
                {
                    locked = true;
                    forgot.style.display = DisplayStyle.Flex;
                    Motion.FadeIn(forgot);
                    long waitMs = (e.RetryAfterSeconds ?? feedback.Number * 60) * 1000L;
                    Root.schedule.Execute(() =>
                    {
                        locked = false;
                        pad.Enabled = true;
                        ShowMessage(null);
                    }).ExecuteLater(waitMs);
                }
            }
            finally
            {
                if (!IsDestroyed) pad.Enabled = !locked;
            }
        }
    }
}
