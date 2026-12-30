using System.Collections.Generic;
using SatsangSpark.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The title of a Shringar card ("Thakorji Shangar" / "Krishna Shangar", polish 5 Dec 2026): Baloo Bhai 2 has very
    /// tall line spacing, so a wrapped title showed a big gap between its lines. The title is two one-line labels: one
    /// line when it fits at ≥ 80 % of the size, else two tight lines (<see cref="DressUpDesign.FitTitle"/>), each label
    /// exactly <see cref="DressUpDesign.TitleLineHeight"/> × the font size tall with the text centred in it. Fitted when
    /// its width changes (only the labels' font size and height change, never the width: no layout loop).
    /// </summary>
    public sealed class CardTitle : VisualElement
    {
        public const string ClassName = "dressup-card__title";
        public const string LineClass = "dressup-card__title-line";

        readonly Label first, second;
        string text = "";
        float fittedWidth = -1f;

        public CardTitle()
        {
            AddToClassList(ClassName);
            pickingMode = PickingMode.Ignore;
            first = Line();
            second = Line();
            Add(first);
            Add(second);
            second.style.display = DisplayStyle.None;
            RegisterCallback<GeometryChangedEvent>(_ => Fit(false));
        }

        static Label Line()
        {
            var l = new Label { pickingMode = PickingMode.Ignore };
            l.AddToClassList(LineClass);
            l.AddToClassList(TextFit.OptOutClass);   // fitted here, not by TextFit
            return l;
        }

        public string Text
        {
            get => text;
            set
            {
                text = value ?? "";
                Fit(true);
            }
        }

        void Fit(bool force)
        {
            float width = resolvedStyle.width;
            if (float.IsNaN(width) || width <= 0)
            {
                first.text = text;   // before the first layout: the whole title on one line
                return;
            }
            if (!force && Mathf.Abs(width - fittedWidth) < 0.5f) return;
            fittedWidth = width;
            var plan = DressUpDesign.FitTitle(text, Measure, width, DressUpDesign.CardTitleSize);
            first.text = plan.First;
            second.text = plan.Second ?? "";
            second.style.display = plan.Lines == 2 ? DisplayStyle.Flex : DisplayStyle.None;
            foreach (var l in new[] { first, second })
            {
                l.style.fontSize = plan.Size;
                l.style.height = Mathf.Ceil(plan.Size * DressUpDesign.TitleLineHeight);
            }
        }

        /// <summary>The width of <paramref name="s"/> at the stylesheet size (measured at the current size, scaled).</summary>
        float Measure(string s)
        {
            float current = first.resolvedStyle.fontSize;
            if (float.IsNaN(current) || current <= 0) current = DressUpDesign.CardTitleSize;
            var size = first.MeasureTextSize(s, 0, MeasureMode.Undefined, 0, MeasureMode.Undefined);
            return size.x * DressUpDesign.CardTitleSize / current;
        }
    }

    /// <summary>
    /// A text in tight one-line labels (phone screenshots, 5 Dec 2026): the Previous Shangars title (one line, font
    /// shrunk to fit), a saved look's name (at most two lines, then "…") and its date (one line). Each line label is
    /// exactly <c>lineHeight</c> × the font size tall, so Baloo / Noto's own tall line spacing leaves no gaps. The base
    /// size and font come from the stylesheet of this element (its class; inherited by the lines).
    /// Fitted when its width changes (only the lines' text, size and height change, never the width: no layout loop).
    /// </summary>
    public sealed class TightLines : VisualElement
    {
        readonly string lineClass;
        readonly int maxLines;
        readonly float lineHeight, minScale;
        readonly List<Label> lines = new List<Label>();
        string text = "";
        float fittedWidth = -1f;

        /// <param name="minScale">1 = never shrink (wrap instead); below 1 = one line, shrunk down to this share.</param>
        public TightLines(string className, string lineClass, int maxLines, float lineHeight, float minScale = 1f)
        {
            this.lineClass = lineClass;
            this.maxLines = Mathf.Max(1, maxLines);
            this.lineHeight = lineHeight;
            this.minScale = minScale;
            AddToClassList(className);
            pickingMode = PickingMode.Ignore;
            Add(Line());
            RegisterCallback<GeometryChangedEvent>(_ => Fit(false));
        }

        Label Line()
        {
            var l = new Label { pickingMode = PickingMode.Ignore };
            l.AddToClassList(lineClass);
            l.AddToClassList(TextFit.OptOutClass);   // fitted here, not by TextFit
            lines.Add(l);
            return l;
        }

        public string Text
        {
            get => text;
            set
            {
                text = value ?? "";
                Fit(true);
            }
        }

        /// <summary>The lines as shown.</summary>
        public IEnumerable<string> ShownLines
        {
            get { foreach (var l in lines) if (l.style.display != DisplayStyle.None) yield return l.text; }
        }

        float BaseSize
        {
            get
            {
                float s = resolvedStyle.fontSize;   // this element's stylesheet size (the lines' inline size never changes it)
                return float.IsNaN(s) || s <= 0 ? 16f : s;
            }
        }

        void Fit(bool force)
        {
            float width = contentRect.width;
            if (float.IsNaN(width) || width <= 0)
            {
                lines[0].text = text;   // before the first layout
                return;
            }
            if (!force && Mathf.Abs(width - fittedWidth) < 0.5f) return;
            fittedWidth = width;
            float size = BaseSize;
            bool oneLine = minScale < 1f;
            if (oneLine) size = DressUpDesign.FitOneLine(text, s => Measure(s, BaseSize), width, BaseSize, minScale);
            var shown = DressUpDesign.WrapLines(text, s => Measure(s, size), width, oneLine ? 1 : maxLines);
            while (lines.Count < shown.Count) Add(Line());
            for (int i = 0; i < lines.Count; i++)
            {
                var l = lines[i];
                bool on = i < Mathf.Max(1, shown.Count);
                l.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                l.text = i < shown.Count ? shown[i] : "";
                l.style.fontSize = size;
                l.style.height = Mathf.Ceil(size * lineHeight);
            }
        }

        /// <summary>The width of <paramref name="s"/> at <paramref name="size"/> (measured at the line's current size, scaled).</summary>
        float Measure(string s, float size)
        {
            var l = lines[0];
            float current = l.resolvedStyle.fontSize;
            if (float.IsNaN(current) || current <= 0) current = size;
            return l.MeasureTextSize(s, 0, MeasureMode.Undefined, 0, MeasureMode.Undefined).x * size / current;
        }
    }

    /// <summary>
    /// A wrapping label that always keeps the height of all its lines (the Shringar card description, phone screenshot
    /// 5 Dec 2026: "flutes." was covered by the ornament). After each layout it measures the text at its real width and
    /// raises its min height if the box is shorter (<see cref="DressUpDesign.TextMinHeight"/>), so the ornament below
    /// moves down instead of covering a line. English and Gujarati alike.
    /// </summary>
    public static class FullHeightText
    {
        public static void Keep(Label label)
        {
            float grownAt = -1f;   // the width the min height was measured for
            bool queued = false;
            label.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                if (queued) return;
                float width = label.contentRect.width;
                // Another width (a foldable opened or closed): the old height no longer counts, measure from the start, on a
                // later frame: never two changes in one layout pass.
                if (grownAt > 0f && Mathf.Abs(width - grownAt) > 0.5f)
                {
                    grownAt = -1f;
                    queued = true;
                    label.schedule.Execute(() =>
                    {
                        label.style.minHeight = StyleKeyword.Null;
                        label.schedule.Execute(() => { queued = false; Grown(); }).ExecuteLater(16);   // once that is laid out
                    });
                    return;
                }
                Grown();
            });

            void Grown()
            {
                if (Grow(label)) grownAt = label.contentRect.width;
            }
        }

        /// <summary>True when it raised the min height.</summary>
        static bool Grow(Label label)
        {
            var r = label.contentRect;
            if (!(r.width > 0f) || string.IsNullOrEmpty(label.text)) return false;
            float measured = label.MeasureTextSize(label.text, r.width, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined).y;
            var s = label.resolvedStyle;
            float padding = s.paddingTop + s.paddingBottom + s.borderTopWidth + s.borderBottomWidth;
            float min = DressUpDesign.TextMinHeight(measured, padding, label.layout.height);
            if (!(min > 0f)) return false;
            label.style.minHeight = min;
            return true;
        }
    }
}
