using System;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace SatsangSpark.UI
{
    /// <summary>
    /// The phone's "reduce motion" setting. Unity has no API for it:
    /// Android: Settings → Accessibility → "Remove animations" sets animator_duration_scale to 0.
    /// iOS: UIAccessibilityIsReduceMotionEnabled() via Assets/Plugins/iOS/ReduceMotion.mm.
    /// </summary>
    public static class ReduceMotionSetting
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern bool _SatsangSpark_IsReduceMotionEnabled();
#endif

        public static bool IsEnabled()
        {
            try
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var resolver = activity.Call<AndroidJavaObject>("getContentResolver");
                using var global = new AndroidJavaClass("android.provider.Settings$Global");
                return global.CallStatic<float>("getFloat", resolver, "animator_duration_scale", 1f) == 0f;
#elif UNITY_IOS && !UNITY_EDITOR
                return _SatsangSpark_IsReduceMotionEnabled();
#else
                return false;   // editor: use the "Simulate reduce motion" toggle in UI preview
#endif
            }
            catch (Exception e)
            {
                Debug.LogWarning("ReduceMotionSetting: could not read the system setting: " + e.Message);
                return false;
            }
        }
    }
}
