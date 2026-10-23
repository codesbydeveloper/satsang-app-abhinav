using System;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Shown while the app loads its config and resumes the session. The diya fades in and breathes, the title rises,
    /// then one golden shimmer crosses it. Purely decorative: boot never waits for it (the next screen replaces the
    /// splash as soon as the server answers, even mid-animation).
    /// </summary>
    public class SplashScreen : AppScreen
    {
        IDisposable breathing;

        protected override string UxmlPath => "Screens/Splash";

        protected override void OnShow()
        {
            var art = Q<VisualElement>("splash-art");
            var title = Q<Label>("splash-title");
            Motion.FadeIn(art, AnimationConfig.SplashArtFade, done: () => breathing = Motion.Breathe(art));
            Motion.SlideUp(title, delayMs: 200);
            Motion.SlideUp(Q<Label>("splash-tagline"), delayMs: 320);
            Motion.Shimmer(title, delayMs: 700);
        }

        protected override void OnHide() => breathing?.Dispose();
    }
}
