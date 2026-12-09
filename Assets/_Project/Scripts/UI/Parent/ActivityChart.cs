using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// A small 7-day bar chart of minutes in the app (oldest left, today right and in saffron), with the weekday under
    /// each bar in the current language. Days come from GET /me/children/{id}/activity (America/New_York days).
    /// </summary>
    public sealed class ActivityChart : VisualElement
    {
        public const string ClassName = "activity-chart";
        public const int MinScaleMinutes = 30;   // a few minutes never fill the whole height

        static readonly string[] WeekdayKeys =
        {
            "weekday.sun", "weekday.mon", "weekday.tue", "weekday.wed", "weekday.thu", "weekday.fri", "weekday.sat",
        };

        IList<ActivityDay> days = Array.Empty<ActivityDay>();

        public ActivityChart()
        {
            AddToClassList(ClassName);
            pickingMode = PickingMode.Ignore;
            RegisterCallback<AttachToPanelEvent>(_ => { Loc.LanguageChanged -= Render; Loc.LanguageChanged += Render; Render(); });
            RegisterCallback<DetachFromPanelEvent>(_ => Loc.LanguageChanged -= Render);
        }

        /// <summary>The top of the scale: the busiest day, but at least <see cref="MinScaleMinutes"/>.</summary>
        public static int ScaleMax(IEnumerable<int> minutes) => Math.Max(MinScaleMinutes, minutes.DefaultIfEmpty(0).Max());

        /// <summary>A bar's height as a share of the chart (0–1).</summary>
        public static float BarShare(int minutes, int scaleMax) => scaleMax <= 0 ? 0f : Math.Min(1f, Math.Max(0, minutes) / (float)scaleMax);

        /// <summary>"Sun" … "Sat" key for a YYYY-MM-DD day (null if it is not a date).</summary>
        public static string WeekdayKey(string day) =>
            DateTime.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                ? WeekdayKeys[(int)d.DayOfWeek] : null;

        public void SetDays(IList<ActivityDay> list)
        {
            days = list ?? Array.Empty<ActivityDay>();
            Render();
        }

        void Render()
        {
            Clear();
            int max = ScaleMax(days.Select(d => d.minutes));
            for (int i = 0; i < days.Count; i++)
            {
                var day = days[i];
                var column = new VisualElement { pickingMode = PickingMode.Ignore };
                column.AddToClassList("activity-chart__column");
                var track = new VisualElement { pickingMode = PickingMode.Ignore };
                track.AddToClassList("activity-chart__track");
                var bar = new VisualElement { pickingMode = PickingMode.Ignore };
                bar.AddToClassList("activity-chart__bar");
                if (i == days.Count - 1) bar.AddToClassList("activity-chart__bar--today");
                if (day.minutes > 0) bar.AddToClassList("activity-chart__bar--some");
                bar.style.height = Length.Percent(BarShare(day.minutes, max) * 100f);
                track.Add(bar);
                var label = new Label { pickingMode = PickingMode.Ignore };
                label.AddToClassList("activity-chart__label");
                var key = WeekdayKey(day.day);
                label.text = key == null ? "" : Loc.Get(key);
                column.Add(track);
                column.Add(label);
                Add(column);
            }
        }
    }
}
