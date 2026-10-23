using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>Shown while the app loads its config and resumes the session.</summary>
    public class SplashScreen : AppScreen
    {
        protected override string UxmlPath => "Screens/Splash";

        protected override void OnCreate() => Spinner.Attach(Q<VisualElement>("spinner"));
    }
}
