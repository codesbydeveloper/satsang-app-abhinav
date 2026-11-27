using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// One News &amp; Updates row (Home preview and the News list): a "Pinned" chip, the title, the date (local time)
    /// and, in the full list, a short preview of the body. Texts in the app (menu) language, English when Gujarati was not
    /// written (<see cref="NewsRules.Text"/>). Styles: News.uss (.news-row).
    /// </summary>
    public static class NewsRow
    {
        public const string ClassName = "news-row";

        public static Button Build(NewsItem item, string language, bool compact)
        {
            var row = new Button();
            row.AddToClassList(ClassName);
            if (compact) row.AddToClassList(ClassName + "--compact");

            if (item.pinned)
            {
                var pinned = new Label(Loc.Get("news.pinned")) { pickingMode = PickingMode.Ignore };
                pinned.AddToClassList("chip");
                pinned.AddToClassList("news-row__pinned");
                row.Add(pinned);
            }
            var title = new Label(NewsRules.Text(item.title, language)) { pickingMode = PickingMode.Ignore };
            title.AddToClassList("news-row__title");
            row.Add(title);
            var date = new Label(SparksText.Date(item.publishAt)) { pickingMode = PickingMode.Ignore };
            date.AddToClassList("news-row__date");
            row.Add(date);
            if (!compact)
            {
                var preview = NewsRules.Preview(NewsRules.Text(item.body, language));
                if (preview.Length > 0)
                {
                    var body = new Label(preview) { pickingMode = PickingMode.Ignore };
                    body.AddToClassList("news-row__preview");
                    row.Add(body);
                }
            }
            return row;
        }
    }
}
