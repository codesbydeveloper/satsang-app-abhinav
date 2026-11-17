using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>Blocking: this build is older than the server's minAppVersion. The only way on is the store.</summary>
    public class UpdateRequiredScreen : AppScreen
    {
        readonly string installed, minimum;

        public UpdateRequiredScreen(string installedVersion, string minimumVersion)
        {
            installed = installedVersion;
            minimum = minimumVersion;
        }

        protected override string UxmlPath => "Screens/UpdateRequired";

        public override bool AutoBackArrow => false;   // a root / end screen: no back arrow (client, 16 Nov 2026)

        protected override void OnCreate()
        {
            SetText(Q<Label>("version-info"), "update.version_info", installed, minimum);
            OnClick("update-button", OpenStore);
        }

        void OpenStore()
        {
            if (string.IsNullOrEmpty(App.StoreUrl))
            {
                Debug.LogWarning("UpdateRequiredScreen: no store URL (set the App Store ID on AppBootstrap).");
                return;
            }
            Application.OpenURL(App.StoreUrl);
        }
    }
}
