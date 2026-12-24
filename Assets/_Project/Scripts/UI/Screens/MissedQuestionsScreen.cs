using System;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// My Missed Questions (18 Dec 2026; backend migration 041): opened from the card on the quiz list. Shows the server's
    /// count (GET /me/missed-questions total) and Practice → a practice session in <see cref="QuizPlayScreen"/> (the same
    /// question screen; no Sparks: "Practice gives no Sparks."). No missed questions: "No missed questions. Great job!",
    /// no Practice button. Loading, and a clear error with Retry. Asked again whenever shown. Nothing is counted here.
    /// </summary>
    public sealed class MissedQuestionsScreen : AppScreen
    {
        int? total;
        bool failed;
        string errorKey;
        int request;

        protected override string UxmlPath => "Screens/MissedQuestions";

        protected override ScreenLook Look => ScreenLook.Navy;

        public override string TabPage => TabBackground.Quizzes;   // the client's picture (21 Dec 2026)

        protected override void OnCreate()
        {
            OnClick("retry-button", Load);
            OnClick("practice-button", Practice);
            Apply();
        }

        protected override void OnShow() => Load();

        protected override void RefreshLanguage() => Apply();

        async void Load()
        {
            if (App.Quizzes == null) return;
            int mine = ++request;
            failed = false;
            Apply();
            try
            {
                int count = await App.Quizzes.MissedCount();
                if (IsDestroyed || mine != request) return;
                total = count;
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"Missed questions: load failed ({e.Status} {e.Code})");
                if (IsDestroyed || mine != request) return;
                var problem = QuizErrors.Of(e);
                if (problem == QuizProblem.ChooseProfile)
                {
                    QuizzesScreen.ChooseProfile(App);
                    return;
                }
                Fail(problem);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (IsDestroyed || mine != request) return;
                Fail(QuizProblem.Other);
            }
            Apply();
        }

        void Fail(QuizProblem problem)
        {
            failed = true;
            errorKey = QuizErrors.KeyFor(problem);
        }

        void Apply()
        {
            if (IsDestroyed) return;
            ShowState(Root, MissedRules.StateFor(total, failed), total ?? 0, errorKey);
        }

        /// <summary>Practice replaces this screen: after the practice, Back and "Back to quizzes" return to the quiz list.</summary>
        void Practice()
        {
            if (App.Screens.Current == this) App.Screens.Replace(QuizPlayScreen.Practice());
        }

        /// <summary>
        /// Shows one state of the screen: the loader, the error (its text in the app language) with Retry, the empty
        /// message (no Practice button), or the server's count with Practice and the no-Sparks note.
        /// </summary>
        public static void ShowState(VisualElement root, MissedRules.State state, int total, string errorKey)
        {
            Show(root.Q("loading"), state == MissedRules.State.Loading);
            Show(root.Q("error"), state == MissedRules.State.Error);
            Show(root.Q("empty"), state == MissedRules.State.Empty);
            Show(root.Q("ready"), state == MissedRules.State.Ready);
            Show(root.Q("practice-button"), state == MissedRules.State.Ready);
            root.Q<Label>("count").text = Loc.Count(MissedRules.CountKey, total);
            root.Q<Label>("error-text").text = Loc.Get(errorKey ?? "common.error");
        }

        static void Show(VisualElement e, bool show)
        {
            if (e != null) e.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
