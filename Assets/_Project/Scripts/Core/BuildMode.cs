using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Core
{
    /// <summary>
    /// Release build (not the editor, not a Development Build) or development build. Release builds: no developer
    /// menus, no [Boot] trace, only errors and exceptions logged, Production API over https (ApiSettings).
    /// Development builds and the editor keep everything.
    /// </summary>
    public static class BuildMode
    {
        public static bool IsRelease => !Debug.isDebugBuild;

        /// <summary>UI preview, Motion preview and every other developer menu.</summary>
        public static bool DevToolsEnabled => !IsRelease;

        /// <summary>
        /// A developer-only element (e.g. the "UI preview (developer)" button): removed from the screen in release
        /// builds, so it can be neither seen nor reached.
        /// </summary>
        public static T DevOnly<T>(T element) where T : VisualElement => DevOnly(element, IsRelease);

        public static T DevOnly<T>(T element, bool releaseBuild) where T : VisualElement
        {
            if (releaseBuild) element.RemoveFromHierarchy();
            return element;
        }

        /// <summary>Release builds log errors and exceptions only (no trace, no warnings). Called first in AppBootstrap.</summary>
        public static void ApplyLogging()
        {
            if (IsRelease) Debug.unityLogger.filterLogType = LogType.Error;
        }
    }
}
