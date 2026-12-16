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
    /// Word Search (Milestone 3, contract 6.6): POST /puzzles/{id}/start, the grid built on the device
    /// (<see cref="WordSearchGame"/>: size and directions by age group, each <c>letters</c> item one cell, never split),
    /// drag in a straight line to select (touch and mouse), a found word keeps its own colour and is crossed off in the
    /// list (tap a word for its hint). Hint flashes the first cell of a word not found yet, Shuffle rebuilds the grid
    /// with the words not found yet, Pause stops the timer. When every word is found: a small celebration, the wait
    /// until the server's minimum time is reached (the loading stays), then one POST complete →
    /// <see cref="PuzzleResultScreen"/>. The app never computes Sparks.
    /// Look (classic word search, 10 Dec 2026): the word panel on top (2-3 columns, <see cref="WordSearchLayout"/>), the
    /// grid as wide as the screen, a coloured capsule behind each found word and one following the finger
    /// (<see cref="WordSearchCapsules"/>), round Hint / Shuffle buttons. The layout is computed from the page's size only.
    /// </summary>
    public sealed class WordSearchScreen : AppScreen
    {
        public const string CellClass = "ws-cell", LetterClass = "ws-cell__letter", WordCellClass = "ws-word-cell",
            HintClass = "ws-cell--hint", WordClass = "ws-word", WordFoundClass = "ws-word--found", StrikeClass = "ws-word__strike";

        /// <summary>A found word's soft background in the list: its colour, very see-through (the text stays readable).</summary>
        public const float FoundWordAlpha = 0.35f;

        const int ReadyCheckMs = 250;     // how often the finish checks whether the minimum time is reached
        const int MaxTooFastRetries = 3;  // then "Try again" by hand

        enum Stage { Loading, Playing, Finishing, Unsent, Ended }   // Unsent: every word found, complete failed (can be sent again)

        readonly PuzzleItem item;
        readonly string ageGroup;
        readonly List<Button> wordButtons = new List<Button>();
        readonly List<VisualElement> wordCells = new List<VisualElement>();
        readonly List<GridCell> selecting = new List<GridCell>();
        VisualElement page, loading, message, game, panel, grid, words, pauseOverlay;
        WordSearchCapsules capsules;
        Label title, timer, progress, wordHint, messageTitle, messageText;
        Button pauseButton, hintButton, shuffleButton, messageButton;
        Action messageAction;
        IVisualElementScheduledItem ticker;
        IDisposable wait;
        WordSearchGame play;
        PlayClock clock;
        Stage stage = Stage.Loading;
        VisualElement[,] cells;
        Label[,] letters;
        float cellSize;
        Vector2 pageSize = new Vector2(-1f, -1f);
        WordSearchLayout.Plan plan;
        WordSearchLayout.WordList wordList;   // the columns / font / widths applied (default = none yet)
        List<float> wordWidths;
        GridCell? dragStart;
        int pointerId = -1, tooFastTries;
        int? serverMinSeconds;
        long profileId;   // who plays: the balance in the answer is theirs
        bool busy, paused, shown;

        public WordSearchScreen(PuzzleItem item, string ageGroup)
        {
            this.item = item;
            this.ageGroup = ageGroup;
        }

        protected override string UxmlPath => "Screens/WordSearch";

        protected override ScreenLook Look => ScreenLook.Navy;

        /// <summary>The Pause button takes the back arrow's place; Back opens the pause menu.</summary>
        public override bool AutoBackArrow => false;

        protected override void OnCreate()
        {
            page = Q<VisualElement>("page");
            loading = Q<VisualElement>("loading");
            message = Q<VisualElement>("message");
            game = Q<VisualElement>("game");
            panel = Q<VisualElement>("panel");
            grid = Q<VisualElement>("grid");
            words = Q<VisualElement>("words");
            pauseOverlay = Q<VisualElement>("pause-overlay");
            title = Q<Label>("puzzle-title");
            timer = Q<Label>("timer");
            progress = Q<Label>("progress");
            wordHint = Q<Label>("word-hint");
            messageTitle = Q<Label>("message-title");
            messageText = Q<Label>("message-text");
            Q<Label>("panel-title").text = PuzzleRules.Title(item, App.Settings.ContentLanguage);
            SetText(title, PuzzleRules.TypeKey(PuzzleTypes.WordSearch));
            ShowDifficulty();
            Q<VisualElement>("pause-icon").Add(new WordSearchGlyph(WordSearchGlyph.Kind.Pause));
            Q<VisualElement>("hint-icon").Add(new WordSearchGlyph(WordSearchGlyph.Kind.Bulb));
            Q<VisualElement>("shuffle-icon").Add(new WordSearchGlyph(WordSearchGlyph.Kind.Shuffle));
            pauseButton = OnClick("pause-button", Pause);
            pauseButton.tooltip = Loc.Get("puzzle.pause");
            hintButton = OnClick("hint-button", Hint);
            shuffleButton = OnClick("shuffle-button", Shuffle);
            OnClick("resume-button", Resume);
            OnClick("exit-button", AskToLeave);
            messageButton = OnClick("message-button", () => messageAction?.Invoke());
            OnClick("message-back", () => App.Screens.PopWithoutAsking(this));

            // Only the page's size matters (it comes from the screen); nothing laid out from it changes it, so this
            // never loops (0.5 dp tolerance).
            page.RegisterCallback<GeometryChangedEvent>(_ => ApplyLayout());
            // Once the words are laid out their text can be measured: the columns are checked again (same plan = no change).
            // The strike lines are placed from the laid-out labels (absolute children: this never changes the list).
            words.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                ApplyColumns();
                PlaceStrikes();
            });
            grid.RegisterCallback<PointerDownEvent>(OnPointerDown);
            grid.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            grid.RegisterCallback<PointerUpEvent>(OnPointerUp);
            grid.RegisterCallback<PointerCaptureOutEvent>(_ => CancelDrag());
            Application.focusChanged += OnFocusChanged;
            StartPuzzle();
        }

        protected override void OnShow()
        {
            shown = true;
            App.Audio?.PlayGameMusic();
            ticker ??= Root.schedule.Execute(Tick).Every(1000);
            ticker.Resume();
            if (stage == Stage.Playing && !paused) clock?.Resume();
            Tick();
        }

        protected override void OnHide()
        {
            shown = false;
            ticker?.Pause();
            clock?.Pause();
            App.Audio?.StopGameMusic();
        }

        protected override void OnDestroy()
        {
            Application.focusChanged -= OnFocusChanged;
            ticker?.Pause();
            EndWait();
            App.Audio?.StopGameMusic();
        }

        protected override void RefreshLanguage()
        {
            SetText(title, PuzzleRules.TypeKey(PuzzleTypes.WordSearch));
            ShowDifficulty();
            pauseButton.tooltip = Loc.Get("puzzle.pause");
            if (play != null) ShowProgress();
        }

        /// <summary>The pills above the title: the started puzzle's difficulty, until then (or without one) the hub's; today's Featured.</summary>
        void ShowDifficulty()
        {
            var started = play?.Session?.puzzle;
            DifficultyPill.ShowInHeading(Q<VisualElement>("heading"), started?.difficulty ?? item.difficulty,
                PuzzleRules.ShowsFeatured(item, started), item.bonusSparks);
        }

        static double Now() => Time.realtimeSinceStartupAsDouble;

        // ---- Start ----

        async void StartPuzzle()
        {
            if (busy || App.Puzzles == null) return;
            busy = true;
            play = null;
            paused = false;
            serverMinSeconds = null;
            tooFastTries = 0;
            clock = new PlayClock(Now);
            Show(pauseOverlay, false);
            SetStage(Stage.Loading);
            profileId = App.Settings.ActiveProfile?.id ?? 0;
            try
            {
                var session = await App.Puzzles.Start(item.id);
                if (IsDestroyed) return;
                play = new WordSearchGame(session, ageGroup);
                ShowDifficulty();
                SetStage(Stage.Playing);
                BuildWords();
                BuildGrid();
                ShowProgress();
                SetText(wordHint, "puzzle.tap_word");
                if (shown) clock.Resume();
                Tick();
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"Word Search: start failed ({e.Status} {e.Code})");
                if (!IsDestroyed) StartFailed(PuzzleErrors.Of(e));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (!IsDestroyed) StartFailed(PuzzleProblem.Other);
            }
            finally { busy = false; }
        }

        void StartFailed(PuzzleProblem problem)
        {
            switch (problem)
            {
                case PuzzleProblem.ChooseProfile: PuzzlesScreen.ChooseProfile(App); break;
                case PuzzleProblem.NotAvailable: NotAvailable(); break;
                default:
                    if (PuzzleErrors.CanRetry(problem))
                        ShowMessage(Stage.Ended, "puzzle.error_title", PuzzleErrors.KeyFor(problem), "common.try_again", StartPuzzle);
                    else ShowMessage(Stage.Ended, "puzzle.error_title", PuzzleErrors.KeyFor(problem));
                    break;
            }
        }

        /// <summary>404 PUZZLE_NOT_FOUND: back to the hub, which loads its list again when it shows.</summary>
        void NotAvailable()
        {
            App.Shell.Toast(Loc.Get("puzzle.error_not_available"));
            App.Screens.PopWithoutAsking(this);
        }

        // ---- The grid ----

        void BuildGrid()
        {
            grid.Clear();
            CancelDrag();
            capsules = new WordSearchCapsules();   // behind the letters
            grid.Add(capsules);
            int n = play.Grid.Size;
            cells = new VisualElement[n, n];
            letters = new Label[n, n];
            for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
            {
                var cell = new VisualElement { pickingMode = PickingMode.Ignore };
                cell.AddToClassList(CellClass);
                var letter = new Label(play.Grid[r, c]) { pickingMode = PickingMode.Ignore, enableRichText = false };
                letter.AddToClassList(LetterClass);
                letter.AddToClassList(TextFit.OptOutClass);   // sized here from the cell (FitLetter)
                letter.RegisterCallback<GeometryChangedEvent>(_ => FitLetter(letter));   // laid out: its text can be measured
                cell.Add(letter);
                grid.Add(cell);
                cells[r, c] = cell;
                letters[r, c] = letter;
            }
            FitGrid();
        }

        /// <summary>The page's size → the panel's width and most height, the grid's side, the word columns.</summary>
        void ApplyLayout()
        {
            var size = page.layout.size;
            if (float.IsNaN(size.x) || float.IsNaN(size.y) || size.x <= 0 || size.y <= 0) return;
            if (Mathf.Abs(size.x - pageSize.x) < 0.5f && Mathf.Abs(size.y - pageSize.y) < 0.5f) return;
            pageSize = size;
            plan = WordSearchLayout.For(size.x, size.y);
            panel.style.width = plan.PanelWidth;
            panel.style.maxHeight = plan.PanelMax;
            ApplyColumns();
            FitGrid();
        }

        /// <summary>Square cells without borders filling the grid's side; the letters large and bold.</summary>
        void FitGrid()
        {
            if (cells == null || plan.GridSide <= 0) return;
            int n = cells.GetLength(0);
            cellSize = WordSearchLayout.CellSize(plan.GridSide, n);
            if (cellSize <= 0) return;
            grid.style.width = cellSize * n;
            grid.style.height = cellSize * n;
            for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
            {
                var s = cells[r, c].style;
                s.left = c * cellSize;
                s.top = r * cellSize;
                s.width = cellSize;
                s.height = cellSize;
                FitLetter(letters[r, c]);
            }
            capsules.SetCellSize(cellSize);
            ShowFound();
            ShowDrag(null);
        }

        /// <summary>
        /// The grid's one font size, smaller only for a letter group that is wider than its cell (its measured width).
        /// Settles at once: the width grows with the font, so the next call gives the same size.
        /// </summary>
        void FitLetter(Label letter)
        {
            if (cellSize <= 0) return;
            float size = letter.resolvedStyle.fontSize, width = 0f;
            if (letter.panel != null && size > 0f)
                width = letter.MeasureTextSize(letter.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x
                    * WordSearchRules.GridFont(cellSize) / size;
            float font = WordSearchRules.LetterFont(cellSize, width);
            var current = letter.style.fontSize;
            if (current.keyword == StyleKeyword.Undefined && Mathf.Abs(current.value.value - font) < 0.5f) return;
            letter.style.fontSize = font;
        }

        /// <summary>Every found word on this grid: a capsule in its own colour from its first to its last letter.</summary>
        void ShowFound()
        {
            if (capsules == null) return;
            capsules.ClearFound();
            if (cellSize <= 0) return;
            foreach (var pair in play.FoundCells)
            {
                var line = pair.Value;
                if (line == null || line.Count == 0) continue;
                if (!WordSearchRules.Inside(line[0], play.Grid.Size) || !WordSearchRules.Inside(line[line.Count - 1], play.Grid.Size)) continue;
                capsules.AddFound(Centre(line[0]), Centre(line[line.Count - 1]), ColourOf(pair.Key));
            }
        }

        Vector2 Centre(GridCell c) => WordSearchCapsules.Centre(c, cellSize, 0f);

        /// <summary>The capsule following the finger: from the first chosen cell along the line, as far as the finger.</summary>
        void ShowDrag(Vector2? finger)
        {
            if (capsules == null) return;
            if (selecting.Count == 0 || cellSize <= 0)
            {
                capsules.ClearDrag();
                return;
            }
            var start = Centre(selecting[0]);
            var end = Centre(selecting[selecting.Count - 1]);
            capsules.SetDrag(start, finger == null ? end : WordSearchCapsules.DragEnd(start, end, finger.Value));
        }

        public static Color ColourOf(int wordIndex) =>
            AnimationConfig.WordSearchColors[((wordIndex % AnimationConfig.WordSearchColors.Length) + AnimationConfig.WordSearchColors.Length) % AnimationConfig.WordSearchColors.Length];

        // ---- Dragging (touch and mouse: pointer events) ----

        bool CanPlay => stage == Stage.Playing && !paused && play != null && cellSize > 0;

        GridCell CellAt(Vector2 world, bool clamp)
        {
            var p = grid.WorldToLocal(world);
            int n = play.Grid.Size;
            int row = Mathf.FloorToInt(p.y / cellSize), col = Mathf.FloorToInt(p.x / cellSize);
            if (clamp)
            {
                row = Mathf.Clamp(row, 0, n - 1);
                col = Mathf.Clamp(col, 0, n - 1);
            }
            return new GridCell(row, col);
        }

        void OnPointerDown(PointerDownEvent e)
        {
            if (!CanPlay || dragStart != null) return;
            var cell = CellAt(e.position, clamp: false);
            if (!WordSearchRules.Inside(cell, play.Grid.Size)) return;
            pointerId = e.pointerId;
            grid.CapturePointer(pointerId);
            dragStart = cell;
            Select(WordSearchRules.Line(cell, cell, play.Grid.Size), null);
            e.StopPropagation();
        }

        void OnPointerMove(PointerMoveEvent e)
        {
            if (dragStart == null || e.pointerId != pointerId || !CanPlay) return;
            Select(WordSearchRules.Line(dragStart.Value, CellAt(e.position, clamp: true), play.Grid.Size), grid.WorldToLocal(e.position));
            e.StopPropagation();
        }

        void OnPointerUp(PointerUpEvent e)
        {
            if (dragStart == null || e.pointerId != pointerId) return;
            var chosen = new List<GridCell>(selecting);
            CancelDrag();
            e.StopPropagation();
            if (!CanPlay) return;
            var found = play.Select(chosen);
            if (found != null) OnFound(found.Value);
        }

        void CancelDrag()
        {
            if (pointerId >= 0 && grid.HasPointerCapture(pointerId)) grid.ReleasePointer(pointerId);
            pointerId = -1;
            dragStart = null;
            Select(null, null);
        }

        /// <summary>The cells chosen so far (a straight line) and the capsule following the finger.</summary>
        void Select(List<GridCell> line, Vector2? finger)
        {
            selecting.Clear();
            if (line != null && cells != null) selecting.AddRange(line);
            ShowDrag(finger);
        }

        void OnFound(int wordIndex)
        {
            ShowFound();
            var button = wordButtons[wordIndex];
            ShowWord(wordIndex);
            Motion.Bloom(button);
            ShowProgress();
            if (play.AllFound) Finish();
        }

        // ---- The word list ----

        void BuildWords()
        {
            words.Clear();
            wordButtons.Clear();
            wordCells.Clear();
            wordList = default;
            wordWidths = null;
            for (int i = 0; i < play.Count; i++)
            {
                int index = i;
                var cell = new VisualElement();   // one column cell, its width in dp (ApplyColumns): never over the next one
                cell.AddToClassList(WordCellClass);
                var button = new Button { enableRichText = false };
                button.text = play.Words[i].word;
                button.AddToClassList(WordClass);
                button.AddToClassList(TextFit.OptOutClass);   // one line; its size comes from WordSearchLayout.PlanWords
                var strike = new VisualElement { pickingMode = PickingMode.Ignore };
                strike.AddToClassList(StrikeClass);
                button.Add(strike);
                button.clicked += () => ShowWordHint(index);
                button.RegisterCallback<GeometryChangedEvent>(_ => PlaceStrike(button));   // only its absolute child moves: no loop
                cell.Add(button);
                words.Add(cell);
                wordCells.Add(cell);
                wordButtons.Add(button);
                ShowWord(i);
            }
            ApplyColumns();
        }

        /// <summary>
        /// 3 columns, else 2, else 2 with a smaller font, else 1 (WordSearchLayout.PlanWords), every column a real width in
        /// dp and every word on one line. Runs after the page's layout and again when the list has been laid out (the
        /// text is measured then); it changes nothing when the plan is the same, so it never loops.
        /// </summary>
        void ApplyColumns()
        {
            if (play == null || wordCells.Count == 0 || plan.PanelWidth <= 0) return;
            var widths = new List<float>(wordButtons.Count);
            foreach (var b in wordButtons) widths.Add(TextWidthAtWordFont(b));
            var list = WordSearchLayout.PlanWords(plan.PanelWidth, widths);
            if (list.Columns == wordList.Columns && Mathf.Approximately(list.Font, wordList.Font)
                && Mathf.Approximately(list.CellWidth, wordList.CellWidth) && SameWidths(widths)) return;
            wordList = list;
            wordWidths = widths;
            words.style.width = list.CellWidth * list.Columns;
            for (int i = 0; i < wordCells.Count; i++)
            {
                wordCells[i].style.width = list.CellWidth;
                var b = wordButtons[i];
                b.style.width = list.CellWidth;
                b.style.fontSize = list.Font;
                // The strike covers the text width only (the text is centred in its column).
                float text = widths[i] * list.Font / WordSearchLayout.WordFont;
                float inset = Mathf.Max(0f, Mathf.Floor((list.CellWidth - text) / 2f));
                var strike = b.Q(className: StrikeClass);
                if (strike != null) strike.style.left = strike.style.right = inset;
            }
            PlaceStrikes();
        }

        /// <summary>
        /// Each strike line through the middle of its word's base letters (StrikeLine: Latin x-height, Gujarati base
        /// letters without the room for vowel signs), from the label's real text box once it is laid out.
        /// </summary>
        void PlaceStrikes()
        {
            foreach (var b in wordButtons) PlaceStrike(b);
        }

        void PlaceStrike(Button b)
        {
            var strike = b.Q(className: StrikeClass);
            if (strike == null) return;
            float top = StrikeTop(b, wordList.Font);
            if (float.IsNaN(top)) return;
            var current = strike.style.top;
            if (current.keyword == StyleKeyword.Undefined && Mathf.Abs(current.value.value - top) < 0.25f) return;
            strike.style.top = top;
        }

        /// <summary>The strike's top in the label (NaN until the label is laid out).</summary>
        static float StrikeTop(Button b, float planFont)
        {
            var content = b.contentRect;
            if (b.panel == null || float.IsNaN(content.height) || content.height <= 0f) return float.NaN;
            float resolved = b.resolvedStyle.fontSize;
            if (float.IsNaN(resolved) || resolved <= 0f) return float.NaN;
            float font = planFont > 0f ? planFont : resolved;   // the size just set may not be resolved yet
            float box = b.MeasureTextSize(b.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).y * font / resolved;
            if (float.IsNaN(box) || box <= 0f) box = StrikeLine.FallbackBoxEm * font;
            var script = StrikeLine.ScriptOf(b.text);
            return StrikeLine.Top(script, StrikeLine.BoxTop(content.y, content.height, box), box, font);
        }

        bool SameWidths(List<float> widths)
        {
            if (wordWidths == null || wordWidths.Count != widths.Count) return false;
            for (int i = 0; i < widths.Count; i++)
                if (Mathf.Abs(wordWidths[i] - widths[i]) > 0.5f) return false;
            return true;
        }

        /// <summary>
        /// The word's text width at the normal word size: measured once the button has a resolved style (after layout),
        /// before that the estimate (WordSearchLayout.TextWidth); ApplyColumns runs again once it is laid out.
        /// </summary>
        static float TextWidthAtWordFont(Button b)
        {
            float estimate = WordSearchLayout.TextWidth(b.text);
            if (b.panel == null) return estimate;
            float font = b.resolvedStyle.fontSize;
            if (float.IsNaN(font) || font <= 0f) return estimate;
            float measured = b.MeasureTextSize(b.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
            if (float.IsNaN(measured) || measured <= 0f) return estimate;
            return measured * WordSearchLayout.WordFont / font;
        }

        /// <summary>Found: dimmed, crossed out, a soft background in the word's capsule colour.</summary>
        void ShowWord(int i)
        {
            bool found = play.IsFound(i);
            var b = wordButtons[i];
            b.EnableInClassList(WordFoundClass, found);
            b.style.backgroundColor = found ? new StyleColor(WordSearchCapsules.SeeThrough(ColourOf(i), FoundWordAlpha)) : new StyleColor(StyleKeyword.Null);
        }

        void ShowWordHint(int i)
        {
            var w = play?.Words[i];
            if (w == null) return;
            wordHint.text = string.IsNullOrWhiteSpace(w.hint) ? Loc.Get("puzzle.no_hint", w.word) : Loc.Get("puzzle.word_hint", w.word, w.hint.Trim());
        }

        void ShowProgress() => SetText(progress, "puzzle.found", play.FoundCount, play.Count);

        // ---- Hint, Shuffle ----

        void Hint()
        {
            if (!CanPlay) return;
            var cell = play.Hint();
            if (cell == null) return;
            Flash(cells[cell.Value.Row, cell.Value.Col]);
        }

        static void Flash(VisualElement cell)
        {
            cell.AddToClassList(HintClass);
            if (!AnimationConfig.ReduceMotion)
            {
                int step = 0, steps = AnimationConfig.WordSearchHintFlash / AnimationConfig.WordSearchHintPulse;
                cell.schedule.Execute(() => cell.EnableInClassList(HintClass, ++step % 2 == 0))
                    .Every(AnimationConfig.WordSearchHintPulse).Until(() => step >= steps);
            }
            cell.schedule.Execute(() => cell.RemoveFromClassList(HintClass)).ExecuteLater(AnimationConfig.WordSearchHintFlash);
        }

        void Shuffle()
        {
            if (!CanPlay) return;
            play.Shuffle();
            BuildGrid();
        }

        // ---- Time, pause ----

        void Tick()
        {
            if (clock == null) return;
            timer.text = PuzzleRules.Time(clock.Seconds);
        }

        void Pause()
        {
            if (stage != Stage.Playing || paused) return;
            paused = true;
            clock.Pause();
            CancelDrag();
            Show(pauseOverlay, true);
            Tick();
        }

        void Resume()
        {
            if (!paused) return;
            paused = false;
            Show(pauseOverlay, false);
            if (stage == Stage.Playing && shown) clock.Resume();
            Tick();
        }

        /// <summary>The app leaves the screen: the pause menu opens (time away never counts).</summary>
        void OnFocusChanged(bool focused)
        {
            if (IsDestroyed || clock == null) return;
            if (!focused)
            {
                if (stage == Stage.Playing) Pause();
                else clock.Pause();
            }
            else if (stage == Stage.Finishing && !busy && shown) clock.Resume();   // waiting for the minimum time
        }

        // ---- Finish and complete ----

        void Finish()
        {
            SetStage(Stage.Finishing);
            SetText(wordHint, "puzzle.well_done");
            Motion.Celebrate(grid);
            Root.schedule.Execute(SendWhenReady).ExecuteLater(AnimationConfig.WordSearchFinishPause);
        }

        /// <summary>Complete is sent only once the minimum time has passed (PUZZLE_TOO_FAST otherwise); the loading stays.</summary>
        void SendWhenReady()
        {
            if (IsDestroyed || play == null || stage != Stage.Finishing || busy) return;
            wait ??= App.Shell.Loading();
            if (clock.Seconds < play.MinSeconds(serverMinSeconds))
            {
                Root.schedule.Execute(SendWhenReady).ExecuteLater(ReadyCheckMs);
                return;
            }
            Complete();
        }

        async void Complete()
        {
            if (busy || play == null) return;
            busy = true;
            SetStage(Stage.Finishing);
            wait ??= App.Shell.Loading();   // also swallows taps and Back
            int seconds = clock.Seconds;
            clock.Pause();
            try
            {
                var result = await App.Puzzles.Complete(profileId, play.Session.sessionId, play.ToRequest(seconds));
                if (!IsDestroyed) ShowResult(result, seconds);
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"Word Search: complete failed ({e.Status} {e.Code})");
                if (!IsDestroyed) CompleteFailed(PuzzleErrors.Of(e), e.MinSeconds, seconds);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (!IsDestroyed) CompleteFailed(PuzzleProblem.Server, null, seconds);   // sending again is safe: one complete per session
            }
            finally
            {
                EndWait();
                busy = false;
            }
        }

        void CompleteFailed(PuzzleProblem problem, int? minSeconds, int seconds)
        {
            if (PuzzleErrors.CanRetry(problem))
            {
                ShowMessage(Stage.Unsent, "puzzle.send_failed_title", PuzzleErrors.KeyFor(problem), "common.try_again", Complete);
                messageText.text = Loc.Get(PuzzleErrors.KeyFor(problem)) + "\n" + Loc.Get("puzzle.progress_kept");
                return;
            }
            switch (problem)
            {
                case PuzzleProblem.TooFast:   // the session stays open: wait for the server's minimum, then send again
                    serverMinSeconds = minSeconds ?? serverMinSeconds;
                    App.Shell.Toast(Loc.Get("puzzle.too_fast"));
                    if (++tooFastTries > MaxTooFastRetries)
                    {
                        ShowMessage(Stage.Unsent, "puzzle.send_failed_title", "puzzle.too_fast", "common.try_again", Complete);
                        return;
                    }
                    if (shown) clock.Resume();
                    Root.schedule.Execute(SendWhenReady).ExecuteLater(ReadyCheckMs);
                    break;
                case PuzzleProblem.NotComplete:   // should not happen: the server's list differs; the session stays open
                    Debug.LogWarning("Word Search: the server did not accept the found words");
                    ShowMessage(Stage.Unsent, "puzzle.error_title", "puzzle.keep_playing", "common.try_again", Complete);
                    break;
                case PuzzleProblem.AlreadyCompleted: ShowResult(null, seconds); break;   // an earlier try did arrive
                case PuzzleProblem.TimesUp: TimesUp(); break;
                case PuzzleProblem.NotAvailable: NotAvailable(); break;
                case PuzzleProblem.ChooseProfile: PuzzlesScreen.ChooseProfile(App); break;
                default:
                    ShowMessage(Stage.Ended, "puzzle.error_title", PuzzleErrors.KeyFor(problem), "puzzle.play_again", StartPuzzle);
                    break;
            }
        }

        void TimesUp() => ShowMessage(Stage.Ended, "puzzle.times_up_title", "puzzle.times_up", "puzzle.play_again", StartPuzzle);

        void ShowResult(PuzzleResult result, int seconds)
        {
            SetStage(Stage.Ended);
            App.Screens.Replace(new PuzzleResultScreen(item, ageGroup, result, seconds));
        }

        void EndWait()
        {
            wait?.Dispose();
            wait = null;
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
        }

        void SetStage(Stage to)
        {
            stage = to;
            if (to != Stage.Playing) CancelDrag();
            Show(loading, to == Stage.Loading);
            Show(game, to == Stage.Playing || to == Stage.Finishing);
            Show(message, to == Stage.Unsent || to == Stage.Ended);
            Show(pauseButton, to == Stage.Playing);
            Show(timer, to == Stage.Playing || to == Stage.Finishing);
            hintButton.SetEnabled(to == Stage.Playing);
            shuffleButton.SetEnabled(to == Stage.Playing);
        }

        // ---- Leaving ----

        /// <summary>Back (Android): the pause menu first; from the pause menu, Exit asks before the puzzle is lost.</summary>
        public override bool OnBack()
        {
            if (busy && stage == Stage.Finishing) return true;   // being sent
            switch (stage)
            {
                case Stage.Playing:
                    if (paused) AskToLeave();
                    else Pause();
                    return true;
                case Stage.Finishing:
                case Stage.Unsent:
                    AskToLeave();
                    return true;
                default:
                    return false;
            }
        }

        async void AskToLeave()
        {
            bool leave = await App.Shell.Confirm(Loc.Get("puzzle.exit_title"), Loc.Get("puzzle.exit_message"),
                Loc.Get("puzzle.exit_confirm"), Loc.Get("puzzle.exit_stay"));
            if (leave && !IsDestroyed) App.Screens.PopWithoutAsking(this);
        }

        static void Show(VisualElement e, bool show) => e.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
