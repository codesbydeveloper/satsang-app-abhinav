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
    /// Jigsaw (Milestone 3, contract 6.6: Hint, Rotate, Pause): POST /puzzles/{id}/start gives one picture and its grid.
    /// The picture is downloaded before the timer starts, then cut once into classic jigsaw pieces (<see cref="JigsawCut"/>,
    /// <see cref="JigsawPieceElement"/>). The pieces wait mixed in the tray (it scrolls along its long side); one finger
    /// drags a piece onto the board: near its place and upright it snaps and locks, else it stays where it lies; let go
    /// over the tray it goes back. Every drop is a move. With rotation on, the pieces start turned and a tap turns one by
    /// 90°. Hint: a glowing outline on the board and around the piece for 3 s. Picture: the faint finished picture on /
    /// off. All pieces placed: a celebration, the wait until the minimum time (pieces × 2 s, or the server's
    /// details.minSeconds), one POST complete { durationSeconds, hintsUsed, moves } → <see cref="PuzzleResultScreen"/>. The
    /// app never computes Sparks. Errors as in <see cref="GuessDifferenceScreen"/>.
    /// </summary>
    public sealed class JigsawScreen : AppScreen
    {
        public const string ToolOffClass = "ws-tool--off";

        const int ReadyCheckMs = 250;       // how often the finish checks whether the minimum time is reached
        const int MaxTooFastRetries = 3;    // then "Try again" by hand
        const double SwipeMaxAge = 0.08;    // s: a finger that rested before it lifted does not throw the tray
        const string MoveChannel = "jigsaw-move", TurnChannel = "jigsaw-turn";

        enum Stage { Loading, Playing, Finishing, Unsent, Ended }   // Unsent: the picture is complete, complete failed
        enum Finger { None, Pressed, Scrolling, Dragging }

        readonly PuzzleItem item;
        readonly string ageGroup;
        readonly List<JigsawPieceElement> pieces = new List<JigsawPieceElement>();   // by piece index
        VisualElement page, loading, message, game, field, board, ghost, placedLayer, tray, trayContent, looseLayer, hintLayer, pauseOverlay;
        Label title, instruction, timer, progress, messageTitle, messageText;
        Button pauseButton, hintButton, ghostButton, messageButton;
        Action messageAction;
        IVisualElementScheduledItem ticker, roll, hintAnimation;
        IDisposable wait;
        Texture2D picture;
        JigsawGame play;
        PlayClock clock;
        Stage stage = Stage.Loading;
        Vector2 pageSize = new Vector2(-1f, -1f);
        JigsawLayout.Plan plan;
        int tooFastTries, attempt;   // attempt: a new start makes older answers worthless
        int? serverMinSeconds;
        long profileId;   // who plays: the balance in the answer is theirs
        bool busy, paused, shown, ghostOn = true;

        // The one finger that plays
        Finger finger = Finger.None;
        int pointerId = -1, held = -1;
        Vector2 downAt, lastAt, grab;   // grab: from the finger to the piece's centre
        double lastMoved;
        float scroll, speed;            // the tray: dp scrolled, dp per second

        // The hint
        JigsawOutline hintOnBoard, hintOnPiece;
        int hinted = -1;
        double hintStarted;

        public JigsawScreen(PuzzleItem item, string ageGroup)
        {
            this.item = item;
            this.ageGroup = ageGroup;
        }

        protected override string UxmlPath => "Screens/Jigsaw";

        protected override ScreenLook Look => ScreenLook.Navy;

        /// <summary>The Pause button takes the back arrow's place; Back opens the pause menu.</summary>
        public override bool AutoBackArrow => false;

        protected override void OnCreate()
        {
            page = Q<VisualElement>("page");
            loading = Q<VisualElement>("loading");
            message = Q<VisualElement>("message");
            game = Q<VisualElement>("game");
            field = Q<VisualElement>("field");
            board = Q<VisualElement>("board");
            ghost = Q<VisualElement>("ghost");
            placedLayer = Q<VisualElement>("placed");
            tray = Q<VisualElement>("tray");
            trayContent = Q<VisualElement>("tray-content");
            trayContent.usageHints = UsageHints.DynamicTransform;
            looseLayer = Q<VisualElement>("loose");
            hintLayer = Q<VisualElement>("hints");
            pauseOverlay = Q<VisualElement>("pause-overlay");
            title = Q<Label>("puzzle-title");
            instruction = Q<Label>("instruction");
            instruction.RegisterCallback<GeometryChangedEvent>(_ => FitInstruction());   // once it is laid out its text can be measured
            timer = Q<Label>("timer");
            progress = Q<Label>("progress");
            messageTitle = Q<Label>("message-title");
            messageText = Q<Label>("message-text");
            // The picture's own title; without one nothing is repeated: the top bar already says "Jigsaw".
            Q<Label>("panel-title").text = PuzzleRules.Title(item, App.Settings.ContentLanguage);
            SetText(title, PuzzleRules.TypeKey(PuzzleTypes.Jigsaw));
            ShowDifficulty();
            Q<VisualElement>("pause-icon").Add(new WordSearchGlyph(WordSearchGlyph.Kind.Pause));
            Q<VisualElement>("hint-icon").Add(new WordSearchGlyph(WordSearchGlyph.Kind.Bulb));
            Q<VisualElement>("ghost-icon").Add(new WordSearchGlyph(WordSearchGlyph.Kind.Picture));
            pauseButton = OnClick("pause-button", Pause);
            pauseButton.tooltip = Loc.Get("puzzle.pause");
            hintButton = OnClick("hint-button", Hint);
            ghostButton = OnClick("ghost-button", () => ShowGhost(!ghostOn));
            OnClick("resume-button", Resume);
            OnClick("exit-button", AskToLeave);
            messageButton = OnClick("message-button", () => messageAction?.Invoke());
            OnClick("message-back", () => App.Screens.PopWithoutAsking(this));

            field.RegisterCallback<PointerDownEvent>(OnPointerDown);
            field.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            field.RegisterCallback<PointerUpEvent>(OnPointerUp);
            field.RegisterCallback<PointerCaptureOutEvent>(_ => CancelFinger());
            tray.RegisterCallback<WheelEvent>(OnWheel);   // the mouse wheel in the editor

            // Only the page's size matters (it comes from the screen); what is laid out from it never changes it, so this
            // never loops (0.5 dp tolerance).
            page.RegisterCallback<GeometryChangedEvent>(_ => ApplyLayout());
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
            CancelFinger();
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
            ClearBoard();
        }

        protected override void RefreshLanguage()
        {
            ShowDifficulty();
            pauseButton.tooltip = Loc.Get("puzzle.pause");
            instruction.schedule.Execute(FitInstruction);   // the new language has another width
        }

        /// <summary>The pills above the title: the started puzzle's difficulty, until then (or without one) the hub's; today's Featured.</summary>
        void ShowDifficulty()
        {
            var started = play?.Session?.puzzle;
            DifficultyPill.ShowInHeading(Q<VisualElement>("heading"), started?.difficulty ?? item.difficulty,
                PuzzleRules.ShowsFeatured(item, started), item.bonusSparks);
        }

        static double Now() => Time.realtimeSinceStartupAsDouble;

        // ---- Start: the session, then the picture (the timer starts only when the pieces are shown) ----

        async void StartPuzzle()
        {
            if (busy || App.Puzzles == null) return;
            busy = true;
            int mine = ++attempt;
            ClearBoard();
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
                if (IsDestroyed || mine != attempt) return;
                play = new JigsawGame(session);   // the pieces are cut here, once
                ShowDifficulty();
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"Jigsaw: start failed ({e.Status} {e.Code})");
                if (!IsDestroyed) StartFailed(PuzzleErrors.Of(e));
                return;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (!IsDestroyed) StartFailed(PuzzleProblem.Other);
                return;
            }
            finally { busy = false; }
            if (!IsDestroyed && play != null && mine == attempt) LoadPicture();
        }

        /// <summary>A failed download offers Try again (the session stays: only the picture loads again).</summary>
        async void LoadPicture()
        {
            if (play == null || busy) return;
            busy = true;
            int mine = attempt;
            SetStage(Stage.Loading);
            Texture2D loaded = null;
            try { loaded = await GuessDifferenceScreen.Download(play.Session.content.image.url); }
            catch (Exception e)
            {
                Debug.LogWarning("Jigsaw: picture download failed (" + e.GetType().Name + ")");
            }
            finally { busy = false; }
            if (IsDestroyed || mine != attempt)
            {
                if (loaded != null) UnityEngine.Object.Destroy(loaded);
                return;
            }
            if (loaded == null)
            {
                ShowMessage(Stage.Ended, "puzzle.error_title", "puzzle.jg_picture_failed", "common.try_again", LoadPicture);
                return;
            }
            ClearBoard();
            picture = loaded;
            ghost.style.backgroundImage = new StyleBackground(picture);
            ShowGhost(ghostOn);
            foreach (var piece in play.Cut.Pieces) pieces.Add(new JigsawPieceElement(play.Cut, piece, picture, play.TurnsOf(piece.Index)));
            SetText(instruction, play.RotationOn ? "puzzle.jg_instruction_turn" : "puzzle.jg_instruction");
            instruction.schedule.Execute(FitInstruction);
            ShowProgress();
            SetStage(Stage.Playing);
            pageSize = new Vector2(-1f, -1f);   // the picture's shape and the grid are known now: lay the page out again
            ApplyLayout();
            if (shown) clock.Resume();
            Tick();
        }

        /// <summary>Takes away everything of the picture that was shown: the pieces first, then the picture itself.</summary>
        void ClearBoard()
        {
            CancelFinger();
            EndHint();
            StopRolling();
            foreach (var p in pieces)
            {
                Motion.Stop(p, MoveChannel);
                Motion.Stop(p, TurnChannel);
                p.RemoveFromHierarchy();
            }
            pieces.Clear();
            scroll = 0f;
            if (ghost != null) ghost.style.backgroundImage = StyleKeyword.Null;
            if (picture != null) UnityEngine.Object.Destroy(picture);
            picture = null;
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

        // ---- Layout: from the page's size only ----

        void ApplyLayout()
        {
            var size = page.layout.size;
            if (play == null || float.IsNaN(size.x) || float.IsNaN(size.y) || size.x <= 0 || size.y <= 0) return;
            if (Mathf.Abs(size.x - pageSize.x) < 0.5f && Mathf.Abs(size.y - pageSize.y) < 0.5f) return;
            pageSize = size;
            CancelFinger();
            EndHint();   // its outline was placed for the old size
            plan = JigsawLayout.For(size.x, size.y, play.Cut.Aspect, play.Cut.Rows, play.Cut.Cols);
            field.style.width = plan.FieldW;
            field.style.height = plan.FieldH;
            SetRect(board, plan.Board);
            SetRect(tray, plan.Tray);
            foreach (var p in pieces)
            {
                p.Resize(plan.Board.H);
                Put(p);
            }
            PlaceTray(animate: false);
        }

        static void SetRect(VisualElement e, PictureRect r)
        {
            e.style.left = r.X;
            e.style.top = r.Y;
            e.style.width = r.W;
            e.style.height = r.H;
        }

        static Vector2 V(JigsawPoint p) => new Vector2(p.X, p.Y);

        Vector2 BoardOrigin => new Vector2(plan.Board.X, plan.Board.Y);

        /// <summary>A piece into the layer its state asks for, at its place (tray pieces: <see cref="PlaceTray"/> follows).</summary>
        void Put(JigsawPieceElement p)
        {
            int i = p.Piece.Index;
            var place = play.PlaceOf(i);
            var layer = place == JigsawPlace.Tray ? trayContent : place == JigsawPlace.Loose ? looseLayer : placedLayer;
            Motion.Stop(p, MoveChannel);
            if (p.parent != layer) layer.Add(p);
            p.SetScale(place == JigsawPlace.Tray ? plan.TrayScale : 1f);
            if (place == JigsawPlace.Tray) return;
            var centre = V(play.CentreOf(i, plan.Board.W, plan.Board.H));
            p.MoveTo(place == JigsawPlace.Loose ? centre + BoardOrigin : centre);
        }

        /// <summary>The tray's pieces in their slots; the ones that change their slot slide there.</summary>
        void PlaceTray(bool animate)
        {
            scroll = Mathf.Clamp(scroll, 0f, plan.MaxScroll(play.Tray.Count));
            ShowScroll();
            for (int slot = 0; slot < play.Tray.Count; slot++)
            {
                var p = pieces[play.Tray[slot]];
                var to = V(plan.SlotCentre(slot, play.Tray.Count));
                if ((to - p.Centre).sqrMagnitude < 0.01f) continue;
                Slide(p, to, animate && InView(to) ? AnimationConfig.JigsawSlide : 0);
            }
        }

        bool InView(Vector2 content)
        {
            float along = (plan.TrayAtSide ? content.y : content.x) - scroll;
            return along > -plan.SlotAlong && along < plan.TrayLength + plan.SlotAlong;
        }

        static void Slide(JigsawPieceElement p, Vector2 to, int ms)
        {
            var from = p.Centre;
            Motion.Tween(p, MoveChannel, AnimationConfig.ReduceMotion ? 0 : ms, t => p.MoveTo(Vector2.Lerp(from, to, t)));
        }

        void ShowScroll() =>
            trayContent.style.translate = plan.TrayAtSide ? new Translate(0f, -scroll) : new Translate(-scroll, 0f);

        /// <summary>
        /// The instruction on one line: its full size, or smaller when the screen is narrow. Its box has a fixed height and
        /// the page's width, so a new font size never changes the layout (no loop).
        /// </summary>
        void FitInstruction()
        {
            if (IsDestroyed || instruction.panel == null) return;
            float size = instruction.resolvedStyle.fontSize, room = page.contentRect.width;
            if (!(size > 0f) || !(room > 0f)) return;
            float width = instruction.MeasureTextSize(instruction.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
            if (!(width > 0f)) return;
            float fit = DifferenceLayout.InstructionFont * HomePills.FitScale(room, width * DifferenceLayout.InstructionFont / size);
            if (Mathf.Abs(fit - size) > 0.2f) instruction.style.fontSize = fit;
        }

        // ---- The finger: tap = turn, along the tray = scroll, else drag ----

        bool CanPlay => stage == Stage.Playing && !paused && play != null && pieces.Count > 0 && plan.Board.W > 0f;

        /// <summary>The piece under a point of the field: the loose ones (topmost first), then the tray's. -1 = none.</summary>
        int PieceAt(Vector2 at)
        {
            for (int k = play.Loose.Count - 1; k >= 0; k--)
            {
                int i = play.Loose[k];
                var d = at - pieces[i].Centre;
                bool sideways = play.TurnsOf(i) % 2 != 0;
                float w = Mathf.Max(JigsawLayout.SlotMin, sideways ? plan.CellH : plan.CellW);
                float h = Mathf.Max(JigsawLayout.SlotMin, sideways ? plan.CellW : plan.CellH);
                if (Mathf.Abs(d.x) <= w / 2f && Mathf.Abs(d.y) <= h / 2f) return i;
            }
            if (!InTray(at)) return -1;
            int slot = SlotUnder(at);
            return slot < play.Tray.Count ? play.Tray[slot] : -1;
        }

        bool InTray(Vector2 at) =>
            at.x >= plan.Tray.X && at.x <= plan.Tray.X + plan.Tray.W && at.y >= plan.Tray.Y && at.y <= plan.Tray.Y + plan.Tray.H;

        Vector2 ScrollOffset => plan.TrayAtSide ? new Vector2(0f, scroll) : new Vector2(scroll, 0f);

        /// <summary>A point of the field → in the tray's unscrolled content.</summary>
        Vector2 InContent(Vector2 at) => at - new Vector2(plan.Tray.X, plan.Tray.Y) + ScrollOffset;

        int SlotUnder(Vector2 at)
        {
            var p = InContent(at);
            return plan.SlotAt(p.x, p.y, play.Tray.Count);
        }

        void OnPointerDown(PointerDownEvent e)
        {
            if (!CanPlay || finger != Finger.None) return;
            Vector2 at = field.WorldToLocal(e.position);
            int piece = PieceAt(at);
            if (piece < 0 && !InTray(at)) return;
            StopRolling();
            finger = Finger.Pressed;
            held = piece;
            pointerId = e.pointerId;
            downAt = lastAt = at;
            lastMoved = Now();
            field.CapturePointer(pointerId);
            e.StopPropagation();
        }

        void OnPointerMove(PointerMoveEvent e)
        {
            if (finger == Finger.None || e.pointerId != pointerId) return;
            e.StopPropagation();
            Vector2 at = field.WorldToLocal(e.position);
            if (finger == Finger.Pressed)
            {
                var d = at - downAt;
                bool fromTray = held < 0 || play.PlaceOf(held) == JigsawPlace.Tray;
                float along = plan.TrayAtSide ? d.y : d.x, across = plan.TrayAtSide ? d.x : d.y;
                var gesture = JigsawLayout.Decide(along, across, fromTray && plan.MaxScroll(play.Tray.Count) > 0f);
                if (gesture == JigsawGesture.Wait) return;
                if (gesture == JigsawGesture.Drag && held >= 0) BeginDrag();
                else finger = Finger.Scrolling;
            }
            if (finger == Finger.Scrolling)
            {
                double now = Now();
                float step = plan.TrayAtSide ? lastAt.y - at.y : lastAt.x - at.x;
                speed = Mathf.Lerp(speed, step / Mathf.Max(0.004f, (float)(now - lastMoved)), 0.5f);
                lastMoved = now;
                ScrollBy(step);
            }
            else if (finger == Finger.Dragging) MoveDrag(at);
            lastAt = at;
        }

        void OnPointerUp(PointerUpEvent e)
        {
            if (finger == Finger.None || e.pointerId != pointerId) return;
            e.StopPropagation();
            var was = finger;
            int piece = held;
            ReleaseFinger();
            switch (was)
            {
                case Finger.Pressed:
                    if (piece >= 0 && CanPlay) TurnPiece(piece);
                    break;
                case Finger.Scrolling:
                    if (Now() - lastMoved < SwipeMaxAge) Roll();
                    break;
                case Finger.Dragging:
                    if (CanPlay) DropPiece(piece);
                    else PutBack(piece);
                    break;
            }
        }

        /// <summary>The finger was taken away (pause, another app, a new layout): a dragged piece goes back, no move counts.</summary>
        void CancelFinger()
        {
            if (finger == Finger.None) return;
            bool dragging = finger == Finger.Dragging;
            int piece = held;
            ReleaseFinger();
            if (dragging) PutBack(piece);
        }

        void ReleaseFinger()
        {
            int id = pointerId;
            finger = Finger.None;   // first: releasing the pointer calls CancelFinger again, which then does nothing
            pointerId = -1;
            held = -1;
            if (id >= 0 && field.HasPointerCapture(id)) field.ReleasePointer(id);
        }

        void PutBack(int piece)
        {
            if (play == null || piece < 0 || piece >= pieces.Count) return;
            Put(pieces[piece]);
            if (play.PlaceOf(piece) == JigsawPlace.Tray) PlaceTray(animate: false);
        }

        /// <summary>The piece comes out of the tray at its full size (its slot stays free until it is let go), above all others.</summary>
        void BeginDrag()
        {
            finger = Finger.Dragging;
            var p = pieces[held];
            bool fromTray = play.PlaceOf(held) == JigsawPlace.Tray;
            Motion.Stop(p, MoveChannel);
            var centre = p.Centre;
            if (fromTray)
            {
                centre += new Vector2(plan.Tray.X, plan.Tray.Y) - ScrollOffset;
                looseLayer.Add(p);
                p.SetScale(1f);
            }
            else p.BringToFront();
            grab = (centre - downAt) / (fromTray ? Mathf.Max(0.1f, plan.TrayScale) : 1f);
            // Held somewhere on the piece, never beside it (a small piece has a bigger tap area).
            grab = new Vector2(Mathf.Clamp(grab.x, -plan.CellW / 2f, plan.CellW / 2f), Mathf.Clamp(grab.y, -plan.CellH / 2f, plan.CellH / 2f));
            grab.y -= JigsawRules.Lift(plan.CellW, plan.CellH);
        }

        void MoveDrag(Vector2 at)
        {
            var c = at + grab;
            pieces[held].MoveTo(new Vector2(Mathf.Clamp(c.x, 0f, plan.FieldW), Mathf.Clamp(c.y, 0f, plan.FieldH)));
        }

        void DropPiece(int piece)
        {
            var p = pieces[piece];
            var from = p.Centre;
            var onBoard = from - BoardOrigin;
            var drop = play.Drop(piece, onBoard.x, onBoard.y, plan.Board.W, plan.Board.H, SlotUnder(from));
            if (drop == JigsawDrop.Locked) Lock(p, onBoard);
            else
            {
                Put(p);
                if (drop == JigsawDrop.Loose) p.BringToFront();
                else p.MoveTo(InContent(from));   // slides into its slot from where it was let go
            }
            PlaceTray(animate: true);
        }

        /// <summary>A quarter turn (rotation puzzles only); a loose piece that now fits locks.</summary>
        void TurnPiece(int piece)
        {
            var drop = play.Turn(piece, plan.Board.W, plan.Board.H);
            if (drop == JigsawDrop.None) return;
            var p = pieces[piece];
            if (drop == JigsawDrop.Locked) Lock(p, p.Centre - BoardOrigin);   // plays its own sound
            else App.PlaySound(SoundEffect.Tap);
            float from = p.Degrees, to = p.TargetDegrees + 90f;
            p.TargetDegrees = to;
            Motion.Tween(p, TurnChannel, AnimationConfig.ReduceMotion ? 0 : AnimationConfig.JigsawTurn, t => p.SetAngle(Mathf.Lerp(from, to, t)));
        }

        /// <summary>The piece slides the last bit into its place and stays there, under the loose ones.</summary>
        void Lock(JigsawPieceElement p, Vector2 onBoard)
        {
            if (hinted == p.Piece.Index) EndHint();
            Put(p);
            var target = p.Centre;
            p.MoveTo(onBoard);
            Slide(p, target, AnimationConfig.JigsawSnap);
            App.PlaySound(SoundEffect.Tap);
            ShowProgress();
            if (play.AllPlaced) Finish();
        }

        // ---- The tray's scrolling ----

        /// <summary>False when nothing moved (at either end).</summary>
        bool ScrollBy(float dp)
        {
            float before = scroll;
            scroll = Mathf.Clamp(scroll + dp, 0f, plan.MaxScroll(play.Tray.Count));
            if (Mathf.Approximately(before, scroll)) return false;
            ShowScroll();
            return true;
        }

        void OnWheel(WheelEvent e)
        {
            if (!CanPlay || finger != Finger.None) return;
            StopRolling();
            ScrollBy((Mathf.Abs(e.delta.y) >= Mathf.Abs(e.delta.x) ? e.delta.y : e.delta.x) * 20f);
            e.StopPropagation();
        }

        /// <summary>The tray rolls out after a swipe (reduce motion: it stops with the finger).</summary>
        void Roll()
        {
            if (AnimationConfig.ReduceMotion) return;
            roll ??= Root.schedule.Execute(RollStep).Every(AnimationConfig.JigsawScrollTick);
            roll.Resume();
        }

        void RollStep()
        {
            speed *= AnimationConfig.JigsawScrollFriction;
            if (!CanPlay || Mathf.Abs(speed) < 20f || !ScrollBy(speed * AnimationConfig.JigsawScrollTick / 1000f)) StopRolling();
        }

        void StopRolling()
        {
            roll?.Pause();
            speed = 0f;
        }

        // ---- Hint, the faint picture ----

        /// <summary>Where one piece belongs: a glowing outline on the board and around the piece, 3 s. Nothing while one shows.</summary>
        void Hint()
        {
            if (!CanPlay || hinted >= 0 || finger != Finger.None) return;
            StopRolling();
            // The first piece the player sees in the tray (one that is cut off by a quarter at most).
            int slot = Mathf.CeilToInt(scroll / plan.SlotAlong - 0.25f) * plan.Lanes;
            int piece = play.Hint(slot);
            if (piece < 0) return;
            hinted = piece;
            hintOnPiece = pieces[piece].ShowGlow(true);
            hintOnBoard = new JigsawOutline(play.Cut.Pieces[piece]);
            hintOnBoard.Resize(plan.Board.H, new Vector2(plan.CellW, plan.CellH) / 2f);
            var at = BoardOrigin + V(play.TargetOf(piece, plan.Board.W, plan.Board.H));
            hintOnBoard.style.translate = new Translate(at.x - plan.CellW / 2f, at.y - plan.CellH / 2f);
            hintLayer.Add(hintOnBoard);
            hintStarted = Now();
            StepHint();
            hintAnimation = Root.schedule.Execute(StepHint).Every(AnimationConfig.DifferenceHintTick);
        }

        void StepHint()
        {
            if (hinted < 0) return;
            var (scale, opacity) = GuessDifferenceScreen.HintPulse((Now() - hintStarted) * 1000.0, AnimationConfig.ReduceMotion);
            if (opacity <= 0f)
            {
                EndHint();
                return;
            }
            hintOnBoard.style.scale = new Scale(new Vector2(scale, scale));
            hintOnBoard.style.opacity = opacity;
            hintOnPiece.style.opacity = opacity;
        }

        void EndHint()
        {
            hintAnimation?.Pause();
            hintAnimation = null;
            hintOnBoard?.RemoveFromHierarchy();
            if (hinted >= 0 && hinted < pieces.Count) pieces[hinted].ShowGlow(false);
            hintOnBoard = hintOnPiece = null;
            hinted = -1;
        }

        void ShowGhost(bool on)
        {
            ghostOn = on;
            Show(ghost, on);
            ghostButton.EnableInClassList(ToolOffClass, !on);
        }

        void ShowProgress() => SetText(progress, "puzzle.jg_placed", play.PlacedCount, play.Count);

        // ---- Time, pause ----

        void Tick()
        {
            if (clock == null) return;
            timer.text = PuzzleRules.Time(clock.Seconds);
        }

        void Pause()
        {
            if (stage != Stage.Playing || paused) return;
            CancelFinger();
            StopRolling();
            paused = true;
            clock.Pause();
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
            if (stage != Stage.Playing) return;
            SetStage(Stage.Finishing);
            EndHint();
            SetText(progress, "puzzle.jg_well_done");
            Motion.Celebrate(board);
            Root.schedule.Execute(SendWhenReady).ExecuteLater(AnimationConfig.JigsawFinishPause);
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
            if (!play.EnoughMoves) Debug.LogWarning("Jigsaw: too few moves were counted");   // never: every piece was dropped once
            try
            {
                var result = await App.Puzzles.Complete(profileId, play.Session.sessionId, play.ToRequest(seconds));
                if (!IsDestroyed) ShowResult(result, seconds);
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"Jigsaw: complete failed ({e.Status} {e.Code})");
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
                messageText.text = Loc.Get(PuzzleErrors.KeyFor(problem)) + "\n" + Loc.Get("puzzle.jg_progress_kept");
                return;
            }
            switch (problem)
            {
                case PuzzleProblem.TooFast:   // the session stays open: wait for the server's minimum, then send again
                    serverMinSeconds = minSeconds ?? serverMinSeconds;
                    App.Shell.Toast(Loc.Get("puzzle.jg_too_fast"));
                    if (++tooFastTries > MaxTooFastRetries)
                    {
                        ShowMessage(Stage.Unsent, "puzzle.send_failed_title", "puzzle.jg_too_fast", "common.try_again", Complete);
                        return;
                    }
                    if (shown) clock.Resume();
                    Root.schedule.Execute(SendWhenReady).ExecuteLater(ReadyCheckMs);
                    break;
                case PuzzleProblem.AlreadyCompleted: ShowResult(null, seconds); break;   // an earlier try did arrive
                case PuzzleProblem.TimesUp: TimesUp(); break;
                case PuzzleProblem.NotAvailable: NotAvailable(); break;
                case PuzzleProblem.ChooseProfile: PuzzlesScreen.ChooseProfile(App); break;
                default:   // also TooFewMoves (should not happen): every piece is locked, so only a new start helps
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
            if (to != Stage.Playing && to != Stage.Finishing) clock?.Pause();
            Show(loading, to == Stage.Loading);
            Show(game, to == Stage.Playing || to == Stage.Finishing);
            Show(message, to == Stage.Unsent || to == Stage.Ended);
            Show(pauseButton, to == Stage.Playing);
            Show(timer, to == Stage.Playing || to == Stage.Finishing);
            hintButton.SetEnabled(to == Stage.Playing);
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
            bool leave = await App.Shell.Confirm(Loc.Get("puzzle.exit_title"), Loc.Get("puzzle.jg_exit_message"),
                Loc.Get("puzzle.exit_confirm"), Loc.Get("puzzle.exit_stay"));
            if (leave && !IsDestroyed) App.Screens.PopWithoutAsking(this);
        }

        static void Show(VisualElement e, bool show) => e.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
