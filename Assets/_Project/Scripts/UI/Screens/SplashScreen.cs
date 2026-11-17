using System;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Shown while the app loads its config and resumes the session: deep navy, the Spark fades in and breathes in its
    /// orange glow, "Satsang Spark" ("Spark" in orange) rises, then one golden shimmer crosses it. Purely decorative:
    /// boot never waits for it (the next screen replaces the splash as soon as the server answers, even mid-animation).
    /// </summary>
    public class SplashScreen : AppScreen
    {
        IDisposable breathing;

        protected override string UxmlPath => "Screens/Splash";

        public override bool AutoBackArrow => false;   // a root / end screen: no back arrow (client, 16 Nov 2026)

        protected override ScreenLook Look => ScreenLook.Navy;

        protected override void OnShow()
        {
            var art = Q<VisualElement>("splash-art");
            var title = Q<VisualElement>("splash-title");
            Motion.FadeIn(art, AnimationConfig.SplashArtFade, done: () => breathing = Motion.Breathe(art));
            Motion.SlideUp(title, delayMs: 200);
            Motion.SlideUp(Q<Label>("splash-tagline"), delayMs: 320);
            Motion.Shimmer(title, delayMs: 700);
        }

        protected override void OnHide() => breathing?.Dispose();
    }
}
