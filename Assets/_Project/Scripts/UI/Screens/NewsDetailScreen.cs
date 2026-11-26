using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>One News &amp; Updates item in full (title, date, text; Gujarati falls back to English). Read only.</summary>
    public sealed class NewsDetailScreen : AppScreen
    {
        readonly NewsItem item;

        public NewsDetailScreen(NewsItem item) { this.item = item; }

        protected override string UxmlPath => "Screens/NewsDetail";

        protected override ScreenLook Look => ScreenLook.Navy;

        public override bool FestiveBackground => true;

        protected override void OnCreate()
        {
            Q<VisualElement>("pinned").style.display = item?.pinned == true ? DisplayStyle.Flex : DisplayStyle.None;
            Show();
            Loc.LanguageChanged += Show;
            App.Settings.ContentLanguageChanged += Show;
        }

        protected override void OnDestroy()
        {
            Loc.LanguageChanged -= Show;
            App.Settings.ContentLanguageChanged -= Show;
        }

        void Show()
        {
            if (IsDestroyed || item == null) return;
            var language = App.Settings.ContentLanguage;
            Q<Label>("title").text = NewsRules.Text(item.title, language);   // Loyadham's own text, not a translation key
            Q<Label>("date").text = SparksText.Date(item.publishAt);
            Q<Label>("body").text = NewsRules.Text(item.body, language);
        }
    }
}
