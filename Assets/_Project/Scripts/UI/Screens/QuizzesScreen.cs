using System;
using System.Collections.Generic;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Quizzes (Milestone 3; the Quizzes icon on Home and Explore Home): GET /quizzes?mode= for the profile playing on
    /// this device, with a Satsang / Sanatan filter (opens on the player's own path). Loaded again whenever it is shown
    /// ("Sparks earned today" changes after a quiz). Explore mode (<c>guest</c>): a tap asks to sign up and never starts a
    /// quiz; if the server wants an account even for the list (401), the sign-up card takes its place.
    /// My Missed Questions (18 Dec 2026): a card at the top with the server's count (GET /me/missed-questions total), asked
    /// for again whenever the list is shown (so it is fresh after a quiz or a practice) → <see cref="MissedQuestionsScreen"/>.
    /// Not in Explore mode (it needs an account).
    /// </summary>
    public sealed class QuizzesScreen : AppScreen
    {
        const string FilterSelected = "lang-toggle__option--selected";

        readonly bool guest;
        readonly Dictionary<string, List<QuizListItem>> loaded = new Dictionary<string, List<QuizListItem>>();
        VisualElement loading, list, empty, error, signup, missedSlot;
        int? missedTotal;      // the server's count; null = not known yet
        int missedRequest;
        Label errorText;
        Button satsang, sanatan;
        string mode;
        int request;   // only the newest request's answer counts (quick filter taps)

        public QuizzesScreen(bool guest = false) { this.guest = guest; }

        protected override string UxmlPath => "Screens/Quizzes";

        protected override ScreenLook Look => ScreenLook.Navy;

        public override string TabPage => TabBackground.Quizzes;   // the client's picture (21 Dec 2026)

        protected override void OnCreate()
        {
            loading = Q<VisualElement>("loading");
            list = Q<VisualElement>("list");
            empty = Q<VisualElement>("empty");
            error = Q<VisualElement>("error");
            errorText = Q<Label>("error-text");
            signup = Q<VisualElement>("signup");
            missedSlot = Q<VisualElement>("missed-slot");
            satsang = OnClick("mode-satsang", () => Choose(UserSettings.Satsang));
            sanatan = OnClick("mode-sanatan", () => Choose(UserSettings.Sanatan));
            OnClick("retry-button", Load);
            OnClick("signup-button", SignUp);
            Loc.LanguageChanged += Rebuild;
            mode = QuizRules.StartMode(guest ? App.Explore?.Current?.mode : App.Settings.Mode);
            ShowFilter();
        }

        protected override void OnDestroy() => Loc.LanguageChanged -= Rebuild;

        protected override void OnShow()
        {
            Load();
            LoadMissed();   // fresh from the server after every quiz or practice
        }

        // ---- My Missed Questions card ----

        /// <summary>The card's Button name; the count label's name.</summary>
        public const string MissedCardName = "missed-card", MissedCountName = "missed-count";

        async void LoadMissed()
        {
            ShowMissedCard();
            if (guest || App.Quizzes == null) return;
            int mine = ++missedRequest;
            try
            {
                int total = await App.Quizzes.MissedCount();
                if (IsDestroyed || mine != missedRequest) return;
                missedTotal = total;
                ShowMissedCard();
            }
            catch (ApiException e)
            {
                // The card stays (without a fresh count); its own screen shows the error and Retry.
                if (!e.IsNetwork) Debug.LogWarning($"Quizzes: missed count failed ({e.Status} {e.Code})");
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        void ShowMissedCard()
        {
            if (IsDestroyed || missedSlot == null) return;
            missedSlot.Clear();
            if (guest) return;
            missedSlot.Add(MissedCard(missedTotal, OpenMissed));
        }

        void OpenMissed()
        {
            if (App.Screens.Current == this) App.Screens.Push(new MissedQuestionsScreen());   // a double tap opens one
        }

        /// <summary>
        /// The My Missed Questions card, in the quiz group rows' style: the title and the server's count ("{0} questions";
        /// no count line while it is unknown). Texts in the app language.
        /// </summary>
        public static Button MissedCard(int? total, Action open)
        {
            var row = new Button { name = MissedCardName };
            row.AddToClassList("quiz-row");
            row.AddToClassList("quiz-row--missed");
            var text = new VisualElement { pickingMode = PickingMode.Ignore };
            text.AddToClassList("quiz-row__text");
            text.Add(Text(Loc.Get("missed.title"), "quiz-row__name"));
            if (total.HasValue)
            {
                var count = Text(Loc.Count(MissedRules.CountKey, total.Value), "quiz-row__count");
                count.name = MissedCountName;
                text.Add(count);
            }
            row.Add(text);
            var icon = new ArtElement("chevron", 0) { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("quiz-row__icon");
            row.Add(icon);
            if (open != null) row.clicked += open;
            return row;
        }

        void Choose(string value)
        {
            if (value == mode) return;
            mode = value;
            ShowFilter();
            Load();
        }

        void ShowFilter()
        {
            satsang.EnableInClassList(FilterSelected, mode == UserSettings.Satsang);
            sanatan.EnableInClassList(FilterSelected, mode == UserSettings.Sanatan);
        }

        async void Load()
        {
            if (App.Quizzes == null) return;
            int mine = ++request;
            var wanted = mode;
            Show(error, false);
            Show(signup, false);
            Rebuild();   // what this filter showed last time stays while it loads
            Show(loading, !loaded.ContainsKey(wanted));
            try
            {
                var answer = await App.Quizzes.Load(wanted, guest);
                if (IsDestroyed) return;
                loaded[wanted] = answer.quizzes;
                if (mine == request) Rebuild();
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"Quizzes: load failed ({e.Status} {e.Code})");
                if (!IsDestroyed && mine == request) Failed(QuizErrors.Of(e));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (!IsDestroyed && mine == request) Failed(QuizProblem.Other);
            }
            finally
            {
                if (!IsDestroyed && mine == request) Show(loading, false);
            }
        }

        void Failed(QuizProblem problem)
        {
            if (problem == QuizProblem.ChooseProfile && !guest)
            {
                ChooseProfile(App);
                return;
            }
            if (guest && problem == QuizProblem.SignedOut)   // the list itself needs an account
            {
                Show(signup, true);
                return;
            }
            SetText(errorText, QuizErrors.KeyFor(problem));
            Show(error, true);
        }

        /// <summary>No profile is playing (403 PROFILE_NOT_ACTIVE): a parent picks who plays.</summary>
        internal static void ChooseProfile(AppServices app)
        {
            app.Shell.Toast(Loc.Get("quiz.choose_profile"));
            if (app.Settings.IsParent) app.Screens.ResetTo(new ParentHomeScreen());
            else app.ShowSignedInStart();
        }

        void Rebuild()
        {
            if (IsDestroyed) return;
            ShowMissedCard();   // the app language
            list.Clear();
            bool known = loaded.TryGetValue(mode, out var items);
            Show(empty, known && items.Count == 0);
            if (!known) return;
            foreach (var item in items) list.Add(Row(item));
        }

        Button Row(QuizListItem item)
        {
            var row = new Button();
            row.AddToClassList("quiz-row");
            var text = new VisualElement { pickingMode = PickingMode.Ignore };
            text.AddToClassList("quiz-row__text");
            text.Add(Text(QuizRules.Text(item.name, Loc.Language), "quiz-row__name"));
            text.Add(Text(Loc.Count("quiz.questions", item.questionCount), "quiz-row__count"));
            if (item.doneToday)
            {
                var badge = Text(Loc.Get("quiz.earned_today"), "quiz-row__badge");
                badge.AddToClassList("chip");
                text.Add(badge);
            }
            row.Add(text);
            var icon = new ArtElement(guest ? "lock" : "chevron", 0) { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("quiz-row__icon");
            row.Add(icon);
            row.clicked += () => Open(item);
            return row;
        }

        internal static Label Text(string text, string className)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(className);
            return label;
        }

        void Open(QuizListItem item)
        {
            if (guest) AskSignUp();
            else if (App.Screens.Current == this) App.Screens.Push(new QuizPlayScreen(item));   // a double tap opens one quiz
        }

        async void AskSignUp()
        {
            bool yes = await App.Shell.Confirm(Loc.Get("quiz.signup"), null,
                Loc.Get("explore.locked_signup"), Loc.Get("explore.locked_later"));
            if (yes && !IsDestroyed) SignUp();
        }

        void SignUp() => App.Screens.Push(new AboutYouScreen());

        static void Show(VisualElement e, bool show) => e.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
