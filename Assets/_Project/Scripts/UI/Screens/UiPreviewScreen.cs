using System;
using System.Threading.Tasks;
using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Developer screen (development builds only): shared UI (toast, confirm popup, loading, banner, theme styles,
    /// back stack) and a Motion preview with a button for every animation and a "Simulate reduce motion" toggle.
    /// </summary>
    public class UiPreviewScreen : AppScreen
    {
        readonly int depth;
        readonly ChoiceGroup demoChoices = new ChoiceGroup();
        VisualElement target;
        Label count;
        IDisposable breathing;
        int sparks;
        bool targetHidden;

        public UiPreviewScreen(int depth = 1) { this.depth = depth; }

        protected override string UxmlPath => "Screens/UiPreview";

        public override bool AutoBackArrow => false;   // a root / end screen: no back arrow (client, 16 Nov 2026)

        protected override void OnCreate()
        {
            SetText(Q<Label>("depth"), "preview.depth", depth);
            OnClick("back-button", () => App.Screens.Back());
            OnClick("language-button", () => Run(() => App.Settings.SetLanguage(Loc.Language == Loc.English ? Loc.Gujarati : Loc.English)));
            OnClick("toast-button", () => App.Shell.Toast(Loc.Get("preview.toast_message")));
            OnClick("toast-check-button", CheckToasts);
            OnClick("confirm-button", ShowConfirm);
            OnClick("loading-button", ShowLoading);
            OnClick("game-music-play", () => App.Audio?.PlayGameMusic());   // developer check of the games' music API
            OnClick("game-music-stop", () => App.Audio?.StopGameMusic());
            OnClick("banner-button", () => App.Shell.BannerForced = !App.Shell.BannerForced);
            OnClick("push-button", () => App.Screens.Push(new UiPreviewScreen(depth + 1)));
            OnClick("mode-button", () => App.Screens.Push(new ModeScreen(onboarding: false)));
            CreateMotionPreview();
        }

        void CreateMotionPreview()
        {
            target = Q<VisualElement>("motion-target");
            count = Q<Label>("motion-count");
            count.text = sparks.ToString();

            var reduce = Q<Button>("reduce-toggle");   // themed switch (.switch-row), not Unity's Toggle
            reduce.EnableInClassList("switch-row--on", AnimationConfig.SimulateReduceMotion);
            reduce.clicked += () =>
            {
                AnimationConfig.SimulateReduceMotion = !AnimationConfig.SimulateReduceMotion;
                reduce.EnableInClassList("switch-row--on", AnimationConfig.SimulateReduceMotion);
            };
            SetText(Q<Label>("reduce-system"), AnimationConfig.SystemReduceMotion ? "preview.system_reduce_on" : "preview.system_reduce_off");

            demoChoices.Add("a", Q<Button>("demo-a"));
            demoChoices.Add("b", Q<Button>("demo-b"));

            OnClick("motion-fade", () =>
            {
                if (targetHidden) Motion.FadeIn(target);
                else Motion.FadeOut(target);
                targetHidden = !targetHidden;
            });
            OnClick("motion-slide", () => Motion.SlideUp(target, AnimationConfig.ScreenSlide));
            OnClick("motion-stagger", () => Motion.Stagger(Q<VisualElement>("motion-stage").Children()));
            OnClick("motion-press", () => Motion.Press(target));
            OnClick("motion-breathe", () =>
            {
                if (breathing != null) { breathing.Dispose(); breathing = null; }
                else breathing = Motion.Breathe(target);
            });
            OnClick("motion-shimmer", () => Motion.Shimmer(Q<Label>("motion-title")));
            OnClick("motion-glow", () => demoChoices.Select(demoChoices.Selected == "a" ? "b" : "a"));
            OnClick("motion-count", () =>
            {
                int from = sparks;
                sparks += 25;
                Motion.CountUp(count, from, sparks);
            });
            OnClick("motion-celebrate", () => Motion.Celebrate(target));
            OnClick("motion-shake", () => Motion.GentleShake(target));
        }

        protected override void OnDestroy()
        {
            breathing?.Dispose();
            if (depth == 1) App.Shell.BannerForced = false;
        }

        /// <summary>Toast size check: a short message ("Parent PIN saved"), then a long Gujarati one.</summary>
        void CheckToasts()
        {
            var result = Q<Label>("toast-check-result");
            result.text = string.Empty;
            void Show(string message, Action next)
            {
                App.Shell.Toast(message);
                App.Shell.CheckToastLayout((width, lines, ok) =>
                {
                    string line = Loc.Get("preview.toast_result", message, Math.Round(width), lines,
                        Loc.Get(ok ? "preview.check_ok" : "preview.check_fail"));
                    result.text = string.IsNullOrEmpty(result.text) ? line : result.text + "\n" + line;
                    if (!ok) UnityEngine.Debug.LogError($"Toast layout: {width} dp, {lines} lines");
                    next?.Invoke();
                });
            }
            Show(Loc.Get("pin.saved"), () => Root.schedule.Execute(() =>
                Show(Loc.GetIn(Loc.Gujarati, "preview.toast_long"), null)).ExecuteLater(AnimationConfig.ToastHold + 400));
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
