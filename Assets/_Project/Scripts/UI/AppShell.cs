using System;
using System.Threading.Tasks;
using SatsangSpark.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The one UI tree of the app (Resources/Shell/AppShell.uxml): the safe-area container with the screen layer,
    /// the no-internet banner and toasts, the celebration layer, plus the confirm popup and loading overlay on top.
    /// Motion (AnimationConfig): popup backdrop fade + card 0.95 → 1; toast slides up; banner slides down;
    /// loading is a breathing diya.
    /// </summary>
    public sealed class AppShell : IDisposable
    {
        public const string UxmlPath = "Shell/AppShell";

        public VisualElement Root { get; }
        public VisualElement SafeRoot { get; }
        public VisualElement ScreenLayer { get; }

        readonly VisualElement banner, popup, popupCard, loading;
        readonly Label toast, popupTitle, popupMessage;
        readonly Button popupOk, popupCancel;
        readonly LocBinder loc;
        readonly DatePicker datePicker;
        TaskCompletionSource<bool> pendingConfirm;
        IVisualElementScheduledItem toastTimer;
        int loadingDepth;
        bool offline, bannerForced;

        public AppShell(VisualElement host)
        {
            var tree = Resources.Load<VisualTreeAsset>(UxmlPath);
            if (tree == null) throw new InvalidOperationException($"Resources/{UxmlPath}.uxml not found.");
            Root = tree.Instantiate();
            Root.AddToClassList("shell-root");
            Root.style.flexGrow = 1;   // the template container must fill the UIDocument root, or every layer is 0 px high
            host.Add(Root);

            SafeRoot = Q("safe-area");
            ScreenLayer = Q("screen-layer");
            banner = Q("offline-banner");
            toast = Q<Label>("toast");
            popup = Q("popup");
            popupCard = Q("popup-card");
            popupTitle = Q<Label>("popup-title");
            popupMessage = Q<Label>("popup-message");
            popupOk = Q<Button>("popup-ok");
            popupCancel = Q<Button>("popup-cancel");
            loading = Q("loading");

            popupOk.clicked += () => ClosePopup(true);
            popupCancel.clicked += () => ClosePopup(false);
            Motion.FxLayer = Q("fx-layer");
            datePicker = new DatePicker(Root);
            SoftKeyboard.Install(Root);   // every TextField configured; a tap outside a text field closes the keyboard
            Decorations.Apply(Root);   // shadows (popup card, toast, buttons), diya loader

            loc = new LocBinder(Root);
            Loc.LanguageChanged += ApplyLanguageClass;
            ApplyLanguageClass();
        }

        VisualElement Q(string name) => Q<VisualElement>(name);

        T Q<T>(string name) where T : VisualElement =>
            Root.Q<T>(name) ?? throw new InvalidOperationException($"AppShell: element '{name}' not found in {UxmlPath}.uxml.");

        // "lang-en" / "lang-gu" on the root lets USS adjust sizes per script.
        void ApplyLanguageClass()
        {
            Root.EnableInClassList("lang-en", Loc.Language == Loc.English);
            Root.EnableInClassList("lang-gu", Loc.Language == Loc.Gujarati);
        }

        // ---- Loading overlay (counted: every Show needs a matching Hide) ----

        public bool IsLoading => loadingDepth > 0;

        public void ShowLoading()
        {
            if (loadingDepth++ == 0) UiFade.In(loading, AnimationConfig.Fade);
        }

        public void HideLoading()
        {
            if (loadingDepth == 0) return;
            if (--loadingDepth == 0) UiFade.Out(loading, AnimationConfig.Fade);
        }

        /// <summary>using (shell.Loading()) { await ... }</summary>
        public IDisposable Loading()
        {
            ShowLoading();
            return new Scope(HideLoading);
        }

        sealed class Scope : IDisposable
        {
            Action onDispose;
            public Scope(Action onDispose) { this.onDispose = onDispose; }
            public void Dispose() { onDispose?.Invoke(); onDispose = null; }
        }

        // ---- Toast ----

        /// <summary>Slides up from the bottom with a fade and hides itself after ~2.5 s.</summary>
        public void Toast(string message, int holdMs = AnimationConfig.ToastHold)
        {
            toastTimer?.Pause();
            toast.text = message;
            UiFade.In(toast, AnimationConfig.Toast, from: new Vector2(0, AnimationConfig.ToastSlide));
            toastTimer = toast.schedule.Execute(() =>
                UiFade.Out(toast, AnimationConfig.Toast, to: new Vector2(0, AnimationConfig.ToastSlide / 2f)));
            toastTimer.ExecuteLater(holdMs);
        }

        // ---- Confirm popup (one at a time; opening a new one cancels the previous) ----

        public bool IsPopupOpen => pendingConfirm != null;

        public Task<bool> Confirm(string title, string message, string okText = null, string cancelText = null)
        {
            SoftKeyboard.Dismiss(Root);   // a popup never opens over an open keyboard
            ClosePopup(false);
            popupTitle.text = title;
            popupMessage.text = message ?? "";
            popupMessage.style.display = string.IsNullOrEmpty(message) ? DisplayStyle.None : DisplayStyle.Flex;
            popupOk.text = okText ?? Loc.Get("common.ok");
            popupCancel.text = cancelText ?? Loc.Get("common.cancel");
            pendingConfirm = new TaskCompletionSource<bool>();
            UiFade.In(popup, AnimationConfig.Popup);   // backdrop
            Motion.PopIn(popupCard);                   // card 0.95 → 1 with fade
            return pendingConfirm.Task;
        }

        void ClosePopup(bool result)
        {
            if (pendingConfirm == null) return;
            var pending = pendingConfirm;
            pendingConfirm = null;
            UiFade.Out(popup, AnimationConfig.Fade);
            pending.TrySetResult(result);
        }

        // ---- No-internet banner ----

        public void SetOffline(bool isOffline)
        {
            offline = isOffline;
            UpdateBanner();
        }

        /// <summary>Developer preview only: shows the banner regardless of the connection.</summary>
        public bool BannerForced
        {
            get => bannerForced;
            set { bannerForced = value; UpdateBanner(); }
        }

        void UpdateBanner()
        {
            if (offline || bannerForced) UiFade.In(banner, AnimationConfig.Fade, from: new Vector2(0, -AnimationConfig.BannerSlide));
            else UiFade.Out(banner, AnimationConfig.Fade, to: new Vector2(0, -AnimationConfig.BannerSlide));
        }

        // ---- Date picker bottom sheet ----

        /// <summary>
        /// Opens the date picker sheet (Day / Month / Year wheels). Resolves with the date (Done) or null (Cancel, Back
        /// or a tap above the sheet). Never use Unity's DropdownField for dates or anything else.
        /// </summary>
        public Task<DateTime?> PickDate(DatePickerOptions options)
        {
            SoftKeyboard.Dismiss(Root);
            return datePicker.Open(options, SafeRoot.resolvedStyle.paddingBottom);
        }

        /// <summary>Back button: closes the date sheet or the popup (as Cancel) and is swallowed while loading.</summary>
        public bool HandleBack()
        {
            if (datePicker.IsOpen)
            {
                datePicker.Close(false);
                return true;
            }
            if (IsPopupOpen)
            {
                ClosePopup(false);
                return true;
            }
            return IsLoading;
        }

        public void Dispose()
        {
            loc.Dispose();
            Loc.LanguageChanged -= ApplyLanguageClass;
            ClosePopup(false);
            datePicker.Close(false);
        }
    }
}
