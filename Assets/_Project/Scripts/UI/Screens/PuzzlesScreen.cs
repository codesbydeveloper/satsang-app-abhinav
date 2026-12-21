using System;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Puzzles hub (Milestone 3, contract 6.6; the Puzzles icon on Home and Explore Home): GET /puzzles for the profile
    /// playing on this device. Featured Today on top ("+N bonus", "Done today"), then one section per type: Word Search
    /// rows open <see cref="WordSearchScreen"/>, Guess the Difference rows <see cref="GuessDifferenceScreen"/>
    /// and Jigsaw rows <see cref="JigsawScreen"/> (<see cref="GameFor"/>; Featured Today too); a type shows "Coming
    /// soon" while empty; Connect the Dots, Coloring and Crossword are Coming Soon. A Jigsaw without a title shows "Jigsaw".
    /// Titles follow the profile's content language, everything else the app language. Loaded again whenever it is shown ("Done today" changes after a puzzle). Explore mode
    /// (<c>guest</c>): GET /puzzles needs an account, so nothing is asked; the sections and a sign-up prompt show, and a
    /// tap asks to sign up (never a start).
    /// </summary>
    public sealed class PuzzlesScreen : AppScreen
    {
        readonly bool guest;
        VisualElement loading, sections, empty, error, signup;
        Label errorText, featuredTitle, featuredDifficulty, featuredBonus, featuredDone;
        Button featured;
        PuzzleHub hub;
        int request;   // only the newest request's answer counts

        public PuzzlesScreen(bool guest = false) { this.guest = guest; }

        protected override string UxmlPath => "Screens/Puzzles";

        protected override ScreenLook Look => ScreenLook.Navy;

        public override string TabPage => TabBackground.Puzzles;   // the client's picture (21 Dec 2026)

        protected override void OnCreate()
        {
            loading = Q<VisualElement>("loading");
            sections = Q<VisualElement>("sections");
            empty = Q<VisualElement>("empty");
            error = Q<VisualElement>("error");
            errorText = Q<Label>("error-text");
            signup = Q<VisualElement>("signup");
            featured = OnClick("featured", () => Open(hub?.featured));
            featuredTitle = Q<Label>("featured-title");
            featuredDifficulty = Q<Label>("featured-difficulty");
            featuredBonus = Q<Label>("featured-bonus");
            featuredDone = Q<Label>("featured-done");
            OnClick("retry-button", Load);
            OnClick("signup-button", SignUp);
        }

        protected override void OnShow() => Load();

        protected override void RefreshLanguage() => Rebuild();

        async void Load()
        {
            if (guest)
            {
                Show(loading, false);
                Show(signup, true);
                Rebuild();
                return;
            }
            if (App.Puzzles == null) return;
            int mine = ++request;
            Show(error, false);
            Show(loading, hub == null);   // what was shown last time stays while it loads
            try
            {
                var answer = await App.Puzzles.Load();
                if (IsDestroyed || mine != request) return;
                hub = answer;
                Rebuild();
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"Puzzles: load failed ({e.Status} {e.Code})");
                if (!IsDestroyed && mine == request) Failed(PuzzleErrors.Of(e));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (!IsDestroyed && mine == request) Failed(PuzzleProblem.Other);
            }
            finally
            {
                if (!IsDestroyed && mine == request) Show(loading, false);
            }
        }

        void Failed(PuzzleProblem problem)
        {
            if (problem == PuzzleProblem.ChooseProfile)
            {
                ChooseProfile(App);
                return;
            }
            if (hub != null) return;   // the last list stays; a fresh one comes with the next visit
            SetText(errorText, PuzzleErrors.KeyFor(problem));
            Show(error, true);
        }

        /// <summary>No profile is playing (403 PROFILE_NOT_ACTIVE): a parent picks who plays.</summary>
        internal static void ChooseProfile(AppServices app)
        {
            app.Shell.Toast(Loc.Get("puzzle.choose_profile"));
            if (app.Settings.IsParent) app.Screens.ResetTo(new ParentHomeScreen());
            else app.ShowSignedInStart();
        }

        string ContentLanguage => guest ? App.Explore?.Current?.language ?? Loc.Language : App.Settings.ContentLanguage;

        void Rebuild()
        {
            if (IsDestroyed) return;
            sections.Clear();
            ShowFeatured(guest ? null : hub?.featured);
            if (!guest && hub == null) { Show(empty, false); return; }
            var list = PuzzleRules.Sections(guest ? null : hub);
            bool anyPuzzle = false;
            foreach (var s in list)
            {
                var key = PuzzleRules.TypeKey(s.type);
                if (key == null) continue;
                sections.Add(QuizzesScreen.Text(Loc.Get(key), "puzzle-section__title"));
                if (guest && PuzzleTypes.Playable(s.type))
                {
                    sections.Add(Row(Loc.Get(key), Loc.Get("puzzle.signup_row"), null, false, locked: true, AskSignUp));
                    continue;
                }
                if (PuzzleRules.ShowsComingSoon(s))
                {
                    sections.Add(Soon());
                    continue;
                }
                foreach (var p in s.puzzles)   // the server's order (mixed, new every day): never sorted here
                {
                    anyPuzzle = true;
                    var item = p;
                    sections.Add(Row(PuzzleRules.ShownTitle(item, ContentLanguage), null, item.difficulty, item.doneToday, locked: false, () => Open(item)));
                }
            }
            Show(empty, !guest && !anyPuzzle && hub.featured == null);
        }

        void ShowFeatured(PuzzleItem item)
        {
            Show(featured, item != null);
            if (item == null) return;
            featuredTitle.text = PuzzleRules.ShownTitle(item, ContentLanguage);
            DifficultyPill.Show(featuredDifficulty, item.difficulty);
            SetText(featuredBonus, "puzzle.bonus", item.bonusSparks);
            Show(featuredBonus, item.bonusSparks > 0);
            Show(featuredDone, item.doneToday);
        }

        Button Row(string title, string note, string difficulty, bool doneToday, bool locked, Action tap)
        {
            var row = new Button();
            row.AddToClassList("puzzle-row");
            var text = new VisualElement { pickingMode = PickingMode.Ignore };
            text.AddToClassList("puzzle-row__text");
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.AddToClassList("puzzle-title-line");
            line.Add(QuizzesScreen.Text(title, "puzzle-row__name"));
            var pill = DifficultyPill.Create(difficulty);
            if (pill != null)
            {
                pill.AddToClassList("difficulty-pill--beside");
                line.Add(pill);
            }
            text.Add(line);
            if (note != null) text.Add(QuizzesScreen.Text(note, "puzzle-row__note"));
            if (doneToday)
            {
                var badge = QuizzesScreen.Text(Loc.Get("puzzle.done_today"), "puzzle-chip");
                badge.AddToClassList("chip");
                text.Add(badge);
            }
            row.Add(text);
            var icon = new ArtElement(locked ? "lock" : "chevron", 0) { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("puzzle-row__icon");
            row.Add(icon);
            row.clicked += tap;
            return row;
        }

        static VisualElement Soon()
        {
            var card = new VisualElement();
            card.AddToClassList("puzzle-soon");
            card.Add(QuizzesScreen.Text(Loc.Get("puzzle.coming_soon_note"), "puzzle-soon__text"));
            var chip = QuizzesScreen.Text(Loc.Get("puzzle.coming_soon"), "puzzle-chip");
            chip.AddToClassList("chip");
            card.Add(chip);
            return card;
        }

        void Open(PuzzleItem item)
        {
            if (item == null) return;
            if (guest) { AskSignUp(); return; }
            if (!PuzzleTypes.Playable(item.type)) { App.Shell.Toast(Loc.Get("home.coming_soon_toast")); return; }
            if (App.Screens.Current == this) App.Screens.Push(GameFor(item, hub?.ageGroup));   // a double tap opens one
        }

        /// <summary>The game screen of a puzzle's type (the hub, Featured Today and the result's "Play again").</summary>
        internal static AppScreen GameFor(PuzzleItem item, string ageGroup) =>
            item?.type == PuzzleTypes.GuessDifference
                ? new GuessDifferenceScreen(item, ageGroup)
                : item?.type == PuzzleTypes.Jigsaw
                    ? new JigsawScreen(item, ageGroup)
                    : (AppScreen)new WordSearchScreen(item, ageGroup);

        async void AskSignUp()
        {
            bool yes = await App.Shell.Confirm(Loc.Get("puzzle.signup"), null,
                Loc.Get("explore.locked_signup"), Loc.Get("explore.locked_later"));
            if (yes && !IsDestroyed) SignUp();
        }

        void SignUp() => App.Screens.Push(new AboutYouScreen());

        static void Show(VisualElement e, bool show) => e.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
