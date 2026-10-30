using UnityEngine;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Shares a short text with other apps. Android: the system share sheet (ACTION_SEND through JNI, no plugin file).
    /// Elsewhere (iOS until a share plugin is reviewed, the editor): the text is copied instead. Returns true when the
    /// share sheet opened, false when the text was copied (the caller says "Copied").
    /// </summary>
    public static class ShareSheet
    {
        public static bool Share(string text, string chooserTitle)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var intentClass = new AndroidJavaClass("android.content.Intent"))
                using (var intent = new AndroidJavaObject("android.content.Intent"))
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    intent.Call<AndroidJavaObject>("setAction", intentClass.GetStatic<string>("ACTION_SEND"));
                    intent.Call<AndroidJavaObject>("setType", "text/plain");
                    intent.Call<AndroidJavaObject>("putExtra", intentClass.GetStatic<string>("EXTRA_TEXT"), text);
                    using (var chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, chooserTitle))
                        activity.Call("startActivity", chooser);
                }
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("ShareSheet: share sheet failed (" + e.GetType().Name + "); copied instead");
            }
#endif
            GUIUtility.systemCopyBuffer = text;
            return false;
        }

        /// <summary>Copies the text (the code itself, never logged).</summary>
        public static void Copy(string text) => GUIUtility.systemCopyBuffer = text;
    }
}
