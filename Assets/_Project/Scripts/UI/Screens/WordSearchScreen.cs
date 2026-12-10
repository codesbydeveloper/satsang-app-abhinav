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
    /// </summary>
    public sealed class WordSearchScreen : AppScreen
    {
        public const string CellClass = "ws-cell", LetterClass = "ws-cell__letter", SelectingClass = "ws-cell--selecting",
            HintClass = "ws-cell--hint", WordClass = "ws-word", WordFoundClass = "ws-word--found", StrikeClass = "ws-word__strike";

        const int ReadyCheckMs = 250;     // how often the finish checks whether the minimum time is reached
        const int MaxTooFastRetries = 3;  // then "Try again" by hand

        enum Stage { Loading, Playing, Finishing, Unsent, Ended }   // Unsent: every word found, complete failed (can be sent again)

        readonly PuzzleItem item;
        readonly string ageGroup;
        readonly List<Button> wordButtons = new List<Button>();
        readonly List<GridCell> selecting = new List<GridCell>();
        VisualElement loading, message, game, gridSlot, grid, words, pauseOverlay;
        Label timer, progress, wordHint, messageTitle, messageText;
        Button pauseButton, hintButton, shuffleButton, messageButton;
        Action messageAction;
        IVisualElementScheduledItem ticker;
        IDisposable wait;
        WordSearchGame play;
        PlayClock clock;
        Stage stage = Stage.Loading;
        VisualElement[,] cells;
        Label[,] letters;
        float cellSize, slotSide = -1f;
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
            loading = Q<VisualElement>("loading");
            message = Q<VisualElement>("message");
            game = Q<VisualElement>("game");
            gridSlot = Q<VisualElement>("grid-slot");
            grid = Q<VisualElement>("grid");
            words = Q<VisualElement>("words");
            pauseOverlay = Q<VisualElement>("pause-overlay");
            timer = Q<Label>("timer");
            progress = Q<Label>("progress");
            wordHint = Q<Label>("word-hint");
            messageTitle = Q<Label>("message-title");
            messageText = Q<Label>("message-text");
            Q<Label>("puzzle-title").text = PuzzleRules.Title(item, App.Settings.ContentLanguage);
            pauseButton = OnClick("pause-button", Pause);
            hintButton = OnClick("hint-button", Hint);
            shuffleButton = OnClick("shuffle-button", Shuffle);
            OnClick("resume-button", Resume);
            OnClick("exit-button", AskToLeave);
            messageButton = OnClick("message-button", () => messageAction?.Invoke());
            OnClick("message-back", () => App.Screens.PopWithoutAsking(this));

            // Only the slot's size matters and the grid inside it never changes it (flex-basis 0), so this never loops.
            gridSlot.RegisterCallback<GeometryChangedEvent>(_ => FitGrid());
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
            if (play != null) ShowProgress();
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
                letter.AddToClassList(TextFit.OptOutClass);   // sized here from the cell (WordSearchRules.FontShare)
                cell.Add(letter);
                grid.Add(cell);
                cells[r, c] = cell;
                letters[r, c] = letter;
            }
            slotSide = -1f;
            FitGrid();
            ShowFound();
        }

        void FitGrid()
        {
            if (cells == null) return;
            var rect = gridSlot.contentRect;
            float side = Mathf.Min(rect.width, rect.height);
            if (float.IsNaN(side) || side <= 0 || Mathf.Abs(side - slotSide) < 0.5f) return;
            slotSide = side;
            int n = cells.GetLength(0);
            cellSize = Mathf.Floor(side / n);
            float gap = Mathf.Max(1f, Mathf.Round(cellSize * 0.06f)), tile = cellSize - gap;
            grid.style.width = cellSize * n;
            grid.style.height = cellSize * n;
            for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
            {
                var s = cells[r, c].style;
                s.left = c * cellSize + gap / 2f;
                s.top = r * cellSize + gap / 2f;
                s.width = tile;
                s.height = tile;
                letters[r, c].style.fontSize = Mathf.Max(8f, tile * WordSearchRules.FontShare(letters[r, c].text));
            }
        }

        /// <summary>Every found word on this grid in its own colour (a cell shared by two words: the later one).</summary>
        void ShowFound()
        {
            if (cells == null) return;
            foreach (var cell in cells)
            {
                cell.style.backgroundColor = StyleKeyword.Null;
                cell.style.borderTopColor = cell.style.borderRightColor = cell.style.borderBottomColor = cell.style.borderLeftColor = StyleKeyword.Null;
            }
            foreach (var pair in play.FoundCells)
            {
                var colour = ColourOf(pair.Key);
                foreach (var c in pair.Value)
                {
                    if (!WordSearchRules.Inside(c, play.Grid.Size)) continue;
                    var s = cells[c.Row, c.Col].style;
                    s.backgroundColor = colour;
                    s.borderTopColor = s.borderRightColor = s.borderBottomColor = s.borderLeftColor = colour;
                }
            }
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
            Select(WordSearchRules.Line(cell, cell, play.Grid.Size));
            e.StopPropagation();
        }

        void OnPointerMove(PointerMoveEvent e)
        {
            if (dragStart == null || e.pointerId != pointerId || !CanPlay) return;
            Select(WordSearchRules.Line(dragStart.Value, CellAt(e.position, clamp: true), play.Grid.Size));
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
            Select(null);
        }

        void Select(List<GridCell> line)
        {
            if (cells != null)
                foreach (var c in selecting)
                    if (WordSearchRules.Inside(c, cells.GetLength(0))) cells[c.Row, c.Col].RemoveFromClassList(SelectingClass);
            selecting.Clear();
            if (line == null || cells == null) return;
            selecting.AddRange(line);
            foreach (var c in selecting) cells[c.Row, c.Col].AddToClassList(SelectingClass);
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
            for (int i = 0; i < play.Count; i++)
            {
                int index = i;
                var button = new Button { enableRichText = false };
                button.text = play.Words[i].word;
                button.AddToClassList(WordClass);
                var strike = new VisualElement { pickingMode = PickingMode.Ignore };
                strike.AddToClassList(StrikeClass);
                button.Add(strike);
                button.clicked += () => ShowWordHint(index);
                words.Add(button);
                wordButtons.Add(button);
                ShowWord(i);
            }
        }

        void ShowWord(int i)
        {
            bool found = play.IsFound(i);
            var b = wordButtons[i];
            b.EnableInClassList(WordFoundClass, found);
            StyleColor edge = found ? new StyleColor(ColourOf(i)) : new StyleColor(StyleKeyword.Null);
            b.style.borderTopColor = b.style.borderRightColor = b.style.borderBottomColor = b.style.borderLeftColor = edge;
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
