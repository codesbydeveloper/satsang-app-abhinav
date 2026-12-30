using UnityEngine;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Panel scale so that 1 USS px ≈ 1 dp (the design spec's units: buttons 56, body text 18). The layout's short side:
    ///  * phones and small foldables: their own dp, about 412, at least <see cref="MinShortSide"/> (a Galaxy Fold's cover);
    ///  * small tablets and open foldables: up to <see cref="TabletShortSide"/> dp;
    ///  * larger tablets: more room (30 Dec 2026), so that nothing is drawn more than <see cref="MaxMagnification"/> times its
    ///    dp size. A 12.9 inch iPad gets about 920 dp instead of a doubled 600 dp layout; the content stays a centred column.
    /// The editor uses the Game view's real size (<see cref="EditorShortDp"/>).
    /// </summary>
    public static class UiScale
    {
        public const float PhoneShortSide = 412f;   // typical Android phone width in dp (also when the dpi is unknown)
        public const float MinShortSide = 360f;
        public const float TabletShortSide = 600f;
        /// <summary>Tablets are held further away than phones, so things are drawn a little larger there, at most this much.</summary>
        public const float MaxMagnification = 1.35f;
        /// <summary>The widest layout (a screen larger than any tablet).</summary>
        public const float LargestShortSide = 960f;

        /// <summary>Editor: a Game view this narrow (or narrower) with a phone's shape is a size in dp, a wider one device pixels.</summary>
        const int EditorPhoneMaxDp = 500;
        /// <summary>Editor: a tablet's short side up to this is a size in dp, more is device pixels at 2 per dp.</summary>
        const int EditorTabletMaxDp = 1100;
        /// <summary>Editor: long side / short side of a phone (16:9 and taller).</summary>
        const float EditorPhoneShape = 1.7f;

        /// <param name="dpi">Screen.dpi (0 if unknown). Not used in the editor (there it is the monitor's).</param>
        public static float For(int width, int height, float dpi, bool isEditor)
        {
            int shortPx = Mathf.Min(width, height);
            if (shortPx <= 0) return 1f;
            float shortDp = isEditor ? EditorShortDp(width, height) : dpi > 0 ? shortPx / (dpi / 160f) : PhoneShortSide;
            return shortPx / LayoutShortSide(shortDp);
        }

        /// <summary>The layout's short side (USS px) for a screen whose short side is <paramref name="shortDp"/> dp.</summary>
        public static float LayoutShortSide(float shortDp) => shortDp <= TabletShortSide
            ? Mathf.Max(shortDp, MinShortSide)
            : Mathf.Clamp(shortDp / MaxMagnification, TabletShortSide, LargestShortSide);

        /// <summary>
        /// The Game view's short side in dp. Sizes like 360 × 640, 800 × 1280 or 1024 × 1366 are dp as they are (menu
        /// Satsang Spark → Dev → Screen Size); device pixels work too: 1080 × 2400 is a phone, 2048 × 2732 a tablet.
        /// </summary>
        public static float EditorShortDp(int width, int height)
        {
            int shortPx = Mathf.Min(width, height), longPx = Mathf.Max(width, height);
            if (shortPx <= 0) return PhoneShortSide;
            if (longPx >= shortPx * EditorPhoneShape) return shortPx <= EditorPhoneMaxDp ? shortPx : PhoneShortSide;
            return shortPx <= EditorTabletMaxDp ? shortPx : shortPx / 2f;
        }
    }
}
