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
    /// loading is the breathing Spark.
    /// </summary>
    public sealed class AppShell : IDisposable
    {
        public const string UxmlPath = "Shell/AppShell";

        public VisualElement Root { get; }
        public VisualElement SafeRoot { get; }
        public VisualElement ScreenLayer { get; }

        readonly VisualElement banner, popup, popupCard, loading;
        readonly VisualElement toast;
        readonly Label toastText, popupTitle, popupMessage;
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
            toast = Q("toast");
            toastText = Q<Label>("toast-text");
            popup = Q("popup");
            popupCard = Q("popup-card");
            popupTitle = Q<Label>("popup-title");
            popupMessage = Q<Label>("popup-message");
            popupOk = Q<Button>("popup-ok");
            popupCancel = Q<Button>("popup-cancel");
            loading = Q("loading");

            popupOk.clicked += () => ClosePopup(true);
            popupCancel.clicked += () => ClosePopup(false);
            popupOk.parent.RegisterCallback<GeometryChangedEvent>(_ => LayoutPopupButtons());
            Motion.FxLayer = Q("fx-layer");
            datePicker = new DatePicker(Root);
            SoftKeyboard.Install(Root);   // every TextField configured; a tap outside a text field closes the keyboard
            Decorations.Apply(Root);   // shadows (popup card, toast, buttons), Spark loader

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
            toastText.text = message;
            UiFade.In(toast, AnimationConfig.Toast, from: new Vector2(0, AnimationConfig.ToastSlide));
            toastTimer = toast.schedule.Execute(() =>
                UiFade.Out(toast, AnimationConfig.Toast, to: new Vector2(0, AnimationConfig.ToastSlide / 2f)));
            toastTimer.ExecuteLater(holdMs);
        }

        /// <summary>
        /// Developer check (UI preview): once the shown toast is laid out, reports its width (dp), its number of text
        /// lines and whether that is right (<see cref="ToastLooksRight"/>).
        /// </summary>
        public void CheckToastLayout(Action<float, int, bool> result)
        {
            toast.schedule.Execute(() =>
            {
                float width = toast.layout.width;
                float lineHeight = toastText.MeasureTextSize("Ag", 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).y;
                int lines = lineHeight > 0 ? Mathf.RoundToInt(toastText.contentRect.height / lineHeight) : 0;
                float maxWidth = toast.parent.contentRect.width;
                result(width, lines, ToastLooksRight(width, lines, toast.resolvedStyle.minWidth.value, maxWidth));
            }).ExecuteLater(AnimationConfig.Toast + 100);
        }

        /// <summary>A toast sizes to its text: at least the min width, at most the screen − 32, one or two lines.</summary>
        public static bool ToastLooksRight(float width, int lines, float minWidth, float maxWidth) =>
            width >= minWidth - 1f && width <= maxWidth + 1f && lines >= 1 && lines <= 2;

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
            LayoutPopupButtons();
            popupCard.schedule.Execute(LayoutPopupButtons);   // again once the new texts are laid out
            pendingConfirm = new TaskCompletionSource<bool>();
            UiFade.In(popup, AnimationConfig.Popup);   // backdrop
            Motion.PopIn(popupCard);                   // card 0.95 → 1 with fade
            return pendingConfirm.Task;
        }

        /// <summary>
        /// Side by side when both texts fit on one line; otherwise stacked, full width, main button on top
        /// (<see cref="PopupLayout"/>). Never squeezed or clipped, in English and Gujarati.
        /// </summary>
        void LayoutPopupButtons()
        {
            var row = popupOk.parent;
            float width = row.contentRect.width;
            if (float.IsNaN(width) || width <= 0) return;
            row.EnableInClassList(PopupLayout.StackedClass, PopupLayout.ShouldStack(width, Needed(popupOk), Needed(popupCancel)));
        }

        /// <summary>Width a button needs to show its text on one line (text + padding + border).</summary>
        static float Needed(Button button)
        {
            if (string.IsNullOrEmpty(button.text)) return 0f;
            var s = button.resolvedStyle;
            float text = button.MeasureTextSize(button.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
            return text + s.paddingLeft + s.paddingRight + s.borderLeftWidth + s.borderRightWidth;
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

        /// <summary>
        /// The colour behind the screens, matching the screen being shown (also under the status bar and between two
        /// screens while they fade), so navy screens never flash cream. Called on every screen change.
        /// </summary>
        public void SetBackdrop(ScreenLook look) => SetBackdrop(Brand.BackdropOf(look));

        /// <summary>A screen with its own picture (<see cref="TabBackground"/>): the picture's dark colour.</summary>
        public void SetBackdrop(Color colour) => Q("shell").style.backgroundColor = colour;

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

    /// <summary>
    /// Confirm popup buttons: side by side only when each text fits on one line in half the row; otherwise stacked,
    /// full width (USS .popup__buttons--stacked: main button on top). Pure, for tests.
    /// </summary>
    public static class PopupLayout
    {
        public const string StackedClass = "popup__buttons--stacked";
        public const float ButtonMargin = 4f;   // --space-xs on each side of a side-by-side button (AppShell.uss)
        const float Tolerance = 1.5f;           // px of measuring / rounding slack

        public static bool ShouldStack(float rowWidth, float okNeeded, float cancelNeeded)
        {
            float half = (rowWidth - 4f * ButtonMargin) / 2f;
            return okNeeded > half + Tolerance || cancelNeeded > half + Tolerance;
        }
    }
}
