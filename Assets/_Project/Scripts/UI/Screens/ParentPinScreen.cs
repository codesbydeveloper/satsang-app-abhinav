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
        Label title, hint, message, countdown;
        Button forgot;
        bool locked;
        DateTime lockedUntil;
        IVisualElementScheduledItem lockTimer;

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

        public override OnboardingSound Onboarding => OnboardingSound.Keep;   // opened from setup and from Settings: the onboarding loop stays as it was

        protected override void OnCreate()
        {
            title = Q<Label>("title");
            hint = Q<Label>("hint");
            message = Q<Label>("message");
            pad = new PinPad(Q<VisualElement>("pin-dots"), Q<VisualElement>("keypad"));
            pad.Completed += Finish;
            countdown = Q<Label>("countdown");
            forgot = OnClick("forgot", () => App.Screens.Push(new ForgotPinScreen()));
            OnClick("cancel", () => App.Screens.PopWithoutAsking(this));
            ShowMessage(null);
            RenderStage();
        }

        protected override void OnDestroy() => lockTimer?.Pause();

        void RenderStage()
        {
            SetText(title, flow.TitleKey(askTitleKey), askTitleArgs);
            SetText(hint, flow.Stage switch
            {
                PinStage.Current => kind == Kind.Change ? "pin.hint_current" : "pin.hint_ask",
                PinStage.New => "pin.hint_new",
                _ => "pin.hint_confirm",
            });
            // Only while the existing PIN is asked for (or it is locked): never on "Choose a Parent PIN" / "Enter the
            // PIN again", so Change no longer offers it once the current PIN was accepted.
            forgot.style.display = flow.ShowsForgotPin || locked ? DisplayStyle.Flex : DisplayStyle.None;
            countdown.style.display = locked ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void ShowMessage(string key, bool error = false, int number = 0)
        {
            message.EnableInClassList("pin__message--error", error);
            if (key == null) message.text = string.Empty;
            else SetText(message, key, number);
        }

        async void Finish(string pin)
        {
            bool checkCurrent = flow.ChecksCurrentFirst && flow.Stage == PinStage.Current;
            var step = flow.Submit(pin);
            if (step == PinStep.Next)
            {
                // Change: the current PIN is checked now, so a wrong one never leads to choosing a new PIN.
                if (checkCurrent && !await Check(() => App.Parent.VerifyPin(flow.CurrentPin))) return;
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

            if (!await Check(() => kind switch
                {
                    Kind.Ask => action(flow.CurrentPin),
                    Kind.Create => action(flow.NewPin),
                    _ => App.Parent.ChangePin(flow.CurrentPin, flow.NewPin),
                })) return;
            if (kind != Kind.Ask)
            {
                Motion.Celebrate(Q<VisualElement>("pin-dots"));
                App.Shell.Toast(Loc.Get("pin.saved"));
            }
            onSuccess?.Invoke();
        }

        /// <summary>
        /// Runs a server call with the keypad disabled. False when refused: the message (tries left / locked) is
        /// shown, the dots shake and empty, and the flow starts again at its first stage.
        /// </summary>
        async Task<bool> Check(Func<Task> call)
        {
            pad.Enabled = false;
            try
            {
                using (App.Shell.Loading()) await call();
                return true;
            }
            catch (ApiException e)
            {
                if (HandleError != null && HandleError(e)) return false;
                var feedback = PinFeedback.From(e);
                ShowMessage(feedback.MessageKey, error: true, feedback.Number);
                pad.Reject();
                if (kind != Kind.Ask) flow.RestartAtCurrent();   // Change: ask the current PIN again; Create: start over
                if (feedback.Problem == PinProblem.Locked) StartLock(PinFeedback.LockSeconds(e.RetryAfterSeconds));
                RenderStage();
                return false;
            }
            finally
            {
                if (!IsDestroyed) pad.Enabled = !locked;
            }
        }

        /// <summary>
        /// 5 wrong PINs: "Try again in 5 minutes" with a live countdown, the keypad disabled, "Forgot PIN?" still
        /// there (a reset with the password also clears the lock). When the time is up the keypad works again.
        /// </summary>
        void StartLock(int seconds)
        {
            locked = true;
            pad.Enabled = false;
            lockedUntil = DateTime.UtcNow.AddSeconds(seconds);
            Motion.FadeIn(forgot);
            lockTimer?.Pause();
            lockTimer = Root.schedule.Execute(TickLock).Every(1000);
            TickLock();
        }

        void TickLock()
        {
            int left = (int)Math.Ceiling((lockedUntil - DateTime.UtcNow).TotalSeconds);
            if (left <= 0)
            {
                lockTimer?.Pause();
                locked = false;
                if (!IsDestroyed) pad.Enabled = true;
                ShowMessage(null);
                RenderStage();
                return;
            }
            var feedback = PinFeedback.Locked(left);
            ShowMessage(feedback.MessageKey, error: true, feedback.Number);
            countdown.text = PinFeedback.Countdown(left);   // digits only, the same in every language
        }
    }
}
