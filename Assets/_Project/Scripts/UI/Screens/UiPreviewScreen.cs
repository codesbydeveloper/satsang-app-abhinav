using System.Threading.Tasks;
using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Developer screen (debug builds only) to check the shared UI: toast, confirm popup, loading overlay,
    /// no-internet banner, theme styles and the back stack.
    /// </summary>
    public class UiPreviewScreen : AppScreen
    {
        readonly int depth;

        public UiPreviewScreen(int depth = 1) { this.depth = depth; }

        protected override string UxmlPath => "Screens/UiPreview";

        protected override void OnCreate()
        {
            SetText(Q<Label>("depth"), "preview.depth", depth);
            OnClick("back-button", () => App.Screens.Back());
            OnClick("language-button", () => Run(() => App.Settings.SetLanguage(Loc.Language == Loc.English ? Loc.Gujarati : Loc.English)));
            OnClick("toast-button", () => App.Shell.Toast(Loc.Get("preview.toast_message")));
            OnClick("confirm-button", ShowConfirm);
            OnClick("loading-button", ShowLoading);
            OnClick("banner-button", () => App.Shell.BannerForced = !App.Shell.BannerForced);
            OnClick("push-button", () => App.Screens.Push(new UiPreviewScreen(depth + 1)));
            OnClick("mode-button", () => App.Screens.Push(new ModeScreen(onboarding: false)));
        }

        protected override void OnDestroy()
        {
            if (depth == 1) App.Shell.BannerForced = false;
        }

        async void ShowConfirm()
        {
            bool ok = await App.Shell.Confirm(Loc.Get("preview.confirm_title"), Loc.Get("preview.confirm_message"));
            App.Shell.Toast(Loc.Get(ok ? "preview.confirm_ok" : "preview.confirm_cancel"));
        }

        async void ShowLoading()
        {
            using (App.Shell.Loading()) await Task.Delay(2000);
        }
    }
}
