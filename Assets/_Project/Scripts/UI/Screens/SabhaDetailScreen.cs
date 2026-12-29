using System;
using System.Collections.Generic;
using System.Linq;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// One Sabha (Learn part 2, 24 Dec 2026; from the server since 26 Dec 2026, GET /learn/sabhas/{id} through
    /// <see cref="SabhaService.LoadSabha"/>): on the Learn purple with its header ("Sabha 3" + title), the description,
    /// then the blocks in order — text (paragraphs that wrap, roomy spacing for Gujarati), image (full width, rounded,
    /// optional caption; a placeholder until the picture is loaded and cached), audio (one row: play / pause, bar, time,
    /// "Loading audio…" while it downloads, an error or "needs the internet" with Try again; ONE audio at a time through
    /// the app's AudioManager, stopped when the page is left, paused in the background), video link (a card that opens the
    /// link outside the app, "Opens YouTube" / "Opens Vimeo"; a grown-up first in Explore / for a child), PDF (a card that
    /// opens our PDF reader, the Gujarati file in Gujarati when there is one) — and "Take the quiz" only when the server
    /// sent an active quiz group. The Sabha opened last is saved on the device: offline it shows with the Offline note.
    /// Titles and blocks follow the content language (Gujarati when written, else English); the rest the app language.
    /// Part 3 (29 Dec 2026): opening and the furthest block read are reported (<see cref="LearnProgressService"/>); a locked
    /// quiz shows a lock and "Finish this Sabha to unlock the quiz" until the server's answer unlocks it, on this page.
    /// </summary>
    public sealed class SabhaDetailScreen : AppScreen
    {
        public const string TextClass = "sabha-text";
        public const string TextGujaratiClass = "sabha-text--gu";
        public const string ParagraphClass = "sabha-text__paragraph";
        public const string ImageClass = "sabha-image";
        public const string ImagePictureClass = "sabha-image__picture";
        public const string ImageCaptionClass = "sabha-image__caption";
        public const string AudioClass = "sabha-audio";
        public const string AudioPlayClass = "sabha-audio__play";
        public const string AudioTitleClass = "sabha-audio__title";
        public const string AudioFillClass = "sabha-audio__fill";
        public const string AudioTimeClass = "sabha-audio__time";
        public const string AudioLoadingClass = "sabha-audio--loading";
        public const string AudioFailedClass = "sabha-audio--failed";
        public const string AudioRetryClass = "sabha-audio__retry";
        public const string ImagePlaceholderClass = "sabha-image__placeholder";
        public const string ImageLoadedClass = "sabha-image__picture--loaded";
        public const string VideoClass = "sabha-video";
        public const string VideoNoteClass = "sabha-video__note";
        public const string PdfClass = "sabha-pdf";
        public const string BlockTitleClass = "sabha-block__title";

        /// <summary>What a block's taps do (the screen sets them; tests leave them empty).</summary>
        public sealed class BlockActions
        {
            public Action<SabhaBlock> ToggleAudio;
            public Action<SabhaBlock> OpenVideo;
            public Action<SabhaBlock> OpenPdf;
            public Action<VisualElement, SabhaBlock> LoadImage;
        }

        readonly Sabha summary;   // the list's card (no blocks from the server)
        Sabha detail;             // with its blocks: from the server, saved on the device, or the sample in tests
        readonly List<(SabhaBlock block, VisualElement row)> audioRows = new List<(SabhaBlock, VisualElement)>();
        SabhaAudioPlayer audio;
        ScrollView scroll;
        VisualElement blocks, descriptionCard, quizArea, loading, error, offlineNote;
        Button quizButton, quizLocked;
        Label number, title, description, errorText;
        IVisualElementScheduledItem ticker;
        bool shown, requested, busy, failed, gone;
        string drawnLanguage;   // "en" / "gu": the language of everything on the page now (Build)
        int request;              // only the newest request's answer counts
        List<SabhaBlock> allBlocks;   // the Sabha's blocks the page was built from
        readonly List<SabhaBlock> shownBlocks = new List<SabhaBlock>();   // those with an element, in the same order
        SabhaReading reading = new SabhaReading();
        bool checkPending;
        bool? lockAnswer;         // quizLocked of the newest progress report (null = none yet)
        long offlineAudio;        // the audio block that was tapped without a connection (0 = none)

        public SabhaDetailScreen(Sabha sabha)
        {
            summary = sabha;
            if (sabha?.blocks != null) detail = sabha;
        }

        /// <summary>What the page shows: the Sabha with its blocks when known, else the list's card.</summary>
        Sabha Current => detail ?? summary;

        protected override string UxmlPath => "Screens/SabhaDetail";

        protected override ScreenLook Look => ScreenLook.Navy;

        public override string TabPage => TabBackground.Learn;

        /// <summary>The page's audio rows share this one player (tests read it).</summary>
        public SabhaAudioPlayer Audio => audio;

        protected override void OnCreate()
        {
            scroll = Q<ScrollView>("scroll");
            blocks = Q<VisualElement>("blocks");
            descriptionCard = Q<VisualElement>("description-card");
            quizArea = Q<VisualElement>("quiz-area");
            number = Q<Label>("sabha-number");
            title = Q<Label>("sabha-title");
            description = Q<Label>("sabha-description");
            loading = Q<VisualElement>("loading");
            error = Q<VisualElement>("error");
            errorText = Q<Label>("error-text");
            offlineNote = Q<VisualElement>("offline-note");
            audio = new SabhaAudioPlayer(new SabhaAudioOutput(App?.Audio));
            audio.Changed += RefreshAudioRows;
            quizButton = OnClick("quiz-button", OpenQuiz);
            quizLocked = OnClick("quiz-locked", () => App.Shell.Toast(Loc.Get("learn.sabha_quiz_locked")));
            OnClick("retry-button", LoadDetail);
            if (scroll != null)
            {
                scroll.verticalScroller.valueChanged += _ => CheckSoon();
                scroll.contentContainer.RegisterCallback<GeometryChangedEvent>(_ => CheckSoon());
            }
            if (detail == null && summary != null) detail = App?.Sabhas?.SavedSabha(summary.id);   // shows at once, offline too
            if (App?.Settings != null) App.Settings.ContentLanguageChanged += RefreshLanguage;
            if (App != null) App.ProfilesRefreshed += CheckLanguage;   // GET /me can change the content language (no event)
            if (App?.LearnProgress != null) App.LearnProgress.SabhaReported += OnReported;
            Build();
        }

        protected override void OnShow()
        {
            shown = true;
            CheckLanguage();   // e.g. back from the PDF reader after the content language changed elsewhere
            if (summary != null) App?.Sabhas?.Progress?.MarkOpened(ProfileId, summary.id);
            if (ticker == null && Root != null) ticker = Root.schedule.Execute(RefreshAudioRows).Every(250);   // the time and bar while one plays
            else ticker?.Resume();
            if (!requested)   // once per page (coming back from the PDF reader keeps the page and its scroll position)
            {
                requested = true;
                if (summary != null) App?.LearnProgress?.SabhaOpened(summary.id);
                LoadDetail();
            }
        }

        /// <summary>GET /learn/sabhas/{id}: a newer copy redraws the page; a failure keeps the saved copy (Offline note) or shows the error.</summary>
        async void LoadDetail()
        {
            if (summary == null || App?.Sabhas == null) { ShowState(); return; }
            int mine = ++request;
            busy = true;
            failed = false;
            gone = false;
            ShowState();
            try
            {
                var fresh = await App.Sabhas.LoadSabha(summary.id);
                if (IsDestroyed || mine != request) return;
                bool changed = !SabhaRules.SameContent(detail, fresh);
                detail = fresh;
                if (changed)
                {
                    reading = new SabhaReading();   // the blocks may be others now
                    Build();
                }
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"Learn: Sabha failed ({e.Status} {e.Code})");
                if (!IsDestroyed && mine == request)
                {
                    failed = true;
                    if (e.Status == 404)   // not for this age group, unpublished or deleted: the saved copy is gone too
                    {
                        gone = true;
                        detail = null;
                        Build();
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Learn: Sabha failed (" + e.GetType().Name + ")");
                if (!IsDestroyed && mine == request) failed = true;
            }
            finally
            {
                if (!IsDestroyed && mine == request)
                {
                    busy = false;
                    ShowState();
                }
            }
        }

        void ShowState()
        {
            if (IsDestroyed) return;
            var state = SabhaRules.DetailState(busy, failed, detail);
            Show(loading, state == LearnListState.Loading);
            Show(error, state == LearnListState.Error);
            if (errorText != null) errorText.text = Loc.Get(SabhaRules.DetailErrorKey(gone));
            Show(offlineNote, !busy && SabhaRules.ShowsOfflineNote(failed, detail));
        }

        protected override void OnHide()
        {
            if (checkPending) CheckReached();
            shown = false;
            _ = App?.LearnProgress?.Flush();
            ticker?.Pause();
            audio?.Stop();   // leaving the page (also to the PDF reader or the quiz) stops the audio
        }

        protected override void OnDestroy()
        {
            audio?.Stop();
            if (App?.Settings != null) App.Settings.ContentLanguageChanged -= RefreshLanguage;
            if (App != null) App.ProfilesRefreshed -= CheckLanguage;
            if (App?.LearnProgress != null) App.LearnProgress.SabhaReported -= OnReported;
        }

        /// <summary>Redraws when the content language is no longer the one the page was drawn in.</summary>
        void CheckLanguage()
        {
            if (IsDestroyed || !SabhaRules.NeedsRedraw(drawnLanguage, ContentLanguage)) return;
            RefreshLanguage();
        }

        /// <summary>The language the page shows (title, description, blocks); every tap uses it too, after
        /// <see cref="CheckLanguage"/>, so the PDF or audio that opens is always in the language of the title above it.</summary>
        string Language
        {
            get
            {
                CheckLanguage();
                return drawnLanguage ?? SabhaRules.DrawLanguage(ContentLanguage);
            }
        }

        protected override void RefreshLanguage()
        {
            audio?.Stop();   // the blocks are rebuilt in the new language (a Gujarati audio may be another file)
            Build();
        }

        long ProfileId => App?.Settings?.ActiveProfile?.id ?? 0;   // Explore: 0

        bool IsExplore => App != null && App.Settings.ActiveProfile == null && App.Explore?.Current != null;

        string ContentLanguage => App == null ? Loc.Language : LearnScreen.ContentLanguageFor(App);

        void Build()
        {
            if (IsDestroyed || blocks == null) return;
            var sabha = Current;
            var language = SabhaRules.DrawLanguage(ContentLanguage);
            drawnLanguage = language;
            // A fresh copy: the playing audio stops if its block is gone or its file was replaced (a new URL).
            audio?.StopIfChanged(id => SabhaRules.MediaFor(sabha?.blocks?.FirstOrDefault(b => b != null && b.id == id), language)?.url);
            var numberText = SabhaRules.NumberText(sabha);
            if (number != null)
            {
                number.text = numberText ?? string.Empty;
                number.style.display = numberText == null ? DisplayStyle.None : DisplayStyle.Flex;
            }
            if (title != null) title.text = SabhaRules.Title(sabha, language);
            var about = SabhaRules.Description(sabha, language);
            if (description != null) description.text = about ?? string.Empty;
            Show(descriptionCard, about != null);
            blocks.Clear();
            shownBlocks.Clear();
            allBlocks = sabha?.blocks;
            audioRows.Clear();
            var actions = new BlockActions { ToggleAudio = ToggleAudio, OpenVideo = OpenVideo, OpenPdf = OpenPdf, LoadImage = LoadImage };
            foreach (var block in SabhaRules.Blocks(sabha, language))
            {
                var element = Block(block, language, actions);
                if (element == null) continue;
                blocks.Add(element);
                shownBlocks.Add(block);
                if (SabhaRules.TypeOf(block.type) == SabhaBlockType.Audio) audioRows.Add((block, element));
            }
            RefreshAudioRows();
            Show(quizArea, SabhaRules.HasQuiz(sabha));
            ShowQuizLock();
            ShowState();
        }

        /// <summary>Locked: the lock and "Finish this Sabha to unlock the quiz" in place of the button.</summary>
        void ShowQuizLock()
        {
            bool locked = SabhaRules.QuizLocked(Current, IsExplore, lockAnswer);
            Show(quizButton, !locked);
            Show(quizLocked, locked);
        }

        /// <summary>The server answered a report of this Sabha: finished → the quiz unlocks without leaving the page.</summary>
        void OnReported(long profileId, SabhaProgressAnswer answer)
        {
            if (IsDestroyed || summary == null || answer.sabhaId != summary.id || profileId != ProfileId) return;
            lockAnswer = answer.quizLocked;
            ShowQuizLock();
        }

        // ---- the blocks (static: the tests build them without a screen) ----

        /// <summary>The element of one block in <paramref name="language"/>; null for an unknown type or nothing to show.</summary>
        public static VisualElement Block(SabhaBlock block, string language, BlockActions actions)
        {
            if (!SabhaRules.HasContent(block, language)) return null;
            switch (SabhaRules.TypeOf(block.type))
            {
                case SabhaBlockType.Text: return TextBlock(block, language);
                case SabhaBlockType.Image: return ImageBlock(block, language, actions);
                case SabhaBlockType.Audio: return AudioRow(block, language, actions);
                case SabhaBlockType.VideoLink: return VideoCard(block, language, actions);
                case SabhaBlockType.Pdf: return PdfCard(block, language, actions);
                default: return null;
            }
        }

        /// <summary>One label per paragraph (wraps at spaces, never shrinks); Gujarati gets a little more room between lines.</summary>
        public static VisualElement TextBlock(SabhaBlock block, string language)
        {
            var box = new VisualElement { name = "block-" + block.id, pickingMode = PickingMode.Ignore };
            box.AddToClassList(TextClass);
            if (LearnRules.FileLanguage(language) == "gu" && !string.IsNullOrWhiteSpace(block.text?.gu)) box.AddToClassList(TextGujaratiClass);
            foreach (var paragraph in SabhaRules.Paragraphs(block, language)) box.Add(Text(paragraph, ParagraphClass));
            return box;
        }

        /// <summary>The picture as wide as the column (its own ratio, 16 : 9 until known), rounded; the caption below.</summary>
        public static VisualElement ImageBlock(SabhaBlock block, string language, BlockActions actions)
        {
            var box = new VisualElement { name = "block-" + block.id, pickingMode = PickingMode.Ignore };
            box.AddToClassList(ImageClass);
            var picture = new VisualElement { pickingMode = PickingMode.Ignore };
            picture.AddToClassList(ImagePictureClass);
            // Until the picture is loaded (or when it cannot load): a soft logo on the dark box, never an empty hole.
            var placeholder = new VisualElement { pickingMode = PickingMode.Ignore };
            placeholder.AddToClassList(ImagePlaceholderClass);
            var logo = new ArtElement("logo", 0) { pickingMode = PickingMode.Ignore };
            logo.AddToClassList("sabha-image__placeholder-logo");
            placeholder.Add(logo);
            picture.Add(placeholder);
            box.Add(picture);
            var media = SabhaRules.MediaFor(block, language);
            float lastWidth = -1f;
            // Only the picture's height follows the box's width (the width never depends on it: no layout loop).
            box.RegisterCallback<GeometryChangedEvent>(e =>
            {
                float width = e.newRect.width;
                if (Mathf.Abs(width - lastWidth) < 0.5f) return;
                lastWidth = width;
                picture.style.height = SabhaRules.ImageHeight(width, media);
            });
            var caption = SabhaRules.Caption(block, language);
            if (caption != null) box.Add(Text(caption, ImageCaptionClass));
            actions?.LoadImage?.Invoke(picture, block);
            return box;
        }

        /// <summary>Play / pause, the title, a thin bar and "0:12 / 3:05". <see cref="ShowAudio"/> draws its state.</summary>
        public static VisualElement AudioRow(SabhaBlock block, string language, BlockActions actions)
        {
            var row = new VisualElement { name = "block-" + block.id };
            row.AddToClassList(AudioClass);
            var play = new Button { name = "play-" + block.id, tooltip = Loc.Get("learn.sabha_play") };
            play.AddToClassList(AudioPlayClass);
            play.Add(new SabhaGlyph { pickingMode = PickingMode.Ignore });
            play.clicked += () => actions?.ToggleAudio?.Invoke(block);
            row.Add(play);
            var column = new VisualElement { pickingMode = PickingMode.Ignore };
            column.AddToClassList("sabha-audio__column");
            column.Add(Text(SabhaRules.BlockTitle(block, language), AudioTitleClass));
            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            bar.AddToClassList("sabha-audio__bar");
            var fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.AddToClassList(AudioFillClass);
            bar.Add(fill);
            column.Add(bar);
            column.Add(Text(string.Empty, AudioTimeClass));
            var retry = new Button { name = "retry-" + block.id, text = Loc.Get("common.try_again") };
            retry.AddToClassList(AudioRetryClass);
            retry.clicked += () => actions?.ToggleAudio?.Invoke(block);
            column.Add(retry);
            row.Add(column);
            ShowAudio(row, SabhaAudioState.Stopped, 0, SabhaRules.MediaFor(block, language)?.durationSeconds ?? 0);
            return row;
        }

        /// <summary>
        /// The row's state: pause sign while it plays, play sign otherwise; bar and time; "Loading audio…" while the file
        /// downloads; a failed load, or a tap without a connection (<paramref name="needsInternet"/>), says so with
        /// "Try again" under it.
        /// </summary>
        public static void ShowAudio(VisualElement row, SabhaAudioState state, double time, double length, bool needsInternet = false)
        {
            if (row == null) return;
            var note = SabhaRules.AudioNote(state, needsInternet);
            var glyph = row.Q<SabhaGlyph>();
            if (glyph != null) glyph.Kind = state == SabhaAudioState.Playing ? SabhaGlyph.Shape.Pause : SabhaGlyph.Shape.Play;
            var play = row.Q<Button>(className: AudioPlayClass);
            if (play != null) play.tooltip = Loc.Get(state == SabhaAudioState.Playing ? "learn.sabha_pause" : "learn.sabha_play");
            row.EnableInClassList(AudioLoadingClass, note == SabhaAudioNote.Loading);
            row.EnableInClassList(AudioFailedClass, SabhaRules.ShowsAudioRetry(note));
            var fill = row.Q(className: AudioFillClass);
            if (fill != null) fill.style.width = Length.Percent(100f * SabhaRules.AudioFraction(time, length));
            var label = row.Q<Label>(className: AudioTimeClass);
            if (label != null)
            {
                var key = SabhaRules.AudioNoteKey(note);
                label.text = key != null ? Loc.Get(key) : SabhaRules.AudioTimeText(time, length);
            }
            var retry = row.Q<Button>(className: AudioRetryClass);
            if (retry != null) retry.style.display = SabhaRules.ShowsAudioRetry(note) ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>A card with a play sign and the title, "Opens YouTube" under it; a tap opens the link outside the app.</summary>
        public static VisualElement VideoCard(SabhaBlock block, string language, BlockActions actions)
        {
            var card = new Button { name = "block-" + block.id };
            card.AddToClassList(VideoClass);
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("sabha-video__icon");
            icon.Add(new SabhaGlyph { pickingMode = PickingMode.Ignore });
            card.Add(icon);
            var column = new VisualElement { pickingMode = PickingMode.Ignore };
            column.AddToClassList("sabha-card__column");
            var name = SabhaRules.BlockTitle(block, language);
            column.Add(Text(name, BlockTitleClass));
            column.Add(Text(Loc.Get(SabhaRules.VideoNoteKey(block)), VideoNoteClass));
            card.Add(column);
            card.tooltip = name;
            card.clicked += () => actions?.OpenVideo?.Invoke(block);
            return card;
        }

        /// <summary>A card with a small PDF cover, the title and the page count; a tap opens our PDF reader.</summary>
        public static VisualElement PdfCard(SabhaBlock block, string language, BlockActions actions)
        {
            var card = new Button { name = "block-" + block.id };
            card.AddToClassList(PdfClass);
            var cover = new VisualElement { pickingMode = PickingMode.Ignore };
            cover.AddToClassList(LearnScreen.CoverClass);
            cover.AddToClassList(LearnScreen.DefaultCoverClass);
            cover.AddToClassList("sabha-pdf__cover");
            cover.Add(Text(Loc.Get("learn.pdf_label"), "learn-cover__label"));
            card.Add(cover);
            var column = new VisualElement { pickingMode = PickingMode.Ignore };
            column.AddToClassList("sabha-card__column");
            var name = SabhaRules.BlockTitle(block, language);
            column.Add(Text(name, BlockTitleClass));
            int pages = SabhaRules.PdfFileFor(block, language)?.pageCount ?? 0;
            if (pages > 0) column.Add(Text(Loc.Count("learn.pages", pages), LearnScreen.CardPagesClass));
            card.Add(column);
            card.tooltip = name;
            card.clicked += () => actions?.OpenPdf?.Invoke(block);
            return card;
        }

        static Label Text(string value, string className)
        {
            var label = new Label(value ?? string.Empty) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(className);
            label.AddToClassList("text-fit--off");   // wraps at spaces instead of shrinking
            return label;
        }

        // ---- taps ----

        /// <summary>
        /// Play / pause / resume (and Try again). A server audio is streamed from its URL, so without a connection it
        /// does not start: the row says it needs the internet (with Try again) instead of loading forever.
        /// </summary>
        void ToggleAudio(SabhaBlock block)
        {
            if (audio == null) return;
            var url = SabhaRules.MediaFor(block, Language)?.url;   // this block's own server URL
            if (SabhaRules.AudioNeedsInternet(url, LearnScreen.Online(), audio.StateOf(block.id)))
            {
                audio.Stop();
                offlineAudio = block.id;
                RefreshAudioRows();
                return;
            }
            offlineAudio = 0;
            audio.Toggle(block.id, url);
        }

        void RefreshAudioRows()
        {
            if (audio == null) return;
            bool online = audioRows.Count > 0 && LearnScreen.Online();
            foreach (var (block, row) in audioRows)
            {
                var state = audio.StateOf(block.id);
                double length = audio.LengthOf(block.id);
                if (length <= 0) length = SabhaRules.MediaFor(block, drawnLanguage)?.durationSeconds ?? 0;
                // Tapped offline, or the download failed while the phone is offline: "needs the internet".
                bool needsInternet = block.id == offlineAudio || (state == SabhaAudioState.Failed && !online);
                ShowAudio(row, state, audio.TimeOf(block.id), length, needsInternet);
            }
        }

        void OpenVideo(SabhaBlock block)
        {
            var url = SabhaRules.VideoUrl(block);
            if (url == null)
            {
                App.Shell.Toast(Loc.Get("learn.sabha_video_unavailable"));
                return;
            }
            audio?.Stop();
            void Open() => LearnScreen.UrlOpener?.Invoke(url);
            bool child = App.Settings.ActiveProfile != null && App.Settings.ActiveProfile.isChild;
            if (SabhaRules.VideoNeedsGate(IsExplore, child)) App.Screens.Push(new ParentalGateScreen(Open));
            else Open();
        }

        void OpenPdf(SabhaBlock block)
        {
            if (App.Screens.Current != this) return;   // a double tap opens one reader
            var language = Language;   // the title's language
            var file = SabhaRules.PdfFileFor(block, language);
            if (file == null || App.Learn == null)
            {
                App.Shell.Toast(Loc.Get("learn.sabha_pdf_unavailable"));
                return;
            }
            var problem = LearnScreen.OpenProblem(App.Learn.Pdfs, file, LearnRules.OpenModeHere, LearnScreen.Online());
            if (problem != null)
            {
                App.Shell.Toast(Loc.Get(problem));
                return;
            }
            if (LearnScreen.OpenOutside(file, LearnRules.OpenModeHere)) return;
            App.Screens.Push(new PdfReaderScreen(file, SabhaRules.BlockTitle(block, language)));
        }

        async void LoadImage(VisualElement picture, SabhaBlock block)
        {
            var media = SabhaRules.MediaFor(block, drawnLanguage);
            if (media == null || picture == null) return;
            Texture2D texture = null;
            var resource = SabhaRules.ResourcePath(media.url);
            if (resource != null) texture = Resources.Load<Texture2D>(resource);
            else if (App?.LearnCovers != null)
            {
                try { texture = await App.LearnCovers.Get(media.url, SabhaRules.ImageFileName(block, media), SabhaRules.ImageMaxPixels); }
                catch (Exception e)
                {
                    Debug.LogWarning("Learn: Sabha picture failed (" + e.GetType().Name + ")");   // never the URL
                    return;
                }
            }
            if (IsDestroyed || texture == null || picture.panel == null) return;
            picture.style.backgroundImage = new StyleBackground(texture);
            picture.AddToClassList(ImageLoadedClass);   // hides the placeholder
        }

        async void OpenQuiz()
        {
            var group = SabhaRules.QuizGroupOf(Current);
            if (group == null || App.Screens.Current != this) return;
            if (IsExplore)   // a quiz needs an account (as on the quiz list)
            {
                bool yes = await App.Shell.Confirm(Loc.Get("quiz.signup"), null, Loc.Get("explore.locked_signup"), Loc.Get("explore.locked_later"));
                if (yes && !IsDestroyed) App.Screens.Push(new AboutYouScreen());
                return;
            }
            App.Screens.Push(new QuizPlayScreen(group));
        }

        /// <summary>
        /// A moment later (and at most a few times a second): when the page is drawn first, the pictures have no height
        /// yet and every block would seem to be on screen.
        /// </summary>
        void CheckSoon()
        {
            if (!shown || checkPending || Root == null) return;
            checkPending = true;
            Root.schedule.Execute(() =>
            {
                if (checkPending) CheckReached();
            }).ExecuteLater(CheckDelayMs);
        }

        const int CheckDelayMs = 250;

        /// <summary>
        /// The furthest block whose end was on screen is reported when it is further than before; the last one: the Sabha
        /// is Finished on this device (the server decides for the Sparks and the quiz).
        /// </summary>
        void CheckReached()
        {
            checkPending = false;
            if (IsDestroyed || !shown || summary == null || allBlocks == null || scroll == null || blocks == null) return;
            if (blocks.childCount == 0 || !(scroll.contentViewport.layout.height > 0)) return;
            var bottoms = blocks.Children().Select(b => b.worldBound.yMax).ToList();
            int index = LearnProgressRules.ServerIndex(allBlocks, shownBlocks,
                LearnProgressRules.FurthestShown(bottoms, scroll.contentViewport.worldBound.yMax));
            if (!reading.Reach(index)) return;
            App?.LearnProgress?.SabhaRead(summary.id, index, allBlocks.Count);
            if (index < allBlocks.Count - 1) return;
            var store = App?.Sabhas?.Progress;
            if (store != null && store.Get(ProfileId, summary.id) != SabhaProgress.Finished) store.MarkFinished(ProfileId, summary.id);
        }

        static void Show(VisualElement e, bool show)
        {
            if (e != null) e.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }

    /// <summary>A drawn play (triangle) or pause (two bars) sign in the element's text colour (no font has them).</summary>
    public sealed class SabhaGlyph : VisualElement
    {
        public enum Shape { Play, Pause }

        Shape kind = Shape.Play;

        public SabhaGlyph()
        {
            AddToClassList("sabha-glyph");
            generateVisualContent += Draw;
        }

        public Shape Kind
        {
            get => kind;
            set
            {
                if (kind == value) return;
                kind = value;
                MarkDirtyRepaint();
            }
        }

        void Draw(MeshGenerationContext context)
        {
            var r = contentRect;
            if (r.width <= 0 || r.height <= 0) return;
            var p = context.painter2D;
            p.fillColor = resolvedStyle.color;
            float s = Mathf.Min(r.width, r.height);
            float x = r.x + (r.width - s) / 2f, y = r.y + (r.height - s) / 2f;
            if (kind == Shape.Play)
            {
                p.BeginPath();   // three corners; ClosePath draws the third edge (never back onto the start point)
                p.MoveTo(new Vector2(x + s * 0.22f, y + s * 0.12f));
                p.LineTo(new Vector2(x + s * 0.88f, y + s * 0.5f));
                p.LineTo(new Vector2(x + s * 0.22f, y + s * 0.88f));
                p.ClosePath();
                p.Fill();
            }
            else
            {
                foreach (float left in new[] { 0.2f, 0.58f })
                {
                    p.BeginPath();
                    p.MoveTo(new Vector2(x + s * left, y + s * 0.14f));
                    p.LineTo(new Vector2(x + s * (left + 0.22f), y + s * 0.14f));
                    p.LineTo(new Vector2(x + s * (left + 0.22f), y + s * 0.86f));
                    p.LineTo(new Vector2(x + s * left, y + s * 0.86f));
                    p.ClosePath();
                    p.Fill();
                }
            }
        }
    }
}
