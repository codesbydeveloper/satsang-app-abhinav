using System;
using System.Threading.Tasks;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// One full screen: a UXML (+ USS) under a Resources folder and this controller. Created once when first shown;
    /// OnShow/OnHide run every time it becomes visible or hidden; OnDestroy runs when it leaves the back stack.
    /// </summary>
    public abstract class AppScreen
    {
        public VisualElement Root { get; private set; }
        public bool IsDestroyed { get; private set; }
        protected AppServices App { get; private set; }
        LocBinder loc;

        /// <summary>Resources path of the UXML, for example "Screens/Home".</summary>
        protected abstract string UxmlPath { get; }

        /// <summary>
        /// Navy brand (hubs: Splash, Language, Welcome, Explore, Home, Who is playing?, Path) or light brand (#F7F8FC,
        /// navy header card, light cards: every other screen, the default since the brand covers the whole app).
        /// </summary>
        protected virtual ScreenLook Look => ScreenLook.Light;

        /// <summary>The look, for the shell's backdrop (no cream flash between navy screens; navy behind the festive sky).</summary>
        public ScreenLook ScreenLook => FestiveBackground ? ScreenLook.Navy : Look;

        /// <summary>
        /// The startup screens (client, 19 Nov 2026: Language on first launch, Welcome, Login, Forgot password, Sign Up
        /// steps 1–2, Verify email), the profile setup screens (16 Nov 2026: Sign Up steps after the email code, Path,
        /// Explore setup, Add child) and Congratulations: the client's festive picture with the Mandir
        /// (<see cref="SetupBackground"/>) instead of the plain background, fixed while the content scrolls or the keyboard
        /// opens. On a light screen the content below the navy header sits on one light panel. Since Milestone 2 (chunk
        /// 2.3B, client) also Home and its screens (My Sparks, Daily Spin, News, Feedback). Never on "Who is playing?",
        /// Settings or other inner screens.
        /// </summary>
        public virtual bool FestiveBackground => false;

        /// <summary>
        /// The client's tab background behind this screen (<see cref="TabBackground"/>, 21 Dec 2026): Learn, Play, Puzzles and
        /// Quizzes with their result pages and My Missed Questions. Null on every other screen.
        /// </summary>
        public virtual string TabPage => null;

        /// <summary>
        /// The onboarding loop (backend /meta/config onboardingUrl; 30 Nov 2026): On for Welcome, Language (first launch),
        /// Login, Forgot password, Sign Up, Verify email and the profile / Explore setup / Add child screens; Keep for
        /// pickers and gates opened from them; Off (fades out) everywhere else, e.g. Home and games. Applied by the
        /// ScreenManager on every switch (<see cref="AudioManager.ScreenShown"/>).
        /// </summary>
        public virtual OnboardingSound Onboarding => OnboardingSound.Off;

        /// <summary>
        /// The phone may turn to landscape while this screen is shown (only the PDF reader; every other screen is portrait
        /// only). Applied by the ScreenManager on every switch (<see cref="ScreenRotation"/>).
        /// </summary>
        public virtual bool AllowsRotation => false;

        protected virtual VisualElement CreateRoot()
        {
            var tree = Resources.Load<VisualTreeAsset>(UxmlPath);
            if (tree == null) throw new InvalidOperationException($"{GetType().Name}: Resources/{UxmlPath}.uxml not found.");
            return tree.Instantiate();
        }

        /// <summary>
        /// Navy screens get the navy gradient as their first child. A screen with its own full-screen picture (Home:
        /// HomeBackground, or a <see cref="TabPage"/>) says false: the gradient would otherwise be drawn on top of a picture
        /// inserted before it.
        /// </summary>
        protected virtual bool NavyGradient => TabPage == null;

        /// <summary>Builds the screen once. Returns true the first time (ScreenManager then plays the staggered entrance).</summary>
        internal bool Create(AppServices app)
        {
            if (Root != null) return false;
            App = app;
            Root = CreateRoot();
            Root.name = GetType().Name;
            Root.AddToClassList("screen");
            var lookClass = Brand.ClassOf(Look);
            if (lookClass != null) Root.AddToClassList(lookClass);
            if (Look == ScreenLook.Navy && !FestiveBackground && NavyGradient)   // the navy gradient behind everything (BrandArt fills it)
            {
                var background = new VisualElement();
                background.AddToClassList(BrandArt.BackgroundClass);
                Root.Insert(0, background);
            }
            if (TabPage != null) TabBackground.AttachTo(Root, TabPage);
            Decorations.Apply(Root);   // shadows, art slots, ambient background (design system, by class name)
            loc = new LocBinder(Root);
            Loc.LanguageChanged += HandleLanguageChanged;   // every built screen, also the ones waiting in the back stack
            OnCreate();
            if (FestiveBackground) SetupBackground.AttachTo(Root, lightScreen: Look != ScreenLook.Navy);   // after OnCreate: its lookups are done
            if (ShowsBackArrow) AttachBackArrow();
            return true;
        }

        bool backArrowAttached;

        /// <summary>Whether the back arrow is on this screen (set up once; a screen's place in the stack never changes).</summary>
        public bool HasBackArrow => backArrowAttached;

        void AttachBackArrow()
        {
            if (backArrowAttached) return;
            backArrowAttached = true;
            BackArrow.AttachTo(Root, GoBack, BackArrowLabelKey, BackArrowHost);
        }

        /// <summary>
        /// Called by the ScreenManager each time the screen is shown: every inner screen (one with a screen to go back to)
        /// gets the back arrow automatically (client, 16 Nov 2026: "My referral code" had none), root screens never do.
        /// </summary>
        internal void SetCanGoBack(bool canGoBack)
        {
            if (canGoBack && AutoBackArrow) AttachBackArrow();
        }

        internal void Show() => OnShow();
        internal void Hide()
        {
            SoftKeyboard.CloseIn(Root);   // a hidden screen never keeps the keyboard (or its input box) open
            OnHide();
        }

        internal void Destroy()
        {
            if (IsDestroyed) return;
            IsDestroyed = true;
            loc?.Dispose();
            Loc.LanguageChanged -= HandleLanguageChanged;
            OnDestroy();
        }

        protected virtual void OnCreate() { }

        void HandleLanguageChanged()
        {
            if (!IsDestroyed) RefreshLanguage();
        }

        /// <summary>
        /// The app language changed (Loc.LanguageChanged; texts set with UXML keys and <see cref="SetText"/> are already
        /// redrawn). Override to redraw what was built in code: pictures with text, tooltips, lists. Runs for every built
        /// screen, also the ones waiting in the back stack, so going back never shows the old language.
        /// </summary>
        protected virtual void RefreshLanguage() { }
        protected virtual void OnShow() { }
        protected virtual void OnHide() { }
        protected virtual void OnDestroy() { }

        /// <summary>Android back / Escape. Return true if the screen handled it; false lets the manager go back.</summary>
        public virtual bool OnBack() => false;

        /// <summary>
        /// Sign-up and setup steps (client, 30 Oct 2026): a visible back arrow at the top-left that does exactly what
        /// Android Back does here (<see cref="OnBack"/> first). Not on root screens unless their OnBack has a meaning.
        /// </summary>
        public virtual bool ShowsBackArrow => false;

        /// <summary>
        /// The back arrow appears automatically whenever this screen was opened on top of another one (client, 16 Nov
        /// 2026: every inner screen has it; Back = the previous screen, the same as Android Back). False for screens that
        /// must never offer a way back even when something is below them: Login (a start screen), Congratulations, and
        /// the root screens (Home, Who is playing?, Welcome, Explore Home, Splash, Farewell, Age gate, Offline, Update).
        /// </summary>
        public virtual bool AutoBackArrow => true;

        /// <summary>
        /// A screen's own top bar that holds the back arrow as its first child (Dress Up screens, 5 Dec 2026). Null: the
        /// arrow goes into the navy header or its own row at the top of the scrolling content.
        /// </summary>
        protected virtual VisualElement BackArrowHost => null;

        /// <summary>The back arrow's accessible name (profile setup steps: "setup.back").</summary>
        protected virtual string BackArrowLabelKey => "common.back";

        /// <summary>
        /// Back on the first step of a profile setup flow (Sign Up steps after the email code, Explore setup, Add child;
        /// client, 16 Nov 2026): "Leave setup? Your progress on this screen will be lost." (Cancel / Leave). True = Leave.
        /// </summary>
        protected Task<bool> ConfirmLeaveSetup() =>
            App.Shell.Confirm(Loc.Get("setup.leave_title"), Loc.Get("setup.leave_message"),
                Loc.Get("setup.leave_confirm"), Loc.Get("setup.leave_cancel"));

        void GoBack()
        {
            if (IsDestroyed || App?.Screens?.Current != this) return;
            SoftKeyboard.Dismiss(Root);
            App.Screens.Back();
        }

        /// <summary>"Step n of N" on <paramref name="label"/> with the progress dots above it (hidden when n is 0).</summary>
        protected void ShowProgress(Label label, int number, int count)
        {
            if (label == null) return;
            if (number <= 0 || count <= 0)
            {
                label.style.display = DisplayStyle.None;
                StepIndicator.Remove(label);
                return;
            }
            label.style.display = DisplayStyle.Flex;
            SetText(label, "profile_setup.step", number, count);
            StepIndicator.Attach(label, number, count);
        }

        /// <summary>
        /// One-step screens of a flow: "Step n of N" + dots in the same spot as on the multi-step screens (first in the
        /// navy header card, under the back arrow row; <see cref="StepIndicator.Place"/>). Nothing when the flow does
        /// not have the step.
        /// </summary>
        protected Label AddProgress(SignupFlow flow, SignupStep step)
        {
            int number = SignupProgress.Number(flow, step);
            var content = Root.Q(className: "screen__content");
            if (number <= 0 || content == null) return null;
            var label = new Label();
            label.AddToClassList("small");
            label.AddToClassList("text-center");
            StepIndicator.Place(content, label);
            ShowProgress(label, number, SignupProgress.Count(flow));
            return label;
        }

        /// <summary>The sign-up flow of this account (or the one being created) on this device.</summary>
        protected SignupFlow SignupFlowFor(string accountType) =>
            SignupProgress.ForAccount(accountType, App?.Explore?.Exists == true);

        protected T Q<T>(string name) where T : VisualElement =>
            Root.Q<T>(name) ?? throw new InvalidOperationException($"{GetType().Name}: element '{name}' not found in {UxmlPath}.");

        protected Button OnClick(string name, Action action)
        {
            var button = Q<Button>(name);
            button.clicked += action;
            return button;
        }

        bool submitting;
        protected bool IsSubmitting => submitting;

        /// <summary>
        /// A form's main action: one request at a time (no double submit), the button shows the breathing Spark while
        /// it runs, API errors go to <paramref name="onError"/>. Logs only status and error code — never field values,
        /// passwords or codes.
        /// </summary>
        protected async void Submit(Button button, Func<Task> work, Action<ApiException> onError)
        {
            if (submitting) return;
            submitting = true;
            SoftKeyboard.Dismiss(Root);   // the main button closes the keyboard
            var busy = BusyButton.Show(button);
            try { await work(); }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"{GetType().Name}: call failed ({e.Status} {e.Code})");
                if (!IsDestroyed) onError?.Invoke(e);   // e.g. ACCOUNT_DELETED: the app already left this screen
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                App?.Shell.Toast(Loc.Get("common.error"));
            }
            finally
            {
                busy.Dispose();
                submitting = false;
            }
        }

        /// <summary>Runs async work from a button. Errors become a toast instead of being lost in an async void.</summary>
        protected async void Run(Func<Task> work)
        {
            try { await work(); }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"{GetType().Name}: call failed ({e.Status} {e.Code})");
                App?.Shell.Toast(e.IsNetwork ? Loc.Get("common.offline_banner") : e.Message);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                App?.Shell.Toast(Loc.Get("common.error"));
            }
        }

        /// <summary>Localized text set from code; kept up to date when the language changes.</summary>
        protected void SetText(TextElement element, string key, params object[] args) => loc.Set(element, key, args);

        /// <summary>Like <see cref="SetText"/>, but a short last word never stands alone on the last line (LineBreaks).</summary>
        protected void SetTextNoWidow(TextElement element, string key, params object[] args) =>
            loc.Set(element, LineBreaks.NoWidow, key, args);
    }
}
