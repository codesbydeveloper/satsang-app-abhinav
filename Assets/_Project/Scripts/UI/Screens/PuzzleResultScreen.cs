using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// The end of a puzzle (Milestone 3), only from the complete response: the time, the Sparks earned (or the reason
    /// for none) and "Featured bonus +X" when there was one. Without a result (409 PUZZLE_ALREADY_COMPLETED: an earlier
    /// try arrived but its answer was lost): "Puzzle complete!" and a fresh Sparks balance. Memory only.
    /// </summary>
    public sealed class PuzzleResultScreen : AppScreen
    {
        readonly PuzzleItem item;
        readonly string ageGroup;
        readonly PuzzleResult result;   // null = completed, the answer was lost
        readonly int seconds;
        Label sparks;
        bool celebrated;

        public PuzzleResultScreen(PuzzleItem item, string ageGroup, PuzzleResult result, int seconds)
        {
            this.item = item;
            this.ageGroup = ageGroup;
            this.result = result;
            this.seconds = seconds;
        }

        protected override string UxmlPath => "Screens/PuzzleResult";

        protected override ScreenLook Look => ScreenLook.Navy;

        public override string TabPage => TabBackground.Puzzles;   // the client's picture (21 Dec 2026)

        protected override void OnCreate()
        {
            ShowTitle();
            SetText(Q<Label>("time"), "puzzle.time", PuzzleRules.Time(seconds));
            OnClick("again-button", () => App.Screens.Replace(PuzzlesScreen.GameFor(item, ageGroup)));
            OnClick("list-button", () => App.Screens.Back());
            sparks = Q<Label>("sparks");
            var bonus = Q<Label>("bonus");
            var reason = Q<Label>("reason");
            if (result == null)
            {
                SetText(reason, "puzzle.complete_note");
                Show(reason, true);
                _ = App.RefreshSparks();
                return;
            }
            bool earned = result.sparksEarned > 0;
            Show(sparks, earned);
            Show(reason, !earned);
            Show(bonus, result.featuredBonus > 0);
            if (earned) SetText(sparks, Plural.Key("puzzle.sparks_earned", result.sparksEarned), result.sparksEarned);   // featuredBonus is already in it
            else SetText(reason, PuzzleRules.ReasonKey(result.reason));
            if (result.featuredBonus > 0) SetText(bonus, "puzzle.featured_bonus", result.featuredBonus);
        }

        protected override void RefreshLanguage() => ShowTitle();   // a Jigsaw without a title shows its type (app language)

        void ShowTitle() => Q<Label>("puzzle-title").text = PuzzleRules.ShownTitle(item, App.Settings.ContentLanguage);

        protected override void OnShow()
        {
            if (celebrated || result == null || result.sparksEarned <= 0) return;
            celebrated = true;
            App.PlaySound(SoundEffect.Reward);
            Root.schedule.Execute(() => Motion.Celebrate(sparks)).ExecuteLater(AnimationConfig.ScreenOut + AnimationConfig.ScreenIn);
        }

        static void Show(VisualElement e, bool show) => e.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
