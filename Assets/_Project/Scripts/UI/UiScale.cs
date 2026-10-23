using UnityEngine;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Panel scale so that 1 USS px ≈ 1 dp (the design spec's units: buttons 56, body text 18). Phones get a layout
    /// about 412 px wide, scaled to the screen; tablets get more room (up to 600 px on the short side) instead of a
    /// blown-up phone layout. In the editor the Game view is treated as a phone.
    /// </summary>
    public static class UiScale
    {
        public const float PhoneShortSide = 412f;   // typical Android phone width in dp
        public const float MinShortSide = 360f;
        public const float MaxShortSide = 600f;     // tablets: more room, same physical sizes

        /// <param name="dpi">Screen.dpi (0 if unknown).</param>
        public static float For(int width, int height, float dpi, bool isEditor)
        {
            int shortPx = Mathf.Min(width, height);
            if (shortPx <= 0) return 1f;
            float shortDp = !isEditor && dpi > 0 ? shortPx / (dpi / 160f) : PhoneShortSide;
            float designShort = Mathf.Clamp(shortDp, MinShortSide, MaxShortSide);
            return shortPx / designShort;
        }
    }
}
