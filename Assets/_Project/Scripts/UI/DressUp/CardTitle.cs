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
}
