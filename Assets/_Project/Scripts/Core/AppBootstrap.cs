using System;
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
            LoadStrings();
        }

        void Start()
        {
            if (instance != this) return;

            var api = new ApiClient(new PlayerPrefsTokenStore());
            var auth = new AuthService(api);
            shell = new AppShell(GetComponent<UIDocument>().rootVisualElement);
            var storeUrl = StoreLinks.For(Application.platform, Application.identifier, appStoreId);

            Context = new AppServices(api, auth, shell, Boot, storeUrl);
            Context.Screens = new ScreenManager(shell.ScreenLayer, Context);
            Context.Screens.ScreenChanged += _ => UpdateOfflineBanner();
            api.SessionExpired += OnSessionExpired;

            shell.Root.RegisterCallback<GeometryChangedEvent>(_ => RefreshSafeArea(force: true));
            Boot();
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
                screens.ResetTo(new SplashScreen());
                var result = await BootFlow.Run(Application.version, Context.Auth.GetConfig, Context.Auth.TryResume);
                if (this == null) return;   // app closed while waiting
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
            if (shell.HandleBack()) return;
            if (Context.Screens.Back()) return;
            MoveTaskToBack();
        }

        static bool BackPressed()
        {
            // Android reports its back button / back gesture as the Escape key.
            bool pressed = false;
#if ENABLE_INPUT_SYSTEM
            pressed |= Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            pressed |= Input.GetKeyDown(KeyCode.Escape);
#endif
            return pressed;
        }

        /// <summary>Back on the root screen: send the app to the background like other Android apps (no quit).</summary>
        static void MoveTaskToBack()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                activity.Call<bool>("moveTaskToBack", true);
            }
            catch (Exception e) { Debug.LogException(e); }
#endif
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
