using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Open-source notices (Settings): the libraries and fonts the app ships, with their licences. Licence texts are
    /// bundled (UI/Resources/Licenses) and shown as published, in English; a licence that lives on the web opens behind
    /// the parental gate. Add a row here whenever a library or font is added (e.g. the Block Blast toolkit in M3).
    /// </summary>
    public class OpenSourceScreen : AppScreen, IParentAreaScreen
    {
        /// <summary>One shipped component. Names and licence names are proper nouns: never translated.</summary>
        public sealed class Notice
        {
            public string Name, License, TextResource, Url;
        }

        public static readonly Notice[] Notices =
        {
            new Notice { Name = "Noto Sans", License = "SIL Open Font License 1.1", TextResource = "Licenses/NotoSans-OFL" },
            new Notice { Name = "Noto Sans Gujarati", License = "SIL Open Font License 1.1", TextResource = "Licenses/NotoSansGujarati-OFL" },
            new Notice { Name = "Baloo Bhai 2", License = "SIL Open Font License 1.1", TextResource = "Licenses/BalooBhai2-OFL" },
            new Notice { Name = "Newtonsoft.Json (Json.NET)", License = "MIT License", TextResource = "Licenses/Newtonsoft-MIT" },
            new Notice { Name = "Unity Input System", License = "Unity Companion License", Url = "https://unity3d.com/legal/licenses/unity_companion_license" },
        };

        bool isParent;

        public bool ClosesWhenLocked => isParent;

        protected override string UxmlPath => "Screens/OpenSource";

        protected override void OnCreate()
        {
            isParent = App.Settings.IsParent;
            var list = Q<VisualElement>("notices");
            foreach (var notice in Notices) list.Add(Card(notice));
            Decorations.Apply(list);
        }

        VisualElement Card(Notice notice)
        {
            var card = new VisualElement();
            card.AddToClassList("card");
            card.AddToClassList("notice-card");
            var name = new Label();
            name.AddToClassList("heading");
            name.text = notice.Name;
            var license = new Label();
            license.AddToClassList("small");
            license.AddToClassList("text-secondary");
            license.text = notice.License;
            var view = new Button();
            view.AddToClassList("btn");
            view.AddToClassList("btn--text");
            view.AddToClassList("notice-card__view");
            SetText(view, "licenses.view");
            view.clicked += () =>
            {
                if (notice.TextResource != null) App.Screens.Push(new LicenseTextScreen(notice));
                else App.Screens.Push(new ParentalGateScreen(() =>
                {
                    if (!Core.AppLinks.Open(notice.Url)) App.Shell.Toast(Localization.Loc.Get("legal.unavailable"));
                }));
            };
            card.Add(name);
            card.Add(license);
            card.Add(view);
            return card;
        }
    }
}
