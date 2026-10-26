using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>One bundled licence text (Open-source notices), shown as published (English).</summary>
    public class LicenseTextScreen : AppScreen, IParentAreaScreen
    {
        readonly OpenSourceScreen.Notice notice;
        bool isParent;

        public LicenseTextScreen(OpenSourceScreen.Notice notice) { this.notice = notice; }

        public bool ClosesWhenLocked => isParent;

        protected override string UxmlPath => "Screens/LicenseText";

        protected override void OnCreate()
        {
            isParent = App.Settings.IsParent;
            Q<Label>("name").text = notice.Name;
            Q<Label>("license").text = notice.License;
            Q<Label>("text").text = Resources.Load<TextAsset>(notice.TextResource)?.text ?? "";
        }
    }
}
