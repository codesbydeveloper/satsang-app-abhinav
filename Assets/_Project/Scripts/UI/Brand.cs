using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>How a screen looks: the warm default, the navy brand (startup: Splash, Language, Welcome, Explore) or
    /// light (#F7F8FC) form screens with a navy header (Sign Up, Login).</summary>
    public enum ScreenLook { Default, Navy, Light }

    public static class Brand
    {
        public const string NavyClass = "screen--navy";
        public const string LightClass = "screen--light";

        public static string ClassOf(ScreenLook look) =>
            look == ScreenLook.Navy ? NavyClass : look == ScreenLook.Light ? LightClass : null;

        /// <summary>True inside a navy screen (orange glows and embers instead of gold and petals).</summary>
        public static bool IsNavy(VisualElement element)
        {
            for (var e = element; e != null; e = e.parent)
                if (e.ClassListContains(NavyClass)) return true;
            return false;
        }

        /// <summary>
        /// The colour behind the screens (also under the status bar and while one screen fades into the next), so
        /// moving between navy screens never flashes cream.
        /// </summary>
        public static Color BackdropOf(ScreenLook look) =>
            look == ScreenLook.Navy ? AnimationConfig.NavyDeep
            : look == ScreenLook.Light ? AnimationConfig.ContentBackground
            : AnimationConfig.Background;
    }
}
