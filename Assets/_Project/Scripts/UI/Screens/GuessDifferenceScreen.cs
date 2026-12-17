using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Guess the Difference (Milestone 3, contract 6.6: progress dots, Hint, Pause): POST /puzzles/{id}/start gives
    /// pictures A and B and how many differences there are (never where). Both pictures are downloaded before the timer
    /// starts (the loading shows). A tap on EITHER picture sends POST /puzzle-sessions/{id}/tap with x, y in 0..1 of that
    /// picture (<see cref="DifferenceRules.ToPicture"/>; bars beside a letterboxed picture are ignored); only one request
    /// at a time. Hit → a green ring on BOTH pictures (where the finger was, or on the hint's area when this difference
    /// was hinted) with a small pop + sound, the next progress dot fills. Miss → a small red X that fades and a gentle
    /// shake (no penalty shown). Already found → nothing. Hint → POST …/hint, then on both pictures a thick pulsing ring
    /// around its area (orange outer + white inner line, outline only, never over the object) with the rest of the picture
    /// dimmed, 3 pulses over 3 s, "Look here!" above the Hint button; Hint does nothing while one shows.
    /// 409 TOO_MANY_WRONG_TAPS → "Too many guesses! Let's try again" + Play again. When every difference is found: a
    /// celebration, the wait until the minimum time (differences × 4 s, or the server's details.minSeconds), one POST
    /// complete { durationSeconds, hintsUsed } → <see cref="PuzzleResultScreen"/>. The app never computes Sparks. Errors as
    /// in <see cref="WordSearchScreen"/>.
    /// </summary>
    public sealed class GuessDifferenceScreen : AppScreen
    {
        public const string RingClass = "gd-ring", HintClass = "gd-hint", HintWhiteClass = "gd-hint__white", HintDimClass = "gd-hint-dim",
            MissClass = "gd-miss", MissBarClass = "gd-miss__bar",
            MissBarBackClass = "gd-miss__bar--back", DotClass = "gd-dot", DotFilledClass = "gd-dot--filled",
            FrameClass = "gd-picture__frame", MarksClass = "gd-picture__marks", SideBySideClass = "gd__pictures--side";

        const int ReadyCheckMs = 250;          // how often the finish checks whether the minimum time is reached
        const int MaxTooFastRetries = 3;       // then "Try again" by hand
        const int DownloadTimeoutSeconds = 30;
        const float MissSize = 24f;            // .gd-miss

        enum Stage { Loading, Playing, Finishing, Unsent, Ended }   // Unsent: every difference found, complete failed

        readonly PuzzleItem item;
        readonly string ageGroup;
        readonly List<VisualElement> dots = new List<VisualElement>();
        readonly List<Texture2D> textures = new List<Texture2D>();
        readonly List<VisualElement> hintRings = new List<VisualElement>();   // both pictures: the rings (pulse + fade) …
        readonly List<VisualElement> hintDims = new List<VisualElement>();    // … and the dimming covers (fade)
        VisualElement hintToast;
        IVisualElementScheduledItem hintAnimation;
        double hintStarted;
        int hintIndex = -1;
        bool hintShowing;
        VisualElement page, loading, message, game, pictures, pictureA, pictureB, marksA, marksB, dotRow, pauseOverlay;
        Label title, panelTitle, instruction, timer, progress, messageTitle, messageText;
        Button pauseButton, hintButton, messageButton;
        Action messageAction;
        IVisualElementScheduledItem ticker;
        IDisposable wait;
        DifferenceGame play;
        PlayClock clock;
        Stage stage = Stage.Loading;
        Vector2 pageSize = new Vector2(-1f, -1f);
        DifferenceLayout.Plan plan;
        int tooFastTries, attempt;   // attempt: a new start makes older answers worthless
        int? serverMinSeconds;
        long profileId;   // who plays: the balance in the answer is theirs
        bool busy, paused, shown;

        public GuessDifferenceScreen(PuzzleItem item, string ageGroup)
        {
            this.item = item;
            this.ageGroup = ageGroup;
        }

        protected override string UxmlPath => "Screens/GuessDifference";

        protected override ScreenLook Look => ScreenLook.Navy;

        /// <summary>The Pause button takes the back arrow's place; Back opens the pause menu.</summary>
        public override bool AutoBackArrow => false;

        protected override void OnCreate()
        {
            page = Q<VisualElement>("page");
            loading = Q<VisualElement>("loading");
            message = Q<VisualElement>("message");
            game = Q<VisualElement>("game");
            pictures = Q<VisualElement>("pictures");
            pictureA = Q<VisualElement>("picture-a");
            pictureB = Q<VisualElement>("picture-b");
            dotRow = Q<VisualElement>("dots");
            pauseOverlay = Q<VisualElement>("pause-overlay");
            title = Q<Label>("puzzle-title");
            panelTitle = Q<Label>("panel-title");
            instruction = Q<Label>("instruction");
            instruction.RegisterCallback<GeometryChangedEvent>(_ => FitInstruction());   // once it is laid out its text can be measured
            timer = Q<Label>("timer");
            progress = Q<Label>("progress");
            messageTitle = Q<Label>("message-title");
            messageText = Q<Label>("message-text");
            panelTitle.text = PuzzleRules.Title(item, App.Settings.ContentLanguage);
            SetText(title, PuzzleRules.TypeKey(PuzzleTypes.GuessDifference));
            ShowDifficulty();
            Q<VisualElement>("pause-icon").Add(new WordSearchGlyph(WordSearchGlyph.Kind.Pause));
            Q<VisualElement>("hint-icon").Add(new WordSearchGlyph(WordSearchGlyph.Kind.Bulb));
            pauseButton = OnClick("pause-button", Pause);
            pauseButton.tooltip = Loc.Get("puzzle.pause");
            hintButton = OnClick("hint-button", Hint);
            hintToast = Q<VisualElement>("hint-toast");
            OnClick("resume-button", Resume);
            OnClick("exit-button", AskToLeave);
            messageButton = OnClick("message-button", () => messageAction?.Invoke());
            OnClick("message-back", () => App.Screens.PopWithoutAsking(this));

            marksA = AddLayers(pictureA);
            marksB = AddLayers(pictureB);
            pictureA.RegisterCallback<PointerDownEvent>(e => OnPictureDown(pictureA, e));
            pictureB.RegisterCallback<PointerDownEvent>(e => OnPictureDown(pictureB, e));
            ShowPictureTooltips();

            // Only the page's size matters (it comes from the screen); the pictures' sizes set from it never change it,
            // so this never loops (0.5 dp tolerance).
            page.RegisterCallback<GeometryChangedEvent>(_ => ApplyLayout());
            Application.focusChanged += OnFocusChanged;
            StartPuzzle();
        }

        /// <summary>The marks layer and the gold frame over a picture: absolute, never taking a tap.</summary>
        static VisualElement AddLayers(VisualElement picture)
        {
            var marks = new VisualElement { pickingMode = PickingMode.Ignore };
            marks.AddToClassList(MarksClass);
            picture.Add(marks);
            var frame = new VisualElement { pickingMode = PickingMode.Ignore };
            frame.AddToClassList(FrameClass);
            picture.Add(frame);
            return marks;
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
            EndHint();
            EndWait();
            App.Audio?.StopGameMusic();
            ReleasePictures();
        }

        protected override void RefreshLanguage()
        {
            SetText(title, PuzzleRules.TypeKey(PuzzleTypes.GuessDifference));
            ShowDifficulty();
            pauseButton.tooltip = Loc.Get("puzzle.pause");
            ShowPictureTooltips();
            instruction.schedule.Execute(FitInstruction);   // the new language has another width
            if (play != null) ShowProgress();
        }

        void ShowPictureTooltips()
        {
            pictureA.tooltip = Loc.Get("puzzle.gd_picture_a");
            pictureB.tooltip = Loc.Get("puzzle.gd_picture_b");
        }

        /// <summary>The pills above the title: the started puzzle's difficulty, until then (or without one) the hub's; today's Featured.</summary>
        void ShowDifficulty()
        {
            var started = play?.Session?.puzzle;
            DifficultyPill.ShowInHeading(Q<VisualElement>("heading"), started?.difficulty ?? item.difficulty,
                PuzzleRules.ShowsFeatured(item, started), item.bonusSparks);
        }

        static double Now() => Time.realtimeSinceStartupAsDouble;

        // ---- Start: the session, then both pictures (the timer starts only when both are shown) ----

        async void StartPuzzle()
        {
            if (busy || App.Puzzles == null) return;
            busy = true;
            int mine = ++attempt;
            play = null;
            paused = false;
            serverMinSeconds = null;
            tooFastTries = 0;
            clock = new PlayClock(Now);
            Show(pauseOverlay, false);
            ClearMarks();
            ReleasePictures();
            SetStage(Stage.Loading);
            profileId = App.Settings.ActiveProfile?.id ?? 0;
            try
            {
                var session = await App.Puzzles.Start(item.id);
                if (IsDestroyed || mine != attempt) return;
                play = new DifferenceGame(session);
                ShowDifficulty();
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"Guess the Difference: start failed ({e.Status} {e.Code})");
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
            if (!IsDestroyed && play != null && mine == attempt) LoadPictures();
        }

        /// <summary>Downloads A and B (in parallel); a failure offers Try again (the session stays: only the pictures load again).</summary>
        async void LoadPictures()
        {
            if (play == null || busy) return;
            busy = true;
            int mine = attempt;
            SetStage(Stage.Loading);
            ReleasePictures();
            var c = play.Session.content;
            var ta = Download(c.imageA.url);
            var tb = Download(c.imageB.url);
            try { await Task.WhenAll(ta, tb); }
            catch (Exception e)
            {
                Debug.LogWarning("Guess the Difference: picture download failed (" + e.GetType().Name + ")");
            }
            finally { busy = false; }
            // a picture that did load is kept in the list (and destroyed with it) even when the other one failed
            var a = ta.Status == TaskStatus.RanToCompletion ? ta.Result : null;
            var b = tb.Status == TaskStatus.RanToCompletion ? tb.Result : null;
            if (a != null) textures.Add(a);
            if (b != null) textures.Add(b);
            if (IsDestroyed || mine != attempt) { ReleasePictures(); return; }
            if (a == null || b == null)
            {
                ReleasePictures();
                ShowMessage(Stage.Ended, "puzzle.error_title", "puzzle.gd_pictures_failed", "common.try_again", LoadPictures);
                return;
            }
            pictureA.style.backgroundImage = new StyleBackground(a);
            pictureB.style.backgroundImage = new StyleBackground(b);
            BuildDots();
            ShowProgress();
            SetStage(Stage.Playing);
            pageSize = new Vector2(-1f, -1f);   // the aspect is known now: lay the pictures out again
            ApplyLayout();
            if (shown) clock.Resume();
            Tick();
        }

        /// <summary>A picture into memory (public URL; its file name is its hash; the Jigsaw's too). Null when it cannot be loaded.</summary>
        internal static async Task<Texture2D> Download(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return null;
            using (var request = UnityWebRequest.Get(url))
            {
                request.timeout = DownloadTimeoutSeconds;
                await request.SendWebRequest().AsTask();
                if (request.result != UnityWebRequest.Result.Success) return null;
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                if (tex.LoadImage(request.downloadHandler.data, true)) return tex;
                UnityEngine.Object.Destroy(tex);
                return null;
            }
        }

        void ReleasePictures()
        {
            if (pictureA != null) pictureA.style.backgroundImage = StyleKeyword.Null;
            if (pictureB != null) pictureB.style.backgroundImage = StyleKeyword.Null;
            foreach (var t in textures)
                if (t != null) UnityEngine.Object.Destroy(t);
            textures.Clear();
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
            if (float.IsNaN(size.x) || float.IsNaN(size.y) || size.x <= 0 || size.y <= 0) return;
            if (Mathf.Abs(size.x - pageSize.x) < 0.5f && Mathf.Abs(size.y - pageSize.y) < 0.5f) return;
            pageSize = size;
            plan = DifferenceLayout.For(size.x, size.y, play?.Aspect ?? 1f);
            pictures.EnableInClassList(SideBySideClass, plan.SideBySide);
            EndHint();   // its circles were placed for the old size
            foreach (var p in new[] { pictureA, pictureB })
            {
                p.style.width = plan.PictureW;
                p.style.height = plan.PictureH;
            }
            PlaceMarks();
        }

        /// <summary>
        /// The instruction on one line: its full size, or smaller when the screen is narrow (English at 360 dp). Its box
        /// has a fixed height and the page's width, so a new font size never changes the layout (no loop).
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

        /// <summary>Where the picture is drawn in its box (the box has the picture's shape, so normally the whole box).</summary>
        PictureRect DrawnRect => DifferenceRules.Fit(plan.PictureW, plan.PictureH, play?.Aspect ?? 1f);

        // ---- Taps ----

        bool CanPlay => stage == Stage.Playing && !paused && play != null && plan.PictureW > 0f;

        void OnPictureDown(VisualElement picture, PointerDownEvent e)
        {
            if (!CanPlay) return;
            var local = picture.WorldToLocal(e.position);
            var box = picture.layout.size;
            if (!DifferenceRules.ToPicture(local.x, local.y, box.x, box.y, play.Aspect, out float x, out float y)) return;   // on a bar
            e.StopPropagation();
            if (!play.TryBegin()) return;   // one request at a time: this tap is ignored
            SendTap(picture, x, y);
        }

        async void SendTap(VisualElement picture, float x, float y)
        {
            var game = play;
            DifferenceTapResult result = null;
            PuzzleProblem? problem = null;
            try
            {
                result = await App.Puzzles.Tap(game.Session.sessionId, x, y);
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"Guess the Difference: tap failed ({e.Status} {e.Code})");
                problem = PuzzleErrors.Of(e);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                problem = PuzzleProblem.Other;
            }
            finally { game.End(); }
            if (IsDestroyed || game != play) return;   // a new start: this answer no longer counts
            if (problem != null)
            {
                RequestFailed(problem.Value);
                return;
            }
            switch (game.Apply(result, x, y))
            {
                case TapOutcome.Found:
                    var mark = game.Marks[game.Marks.Count - 1];
                    if (hintShowing && mark.Index == hintIndex) EndHint();   // the hinted difference is found: its ring replaces the hint
                    ShowRing(mark, pop: true);
                    App.PlaySound(SoundEffect.Reward);
                    ShowProgress();
                    if (game.AllFound) Finish();
                    break;
                case TapOutcome.Miss:
                    ShowMiss(picture, x, y);
                    Motion.GentleShake(picture);
                    if (game.AllFound) Finish();   // the server's count says so (e.g. found on another try)
                    break;
                default:
                    if (game.AllFound) Finish();   // already found: nothing to show
                    break;
            }
        }

        /// <summary>A tap or hint failed. Network / 429 / 5xx: a toast, the player taps again. Others end or move on.</summary>
        void RequestFailed(PuzzleProblem problem)
        {
            switch (problem)
            {
                case PuzzleProblem.TooManyWrongTaps:
                    ShowMessage(Stage.Ended, "puzzle.gd_too_many", "puzzle.gd_too_many_note", "puzzle.play_again", StartPuzzle);
                    break;
                case PuzzleProblem.TimesUp: TimesUp(); break;
                case PuzzleProblem.AlreadyCompleted: ShowResult(null, clock?.Seconds ?? 0); break;
                case PuzzleProblem.ChooseProfile: PuzzlesScreen.ChooseProfile(App); break;
                case PuzzleProblem.NotAvailable: NotAvailable(); break;
                case PuzzleProblem.AllFound:
                    play?.MarkAllFound();
                    ShowProgress();
                    if (stage == Stage.Playing) Finish();
                    break;
                default:
                    App.Shell.Toast(Loc.Get(PuzzleErrors.KeyFor(problem)));
                    break;
            }
        }

        // ---- Marks: rings (both pictures), the hint glow (both), a miss (the tapped one) ----

        void ClearMarks()
        {
            EndHint();
            marksA?.Clear();
            marksB?.Clear();
        }

        /// <summary>Every found ring again at the current picture size (after a layout change).</summary>
        void PlaceMarks()
        {
            foreach (var ring in marksA.Query(className: RingClass).ToList()) ring.RemoveFromHierarchy();
            foreach (var ring in marksB.Query(className: RingClass).ToList()) ring.RemoveFromHierarchy();
            if (play == null) return;
            foreach (var m in play.Marks) ShowRing(m, pop: false);
        }

        void ShowRing(DifferenceMark m, bool pop)
        {
            var rect = DrawnRect;
            if (rect.W <= 0f) return;
            foreach (var layer in new[] { marksA, marksB })
            {
                var ring = Circle(RingClass, m.X, m.Y, DifferenceRules.RingRadius(m.R, rect), rect);
                layer.Add(ring);
                if (pop) Motion.PopIn(ring);
            }
        }

        static VisualElement Circle(string className, float x, float y, float radius, PictureRect rect)
        {
            var (cx, cy) = DifferenceRules.FromPicture(x, y, rect);
            var c = new VisualElement { pickingMode = PickingMode.Ignore };
            c.AddToClassList(className);
            c.style.left = cx - radius;
            c.style.top = cy - radius;
            c.style.width = radius * 2f;
            c.style.height = radius * 2f;
            return c;
        }

        void ShowMiss(VisualElement picture, float x, float y)
        {
            var rect = DrawnRect;
            if (rect.W <= 0f) return;
            var (cx, cy) = DifferenceRules.FromPicture(x, y, rect);
            var miss = new VisualElement { pickingMode = PickingMode.Ignore };
            miss.AddToClassList(MissClass);
            miss.style.left = cx - MissSize / 2f;
            miss.style.top = cy - MissSize / 2f;
            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            bar.AddToClassList(MissBarClass);
            var back = new VisualElement { pickingMode = PickingMode.Ignore };
            back.AddToClassList(MissBarClass);
            back.AddToClassList(MissBarBackClass);
            miss.Add(bar);
            miss.Add(back);
            (picture == pictureA ? marksA : marksB).Add(miss);
            miss.schedule.Execute(() => Motion.FadeOut(miss, AnimationConfig.DifferenceMissFade, miss.RemoveFromHierarchy))
                .ExecuteLater(AnimationConfig.DifferenceMissHold);
        }

        // ---- Hint ----

        /// <summary>Hint does nothing while a hint shows (no extra hint is asked for) or while a request is on its way.</summary>
        async void Hint()
        {
            if (!CanPlay || hintShowing || !play.TryBegin()) return;
            var game = play;
            DifferenceHint hint = null;
            PuzzleProblem? problem = null;
            try
            {
                hint = await App.Puzzles.Hint(game.Session.sessionId);
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"Guess the Difference: hint failed ({e.Status} {e.Code})");
                problem = PuzzleErrors.Of(e);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                problem = PuzzleProblem.Other;
            }
            finally { game.End(); }
            if (IsDestroyed || game != play) return;
            if (problem != null)
            {
                RequestFailed(problem.Value);
                return;
            }
            game.Remember(hint);
            ShowProgress();
            if (stage == Stage.Playing) ShowHint(hint);
        }

        /// <summary>
        /// The hint on both pictures (client, 14 Dec 2026: visible on any colour): the dimming cover with a hole at the hint,
        /// then the ring (orange outer line around a white inner line, outline only, just outside the difference so the
        /// object stays visible). 3 pulses, then a fade (<see cref="HintPulse"/>); a small sound; "Look here!" above Hint.
        /// </summary>
        void ShowHint(DifferenceHint h)
        {
            EndHint();
            var rect = DrawnRect;
            if (rect.W <= 0f || h == null) return;
            var g = DifferenceRules.Hint(h.r, rect);
            foreach (var layer in new[] { marksA, marksB })
            {
                var dim = Circle(HintDimClass, h.x, h.y, g.DimRadius, rect);
                dim.style.borderTopWidth = dim.style.borderRightWidth = dim.style.borderBottomWidth = dim.style.borderLeftWidth = g.DimBorder;
                layer.Add(dim);
                hintDims.Add(dim);
                var ring = Circle(HintClass, h.x, h.y, g.Orange, rect);   // the orange line is its border (.gd-hint)
                var white = new VisualElement { pickingMode = PickingMode.Ignore };
                white.AddToClassList(HintWhiteClass);   // fills the ring's inside: its border is the white line
                ring.Add(white);
                layer.Add(ring);
                hintRings.Add(ring);
            }
            hintIndex = h.index;
            hintShowing = true;
            Show(hintToast, true);
            App.PlaySound(SoundEffect.Tap);
            hintStarted = Now();
            StepHint();
            hintAnimation = Root.schedule.Execute(StepHint).Every(AnimationConfig.DifferenceHintTick);
        }

        void StepHint()
        {
            if (!hintShowing) return;
            var (scale, opacity) = HintPulse((Now() - hintStarted) * 1000.0, AnimationConfig.ReduceMotion);
            if (opacity <= 0f)
            {
                EndHint();
                return;
            }
            foreach (var ring in hintRings)
            {
                ring.style.scale = new Scale(new Vector3(scale, scale, 1f));
                ring.style.opacity = opacity;
            }
            foreach (var dim in hintDims) dim.style.opacity = opacity;
            hintToast.style.opacity = opacity;
        }

        /// <summary>Removes the hint from both pictures (finished, found, a new layout, finish, leaving).</summary>
        void EndHint()
        {
            hintAnimation?.Pause();
            hintAnimation = null;
            foreach (var e in hintRings) e.RemoveFromHierarchy();
            foreach (var e in hintDims) e.RemoveFromHierarchy();
            hintRings.Clear();
            hintDims.Clear();
            hintIndex = -1;
            hintShowing = false;
            if (hintToast != null)
            {
                Show(hintToast, false);
                hintToast.style.opacity = StyleKeyword.Null;
            }
        }

        /// <summary>
        /// The hint at <paramref name="ms"/> after it appeared: 3 pulses (the ring grows by DifferenceHintGrow and back,
        /// fully bright), then a fade to 0 at DifferenceHintGlow (3 s). Reduce motion: no growing, the same fade.
        /// Returns the ring's scale and the opacity of the ring, the dimming and "Look here!".
        /// </summary>
        public static (float scale, float opacity) HintPulse(double ms, bool reduceMotion)
        {
            const int pulses = AnimationConfig.DifferenceHintPulses * AnimationConfig.DifferenceHintPulse;
            if (ms < 0) ms = 0;
            if (ms >= AnimationConfig.DifferenceHintGlow) return (1f, 0f);
            if (ms >= pulses) return (1f, 1f - (float)((ms - pulses) / AnimationConfig.DifferenceHintFade));
            if (reduceMotion) return (1f, 1f);
            double phase = (ms % AnimationConfig.DifferenceHintPulse) / AnimationConfig.DifferenceHintPulse;
            return (1f + AnimationConfig.DifferenceHintGrow * (float)Math.Sin(Math.PI * phase), 1f);
        }

        // ---- Progress ----

        void BuildDots()
        {
            dotRow.Clear();
            dots.Clear();
            for (int i = 0; i < play.Total; i++)
            {
                var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                dot.AddToClassList(DotClass);
                dotRow.Add(dot);
                dots.Add(dot);
            }
        }

        void ShowProgress()
        {
            if (play == null) return;
            if (dots.Count != play.Total) BuildDots();
            var filled = play.Dots();
            for (int i = 0; i < dots.Count; i++)
            {
                bool was = dots[i].ClassListContains(DotFilledClass);
                dots[i].EnableInClassList(DotFilledClass, filled[i]);
                if (filled[i] && !was) Motion.Bloom(dots[i]);
            }
            SetText(progress, "puzzle.gd_found", play.FoundCount, play.Total);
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
            SetText(progress, "puzzle.gd_well_done");
            Motion.Celebrate(pictures);
            Root.schedule.Execute(SendWhenReady).ExecuteLater(AnimationConfig.DifferenceFinishPause);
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
                if (!e.IsNetwork) Debug.LogWarning($"Guess the Difference: complete failed ({e.Status} {e.Code})");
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
                messageText.text = Loc.Get(PuzzleErrors.KeyFor(problem)) + "\n" + Loc.Get("puzzle.gd_progress_kept");
                return;
            }
            switch (problem)
            {
                case PuzzleProblem.TooFast:   // the session stays open: wait for the server's minimum, then send again
                    serverMinSeconds = minSeconds ?? serverMinSeconds;
                    App.Shell.Toast(Loc.Get("puzzle.gd_too_fast"));
                    if (++tooFastTries > MaxTooFastRetries)
                    {
                        ShowMessage(Stage.Unsent, "puzzle.send_failed_title", "puzzle.gd_too_fast", "common.try_again", Complete);
                        return;
                    }
                    if (shown) clock.Resume();
                    Root.schedule.Execute(SendWhenReady).ExecuteLater(ReadyCheckMs);
                    break;
                case PuzzleProblem.NotComplete:   // should not happen: every count came from the server; start afresh
                    Debug.LogWarning("Guess the Difference: the server has not recorded every difference");
                    ShowMessage(Stage.Ended, "puzzle.error_title", "puzzle.keep_playing", "puzzle.play_again", StartPuzzle);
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
            bool leave = await App.Shell.Confirm(Loc.Get("puzzle.exit_title"), Loc.Get("puzzle.gd_exit_message"),
                Loc.Get("puzzle.exit_confirm"), Loc.Get("puzzle.exit_stay"));
            if (leave && !IsDestroyed) App.Screens.PopWithoutAsking(this);
        }

        static void Show(VisualElement e, bool show) => e.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
