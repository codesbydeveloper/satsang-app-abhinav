using UnityEditor;
using UnityEngine;

namespace SatsangSpark.Editor
{
    /// <summary>Editor-only helpers for testing the app flow (never part of a player build).</summary>
    public static class DevMenu
    {
        /// <summary>
        /// Forgets everything this editor stored for the app: language choice, Explore profile, unsent choices and the
        /// development stand-in for secure storage (session). The next Play starts like a fresh install: Splash → Language.
        /// On a phone: Settings → Apps → Satsang Spark → Storage → Clear storage (or uninstall).
        /// </summary>
        [MenuItem("Satsang Spark/Dev/Reset to First Launch")]
        public static void ResetToFirstLaunch()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Reset to first launch", "Stop Play mode first, then reset.", "OK");
                return;
            }
            PlayerPrefs.DeleteAll();
            PlayerPrefs.Save();
            Debug.Log("Satsang Spark: device data cleared; the next Play starts at the Language screen.");
        }
    }
}
