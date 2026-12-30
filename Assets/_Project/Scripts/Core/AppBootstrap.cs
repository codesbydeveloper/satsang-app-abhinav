using System;
using System.Threading.Tasks;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.UIElements;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace SatsangSpark.Core
{
    /// <summary>
    /// The one long-lived object of the app (Boot.unity). Creates ApiClient + AuthService once, builds the UI shell
    /// on this GameObject's UIDocument, runs the start-up flow and forwards the Android back button.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class AppBootstrap : MonoBehaviour
    {
        const string EnglishPath = "Assets/_Project/Localization/en.json";
        const string GujaratiPath = "Assets/_Project/Localization/gu.json";
        const string PanelSettingsPath = "Assets/_Project/UI/Settings/PanelSettings.asset";

        [SerializeField] TextAsset englishStrings;
        [SerializeField] TextAsset gujaratiStrings;
        [Tooltip("Numeric Apple ID from App Store Connect, used by the Update button on iPhone. Empty until the app exists there.")]
        [SerializeField] string appStoreId = "";

        public static AppServices Context { get; private set; }
        static AppBootstrap instance;

        AppShell shell;
        Rect lastSafeArea;
        Vector2Int lastScreen;
        float lastDpi;
        float nextReachabilityCheck, nextActivityFlush, nextInsetsCheck;
        bool booting;
        PanelSettings runtimePanel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()   // play mode without domain reload keeps statics
        {
            instance = null;
            Context = null;
            Loc.Reset();
        }

        void Awake()
        {
            if (instance != null)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            DontDestroyOnLoad(gameObject);
            BuildMode.ApplyLogging();   // release builds: errors and exceptions only
            BootLog.Step($"Awake: Satsang Spark {Application.version} on {Application.platform}");
            EnsurePanelSettings();
            UseDpScale();
            AnimationConfig.RefreshSystemSetting();
            TouchScreenKeyboard.hideInput = true;   // no input box above the keyboard (also per field: SoftKeyboard)
            BootLog.Step($"Reduce motion: {(AnimationConfig.ReduceMotion ? "on (simple fades only)" : "off")}");
            LoadStrings();
        }

        /// <summary>
        /// A UIDocument without Panel Settings is never added to a panel: nothing is drawn and Unity logs nothing.
        /// </summary>
        void EnsurePanelSettings()
        {
            var doc = GetComponent<UIDocument>();
            if (doc.panelSettings != null)
            {
                BootLog.Step($"UIDocument Panel Settings: {doc.panelSettings.name} (theme: " +
                             $"{(doc.panelSettings.themeStyleSheet != null ? doc.panelSettings.themeStyleSheet.name : "NONE")})");
                return;
            }
#if UNITY_EDITOR
            var fallback = UnityEditor.AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (fallback != null)
            {
                doc.panelSettings = fallback;
                BootLog.Problem($"UIDocument on '{name}' has no Panel Settings; using {PanelSettingsPath} for this Play session. " +
                                "Run Satsang Spark > Setup > Build Boot Scene again (or assign it in the Inspector) and save the scene.");
                return;
            }
#endif
            Debug.LogError($"AppBootstrap: UIDocument on '{name}' has no Panel Settings, so no UI can be drawn. Assign {PanelSettingsPath}.");
        }

        /// <summary>
        /// A runtime copy of the Panel Settings with a constant pixel scale so 1 USS px ≈ 1 dp (UiScale). The asset
        /// itself stays unchanged (GujaratiTest uses it, and play mode must not edit assets).
        /// </summary>
        void UseDpScale()
        {
            var doc = GetComponent<UIDocument>();
            if (doc.panelSettings == null) return;
            runtimePanel = Instantiate(doc.panelSettings);
            runtimePanel.name = doc.panelSettings.name + " (runtime)";
            runtimePanel.scaleMode = PanelScaleMode.ConstantPixelSize;
            runtimePanel.scale = CurrentScale();
            doc.panelSettings = runtimePanel;
            BootLog.Step($"UI scale {runtimePanel.scale:0.##} for {Screen.width}×{Screen.height} @ {Screen.dpi:0} dpi " +
                         $"(layout {Screen.width / runtimePanel.scale:0}×{Screen.height / runtimePanel.scale:0} px)");
        }

        static float CurrentScale() => UiScale.For(Screen.width, Screen.height, Screen.dpi, Application.isEditor);

        void OnApplicationFocus(bool focused)
        {
            if (focused) AnimationConfig.RefreshSystemSetting();   // the user may have changed "Remove animations"
        }

        void Start()
        {
            if (instance != this) return;

            // Secrets (refresh token, queued daily time) live in secure storage; plain PlayerPrefs keep device choices only.
            var prefs = new PlayerPrefsStore();
            var secure = SecureStorage.ForThisDevice();
            SecureStorage.ResetIfNewInstall(secure, prefs);
            var api = new ApiClient(new SecureTokenStore(secure, prefs));
            // "Remember me" off at the last sign-in: no session survives the restart (before Boot resumes anything).
            var loginMemory = new LoginMemory(prefs, new SecureKeyValueStore(secure));
            loginMemory.ApplyAtStart(api.Tokens);
            var auth = new AuthService(api);
            var settings = new UserSettings(prefs, auth);
            settings.ApplySavedLanguage();
            BootLog.Step($"Services created (ApiClient → {SafeBaseUrl()}); language {Loc.Language} " +
                         $"({(settings.HasChosenLanguage ? "saved" : "not chosen yet: first launch")})");

            var doc = GetComponent<UIDocument>();
            shell = new AppShell(doc.rootVisualElement);
            shell.SetBackdrop(ScreenLook.Navy);   // the first screen is always the navy splash
            BootLog.Step($"Shell loaded from Resources/{AppShell.UxmlPath}.uxml; on a panel: {(shell.Root.panel != null ? "yes" : "NO – nothing will draw")}");
            var storeUrl = StoreLinks.For(Application.platform, Application.identifier, appStoreId);

            Context = new AppServices(api, auth, shell, settings, Boot, storeUrl);
            Context.Explore = new ExploreStore(prefs);   // Explore mode: device only, no personal data
            Context.LoginMemory = loginMemory;
            Context.StudentCelebration = new StudentCelebration(prefs);   // "seen" flags only (profile id + status)
            settings.LanguageSaved += Context.Explore.SetLanguage;
            SecureStorage.MoveFromPlain(secure, prefs, ActivityTracker.StoreKey);
            Context.Activity = new ActivityTracker(new SecureKeyValueStore(secure), Context.Parent.SendBeats);
            Context.InstallId = InstallId.Get(new SecureKeyValueStore(secure));   // referral abuse check only
            Context.Sparks = new SparksService(auth, new SparksCache(new SecureKeyValueStore(secure)));   // cached balance per profile
            Context.Home = new HomeService(auth, new HomeCache(new SecureKeyValueStore(secure)), new RewardAttempts(new SecureKeyValueStore(secure)));
            Context.Home.Rewarded += b =>   // Daily Spin / Streak Bonus paid: the new balance at once, then a fresh GET
            {
                Context.Sparks.Accept(b);
                _ = Context.RefreshSparks();
            };
            // Dress Up (chunk 2.5B): the public catalogue in plain prefs, each profile's items and looks in secure storage;
            // purchases share the reward attempts (one transactionId per item, kept after a network error).
            Context.DressUp = new DressUpService(auth, prefs, new DressUpCache(new SecureKeyValueStore(secure)), Context.Home.Attempts);
            Context.DressUp.Spent += b =>   // a purchase answered with the new balance: at once, then a fresh GET
            {
                Context.Sparks.Accept(b);
                _ = Context.RefreshSparks();
            };
            // Thakorji Shangar (part 3): prices, owned items, locks and saved looks from the server; a purchase answers with the
            // new balance (same transactionId rules as Dress Up).
            Context.ThakorjiShangar = new ThakorjiShangarService(auth, Context.Home.Attempts);
            Context.ThakorjiShangar.Spent += b =>
            {
                Context.Sparks.Accept(b);
                _ = Context.RefreshSparks();
            };
            Context.DressUpImages = DressUpImages.ForThisDevice();
            // Quizzes (M3): a graded quiz answers with the new balance: at once, then a fresh GET.
            Context.Quizzes = new QuizService(auth);
            Context.Quizzes.BalanceChanged += b =>
            {
                Context.Sparks.Accept(b);
                _ = Context.RefreshSparks();
            };
            Context.QuizImages = new DressUpImages(System.IO.Path.Combine(Application.temporaryCachePath, "quiz"));
            // Puzzles (M3): a completed puzzle answers with the new balance: at once, then a fresh GET.
            Context.Puzzles = new PuzzleService(auth);
            Context.Puzzles.BalanceChanged += b =>
            {
                Context.Sparks.Accept(b);
                _ = Context.RefreshSparks();
            };
            // Learn (M3 part 1): Sanatan PDFs, public; PDFs and covers stay on the device by id + version, the last page
            // read per PDF is a device choice (plain prefs, per playing profile). The last list
            // loaded stays in plain prefs too (public content), so the cached PDFs open offline.
            Context.Learn = new LearnService(auth.GetSanatanPdfs,
                new PdfLibrary(System.IO.Path.Combine(Application.persistentDataPath, LearnConfig.PdfFolderName), new SatsangSpark.UI.UnityPdfDownloader()),
                new ReadingPositions(prefs), prefs);
            Context.Learn.Positions.Viewer = () => auth.SabhaViewer;
            Context.LearnCovers = new DressUpImages(System.IO.Path.Combine(Application.persistentDataPath, LearnConfig.CoverFolderName));
            // Learn part 2: Sabhas from the server (GET /learn/sabhas, GET /learn/sabhas/{id}) for the playing
            // profile's age group (all in Explore). The last list and every opened Sabha are saved per playing profile in
            // plain prefs (public content), so they show offline like the PDFs.
            Context.Sabhas = new SabhaService(new ServerSabhaSource(auth.GetSabhas, auth.GetSabha), new SabhaProgressStore(prefs), prefs, () => auth.SabhaViewer);
            // Learn part 3: reading progress to the server (queue + last known state in secure storage). The server decides
            // what is finished and pays; the app shows its Sparks and its balance.
            Context.LearnProgress = new LearnProgressService(auth, new SecureKeyValueStore(secure), () => auth.SabhaViewer);
            Context.LearnProgress.BalanceChanged += b => Context.Sparks.Accept(b);
            Context.LearnProgress.SabhaReported += (profileId, answer) => Context.Sabhas.SetQuizLocked(profileId, answer.sabhaId, answer.quizLocked);
            Context.LearnProgress.Rewarded += OnLearnRewarded;
            // Audio (chunk 2.4B): music + sound effects; switches, track and the track list are device choices (plain prefs).
            Context.Music = new MusicService(auth.GetMusic, prefs);
            Context.Audio = AudioManager.Create(gameObject, new AudioPrefs(prefs), Context.Music,
                new AudioFileCache(System.IO.Path.Combine(Application.persistentDataPath, AudioConfig.CacheFolderName)));
            Context.Audio.AppOpened();   // the cached opening jingle at once (offline too); otherwise after /meta/config
            shell.Root.RegisterCallback<ClickEvent>(OnAnyClick, TrickleDown.TrickleDown);   // the button-tap sound
            shell.Root.RegisterCallback<PointerDownEvent>(_ => Context.ParentLock.Touch(DateTime.UtcNow), TrickleDown.TrickleDown);
            Context.Screens = new ScreenManager(shell.ScreenLayer, Context);
            Context.ParentLock.Locked += () =>   // idle, background or leaving: parent-area screens close
            {
                if (Context.Screens.Current is IParentAreaScreen s && s.ClosesWhenLocked) Context.Screens.ResetTo(new ParentHomeScreen());
            };
            Context.Screens.ScreenChanged += OnScreenChanged;
            Context.Screens.ConfirmExit = ConfirmExit;
            Context.Screens.ExitApp = ExitApp;
            api.SessionExpired += OnSessionExpired;
            api.AccountGone += OnAccountGone;
            api.ChildSessionForbidden += OnChildSessionForbidden;

            shell.Root.RegisterCallback<GeometryChangedEvent>(_ => RefreshSafeArea(force: true));
            Boot();
        }

        /// <summary>A PDF or Sabha was finished and paid (the server's number), or the daily limit was reached.</summary>
        void OnLearnRewarded(LearnNote note, int sparks)
        {
            if (note == LearnNote.DailyCap)
            {
                shell.Toast(Loc.Get("learn.daily_cap"));
                return;
            }
            shell.Toast(Loc.Count(SparksText.AddedKey, sparks, SparksText.Number(sparks)));
            Context.PlaySound(SoundEffect.Reward);
            _ = Context.RefreshSparks();
        }

        static string SafeBaseUrl()
        {
            try { return ApiConfig.BaseUrl; }
            catch (Exception e) { return "NO URL: " + e.Message; }
        }

        void OnScreenChanged(AppScreen screen)
        {
            if (screen.TabPage != null) shell.SetBackdrop(TabBackground.EdgeOf(screen.TabPage));   // the picture's own dark colour
            else shell.SetBackdrop(screen.ScreenLook);   // navy behind navy screens (no cream flash while fading)
            UpdateOfflineBanner();
            BootLog.Step($"Showing {screen.GetType().Name} (back stack: {Context.Screens.Count})");
            if (Debug.isDebugBuild) CheckVisibleAfterFade(screen);
        }

        /// <summary>Shortly after the fade-in, report whether the screen is really on screen.</summary>
        void CheckVisibleAfterFade(AppScreen screen)
        {
            var el = screen.Root;
            if (el.panel == null)
            {
                BootLog.Problem($"{screen.GetType().Name} is not on a panel (UIDocument has no Panel Settings?)");
                return;
            }
            el.schedule.Execute(() =>
            {
                if (Context == null || Context.Screens.Current != screen) return;
                var style = el.resolvedStyle;
                var state = $"{screen.GetType().Name}: opacity {style.opacity:0.##}, display {style.display}, " +
                            $"size {el.layout.width:0}×{el.layout.height:0}, screen layer {shell.ScreenLayer.layout.width:0}×{shell.ScreenLayer.layout.height:0}, " +
                            $"panel {el.panel.visualTree.layout.width:0}×{el.panel.visualTree.layout.height:0}";
                bool visible = style.opacity > 0.99f && style.display == DisplayStyle.Flex && el.layout.width >= 1 && el.layout.height >= 1;
                if (visible) BootLog.Step("Visible – " + state);
                else BootLog.Problem("NOT VISIBLE – " + state);
            }).ExecuteLater(Context.Screens.FadeMs + 1000);   // generous: the first frames on a phone can be slow
        }

        void LoadStrings()
        {
#if UNITY_EDITOR
            if (englishStrings == null) englishStrings = UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>(EnglishPath);
            if (gujaratiStrings == null) gujaratiStrings = UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>(GujaratiPath);
#endif
            if (englishStrings == null || gujaratiStrings == null)
                Debug.LogError($"AppBootstrap: assign {EnglishPath} and {GujaratiPath} in the inspector.");
            if (englishStrings != null) Loc.Load(Loc.English, englishStrings.text);
            if (gujaratiStrings != null) Loc.Load(Loc.Gujarati, gujaratiStrings.text);
            // The saved language is applied by UserSettings in Start (it owns saving it too).
            BootLog.Step($"Strings loaded (en: {(englishStrings != null ? "yes" : "MISSING")}, gu: {(gujaratiStrings != null ? "yes" : "MISSING")})");
        }

        /// <summary>Config → version check → resume stored session. Also used by "Try again".</summary>
        public async void Boot()
        {
            if (booting) return;
            booting = true;
            var screens = Context.Screens;
            try
            {
                BootLog.Step("Boot started");
                screens.ResetTo(new SplashScreen());
                var result = await BootFlow.Run(Application.version, Context.Auth.GetConfig, Context.Auth.TryResume, BootLog.Step);
                if (this == null) return;   // app closed while waiting
                if (result.Config != null)
                {
                    Context.Config = result.Config;
                    Context.Home?.Clock.Sync(result.Config.serverTimeUtc, DateTime.UtcNow);   // the spin countdown uses server time
                }
                Context.Audio?.OnConfig(result.Config);   // jingle (once per start), music list + offline cache
                var settings = Context.Settings;
                if (result.Outcome == BootOutcome.LoggedIn)
                {
                    settings.AdoptAccountLanguage();
                    if (settings.IsChildSession) settings.ApplyActiveLanguage();   // the parent may have changed it meanwhile
                    try { await settings.SyncPending(); }   // choices saved while offline
                    catch (Exception e) { Debug.LogException(e); }
                    if (this == null) return;
                    Context.RetryExploreImport();   // an Explore import that failed before (in the background)
                }
                // Explore Home only without an account session on this device (an account always wins).
                bool explore = Context.Explore.Exists && string.IsNullOrEmpty(Context.Api.Tokens.RefreshToken);
                var start = StartRoute.For(result.Outcome, settings.HasChosenLanguage, settings.NeedsProfileSetup, settings.NeedsMode,
                    settings.IsInParentArea, explore, Context.LoginMemory != null && Context.LoginMemory.OpensLoginAtStart);
                BootLog.Step($"Boot outcome: {result.Outcome} → {start} (explore: {explore}, language chosen: {settings.HasChosenLanguage}, " +
                             $"mode: {settings.Mode ?? "none"})");
                Context.ShowStart(start, result);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (this != null) screens.ResetTo(new OfflineScreen());
            }
            finally { booting = false; }
        }

        /// <summary>A tap on any enabled button (cards, rows, switches too) plays the soft tap sound.</summary>
        static void OnAnyClick(ClickEvent evt)
        {
            for (var e = evt.target as VisualElement; e != null; e = e.parent)
            {
                if (!(e is Button button)) continue;
                if (button.enabledInHierarchy) Context?.PlaySound(SoundEffect.Tap);
                return;
            }
        }

        void OnSessionExpired()
        {
            Context.Screens.ResetTo(new WelcomeScreen());
            shell.Toast(Loc.Get("session.expired"));
        }

        /// <summary>The server says the account no longer exists: clear this device and say goodbye.</summary>
        void OnAccountGone()
        {
            Context.Screens.ResetTo(new FarewellScreen(alreadyDeleted: true));
            Context.ForgetAccountOnDevice();   // after the farewell is showing (see ForgetAccountOnDevice)
        }

        /// <summary>
        /// A child's own session asked for something only the parent may do. On the next frame, after the screen that asked
        /// dealt with its error, so this message is the one that stays.
        /// </summary>
        void OnChildSessionForbidden()
        {
            var screen = Context.Screens.Current;
            shell.Root.schedule.Execute(() => Context?.LeaveForbidden(screen));
        }

        void Update()
        {
            if (shell == null) return;
            RefreshSafeArea(force: RefreshSystemInsets());
            SoftKeyboard.Tick();
            if (BackPressed()) HandleBack();
            if (Time.unscaledTime >= nextReachabilityCheck)
            {
                nextReachabilityCheck = Time.unscaledTime + 1f;
                UpdateOfflineBanner();
                Context.LearnProgress?.Tick(Application.internetReachability != NetworkReachability.NotReachable);
                Context.ParentLock.Check(DateTime.UtcNow);   // 5 minutes without a tap locks the parent area
            }
            TrackDailyTime();
        }

        /// <summary>Daily time: counts while the app is in front and a child plays; sends queued beats about once a minute.</summary>
        void TrackDailyTime()
        {
            var activity = Context.Activity;
            if (activity == null) return;
            var child = Context.Auth.Current != null ? Context.Settings.ActiveChildId : null;
            activity.Tick(DateTime.UtcNow, child);
            if (Time.unscaledTime < nextActivityFlush) return;
            nextActivityFlush = Time.unscaledTime + ActivityTracker.BeatSeconds;
            if (child != null && activity.PendingFor(child.Value) > 0) FlushDailyTime(child);
        }

        async void FlushDailyTime(long? child)
        {
            try { await Context.Activity.Flush(DateTime.UtcNow, child); }
            catch (Exception e) { Debug.LogException(e); }
        }

        void OnApplicationPause(bool paused)
        {
            if (Context == null) return;
            if (!paused)
            {
                // Back in the foreground: fresh profile data (an admin may have verified a student meanwhile); the
                // screens showing it update on AppServices.ProfilesRefreshed.
                _ = Context.RefreshProfiles();
                _ = Context.RefreshSparks();     // the playing profile's balance (Milestone 2)
                _ = Context.CheckInStreak(force: true);   // the app is open again: today counts for the Streak Bonus
                return;
            }
            _ = Context.LearnProgress?.Flush();   // the page read last
            Context.Activity?.Pause();   // time in the background does not count
            Context.ParentLock.Lock();    // the parent area locks when the app leaves the screen
        }

        void HandleBack()
        {
            BootLog.Step($"Back pressed on {Context.Screens.Current?.GetType().Name} (back stack: {Context.Screens.Count})");
            Context.Screens.HandleBackButton();
        }

        static bool BackPressed()
        {
            // Input System Package (New) only (CLAUDE.md). It reports the Android back button / back gesture as the
            // Escape key; taps reach UI Toolkit through the "UI" map of the project-wide Input Actions.
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
            return false;   // Active Input Handling is not "Input System Package (New)": BuildChecks blocks such builds
#endif
        }

        Task<bool> ConfirmExit() =>
            shell.Confirm(Loc.Get("exit.title"), null, Loc.Get("exit.confirm"), Loc.Get("common.cancel"));

        static void ExitApp()
        {
            BootLog.Step("Exit confirmed: Application.Quit()");
            Application.Quit();   // no effect in the editor
        }

        void UpdateOfflineBanner()
        {
            // The Offline screen already says so; the banner is for every other screen.
            bool noNetwork = Application.internetReachability == NetworkReachability.NotReachable;
            shell.SetOffline(noNetwork && !(Context.Screens.Current is OfflineScreen));
        }

        /// <summary>Android's navigation bar can appear, hide or change size: read its inset 4 times a second (JNI).</summary>
        bool RefreshSystemInsets()
        {
            if (Time.unscaledTime < nextInsetsCheck) return false;
            nextInsetsCheck = Time.unscaledTime + 0.25f;
            return SystemInsets.Refresh();
        }

        /// <summary>
        /// Folding / unfolding, split screen, rotation (and a new Game view size in the editor): a new scale and safe area,
        /// nothing else. The screens lay themselves out again from their GeometryChanged callbacks, so the screen that is
        /// open and everything on it stays as it was.
        /// </summary>
        void RefreshSafeArea(bool force)
        {
            var screen = new Vector2Int(Screen.width, Screen.height);
            if (!force && Screen.safeArea == lastSafeArea && screen == lastScreen && Screen.dpi == lastDpi) return;
            lastDpi = Screen.dpi;   // a foldable's two screens may differ
            lastSafeArea = Screen.safeArea;
            lastScreen = screen;
            if (runtimePanel != null) runtimePanel.scale = CurrentScale();   // rotation, split screen, foldables
            SafeArea.Apply(shell.SafeRoot);
        }

        void OnDestroy()
        {
            if (instance != this) return;
            shell?.Dispose();
            if (runtimePanel != null) Destroy(runtimePanel);
            instance = null;
            Context = null;
        }
    }
}
