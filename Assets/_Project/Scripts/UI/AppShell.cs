using System;
using System.Threading.Tasks;
using SatsangSpark.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The one UI tree of the app (Resources/Shell/AppShell.uxml): the safe-area container with the screen layer,
    /// the no-internet banner and toasts, plus the confirm popup and loading overlay on top.
    /// </summary>
    public sealed class AppShell : IDisposable
    {
        public const string UxmlPath = "Shell/AppShell";
        public int FadeMs { get; set; } = 150;

        public VisualElement Root { get; }
        public VisualElement SafeRoot { get; }
        public VisualElement ScreenLayer { get; }

        readonly VisualElement banner, popup, loading;
        readonly Label toast, popupTitle, popupMessage;
        readonly Button popupOk, popupCancel;
        readonly LocBinder loc;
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
            popupTitle = Q<Label>("popup-title");
            popupMessage = Q<Label>("popup-message");
            popupOk = Q<Button>("popup-ok");
            popupCancel = Q<Button>("popup-cancel");
            loading = Q("loading");

            popupOk.clicked += () => ClosePopup(true);
            popupCancel.clicked += () => ClosePopup(false);
            Spinner.Attach(Q("loading-spinner"));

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
            if (loadingDepth++ == 0) UiFade.In(loading, FadeMs);
        }

        public void HideLoading()
        {
            if (loadingDepth == 0) return;
            if (--loadingDepth == 0) UiFade.Out(loading, FadeMs);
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

        public void Toast(string message, float seconds = 2.5f)
        {
            toastTimer?.Pause();
            toast.text = message;
            UiFade.In(toast, FadeMs);
            toastTimer = toast.schedule.Execute(() => UiFade.Out(toast, FadeMs));
            toastTimer.ExecuteLater((long)(seconds * 1000));
        }

        // ---- Confirm popup (one at a time; opening a new one cancels the previous) ----

        public bool IsPopupOpen => pendingConfirm != null;

        public Task<bool> Confirm(string title, string message, string okText = null, string cancelText = null)
        {
            ClosePopup(false);
            popupTitle.text = title;
            popupMessage.text = message ?? "";
            popupMessage.style.display = string.IsNullOrEmpty(message) ? DisplayStyle.None : DisplayStyle.Flex;
            popupOk.text = okText ?? Loc.Get("common.ok");
            popupCancel.text = cancelText ?? Loc.Get("common.cancel");
            pendingConfirm = new TaskCompletionSource<bool>();
            UiFade.In(popup, FadeMs);
            return pendingConfirm.Task;
        }

        void ClosePopup(bool result)
        {
            if (pendingConfirm == null) return;
            var pending = pendingConfirm;
            pendingConfirm = null;
            UiFade.Out(popup, FadeMs);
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
            if (offline || bannerForced) UiFade.In(banner, FadeMs);
            else UiFade.Out(banner, FadeMs);
        }

        /// <summary>Back button: closes the popup (as Cancel) and is swallowed while loading.</summary>
        public bool HandleBack()
        {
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
        }
    }
}
