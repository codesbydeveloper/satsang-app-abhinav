using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Subtle progress dots above a "Step X of N" label (client, 30 Oct 2026): done steps soft, the current one orange
    /// and a little wider, later ones faint (Theme.uss .step-dots). Placed as the label's sibling just before it, so
    /// the label keeps its own text binding (re-localized with the language).
    /// </summary>
    public static class StepIndicator
    {
        public const string DotsClass = "step-dots";
        public const string DotClass = "step-dots__dot";
        public const string CurrentClass = "step-dots__dot--current";
        public const string DoneClass = "step-dots__dot--done";

        /// <summary>A row of <paramref name="count"/> dots, <paramref name="number"/> (1-based) the current one.</summary>
        public static VisualElement Dots(int number, int count)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList(DotsClass);
            for (int i = 1; i <= count; i++)
            {
                var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                dot.AddToClassList(DotClass);
                if (i < number) dot.AddToClassList(DoneClass);
                else if (i == number) dot.AddToClassList(CurrentClass);
                row.Add(dot);
            }
            return row;
        }

        /// <summary>Puts (or replaces) the dots just before <paramref name="label"/>.</summary>
        public static void Attach(VisualElement label, int number, int count)
        {
            if (label?.parent == null) return;
            Remove(label);
            var parent = label.parent;
            parent.Insert(parent.IndexOf(label), Dots(number, count));
        }

        public static void Remove(VisualElement label)
        {
            if (label?.parent == null) return;
            int i = label.parent.IndexOf(label);
            if (i > 0 && label.parent[i - 1].ClassListContains(DotsClass)) label.parent.RemoveAt(i - 1);
        }
    }

    /// <summary>
    /// The back arrow of the sign-up and setup steps (client, 30 Oct 2026): top-left, 44 dp tap area, a "&lt;" drawn in
    /// the text colour (light on navy headers and navy screens). A tap does exactly what Android Back does on that
    /// screen (the screen's OnBack, e.g. "Leave without verifying?"), after closing the keyboard. Inside every navy
    /// header card of the screen (multi-step screens have one per step), otherwise at the screen's top-left.
    /// </summary>
    public static class BackArrow
    {
        public const string ArrowClass = "back-arrow";
        public const string LightClass = "back-arrow--light";
        public const string ScreenClass = "screen--has-back";
        public const int RepeatGuardMs = 450;

        public static void AttachTo(VisualElement root, Action onTap)
        {
            if (root == null) return;
            var headers = root.Query(className: "brand-header").ToList();
            if (headers.Count == 0)
            {
                root.AddToClassList(ScreenClass);
                root.Add(Create(onTap, light: Brand.IsNavy(root)));
                return;
            }
            foreach (var header in headers) header.Add(Create(onTap, light: true));
        }

        static Button Create(Action onTap, bool light)
        {
            var button = new Button { focusable = false, tooltip = Localization.Loc.Get("common.back") };
            button.AddToClassList(ArrowClass);
            if (light) button.AddToClassList(LightClass);
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList(ArrowClass + "__icon");
            icon.generateVisualContent += mgc => Draw(mgc, icon);
            button.Add(icon);
            long last = 0;
            button.clicked += () =>
            {
                long now = Environment.TickCount;
                if (now - last < RepeatGuardMs) return;   // a double tap goes back once
                last = now;
                onTap?.Invoke();
            };
            return button;
        }

        static void Draw(MeshGenerationContext mgc, VisualElement icon)
        {
            var r = icon.contentRect;
            if (r.width <= 0) return;
            var p = mgc.painter2D;
            p.strokeColor = icon.resolvedStyle.color;
            p.lineWidth = Mathf.Max(2f, r.width * 0.11f);
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin + r.width * 0.62f, r.yMin + r.height * 0.2f));
            p.LineTo(new Vector2(r.xMin + r.width * 0.32f, r.yMin + r.height * 0.5f));
            p.LineTo(new Vector2(r.xMin + r.width * 0.62f, r.yMin + r.height * 0.8f));
            p.Stroke();
        }
    }
}
