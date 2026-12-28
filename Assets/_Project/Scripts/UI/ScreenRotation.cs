using System;
using UnityEngine;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The phone's rotation (28 Dec 2026): the app is portrait only (Player Settings), except while a screen with
    /// <see cref="AppScreen.AllowsRotation"/> is shown (the PDF reader). The ScreenManager sets it on every switch, so
    /// however the reader is left (Back, log out, account gone) the phone returns to portrait. The user's own rotation
    /// lock is respected. Large screens ignore the portrait lock anyway (Android 16).
    /// </summary>
    public static class ScreenRotation
    {
        /// <summary>Whether the phone may turn to landscape now.</summary>
        public static bool Allowed { get; private set; }

        /// <summary>Changes the device (tests set a fake).</summary>
        public static Action<bool> Apply = ApplyToDevice;

        public static void Set(bool allowed)
        {
            if (Allowed == allowed) return;   // the normal case: nothing is touched
            Allowed = allowed;
            Apply?.Invoke(allowed);
        }

        public static void Reset()
        {
            Allowed = false;
            Apply = ApplyToDevice;
        }

        static void ApplyToDevice(bool allowed)
        {
            // Only Android has the in-app reader; the iOS build supports portrait only.
            if (Application.platform != RuntimePlatform.Android) return;
            Screen.autorotateToPortrait = true;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = allowed;
            Screen.autorotateToLandscapeRight = allowed;
            Screen.orientation = allowed ? ScreenOrientation.AutoRotation : ScreenOrientation.Portrait;
        }
    }
}
