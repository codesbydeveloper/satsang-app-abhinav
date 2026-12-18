using System.Collections.Generic;
using System.Linq;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// The end of a quiz (Milestone 3), only from the submit response: score, Sparks earned and the reward reason's message
    /// (FULL, REPEAT_REDUCED, ALREADY_EARNED_TODAY, LOW_SCORE, NO_REWARD_SET; unknown or missing: the Sparks number only), and
    /// per question the player's answer, the right answer and the explanation. Without a result (the connection dropped
    /// after the submit arrived): "Your quiz was submitted" and a fresh Sparks balance. Memory only.
    /// </summary>
    public sealed class QuizResultScreen : AppScreen
    {
        readonly QuizGroup group;
        readonly QuizSession session;
        readonly QuizResult result;   // null = submitted, results not available
        Label sparks;
        bool celebrated;

        public QuizResultScreen(QuizGroup group, QuizSession session, QuizResult result)
        {
            this.group = group;
            this.session = session;
            this.result = result;
        }

        protected override string UxmlPath => "Screens/QuizResult";

        protected override ScreenLook Look => ScreenLook.Navy;

        public override bool FestiveBackground => true;

        protected override void OnCreate()
        {
            SetText(Q<Label>("title"), result == null ? "quiz.submitted" : "quiz.result_title");
            Q<Label>("group-name").text = QuizRules.Text(group.name, Loc.Language);
            OnClick("again-button", () => App.Screens.Replace(new QuizPlayScreen(group)));
            OnClick("list-button", () => App.Screens.Back());
            sparks = Q<Label>("sparks");
            var percent = Q<Label>("percent");
            var count = Q<Label>("correct-count");
            var reason = Q<Label>("reason");
            Show(percent, result?.score != null);
            Show(count, result?.score != null);
            if (result == null)
            {
                SetText(reason, "quiz.submitted_note");
                Show(reason, true);
                _ = App.RefreshSparks();
                return;
            }
            if (result.score != null)
            {
                percent.text = QuizRules.Percent(result.score.percent);
                SetText(count, "quiz.correct_count", result.score.correct, result.score.total);
            }
            // Sparks only from the server (sparksEarned); the message from its reason (QuizRules.Reward).
            var reward = QuizRules.Reward(result.sparksEarned, result.reason);
            Show(sparks, reward.SparksKey != null);
            Show(reason, reward.MessageKey != null);
            if (reward.SparksKey != null) SetText(sparks, reward.SparksKey, result.sparksEarned);
            if (reward.MessageKey != null) SetText(reason, reward.MessageKey, result.sparksEarned);
            BuildReview(Q<VisualElement>("review"));
        }

        protected override void OnShow()
        {
            if (celebrated || result == null || result.sparksEarned <= 0) return;
            celebrated = true;
            App.PlaySound(SoundEffect.Reward);
            Root.schedule.Execute(() => Motion.Celebrate(sparks)).ExecuteLater(AnimationConfig.ScreenOut + AnimationConfig.ScreenIn);
        }

        void BuildReview(VisualElement list)
        {
            var results = result.results ?? new List<QuizQuestionResult>();
            Show(Q<Label>("review-title"), results.Count > 0);
            var language = App.Settings.ContentLanguage;   // the quiz's own texts; the labels follow the app language
            foreach (var r in results)
            {
                var q = session.questions.FirstOrDefault(x => x.id == r.questionId);
                var card = new VisualElement();
                card.AddToClassList("card");
                card.AddToClassList("quiz-review");
                var mark = QuizzesScreen.Text(Loc.Get(r.correct ? "quiz.right" : "quiz.wrong"), "quiz-review__mark");
                mark.EnableInClassList("quiz-review__mark--right", r.correct);
                card.Add(mark);
                if (q != null) card.Add(Fitted(QuizRules.Text(q.text, language), "quiz-review__question"));
                Add(card, "quiz.your_answer", (QuizRules.YourAnswer(q, r, language) ?? Loc.Get("quiz.not_answered")).Split('\n'));
                Add(card, "quiz.correct_answer", QuizRules.RightAnswer(r, language)?.Split('\n'));
                Add(card, "quiz.explanation", QuizRules.Explanation(r, language));
                list.Add(card);
            }
        }

        /// <summary>A small label and its texts, one wrapping line group each (several answers: with a gap between them).</summary>
        static void Add(VisualElement card, string labelKey, params string[] values)
        {
            if (values == null || values.All(string.IsNullOrEmpty)) return;
            card.Add(QuizzesScreen.Text(Loc.Get(labelKey), "quiz-review__label"));
            for (int i = 0; i < values.Length; i++)
            {
                var value = Fitted(values[i], "quiz-review__value");
                if (i > 0) value.AddToClassList("quiz-review__value--next");
                card.Add(value);
            }
        }

        static Label Fitted(string text, string className)
        {
            var label = QuizzesScreen.Text(text, className);
            TextFit.Attach(label);   // built after the screen's own decoration: a word wider than the card shrinks, never cut
            return label;
        }

        static void Show(VisualElement e, bool show) => e.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
