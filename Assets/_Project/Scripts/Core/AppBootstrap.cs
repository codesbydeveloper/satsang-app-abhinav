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
        const string LanguagePrefKey = "ss_lang";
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
        float nextReachabilityCheck;
        bool booting;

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
            BootLog.Step($"Awake: Satsang Spark {Application.version} on {Application.platform}");
            EnsurePanelSettings();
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
            Debug.LogError($"[Boot] UIDocument on '{name}' has no Panel Settings, so no UI can be drawn. Assign {PanelSettingsPath}.");
        }

        void Start()
        {
            if (instance != this) return;

            var api = new ApiClient(new PlayerPrefsTokenStore());
            var auth = new AuthService(api);
            BootLog.Step($"Services created (ApiClient → {SafeBaseUrl()})");

            var doc = GetComponent<UIDocument>();
            shell = new AppShell(doc.rootVisualElement);
            BootLog.Step($"Shell loaded from Resources/{AppShell.UxmlPath}.uxml; on a panel: {(shell.Root.panel != null ? "yes" : "NO – nothing will draw")}");
            var storeUrl = StoreLinks.For(Application.platform, Application.identifier, appStoreId);

            Context = new AppServices(api, auth, shell, Boot, storeUrl);
            Context.Screens = new ScreenManager(shell.ScreenLayer, Context);
            Context.Screens.ScreenChanged += OnScreenChanged;
            Context.Screens.ConfirmExit = ConfirmExit;
            Context.Screens.ExitApp = ExitApp;
            api.SessionExpired += OnSessionExpired;

            shell.Root.RegisterCallback<GeometryChangedEvent>(_ => RefreshSafeArea(force: true));
            Boot();
        }

        static string SafeBaseUrl()
        {
            try { return ApiConfig.BaseUrl; }
            catch (Exception e) { return "NO URL: " + e.Message; }
        }

        void OnScreenChanged(AppScreen screen)
        {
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

            var saved = PlayerPrefs.GetString(LanguagePrefKey, Loc.English);
            if (Loc.HasLanguage(saved)) Loc.SetLanguage(saved);
            BootLog.Step($"Strings loaded (en: {(englishStrings != null ? "yes" : "MISSING")}, gu: {(gujaratiStrings != null ? "yes" : "MISSING")}); language {Loc.Language}");
            Loc.LanguageChanged += () =>
            {
                PlayerPrefs.SetString(LanguagePrefKey, Loc.Language);
                PlayerPrefs.Save();
            };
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
                BootLog.Step($"Boot outcome: {result.Outcome}");
                switch (result.Outcome)
                {
                    case BootOutcome.UpdateRequired:
                        screens.ResetTo(new UpdateRequiredScreen(Application.version, result.Config.minAppVersion));
                        break;
                    case BootOutcome.LoggedIn:
                        screens.ResetTo(new HomeScreen());
                        break;
                    case BootOutcome.LoggedOut:
                        screens.ResetTo(new WelcomeScreen());
                        break;
                    default:
                        screens.ResetTo(new OfflineScreen());
                        break;
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (this != null) screens.ResetTo(new OfflineScreen());
            }
            finally { booting = false; }
        }

        void OnSessionExpired()
        {
            Context.Screens.ResetTo(new WelcomeScreen());
            shell.Toast(Loc.Get("session.expired"));
        }

        void Update()
        {
            if (shell == null) return;
            RefreshSafeArea(force: false);
            if (BackPressed()) HandleBack();
            if (Time.unscaledTime >= nextReachabilityCheck)
            {
                nextReachabilityCheck = Time.unscaledTime + 1f;
                UpdateOfflineBanner();
            }
        }

        void HandleBack()
        {
            BootLog.Step($"Back pressed on {Context.Screens.Current?.GetType().Name} (back stack: {Context.Screens.Count})");
            Context.Screens.HandleBackButton();
        }

        static bool BackPressed()
        {
            // The Input System reports the Android back button / back gesture as the Escape key.
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Escape);
#else
            return false;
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

        void RefreshSafeArea(bool force)
        {
            var screen = new Vector2Int(Screen.width, Screen.height);
            if (!force && Screen.safeArea == lastSafeArea && screen == lastScreen) return;
            lastSafeArea = Screen.safeArea;
            lastScreen = screen;
            SafeArea.Apply(shell.SafeRoot);
        }

        void OnDestroy()
        {
            if (instance != this) return;
            shell?.Dispose();
            instance = null;
            Context = null;
        }
    }
}
