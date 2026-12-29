using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// A child's progress for the parent (29 Dec 2026; parent area → a child's card → Progress; backend
    /// docs/postman-parent-report.md): the last 7 days as tiles, the 7-day chart with minutes, quizzes, games and Sparks per
    /// day, and three tabs: Quizzes (paged, with the My Missed Questions count), Learn (paged) and Puzzles (by type and
    /// difficulty). A tab is loaded when it is first opened. Each part has its own loading, "No activity yet" and error +
    /// Try again. Titles follow the child's content language (else English), everything else the parent's app language; days
    /// are game days (New York). All numbers are the server's. Closes when the parent area locks.
    /// </summary>
    public sealed class ChildProgressScreen : AppScreen, IParentAreaScreen
    {
        public const string Overview = "overview", Quizzes = "quizzes", Learn = "learn", Puzzles = "puzzles";

        const string SelectedTab = "lang-toggle__option--selected";

        /// <summary>One part of the page: its elements are named "{name}-loading", "-error", "-error-text", "-retry", "-empty", "-content".</summary>
        sealed class Part
        {
            public string Name;
            public Func<Task> Load;       // asks the server and keeps the answer
            public Func<bool> IsEmpty;
            public Func<bool> HasMore = () => false;
            public Action Draw;           // fills the content from the kept answer
            public bool Loaded, Busy, Failed;
            public string ErrorKey;
        }

        readonly ProfileView child;
        readonly IChildProgressApi givenApi;

        readonly PagedRows<ChildQuizResult> quizzes = new PagedRows<ChildQuizResult>(r => r.sessionId);
        readonly PagedRows<ChildLearnItem> learn = new PagedRows<ChildLearnItem>(i => i.type + ":" + i.id);
        ChildSummary summary;
        List<ActivityDay> days = new List<ActivityDay>();
        int missedQuestions;
        ChildLearnPage learnTotals;
        ChildPuzzles puzzles;

        Part overview, quizPart, learnPart, puzzlePart, open;
        Part[] tabs, parts;

        /// <param name="api">For tests; normally the app's <see cref="ParentService"/>.</param>
        public ChildProgressScreen(ProfileView child, IChildProgressApi api = null)
        {
            this.child = child;
            givenApi = api;
        }

        public bool ClosesWhenLocked => true;

        protected override string UxmlPath => "Screens/ChildProgress";

        IChildProgressApi Api => givenApi ?? App.Parent;

        /// <summary>The child's content language now (the parent may have changed it in Edit child meanwhile).</summary>
        string ContentLanguage => UserSettings.ContentLanguageOf(App.Auth?.Current?.profiles?.Find(p => p.id == child.id) ?? child);

        /// <summary>The "Progress" button of a child's card; null where it must not be (<see cref="ChildProgressRules.CanOpen"/>).</summary>
        public static Button OpenButton(AppServices app, ProfileView child, TextSetter setText)
        {
            if (!ChildProgressRules.CanOpen(app.Settings, child)) return null;
            var button = new Button(() =>
            {
                if (ChildProgressRules.CanOpen(app.Settings, child)) app.Screens.Push(new ChildProgressScreen(child));
            }) { name = "child-progress" };
            button.AddToClassList("btn");
            button.AddToClassList("btn--secondary");
            ShadowLayer.Attach(button);
            setText(button, "child_progress.button");
            return button;
        }

        protected override void OnCreate()
        {
            Q<Label>("child-name").text = child.username;   // the child's own name
            overview = new Part { Name = Overview, Load = LoadOverview, IsEmpty = () => false, Draw = DrawOverview };
            quizPart = new Part
            {
                Name = Quizzes, Load = LoadQuizzes, Draw = DrawQuizzes,
                IsEmpty = () => quizzes.Items.Count == 0 && missedQuestions <= 0, HasMore = () => quizzes.HasMore,
            };
            learnPart = new Part
            {
                Name = Learn, Load = LoadLearn, Draw = DrawLearn,
                IsEmpty = () => learn.Items.Count == 0 && (learnTotals?.sparksEarned ?? 0) <= 0, HasMore = () => learn.HasMore,
            };
            puzzlePart = new Part { Name = Puzzles, Load = LoadPuzzles, IsEmpty = () => (puzzles?.total ?? 0) <= 0, Draw = DrawPuzzles };
            tabs = new[] { quizPart, learnPart, puzzlePart };
            parts = new[] { overview, quizPart, learnPart, puzzlePart };
            open = quizPart;

            foreach (var part in parts)
            {
                var p = part;
                OnClick(p.Name + "-retry", () => Load(p.Name));
            }
            OnClick("quizzes-more", () => Load(Quizzes));
            OnClick("learn-more", () => Load(Learn));
            foreach (var part in tabs)
            {
                var p = part;
                OnClick("tab-" + p.Name, () => OpenTab(p.Name));
            }
            ShowTabs();
        }

        protected override void OnShow()
        {
            if (!overview.Loaded) Load(overview.Name);
            if (!open.Loaded) Load(open.Name);
        }

        protected override void RefreshLanguage()
        {
            foreach (var part in parts) Show(part);
        }

        /// <summary>Shows a tab; its data is asked for when it is opened the first time.</summary>
        public void OpenTab(string name)
        {
            open = Array.Find(tabs, p => p.Name == name) ?? open;
            ShowTabs();
            if (!open.Loaded) Load(open.Name);
        }

        /// <summary>First load, "Load more" and "Try again" of a part are the same call: the next page that is not here yet.</summary>
        public void Load(string name)
        {
            var part = Array.Find(parts, p => p.Name == name);
            if (part != null && ChildProgressRules.CanOpen(App.Settings, child)) Ask(part);   // never a request from another session
        }

        void ShowTabs()
        {
            foreach (var part in tabs)
            {
                Q<Button>("tab-" + part.Name).EnableInClassList(SelectedTab, part == open);
                Display(Q<VisualElement>(part.Name + "-panel"), part == open);
            }
        }

        // ---- Loading ----

        async void Ask(Part part)
        {
            if (part.Busy) return;
            part.Busy = true;
            part.Failed = false;
            Show(part);
            try
            {
                await part.Load();
                part.Loaded = true;
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"Child progress: {part.Name} failed ({e.Status} {e.Code})");
                part.Failed = true;
                part.ErrorKey = ChildProgressRules.ErrorKey(e);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                part.Failed = true;
                part.ErrorKey = ChildProgressRules.ErrorKey(null);
            }
            part.Busy = false;
            if (!IsDestroyed) Show(part);
        }

        async Task LoadOverview()
        {
            var summaryTask = Api.GetChildSummary(child.id);
            var activityTask = Api.GetActivity(child.id, ChildProgressRules.Days);
            await Task.WhenAll(summaryTask, activityTask);
            summary = summaryTask.Result ?? new ChildSummary();
            days = activityTask.Result?.days ?? new List<ActivityDay>();
        }

        async Task LoadQuizzes()
        {
            var page = await Api.GetChildQuizzes(child.id, quizzes.NextPage, ChildProgressRules.PageSize);
            quizzes.Add(page?.page ?? 0, page?.total ?? 0, page?.items);
            missedQuestions = page?.missedQuestions ?? 0;
        }

        async Task LoadLearn()
        {
            var page = await Api.GetChildLearn(child.id, learn.NextPage, ChildProgressRules.PageSize);
            learn.Add(page?.page ?? 0, page?.total ?? 0, page?.items);
            learnTotals = page;
        }

        async Task LoadPuzzles() => puzzles = await Api.GetChildPuzzles(child.id);

        // ---- Drawing ----

        void Show(Part part)
        {
            var view = ChildProgressRules.ViewOf(part.Loaded, part.Failed, part.Loaded && part.IsEmpty(), part.Loaded && part.HasMore());
            Display(Q<VisualElement>(part.Name + "-loading"), view.Loading);
            Display(Q<VisualElement>(part.Name + "-error"), view.Error);
            Display(Q<VisualElement>(part.Name + "-content"), view.Content);
            if (view.Error) Q<Label>(part.Name + "-error-text").text = Loc.Get(part.ErrorKey);
            if (part != overview) Display(Q<VisualElement>(part.Name + "-empty"), view.Empty);
            var more = Root.Q<Button>(part.Name + "-more");
            if (more != null)
            {
                Display(more, view.More);
                more.SetEnabled(!part.Busy);
            }
            if (view.Content) part.Draw();
        }

        void DrawOverview()
        {
            var tiles = Q<VisualElement>("tiles");
            tiles.Clear();
            tiles.Add(Tile("time", "child_progress.tile_time", ChildProgressRules.TimeText(summary.activeMinutes)));
            tiles.Add(Tile("quizzes", "quiz.title", SparksText.Number(summary.quizzesCompleted)));
            tiles.Add(Tile("puzzles", "puzzle.title", SparksText.Number(summary.puzzlesCompleted)));
            tiles.Add(Tile("learn", "child_progress.tile_learn", SparksText.Number(summary.learnItemsFinished)));
            tiles.Add(Tile("sparks", "child_progress.tile_sparks", SparksText.Number(summary.sparksEarned)));
            tiles.Add(Tile("streak", "child_progress.tile_streak", Loc.Count("child_progress.days", summary.currentStreak)));

            bool nothing = ChildProgressRules.NothingOn(days);
            Display(Q<VisualElement>("chart-empty"), nothing);
            Display(Q<VisualElement>("chart-block"), !nothing);
            if (nothing) return;
            var slot = Q<VisualElement>("chart-slot");
            slot.Clear();
            var chart = new ActivityChart();
            chart.SetDays(days);
            slot.Add(chart);
            slot.Add(DayRow("minutes", "child_progress.per_day_minutes", days, d => d.minutes));
            slot.Add(DayRow("quizzes", "quiz.title", days, d => d.quizzesCompleted));
            slot.Add(DayRow("games", "child_progress.per_day_games", days, d => d.gamesPlayed));
            slot.Add(DayRow("sparks", "child_progress.per_day_sparks", days, d => d.sparksEarned));
        }

        static VisualElement Tile(string name, string titleKey, string value)
        {
            var tile = Box("progress-tile");
            tile.name = "tile-" + name;
            tile.Add(Text(value, "tile-" + name + "-value", "progress-tile__value"));
            tile.Add(Text(Loc.Get(titleKey), null, "small", "progress-tile__title"));
            return tile;
        }

        /// <summary>One line of numbers under the chart, each under its day's bar (0 is pale).</summary>
        static VisualElement DayRow(string name, string titleKey, List<ActivityDay> days, Func<ActivityDay, int> valueOf)
        {
            var block = Box("progress-days");
            block.name = "days-" + name;
            block.Add(Text(Loc.Get(titleKey), null, "small", "progress-days__title"));
            var row = Box("progress-days__row");
            foreach (var day in days)
            {
                int value = valueOf(day);
                var cell = Text(SparksText.Number(value), null, "progress-days__value");
                cell.EnableInClassList("progress-days__value--none", value <= 0);
                row.Add(cell);
            }
            block.Add(row);
            return block;
        }

        void DrawQuizzes()
        {
            Q<Label>("missed-count").text = Loc.Count("quiz.questions", missedQuestions);
            var list = Q<VisualElement>("quizzes-list");
            list.Clear();
            Display(list, quizzes.Items.Count > 0);
            foreach (var r in quizzes.Items)
            {
                var row = Row(ChildProgressRules.QuizTitle(r, ContentLanguage) ?? Loc.Get("child_progress.quiz_deleted"), ChildProgressRules.DayText(r.day));
                row.Add(Side(QuizRules.Fraction(r.score?.correct ?? 0, r.score?.total ?? 0), Loc.Count("sparks.count", r.sparksEarned)));
                list.Add(row);
            }
            MarkLast(list);
        }

        void DrawLearn()
        {
            Q<Label>("learn-pdfs").text = Counts(learnTotals?.pdfs);
            Q<Label>("learn-sabhas").text = Counts(learnTotals?.sabhas);
            Q<Label>("learn-sparks").text = Loc.Count("sparks.count", learnTotals?.sparksEarned ?? 0);
            var list = Q<VisualElement>("learn-list");
            list.Clear();
            Display(list, learn.Items.Count > 0);
            foreach (var item in learn.Items)
            {
                var kind = item.type == "sabha" ? Loc.Get("learn.sabha_number", item.sabhaNumber) : Loc.Get("learn.pdf_label");
                var lines = new List<string> { kind, Loc.Get("child_progress.opened_on", ChildProgressRules.DayTextOf(item.openedAt)) };
                if (item.finished) lines.Add(Loc.Get("child_progress.finished_on", ChildProgressRules.DayTextOf(item.finishedAt)));
                var row = Row(ChildProgressRules.LearnTitle(item, ContentLanguage), lines.ToArray());
                row.Add(Side(item.finished ? Loc.Get("learn.finished") : null, item.sparksEarned > 0 ? Loc.Count("sparks.count", item.sparksEarned) : null));
                list.Add(row);
            }
            MarkLast(list);
        }

        static string Counts(ChildLearnCounts c) => Loc.Get("child_progress.opened_finished", c?.opened ?? 0, c?.finished ?? 0);

        void DrawPuzzles()
        {
            Q<Label>("puzzles-total").text = Loc.Count("child_progress.puzzles_done", puzzles.total);
            var last = ChildProgressRules.DayTextOf(puzzles.lastCompletedAt);
            var lastLabel = Q<Label>("puzzles-last");
            Display(lastLabel, last.Length > 0);
            lastLabel.text = Loc.Get("child_progress.puzzles_last", last);
            var list = Q<VisualElement>("puzzles-list");
            list.Clear();
            foreach (var t in puzzles.types ?? new List<ChildPuzzleType>())
            {
                var typeKey = PuzzleRules.TypeKey(t.type);
                if (typeKey == null) continue;   // a type this version does not know (it is in the total)
                var block = Box("progress-type");
                block.name = "puzzle-" + t.type;
                var head = Box("progress-type__head");
                head.Add(Text(Loc.Get(typeKey), null, "progress-row__title", "progress-type__title"));
                head.Add(Text(SparksText.Number(t.total), "puzzle-" + t.type + "-total", "progress-row__value"));
                block.Add(head);
                var levels = t.byDifficulty ?? new ChildPuzzleLevels();
                var pills = Box("progress-type__levels");
                pills.Add(Level(PuzzleDifficulty.Easy, levels.easy));
                pills.Add(Level(PuzzleDifficulty.Medium, levels.medium));
                pills.Add(Level(PuzzleDifficulty.Hard, levels.hard));
                if (levels.unknown > 0) pills.Add(Text(Loc.Get("child_progress.level_count", Loc.Get("child_progress.level_unknown"), levels.unknown), "level-unknown", "small", "progress-type__unknown"));
                block.Add(pills);
                list.Add(block);
            }
            MarkLast(list);
        }

        /// <summary>"Easy: 2" in the difficulty's own colour (the same pill as in the games).</summary>
        static Label Level(string difficulty, int count) =>
            Text(Loc.Get("child_progress.level_count", Loc.Get(PuzzleDifficulty.TextKey(difficulty)), count), "level-" + difficulty,
                DifficultyPill.ClassName, DifficultyPill.LevelClass(difficulty), "progress-type__level");

        // ---- Small pieces ----

        static VisualElement Row(string title, params string[] lines)
        {
            var row = Box("progress-row");
            var text = Box("progress-row__text");
            text.Add(Text(title, null, "progress-row__title"));
            foreach (var line in lines) text.Add(Text(line, null, "small", "progress-row__line"));
            row.Add(text);
            return row;
        }

        /// <summary>The right side of a row: the big value and the small line under it (either may be missing).</summary>
        static VisualElement Side(string value, string line)
        {
            var side = Box("progress-row__side");
            if (value != null) side.Add(Text(value, null, "progress-row__value"));
            if (line != null) side.Add(Text(line, null, "small", "progress-row__sparks"));
            return side;
        }

        static void MarkLast(VisualElement list)
        {
            if (list.childCount > 0) list[list.childCount - 1].AddToClassList("progress-row--last");
        }

        static VisualElement Box(string className)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.AddToClassList(className);
            return box;
        }

        static Label Text(string text, string name, params string[] classes)
        {
            var label = new Label { name = name, text = text, pickingMode = PickingMode.Ignore };
            foreach (var c in classes) label.AddToClassList(c);
            TextFit.Attach(label);
            return label;
        }

        static void Display(VisualElement e, bool show) => e.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
