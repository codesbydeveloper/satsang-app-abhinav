using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>Inset sizes (in panel units) that keep content clear of notches, cutouts and gesture bars.</summary>
    public readonly struct SafeAreaInsets
    {
        public readonly float Left, Top, Right, Bottom;

        public SafeAreaInsets(float left, float top, float right, float bottom)
        {
            Left = left; Top = top; Right = right; Bottom = bottom;
        }
    }

    /// <summary>Applies Screen.safeArea to a UI Toolkit element as padding. Call Apply again when the screen size or orientation changes.</summary>
    public static class SafeArea
    {
        /// <summary>
        /// Converts a safe area in screen pixels (origin bottom-left, as Screen.safeArea reports it)
        /// into insets in panel units (origin top-left, scaled by the PanelSettings scale mode).
        /// </summary>
        public static SafeAreaInsets ComputeInsets(Rect safeArea, Vector2 screenPixels, Vector2 panelSize)
        {
            if (screenPixels.x <= 0 || screenPixels.y <= 0) return default;
            float sx = panelSize.x / screenPixels.x;
            float sy = panelSize.y / screenPixels.y;
            return new SafeAreaInsets(
                Mathf.Max(0, safeArea.xMin) * sx,
                Mathf.Max(0, screenPixels.y - safeArea.yMax) * sy,
                Mathf.Max(0, screenPixels.x - safeArea.xMax) * sx,
                Mathf.Max(0, safeArea.yMin) * sy);
        }

        /// <summary>
        /// The safe area narrowed by the system bars (screen pixels, origin bottom-left): each edge keeps whichever
        /// inset is larger, Screen.safeArea's or the bar's. Screen.safeArea alone misses Android's navigation bar in
        /// our fullscreen app (Part 8 phone test: "Delete account" sat behind the 3-button bar).
        /// </summary>
        public static Rect Merge(Rect safeArea, Vector2 screenPixels, SafeAreaInsets barsPixels)
        {
            float left = Mathf.Max(safeArea.xMin, barsPixels.Left);
            float bottom = Mathf.Max(safeArea.yMin, barsPixels.Bottom);
            float right = Mathf.Min(safeArea.xMax, screenPixels.x - barsPixels.Right);
            float top = Mathf.Min(safeArea.yMax, screenPixels.y - barsPixels.Top);
            return Rect.MinMaxRect(left, bottom, Mathf.Max(left, right), Mathf.Max(bottom, top));
        }

        /// <summary>The device safe area in screen pixels, including Android's system bars (<see cref="SystemInsets"/>).</summary>
        public static Rect Current => Merge(Screen.safeArea, new Vector2(Screen.width, Screen.height), SystemInsets.Bars);

        /// <summary>Sets padding on <paramref name="element"/> so its children stay inside the device safe area.</summary>
        public static void Apply(VisualElement element)
        {
            var root = element?.panel?.visualTree;
            if (root == null) return;
            var panelSize = new Vector2(root.layout.width, root.layout.height);
            if (float.IsNaN(panelSize.x) || panelSize.x <= 0) return;

            var insets = ComputeInsets(Current, new Vector2(Screen.width, Screen.height), panelSize);
            element.style.paddingLeft = insets.Left;
            element.style.paddingTop = insets.Top;
            element.style.paddingRight = insets.Right;
            element.style.paddingBottom = insets.Bottom;
        }

        /// <summary>Screen pixels → panel units (vertical), e.g. for the keyboard height.</summary>
        public static float ToPanel(VisualElement anyInPanel, float screenPixels)
        {
            var root = anyInPanel?.panel?.visualTree;
            if (root == null || Screen.height <= 0) return screenPixels;
            return screenPixels * root.layout.height / Screen.height;
        }
    }

    /// <summary>
    /// Android's own insets, read through JNI (zero in the editor and on iOS, where Screen.safeArea is complete):
    /// the visible system bars + display cutout, and the on-screen keyboard height. In screen pixels.
    /// AppBootstrap calls <see cref="Refresh"/> a few times a second (the navigation bar can appear and hide).
    /// </summary>
    public static class SystemInsets
    {
        /// <summary>Status bar, navigation bar and cutout (left, top, right, bottom).</summary>
        public static SafeAreaInsets Bars { get; private set; }

        /// <summary>Keyboard height from the bottom of the screen (0 when closed or unknown).</summary>
        public static float Keyboard { get; private set; }

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject decorView;
        static int sdk;
        static bool failed;
#endif

        /// <summary>Reads the insets again. True if the bars changed (the safe area must be applied again).</summary>
        public static bool Refresh()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (failed) return false;
            try
            {
                var before = Bars;
                Read();
                return before.Left != Bars.Left || before.Top != Bars.Top || before.Right != Bars.Right || before.Bottom != Bars.Bottom;
            }
            catch (System.Exception e)
            {
                failed = true;   // once: Screen.safeArea alone is still applied
                Debug.LogWarning("SystemInsets: Android insets not available: " + e.Message);
            }
#endif
            return false;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static void Read()
        {
            if (decorView == null)
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                if (activity == null) return;
                using var window = activity.Call<AndroidJavaObject>("getWindow");
                decorView = window.Call<AndroidJavaObject>("getDecorView");
                using var version = new AndroidJavaClass("android.os.Build$VERSION");
                sdk = version.GetStatic<int>("SDK_INT");
            }
            int height = decorView.Call<int>("getHeight");
            using var insets = decorView.Call<AndroidJavaObject>("getRootWindowInsets");
            if (insets == null || height <= 0) return;
            float k = Screen.height / (float)height;   // window pixels → Unity screen pixels
            if (sdk >= 30)
            {
                using var type = new AndroidJavaClass("android.view.WindowInsets$Type");
                int bars = type.CallStatic<int>("systemBars") | type.CallStatic<int>("displayCutout");
                using var b = insets.Call<AndroidJavaObject>("getInsets", bars);
                Bars = new SafeAreaInsets(b.Get<int>("left") * k, b.Get<int>("top") * k, b.Get<int>("right") * k, b.Get<int>("bottom") * k);
                using var ime = insets.Call<AndroidJavaObject>("getInsets", type.CallStatic<int>("ime"));
                Keyboard = ime.Get<int>("bottom") * k;
            }
            else
            {
                // Before Android 11: the stable insets are the bars without the keyboard.
                Bars = new SafeAreaInsets(insets.Call<int>("getStableInsetLeft") * k, insets.Call<int>("getStableInsetTop") * k,
                    insets.Call<int>("getStableInsetRight") * k, insets.Call<int>("getStableInsetBottom") * k);
                Keyboard = 0f;
            }
        }
#endif
    }
}
