using System;
using System.Collections.Generic;
using System.Globalization;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Playing one quiz (Milestone 3): POST start, one question at a time (<see cref="QuizPlay"/>), then one POST submit →
    /// <see cref="QuizResultScreen"/>. Next needs an answer, Skip leaves the question unanswered. A countdown shows in the
    /// last 5 minutes. A failed submit keeps every answer for "Try again" (409 QUIZ_ALREADY_SUBMITTED = the first try did
    /// arrive). Questions and options are in the profile's content language, everything else in the app language. Back asks before the answers are lost. Nothing is graded or stored here.
    /// </summary>
    public sealed class QuizPlayScreen : AppScreen
    {
        const float ImageMaxHeight = 220f;   // dp: the options stay near the picture
        const int ImageMaxPixels = 1024;
        const string SelectedClass = "quiz-option--selected";

        /// <summary>The marker on an option: round (pick one), square (pick several), round with a number (order).</summary>
        public const string RadioClass = "quiz-option__badge--radio", CheckboxClass = "quiz-option__badge--checkbox",
            OrderClass = "quiz-option__badge--order";

        /// <summary>Checked, pick several: the square itself is orange with a white tick (never the round check).</summary>
        public const string CheckboxCheckedClass = "quiz-option__badge--checkbox-checked", TickClass = "quiz-option__tick";

        /// <summary>The round check inside a radio marker (shown by the option's selected class).</summary>
        public const string RadioCheckClass = "quiz-option__check";

        /// <summary>The marker of one option; <paramref name="number"/> is its order label (arrange_order only).</summary>
        public static VisualElement BuildMarker(string questionType, out Label number)
        {
            number = null;
            var badge = new VisualElement { pickingMode = PickingMode.Ignore };
            badge.AddToClassList("quiz-option__badge");
            badge.AddToClassList(MarkerClass(questionType));
            if (questionType == QuizTypes.ArrangeOrder)
            {
                number = QuizzesScreen.Text(string.Empty, "quiz-option__number");
                badge.Add(number);
            }
            else if (questionType == QuizTypes.MultiSelect)
            {
                var tick = new VisualElement { pickingMode = PickingMode.Ignore };
                tick.AddToClassList(TickClass);
                tick.generateVisualContent += mgc => DrawTick(mgc, tick);
                badge.Add(tick);
            }
            else
            {
                var check = new ArtElement("check", 0) { pickingMode = PickingMode.Ignore };
                check.AddToClassList(RadioCheckClass);
                badge.Add(check);
            }
            return badge;
        }

        public static void SetMarker(VisualElement badge, bool selected) =>
            badge.EnableInClassList(CheckboxCheckedClass, selected && badge.ClassListContains(CheckboxClass));

        static void DrawTick(MeshGenerationContext mgc, VisualElement tick)
        {
            var r = tick.contentRect;
            if (!(r.width > 0)) return;
            var p = mgc.painter2D;
            p.strokeColor = tick.resolvedStyle.color;
            p.lineWidth = Mathf.Max(2f, r.width * 0.16f);
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin + r.width * 0.14f, r.yMin + r.height * 0.54f));
            p.LineTo(new Vector2(r.xMin + r.width * 0.40f, r.yMin + r.height * 0.78f));
            p.LineTo(new Vector2(r.xMin + r.width * 0.86f, r.yMin + r.height * 0.24f));
            p.Stroke();
        }

        /// <summary>Next / Finish while nothing is answered: grey, no glow (Quizzes.uss).</summary>
        public const string DisabledClass = "quiz-next--disabled";

        public static string MarkerClass(string questionType) =>
            questionType == QuizTypes.MultiSelect ? CheckboxClass
            : questionType == QuizTypes.ArrangeOrder ? OrderClass : RadioClass;

        public static void SetNextEnabled(Button button, bool enabled)
        {
            button.SetEnabled(enabled);
            button.EnableInClassList(DisabledClass, !enabled);
        }

        enum Stage { Loading, Playing, Unsent, Ended }   // Unsent: all answered, the submit failed (it can be sent again)

        readonly QuizGroup group;
        readonly List<(long id, Button button, VisualElement badge, Label number)> optionButtons = new List<(long, Button, VisualElement, Label)>();
        ScrollView scroll;
        VisualElement loading, question, message, progressArea, bar, options, imageSlot, image;
        Label progress, countdown, questionText, hint, imageFailed, messageTitle, messageText;
        Button next, messageButton;
        Action messageAction;
        IVisualElementScheduledItem ticker;
        QuizPlay play;
        Stage stage = Stage.Loading;
        long profileId;      // who plays this quiz: the balance in the answer is theirs
        bool busy, clockUsable;
        int imageWidth, imageHeight;
        float imageSlotWidth = -1f;

        public QuizPlayScreen(QuizGroup group) { this.group = group; }

        protected override string UxmlPath => "Screens/QuizPlay";

        protected override ScreenLook Look => ScreenLook.Navy;

        protected override void OnCreate()
        {
            scroll = Q<ScrollView>("scroll");
            loading = Q<VisualElement>("loading");
            question = Q<VisualElement>("question");
            message = Q<VisualElement>("message");
            progressArea = Q<VisualElement>("progress-area");
            progress = Q<Label>("progress");
            countdown = Q<Label>("countdown");
            bar = Q<VisualElement>("bar");
            questionText = Q<Label>("question-text");
            hint = Q<Label>("hint");
            imageSlot = Q<VisualElement>("image-slot");
            image = Q<VisualElement>("image");
            imageFailed = Q<Label>("image-failed");
            options = Q<VisualElement>("options");
            messageTitle = Q<Label>("message-title");
            messageText = Q<Label>("message-text");
            Q<Label>("group-name").text = QuizRules.Text(group.name, Loc.Language);
            next = OnClick("next-button", () => GoOn(skip: false));
            OnClick("skip-button", () => GoOn(skip: true));
            messageButton = OnClick("message-button", () => messageAction?.Invoke());
            OnClick("message-back", () => App.Screens.Back());
            // Only the slot's width matters and nothing here changes it, so this never loops.
            imageSlot.RegisterCallback<GeometryChangedEvent>(_ => FitImage());
            StartQuiz();
        }

        protected override void OnShow()
        {
            ticker ??= Root.schedule.Execute(Tick).Every(1000);
            ticker.Resume();
            Tick();
        }

        protected override void OnHide() => ticker?.Pause();

        protected override void OnDestroy()
        {
            ticker?.Pause();
            App.QuizImages?.ReleaseAll();
        }

        // ---- Start ----

        async void StartQuiz()
        {
            if (busy || App.Quizzes == null) return;
            busy = true;
            play = null;
            SetStage(Stage.Loading);
            profileId = App.Settings.ActiveProfile?.id ?? 0;
            try
            {
                var session = await App.Quizzes.Start(group.id);
                if (IsDestroyed) return;
                play = new QuizPlay(session);
                clockUsable = QuizRules.ClockUsable(QuizRules.Remaining(session.expiresAt, Now));
                SetStage(Stage.Playing);
                ShowQuestion();
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"Quiz: start failed ({e.Status} {e.Code})");
                if (!IsDestroyed) StartFailed(QuizErrors.Of(e));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (!IsDestroyed) StartFailed(QuizProblem.Other);
            }
            finally { busy = false; }
        }

        void StartFailed(QuizProblem problem)
        {
            if (problem == QuizProblem.ChooseProfile) QuizzesScreen.ChooseProfile(App);
            else if (problem == QuizProblem.NotAvailable) ShowMessage(Stage.Ended, "quiz.error_title", QuizErrors.KeyFor(problem));
            else ShowMessage(Stage.Ended, "quiz.error_title", QuizErrors.KeyFor(problem), "common.try_again", StartQuiz);
        }

        // ---- Questions ----

        void ShowQuestion()
        {
            var q = play.Current;
            progress.text = QuizRules.Fraction(play.Number, play.Total);
            bar.style.width = Length.Percent(100f * play.Number / Mathf.Max(1, play.Total));
            questionText.text = QuizRules.Text(q.text, App.Settings.ContentLanguage);
            hint.text = Loc.Get(q.type == QuizTypes.MultiSelect ? "quiz.hint_many"
                : q.type == QuizTypes.ArrangeOrder ? "quiz.hint_order" : "quiz.hint_one");
            SetText(next, play.IsLast ? "quiz.finish" : "quiz.next");

            options.Clear();
            optionButtons.Clear();
            if (q.options != null)
                foreach (var option in q.options) AddOption(q, option);
            ShowChoices();
            ShowImage(q);
            scroll.scrollOffset = Vector2.zero;
            Motion.SlideUp(question);
        }

        void AddOption(QuizQuestion q, QuizOption option)
        {
            var button = new Button();
            button.AddToClassList("quiz-option");
            var badge = BuildMarker(q.type, out var number);
            button.Add(badge);
            button.Add(QuizzesScreen.Text(QuizRules.Text(option.text, App.Settings.ContentLanguage), "quiz-option__text"));
            var id = option.id;
            button.clicked += () =>
            {
                if (stage != Stage.Playing || busy || play?.Current != q) return;
                play.Tap(id);
                ShowChoices();
            };
            options.Add(button);
            optionButtons.Add((id, button, badge, number));
        }

        void ShowChoices()
        {
            foreach (var (id, button, badge, number) in optionButtons)
            {
                int position = play.Position(id);
                button.EnableInClassList(SelectedClass, position > 0);
                SetMarker(badge, position > 0);
                if (number != null) number.text = position > 0 ? position.ToString(CultureInfo.InvariantCulture) : string.Empty;
            }
            SetNextEnabled(next, play.CanGoOn);
        }

        void GoOn(bool skip)
        {
            if (stage != Stage.Playing || busy || play == null) return;
            if (skip) play.ClearCurrent();
            else if (!play.CanGoOn) return;
            if (play.Next()) ShowQuestion();
            else Submit();
        }

        // ---- The question's picture ----

        async void ShowImage(QuizQuestion q)
        {
            var file = QuizRules.ImageFile(q);
            Show(imageSlot, file != null);
            Show(imageFailed, false);
            image.style.backgroundImage = StyleKeyword.None;
            imageWidth = q.image?.width ?? 0;
            imageHeight = q.image?.height ?? 0;
            imageSlotWidth = -1f;
            FitImage();   // its room is kept from the start, so the options do not jump
            if (file == null || App.QuizImages == null) return;
            Texture2D texture = null;
            try { texture = await App.QuizImages.Get(q.image.url, file, ImageMaxPixels); }
            catch (Exception e) { Debug.LogException(e); }
            if (IsDestroyed || play?.Current != q) return;
            if (texture == null)
            {
                imageWidth = imageHeight = 0;
                Show(imageFailed, true);
            }
            else
            {
                image.style.backgroundImage = new StyleBackground(texture);
                if (imageWidth <= 0 || imageHeight <= 0)
                {
                    imageWidth = texture.width;
                    imageHeight = texture.height;
                }
            }
            imageSlotWidth = -1f;
            FitImage();
        }

        void FitImage()
        {
            float available = imageSlot.contentRect.width;
            if (float.IsNaN(available) || Mathf.Abs(available - imageSlotWidth) < 0.5f) return;
            imageSlotWidth = available;
            var (w, h) = QuizRules.ImageSize(available, ImageMaxHeight, imageWidth, imageHeight);
            image.style.width = w;
            image.style.height = h;
        }

        // ---- Time ----

        DateTime Now => App.Home?.ServerNow ?? DateTime.UtcNow;

        void Tick()
        {
            var left = stage == Stage.Playing && clockUsable && play != null ? QuizRules.Remaining(play.Session.expiresAt, Now) : null;
            Show(countdown, QuizRules.ShowsCountdown(left));
            if (left == null || busy) return;
            if (left <= TimeSpan.Zero) TimesUp();
            else SetCountdown(left.Value);
        }

        void SetCountdown(TimeSpan left) => countdown.text = Loc.Get("quiz.time_left", QuizRules.Countdown(left));

        void TimesUp() => ShowMessage(Stage.Ended, "quiz.times_up_title", "quiz.times_up", "quiz.start_again", StartQuiz);

        // ---- Submit ----

        async void Submit()
        {
            if (busy || play == null) return;
            busy = true;
            var wait = App.Shell.Loading();   // also swallows taps and Back
            try
            {
                var result = await App.Quizzes.Submit(profileId, play.Session.sessionId, play.ToRequest());
                if (!IsDestroyed) ShowResult(result);
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"Quiz: submit failed ({e.Status} {e.Code})");
                if (!IsDestroyed) SubmitFailed(QuizErrors.Of(e));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (!IsDestroyed) SubmitFailed(QuizProblem.Server);   // sending again is safe: one submit per session
            }
            finally
            {
                wait.Dispose();
                busy = false;
            }
        }

        void SubmitFailed(QuizProblem problem)
        {
            if (QuizErrors.CanRetry(problem))
            {
                ShowMessage(Stage.Unsent, "quiz.submit_failed_title", QuizErrors.KeyFor(problem), "common.try_again", Submit);
                messageText.text = Loc.Get(QuizErrors.KeyFor(problem)) + "\n" + Loc.Get("quiz.answers_kept");
                return;
            }
            switch (problem)
            {
                case QuizProblem.AlreadySubmitted: ShowResult(null); break;   // the earlier try did arrive
                case QuizProblem.TimesUp: TimesUp(); break;
                case QuizProblem.ChooseProfile: QuizzesScreen.ChooseProfile(App); break;
                default:
                    ShowMessage(Stage.Ended, "quiz.error_title", QuizErrors.KeyFor(problem), "quiz.start_again", StartQuiz);
                    break;
            }
        }

        void ShowResult(QuizResult result)
        {
            SetStage(Stage.Ended);
            App.Screens.Replace(new QuizResultScreen(group, play.Session, result));
        }

        // ---- Stages ----

        void ShowMessage(Stage to, string titleKey, string textKey, string buttonKey = null, Action action = null)
        {
            SetText(messageTitle, titleKey);
            messageText.text = Loc.Get(textKey);
            messageAction = action;
            Show(messageButton, buttonKey != null);
            if (buttonKey != null) SetText(messageButton, buttonKey);
            SetStage(to);
            scroll.scrollOffset = Vector2.zero;
        }

        void SetStage(Stage to)
        {
            stage = to;
            Show(loading, to == Stage.Loading);
            Show(question, to == Stage.Playing);
            Show(progressArea, to == Stage.Playing);
            Show(message, to == Stage.Unsent || to == Stage.Ended);
        }

        // ---- Leaving ----

        /// <summary>Back (arrow or Android): asks first while there are answers to lose.</summary>
        public override bool OnBack()
        {
            if (busy && stage != Stage.Loading) return true;   // being submitted
            if (stage != Stage.Playing && stage != Stage.Unsent) return false;
            AskToLeave();
            return true;
        }

        async void AskToLeave()
        {
            bool leave = await App.Shell.Confirm(Loc.Get("quiz.leave_title"), Loc.Get("quiz.leave_message"),
                Loc.Get("quiz.leave_confirm"), Loc.Get("quiz.leave_stay"));
            if (leave && !IsDestroyed) App.Screens.PopWithoutAsking(this);
        }

        static void Show(VisualElement e, bool show) => e.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
