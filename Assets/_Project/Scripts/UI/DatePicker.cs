using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using SatsangSpark.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// One scroll-wheel column (like the native iOS / Android pickers): drag or fling with the finger, it snaps to a
    /// row; tap a row to jump to it; the centre row sits on a soft saffron band, rows further away fade. No ScrollView
    /// and no scrollbar: the touch handling is our own. Mouse wheel works in the editor.
    /// </summary>
    public sealed class WheelColumn : VisualElement
    {
        public const float RowHeight = 48f;
        public const int VisibleRows = 5;
        const float CentreTop = RowHeight * (VisibleRows / 2);
        const float TapSlop = 8f;            // px a finger may move and still count as a tap
        const float FlingSeconds = 0.18f;    // how far a fling carries (velocity × this)
        const float RubberBand = 0.35f;      // resistance past the first / last row

        readonly VisualElement track;
        readonly List<Label> rows = new List<Label>();
        int count;
        float offset;                          // track translate y; row i is centred when offset == -i * RowHeight
        bool dragging, moved;
        int pointerId = -1;
        float startY, startOffset, lastY, lastTime, velocity;

        public int Selected { get; private set; }
        public int Count => count;
        public event Action<int> Changed;

        public WheelColumn()
        {
            AddToClassList("wheel");
            style.height = RowHeight * VisibleRows;
            style.overflow = Overflow.Hidden;

            var band = new VisualElement { pickingMode = PickingMode.Ignore };
            band.AddToClassList("wheel__band");
            band.style.top = CentreTop;
            band.style.height = RowHeight;
            Add(band);

            track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.AddToClassList("wheel__track");
            track.style.top = CentreTop;
            Add(track);

            RegisterCallback<PointerDownEvent>(OnDown);
            RegisterCallback<PointerMoveEvent>(OnMove);
            RegisterCallback<PointerUpEvent>(OnUp);
            RegisterCallback<PointerCaptureOutEvent>(_ =>
            {
                if (!dragging) return;
                EndDrag();   // the finger was taken away (e.g. the sheet closed): still settle on a row
                Select(Mathf.RoundToInt(-offset / RowHeight), animate: true);
            });
            RegisterCallback<WheelEvent>(e =>
            {
                Select(Selected + (e.delta.y > 0 ? 1 : -1), animate: true);
                e.StopPropagation();
            });
        }

        public void SetItems(IList<string> items, int select)
        {
            while (rows.Count < items.Count)
            {
                var row = new Label { pickingMode = PickingMode.Ignore };
                row.AddToClassList("wheel__row");
                row.style.height = RowHeight;
                track.Add(row);
                rows.Add(row);
            }
            for (int i = 0; i < rows.Count; i++)
            {
                bool used = i < items.Count;
                rows[i].style.display = used ? DisplayStyle.Flex : DisplayStyle.None;
                if (used) rows[i].text = items[i];
            }
            count = items.Count;
            Select(select, animate: false, notify: false);
        }

        public void Select(int index, bool animate, bool notify = true)
        {
            if (count == 0) return;
            index = Mathf.Clamp(index, 0, count - 1);
            float from = offset, to = -index * RowHeight;
            bool changed = index != Selected;
            Selected = index;
            void Done()
            {
                offset = to;
                Apply();
                if (notify && changed) Changed?.Invoke(index);
            }
            if (!animate || Mathf.Approximately(from, to))
            {
                Motion.Stop(this, "wheel");
                Done();
                return;
            }
            int ms = Mathf.Clamp((int)(Mathf.Abs(to - from) / RowHeight * 60f), 180, 600);
            Motion.Tween(this, "wheel", AnimationConfig.ReduceMotion ? 0 : ms, t => { offset = Mathf.Lerp(from, to, t); Apply(); }, Done);
        }

        void OnDown(PointerDownEvent e)
        {
            Motion.Stop(this, "wheel");
            dragging = true;
            moved = false;
            pointerId = e.pointerId;
            this.CapturePointer(pointerId);
            startY = lastY = e.position.y;
            startOffset = offset;
            lastTime = Time.realtimeSinceStartup;
            velocity = 0;
            e.StopPropagation();
        }

        void OnMove(PointerMoveEvent e)
        {
            if (!dragging || e.pointerId != pointerId) return;
            float y = e.position.y;
            if (Mathf.Abs(y - startY) > TapSlop) moved = true;
            float raw = startOffset + (y - startY);
            float min = -(count - 1) * RowHeight;
            offset = raw > 0 ? raw * RubberBand : raw < min ? min + (raw - min) * RubberBand : raw;

            float now = Time.realtimeSinceStartup, dt = Mathf.Max(0.001f, now - lastTime);
            velocity = Mathf.Lerp(velocity, (y - lastY) / dt, 0.4f);   // px/s, smoothed
            lastY = y;
            lastTime = now;
            Apply();
            e.StopPropagation();
        }

        void OnUp(PointerUpEvent e)
        {
            if (!dragging || e.pointerId != pointerId) return;
            if (!moved)
            {
                // Tap: jump to the tapped row.
                float local = this.WorldToLocal(e.position).y;
                int delta = Mathf.RoundToInt((local - CentreTop - RowHeight / 2f) / RowHeight);
                EndDrag();
                Select(Selected + delta, animate: true);
                return;
            }
            EndDrag();
            float projected = offset + velocity * FlingSeconds;
            Select(Mathf.RoundToInt(-projected / RowHeight), animate: true);
        }

        void EndDrag()
        {
            dragging = false;
            int id = pointerId;
            pointerId = -1;
            if (id >= 0 && this.HasPointerCapture(id)) this.ReleasePointer(id);
        }

        /// <summary>Moves the rows and fades / shrinks them by distance from the centre (only rows near the view).</summary>
        void Apply()
        {
            track.style.translate = new Translate(0, offset);
            float centre = -offset / RowHeight;
            int first = Mathf.Max(0, Mathf.FloorToInt(centre) - 4), last = Mathf.Min(count - 1, Mathf.CeilToInt(centre) + 4);
            for (int i = first; i <= last; i++)
            {
                float d = Mathf.Abs(i - centre);
                rows[i].style.opacity = Mathf.Clamp01(1f - d * 0.3f);
                float s = 1f - Mathf.Min(d, 2f) * 0.07f;
                rows[i].style.scale = new Scale(new Vector2(s, s));
                rows[i].EnableInClassList("wheel__row--centre", d < 0.5f);
            }
        }
    }

    /// <summary>What the date picker shows and allows.</summary>
    public struct DatePickerOptions
    {
        public string TitleKey;
        public DateTime? Value;          // the current choice (opens there), or null
        public int FirstYear, LastYear;  // year wheel range (ascending)
        public DateTime NeutralStart;    // where the wheels start when there is no value yet
    }

    /// <summary>
    /// Date picker bottom sheet (AppShell): Day / Month / Year wheels, Cancel and Done. The Day wheel follows the
    /// month and leap years (no 31 February). Full month names in the current language. Slides up with the motion
    /// system (reduce motion: fade). Used for the birthday (Part 5) and the child's birthday (Part 8).
    /// </summary>
    public sealed class DatePicker
    {
        public static readonly string[] MonthKeys =
        {
            "month.1", "month.2", "month.3", "month.4", "month.5", "month.6",
            "month.7", "month.8", "month.9", "month.10", "month.11", "month.12",
        };

        readonly VisualElement scrim, sheet;
        readonly Label title;
        readonly WheelColumn days = new WheelColumn(), months = new WheelColumn(), years = new WheelColumn();
        readonly List<int> yearValues = new List<int>();
        TaskCompletionSource<DateTime?> pending;

        public bool IsOpen => pending != null;
        public WheelColumn Days => days;
        public WheelColumn Months => months;
        public WheelColumn Years => years;

        public DatePicker(VisualElement shellRoot)
        {
            scrim = shellRoot.Q("sheet-scrim");
            sheet = shellRoot.Q("sheet");
            title = shellRoot.Q<Label>("sheet-title");
            var wheels = shellRoot.Q("date-wheels");
            days.AddToClassList("wheel--day");
            months.AddToClassList("wheel--month");
            years.AddToClassList("wheel--year");
            wheels.Add(days);
            wheels.Add(months);
            wheels.Add(years);
            months.Changed += _ => UpdateDays();
            years.Changed += _ => UpdateDays();
            shellRoot.Q<Button>("sheet-done").clicked += () => Close(true);
            shellRoot.Q<Button>("sheet-cancel").clicked += () => Close(false);
            // Tapping the dimmed area above the sheet = Cancel.
            scrim.RegisterCallback<PointerDownEvent>(e => { if (e.target == scrim) Close(false); });
        }

        /// <summary>"5 May 2001" with the month in the current language.</summary>
        public static string Format(DateTime d) =>
            d.Day.ToString(CultureInfo.InvariantCulture) + " " + Loc.Get(MonthKeys[d.Month - 1]) + " " + d.Year.ToString(CultureInfo.InvariantCulture);

        /// <summary>Opens the sheet; resolves with the chosen date (Done) or null (Cancel / Back / tap outside).</summary>
        public Task<DateTime?> Open(DatePickerOptions o, float bottomInset)
        {
            Close(false);
            title.text = Loc.Get(o.TitleKey);

            yearValues.Clear();
            for (int y = o.FirstYear; y <= o.LastYear; y++) yearValues.Add(y);
            var start = o.Value ?? o.NeutralStart;
            int yearIndex = Mathf.Clamp(yearValues.IndexOf(start.Year), 0, yearValues.Count - 1);

            years.SetItems(yearValues.Select(y => y.ToString(CultureInfo.InvariantCulture)).ToList(), yearIndex);
            months.SetItems(MonthKeys.Select(k => Loc.Get(k)).ToList(), start.Month - 1);
            SetDays(start.Day - 1);

            sheet.style.paddingBottom = 16f + bottomInset;
            pending = new TaskCompletionSource<DateTime?>();
            UiFade.In(scrim, AnimationConfig.Fade);
            UiFade.In(sheet, AnimationConfig.Sheet, from: new Vector2(0, 420f));
            return pending.Task;
        }

        void UpdateDays() => SetDays(days.Selected);

        void SetDays(int selectIndex)
        {
            int dayCount = DateTime.DaysInMonth(yearValues[years.Selected], months.Selected + 1);
            if (days.Count == dayCount && selectIndex == days.Selected) return;
            days.SetItems(Enumerable.Range(1, dayCount).Select(d => d.ToString(CultureInfo.InvariantCulture)).ToList(),
                Mathf.Min(selectIndex, dayCount - 1));
        }

        public DateTime Current => new DateTime(yearValues[years.Selected], months.Selected + 1, days.Selected + 1);

        public void Close(bool done)
        {
            if (pending == null) return;
            var p = pending;
            pending = null;
            UiFade.Out(sheet, AnimationConfig.Fade, to: new Vector2(0, 420f));
            UiFade.Out(scrim, AnimationConfig.Fade);
            p.TrySetResult(done ? Current : (DateTime?)null);
        }
    }
}
