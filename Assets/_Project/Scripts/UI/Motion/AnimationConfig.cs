using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Every motion timing, easing and colour used from C#, in one place. The USS side lives in Theme.uss (:root
    /// --color-* and --motion-*); ThemeConfigTests fails if the two copies drift apart.
    /// Style: calm, graceful, warm. Ease-out only, small distances, never bouncy.
    /// </summary>
    public static class AnimationConfig
    {
        // ---- Durations (ms) ----
        public const int Press = 120;            // --motion-press: button / card press and release
        public const int Select = 250;           // --motion-select: card selection glow + check bloom
        public const int Fade = 180;             // --motion-fade: overlays, banner, every reduced-motion fade
        public const int Screen = 300;           // total screen change: the old screen fades out, then the new one fades in
        public const int ScreenOut = 120;        // outgoing screen fade (the new one waits for it: no overlap)
        public const int ScreenIn = 260;         // incoming screen fade + rise
        public const int Sheet = 280;            // bottom sheet (date picker) slide-up
        public const int Popup = 220;            // confirm popup: backdrop fade + card 0.95 → 1
        public const int Toast = 260;            // toast slide-up
        public const int ToastHold = 2500;       // toast visible time
        public const int StaggerStep = 60;       // delay between staggered elements
        public const int StaggerMaxItems = 8;    // later items share the last delay (entrance stays < 0.8 s)
        public const int Shake = 380;            // gentle shake (wrong answer)
        public const int CountUp = 900;          // Sparks counting up
        public const int Celebrate = 1100;       // glow + petal burst
        public const int CongratsSecondBurst = 700;   // "Congratulations": the second, softer petal burst
        public const int Breathe = 2800;         // one full breath (the Spark: loader, heroes)
        public const int Shimmer = 1100;         // golden sweep across a title
        public const int SplashArtFade = 600;
        public const int MascotBounce = 2400;    // one gentle hop + wave of the Congratulations mascot (client, 3 Nov 2026)
        public const int StatusSpinTurn = 900;   // one turn of the small "Checking…" spinner (username check, client 31 Oct)
        public const int SpinWheel = 4200;       // Daily Spark Spin: the wheel slows down to the server segment (reduce motion: none)
        public const int SpinWheelTurns = 5;     // full turns before it stops
        public const int AmbientCycleMin = 14000, AmbientCycleMax = 22000;   // one float of an ambient petal

        // ---- Distances / scales ----
        public const float ScreenSlide = 16f;    // px the incoming screen rises
        public const float StaggerSlide = 12f;
        public const float ToastSlide = 24f;
        public const float BannerSlide = 12f;
        public const float PressScale = 0.97f;   // --motion-press-scale
        public const float PopupStartScale = 0.95f;
        public const float BloomStartScale = 0.6f;
        public const float BreatheScale = 1.05f;
        public const float ShakeDistance = 6f;
        public const float MascotHop = 8f;       // px the mascot rises at the top of its hop
        public const float MascotTilt = 3f;      // degrees it sways while waving
        public const int CelebratePetals = 14;
        public const int MilestoneBurstGap = 380;   // streak milestone: ms between the bursts of its little firework
        public const int AmbientParticles = 9;

        // ---- Easing (C# tweens and USS transitions use the same curve) ----
        public static readonly EasingMode UssEase = EasingMode.EaseOutCubic;
        public static float EaseOut(float t) => 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);
        public static float EaseInOut(float t)
        {
            t = Mathf.Clamp01(t);
            return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
        }

        // ---- Colours (brand since Oct 2026: light #F7F8FC, navy text, orange accents; keep equal to Theme.uss) ----
        public static readonly Color Background = Hex("#F7F8FC");      // --color-bg (light, brand)
        public static readonly Color Surface = Hex("#FFFFFF");         // --color-surface
        public static readonly Color Peach = Hex("#E3E8F2");           // --color-peach (soft navy tint; name kept)
        public static readonly Color Primary = Hex("#F47B20");         // --color-primary (brand orange)
        public static readonly Color PrimaryPressed = Hex("#D9661A");  // --color-primary-pressed
        public static readonly Color Gold = Hex("#FF9A3C");            // --color-gold (accent: brand orange-light; name kept)
        public static readonly Color GoldGlow = Hex("#FFB25B");        // --color-gold-glow (brand orange-glow)
        public static readonly Color Text = Hex("#14254A");            // --color-text (navy)
        public static readonly Color TextSecondary = Hex("#5B6785");   // --color-text-secondary (navy-grey)
        public static readonly Color Success = Hex("#4CAF7A");         // --color-success
        public static readonly Color Error = Hex("#E06A5A");           // --color-error

        // ---- Brand (client, Oct 2026: navy + orange + the Spark; startup flow; exact codes from the client later) ----
        public static readonly Color NavyDeep = Hex("#0B1733");          // --color-navy-deep: gradient ends, backdrop
        public static readonly Color Navy = Hex("#14254A");              // --color-navy: gradient middle, headings
        public static readonly Color NavyCard = Hex("#16295A");          // --color-navy-card: cards on navy
        public static readonly Color BrandOrange = Hex("#F47B20");       // --color-brand-orange (= saffron primary)
        public static readonly Color OrangeLight = Hex("#FF9A3C");       // --color-orange-light: gradient end, links on navy
        public static readonly Color OrangeGlow = Hex("#FFB25B");        // --color-orange-glow: glows, Spark, particles
        public static readonly Color OnNavy = Hex("#FFFFFF");            // --color-on-navy: text on navy
        public static readonly Color OnNavySecondary = Hex("#B8C4E0");   // --color-on-navy-secondary
        public static readonly Color ContentBackground = Hex("#F7F8FC"); // --color-content-bg: light form screens

        // ---- Tab backgrounds (TabBackground, client pictures 21 Dec 2026): = --color-tab-* ----
        public static readonly Color TabLearn = Hex("#3B2170");           // dark purple
        public static readonly Color TabPlay = Hex("#5A1E00");            // dark brown
        public static readonly Color TabPuzzles = Hex("#0B2F66");         // dark blue
        public static readonly Color TabQuizzes = Hex("#04402F");         // dark green

        // ---- Festive background (SetupBackground: the client's picture "REFERENCE FOR BG", 16 / 18 Nov 2026) ----
        public static readonly Color SetupTopFill = Hex("#011246");       // the picture's top navy (sampled): fills the gap above it
        public const float SetupStarMin = 0.3f, SetupStarMax = 0.6f;      // the twinkling Sparks stay subtle (peak opacity)
        public const int SetupTwinkleMin = 2400, SetupTwinkleMax = 4800; // one twinkle of a star (ms)
        // ---- Congratulations page (CongratsArt / CongratsMotion; client reference "CONGRATS REFERENCE PAGE", 18 Nov 2026) ----
        public static readonly Color CongratsGold = Hex("#FFC23A");       // = --color-festive-gold: ring, sparkles, lotus, chip
        public static readonly Color CongratsGoldLight = Hex("#FFE7A3");  // orbit swoosh, lotus edges
        public static readonly Color CongratsGlow = Hex("#FFB85C");       // halo and platform glow
        public static readonly Color CongratsRays = Hex("#F47B20");       // the little lines beside the name (brand orange)
        public static readonly Color CongratsBubble = Hex("#FFF6E5");     // = --color-cream: the drawn speech bubble's fill (19 Nov 2026)
        public const int CongratsTwinkleMin = 1800, CongratsTwinkleMax = 3600;   // one twinkle of a sparkle (ms)
        public const int CongratsGlowPulse = 4000;                        // one slow pulse of the glow behind the mascot (ms)
        public const int CongratsTick = 50;                               // 20 updates a second: smooth for slow fades
        public const int SetupTick = 50;                                  // twinkle / pulse update (ms): 20 per second is smooth for slow fades
        // ---- Game-style Home (client mockup + art, 2 Dec 2026; HomeBackground, HomeScreen) ----
        public const float HomePulseScale = 1.04f;                        // the ready spin icon / Featured card breathe gently
        public const int HomePulse = 3200;                                // one slow pulse (ms)
        public const float HomeTapScale = 0.92f;                          // a ring / bar icon dips to this on a tap, then springs back
        public const int HomeTap = 220;                                   // the whole tap bounce (ms)
        /// <summary>home_header's top row, sampled at 9 points left → right (phone fit, 2 Dec 2026): the sky above it, behind the top bar.</summary>
        public static readonly Color[] HomeSkyTop =
        {
            Hex("#240361"), Hex("#2D0275"), Hex("#300278"), Hex("#30037A"), Hex("#30027E"), Hex("#2F037A"), Hex("#30037A"), Hex("#2B0272"), Hex("#230361"),
        };
        /// <summary>The plain navy of home_bg below its divider line (its top rows since 16 Dec 2026): the room above the picture on tall phones.</summary>
        public static readonly Color HomeNavy = Hex("#001D75");
        /// <summary>
        /// Left and right of a home_bg narrower than the screen (tablets, open foldables), from its top to its bottom, evenly
        /// spaced: the colours of its outer columns (measured; the garden part smoothed to dark greens).
        /// </summary>
        public static readonly Color[] HomeSides =
        {
            HomeNavy, HomeNavy, HomeNavy, HomeNavy, HomeNavy, HomeNavy, Hex("#001C74"), Hex("#001C75"), Hex("#001C76"), Hex("#021D77"),
            Hex("#011D7B"), Hex("#011D7F"), Hex("#002084"), Hex("#012490"), Hex("#01289F"), Hex("#1A2DB4"), Hex("#6A3AC4"), Hex("#6B41C0"),
            Hex("#3A3358"), Hex("#1E2A1C"), Hex("#2B3716"), Hex("#38412A"), Hex("#3F4A33"), Hex("#4A4A5C"), Hex("#4A4A66"),
        };
        public static readonly Color HomeLogoShade = new Color(0.02f, 0.02f, 0.12f, 0.55f);   // the soft dark glow behind the Home logo (centre alpha)
        public static readonly Color HomeGold = CongratsGold;             // status pills, sparkles, greeting lines (= --color-festive-gold)

        // ---- Daily Spark Spin wheel (client feedback, 3 Dec 2026; SpinWheel / SpinArt) ----
        public static readonly Color SpinGoldDark = Hex("#B07415");        // rim base, outlines of gold shapes
        public static readonly Color SpinGoldLight = Hex("#FFF0B8");       // rim highlight, lit gem lights
        public static readonly Color SpinRuby = Hex("#D7263D");            // the jewel in the pointer
        public const float SpinGlowAlpha = 0.55f;                          // the soft outer glow's strongest alpha (at the rim)
        public const int SpinTwinkle = 130;                                // rim lights swap while the wheel turns (ms)
        public const int SpinFlash = 220;                                  // after it stops: the lights flash this often …
        public const int SpinFlashCount = 6;                               // … this many times (reduce motion: none)

        // The result box (client, 16 Dec 2026; SpinWin): glossy panel top → middle → bottom, the gold pill, the pop and burst.
        public static readonly Color SpinWinTop = Hex("#5A22B8"), SpinWinMiddle = Hex("#35127F"), SpinWinBottom = Hex("#0B0F3F");
        public static readonly Color SpinWinPillTop = Hex("#FFE58A"), SpinWinPillBottom = Hex("#F2A51E");
        public const int SpinWinPop = 420;                                 // the box pops in with a small overshoot (ms)
        public const float SpinWinPopStart = 0.55f;                        // … from this scale
        public const int SpinWinBurst = 700;                               // the sparkles fly out behind it (ms), then rest there

        /// <summary>Orange selection glow on navy (language cards, Sign Up card).</summary>
        public static readonly Color BrandGlow = new Color(OrangeGlow.r, OrangeGlow.g, OrangeGlow.b, 0.70f);

        // Glow (phone test, 30 Oct): never a solid disc. A large logo gets a very soft radial gradient, orange-gold →
        // fully transparent, at most LogoGlowPeak in the centre (under the emblem) and no visible edge, so it never
        // reads as a brown circle on navy. Icons, chips and banners get no halo at all. Theme.uss: --glow-logo-size.
        public const float LogoGlowSize = 1.3f;       // --glow-logo-size: the soft fade reaches a little past the hero
        public const float LogoGlowPeak = 0.25f;      // alpha in the very centre (≤ 0.25–0.30, client)

        // Dress Up redesign (5 Dec 2026, contract mockups docs/dressup-mockup-*.png): warm cream / gold panels. The same
        // codes as the Theme.uss --color-dressup-* variables (DressUpRedesign5DecTests).
        public static readonly Color DressUpGold = Hex("#C8902E");         // --color-dressup-gold: ornaments, icon accents, borders
        public static readonly Color DressUpGoldLight = Hex("#F6DE9C");    // --color-dressup-gold-light: arch light, highlights
        public static readonly Color DressUpMaroon = Hex("#6B1F1A");       // --color-dressup-maroon: titles, drawn icons
        public static readonly Color DressUpBlue = Hex("#2F7FD8");         // --color-dressup-blue: Krishna's button and ornament
        public static readonly Color DressUpCream = Hex("#FFF8EC");        // --color-dressup-cream: panels
        public static readonly Color DressUpStageTop = Hex("#F4E2BF");     // the drawn temple stage: wall at the top
        public static readonly Color DressUpStageBottom = Hex("#D8B072");  // … and the floor
        public static readonly Color DressUpArchGlow = Hex("#FFF7E2");     // the soft light inside the arch
        public static readonly Color DressUpPillar = Hex("#E7C88C");       // the pillars beside the arch

        // Word Search (Milestone 3): each found word keeps its own colour on the grid and in the word list, cycled
        // (= Theme.uss --color-wordsearch-1 … 8; Puzzles10DecTests). Soft and bright, navy text stays readable on all.
        public static readonly Color[] WordSearchColors =
        {
            Hex("#FFC23A"), Hex("#6FCF97"), Hex("#6EC1F0"), Hex("#F48FB1"),
            Hex("#F7A35C"), Hex("#B39DDB"), Hex("#4DD0C0"), Hex("#C5E1A5"),
        };

        public const int WordSearchHintFlash = 1600;   // ms the hint cell glows (reduce motion: it simply shows that long)
        public const int WordSearchHintPulse = 400;    // ms per on / off step of the hint glow
        public const int WordSearchFinishPause = 900;  // ms of the "found every word" moment before complete is sent
        // Guess the Difference (Milestone 3)
        public const int DifferenceHintPulses = 3;     // the hint ring pulses 3 times …
        public const int DifferenceHintPulse = 800;    // … ms each (grows by DifferenceHintGrow and back) …
        public const int DifferenceHintFade = 600;     // … then the ring and the dimming fade out
        public const int DifferenceHintGlow = DifferenceHintPulses * DifferenceHintPulse + DifferenceHintFade;   // 3000 ms in all
        public const float DifferenceHintGrow = 0.12f; // the ring's extra scale at the top of a pulse (reduce motion: none)
        public const int DifferenceHintTick = 33;      // ms between animation steps (~30 fps; opacity / scale only)
        public const int DifferenceMissHold = 450;     // ms the small red X of a miss stays before it fades
        public const int DifferenceMissFade = 350;     // ms of its fade
        public const int DifferenceFinishPause = 900;  // ms of the "found every difference" moment before complete is sent
        // Jigsaw (Milestone 3); its hint pulses like the Guess the Difference one
        public const int JigsawTurn = 150;             // ms of a piece's quarter turn
        public const int JigsawSnap = 120;             // ms a piece slides into its place
        public const int JigsawSlide = 160;            // ms the tray's pieces close up
        public const int JigsawScrollTick = 16;        // ms between steps while the tray rolls out after a swipe …
        public const float JigsawScrollFriction = 0.92f;   // … and what is left of its speed after each step
        public const int JigsawFinishPause = 900;      // ms of the "picture is complete" moment before complete is sent
        public static readonly Color JigsawLine = new Color(NavyDeep.r, NavyDeep.g, NavyDeep.b, 0.55f);   // the thin line around every piece
        public const float WordSearchCapsuleAlpha = 0.55f;   // a found word's capsule: its colour, see-through (the letters stay readable)
        public const float WordSearchDragAlpha = 0.45f;      // the capsule following the finger (brand orange)

        /// <summary>Strength of the large-logo glow at <paramref name="distance01"/> (0 centre, 1 edge): a smooth
        /// fall-off from <see cref="LogoGlowPeak"/> to exactly 0, with no flat (solid) part.</summary>
        public static float LogoHaloAlpha(float distance01)
        {
            float d = Mathf.Clamp01(distance01);
            float s = d * d * (3f - 2f * d);   // smoothstep: zero slope at both ends, so no edge or ring
            float fade = 1f - s;
            return LogoGlowPeak * fade * fade;
        }

        // Shadows: navy at ~10 %, never black. Glow: orange, for selection.
        public static readonly Color Shadow = new Color(Text.r, Text.g, Text.b, 0.10f);
        public static readonly Color Glow = new Color(GoldGlow.r, GoldGlow.g, GoldGlow.b, 0.75f);
        public const float ShadowBlur = 14f, ShadowOffsetY = 4f, GlowBlur = 14f;

        // Buttons: lighter than cards so they look crisp. Primary: a faint warm saffron glow underneath;
        // secondary: a very light brown shadow (its thin peach border does the rest).
        public static readonly Color PrimaryButtonShadow = new Color(Primary.r, Primary.g, Primary.b, 0.22f);
        public static readonly Color SecondaryButtonShadow = new Color(Text.r, Text.g, Text.b, 0.06f);
        public const float ButtonShadowBlur = 8f, ButtonShadowOffsetY = 3f;

        // ---- Reduce motion: the phone's setting, or the developer toggle in UI preview ----
        public static bool SystemReduceMotion { get; private set; }
        static bool simulateReduceMotion;

        public static bool SimulateReduceMotion
        {
            get => simulateReduceMotion;
            set
            {
                if (simulateReduceMotion == value) return;
                simulateReduceMotion = value;
                ReduceMotionChanged?.Invoke();
            }
        }

        /// <summary>True: only simple fades (no slides, scales, shakes, particles or loops).</summary>
        public static bool ReduceMotion => SystemReduceMotion || simulateReduceMotion;
        public static event Action ReduceMotionChanged;

        /// <summary>Reads the phone setting again (at start and when the app returns to the foreground).</summary>
        public static void RefreshSystemSetting()
        {
            bool value = ReduceMotionSetting.IsEnabled();
            if (value == SystemReduceMotion) return;
            SystemReduceMotion = value;
            ReduceMotionChanged?.Invoke();
        }

        /// <summary>Duration to use for a fade, honouring reduce motion.</summary>
        public static int FadeMs(int full) => ReduceMotion ? Mathf.Min(full, Fade) : full;

        public static Color Hex(string hex)
        {
            hex = hex.TrimStart('#');
            uint v = Convert.ToUInt32(hex, 16);
            if (hex.Length == 6) v = (v << 8) | 0xFF;
            return new Color(((v >> 24) & 0xFF) / 255f, ((v >> 16) & 0xFF) / 255f, ((v >> 8) & 0xFF) / 255f, (v & 0xFF) / 255f);
        }

        /// <summary>Tests only.</summary>
        public static void ResetForTests()
        {
            simulateReduceMotion = false;
            SystemReduceMotion = false;
            ReduceMotionChanged = null;
        }
    }
}
