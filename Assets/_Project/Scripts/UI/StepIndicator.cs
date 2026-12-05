using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Progress dots above a "Step X of N" label (client, 30 / 31 Oct 2026), both in one <see cref="BlockClass"/> block
    /// that sits in the same spot on every sign-up / setup screen: first in the navy header, below the back arrow row
    /// (on navy screens without a header: first in the content). Readable on navy in English and Gujarati: white label,
    /// done dots light orange, the current one brand orange and wider, later ones light blue-grey (Theme.uss
    /// .step-progress). The label keeps its own text binding (re-localized with the language).
    /// </summary>
    public static class StepIndicator
    {
        public const string BlockClass = "step-progress";
        public const string LabelClass = "step-progress__label";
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

        /// <summary>
        /// Shows "dots + label" for step <paramref name="number"/> of <paramref name="count"/>: the label is moved into
        /// its block (created once, at the label's place) and the dots are put (or replaced) above it.
        /// </summary>
        public static void Attach(VisualElement label, int number, int count)
        {
            if (label?.parent == null) return;
            var block = BlockOf(label) ?? Wrap(label);
            block.Q(className: DotsClass)?.RemoveFromHierarchy();
            block.Insert(0, Dots(number, count));
            block.style.display = DisplayStyle.Flex;
        }

        /// <summary>Hides the whole block (the flow does not have this step).</summary>
        public static void Remove(VisualElement label)
        {
            var block = BlockOf(label);
            if (block == null) return;
            block.Q(className: DotsClass)?.RemoveFromHierarchy();
            block.style.display = DisplayStyle.None;
        }

        public static VisualElement BlockOf(VisualElement label) =>
            label?.parent != null && label.parent.ClassListContains(BlockClass) ? label.parent : null;

        static VisualElement Wrap(VisualElement label)
        {
            var parent = label.parent;
            var block = new VisualElement { pickingMode = PickingMode.Ignore };
            block.AddToClassList(BlockClass);
            parent.Insert(parent.IndexOf(label), block);
            block.Add(label);
            label.AddToClassList(LabelClass);
            return block;
        }

        /// <summary>
        /// Where a screen with one step puts its label: first in the navy header card (under the back arrow row), else
        /// first in <paramref name="content"/> (navy screens without a header card).
        /// </summary>
        public static void Place(VisualElement content, VisualElement label)
        {
            var header = content.Q(className: "brand-header");
            (header ?? content).Insert(0, label);
        }
    }

    /// <summary>
    /// The back arrow of the sign-up and setup steps (client, 30 Oct 2026; look from the 16 Nov 2026 reference): top-left,
    /// a 44 dp rounded tile with a "←" drawn in the text colour (light on a soft lighter-navy tile in navy headers and on
    /// navy screens). A tap does exactly what Android Back does on that
    /// screen (the screen's OnBack, e.g. "Leave without verifying?"), after closing the keyboard. Inside every navy
    /// header card of the screen (multi-step screens have one per step), otherwise at the screen's top-left.
    /// </summary>
    public static class BackArrow
    {
        public const string ArrowClass = "back-arrow";
        public const string LightClass = "back-arrow--light";
        public const string ScreenClass = "screen--has-back";
        public const string HeaderClass = "brand-header--has-back";   // the header keeps a top row free for the arrow
        public const string RowClass = "back-arrow-row";              // no header, a ScrollView: the arrow's row scrolls with the content
        public const string ScrollsClass = "screen--back-scrolls";
        public const int RepeatGuardMs = 450;

        /// <param name="labelKey">The button's accessible name (profile setup: "setup.back", client 16 Nov 2026).</param>
        public const string InlineClass = "back-arrow--inline";

        /// <param name="host">A screen's own top bar (Dress Up redesign, 5 Dec 2026): the arrow is its first child, in the
        /// row like the mockups, instead of the header / scroll row.</param>
        public static void AttachTo(VisualElement root, Action onTap, string labelKey = "common.back", VisualElement host = null)
        {
            if (root == null) return;
            if (host != null)
            {
                var inline = Create(onTap, light: false, labelKey);
                inline.AddToClassList(InlineClass);
                host.Insert(0, inline);
                return;
            }
            var headers = root.Query(className: "brand-header").ToList();
            if (headers.Count == 0)
            {
                var arrow = Create(onTap, light: Brand.IsNavy(root), labelKey);
                var scroll = root.Q<ScrollView>();
                if (scroll != null)
                {
                    // 18 Nov 2026: its own row at the top of the scrolling content, so it scrolls away with it and never
                    // floats over the text (Explore info, Explore setup, Path, Language). Steps shown one at a time all
                    // sit below the same row.
                    var row = new VisualElement { pickingMode = PickingMode.Ignore };
                    row.AddToClassList(RowClass);
                    row.Add(arrow);
                    scroll.contentContainer.Insert(0, row);
                    root.AddToClassList(ScrollsClass);
                    return;
                }
                root.AddToClassList(ScreenClass);   // nothing scrolls here: fixed at the top-left, the content below it
                root.Add(arrow);
                return;
            }
            foreach (var header in headers)
            {
                header.AddToClassList(HeaderClass);   // its own row: the title never sits under the arrow
                header.Add(Create(onTap, light: true, labelKey));
            }
        }

        static Button Create(Action onTap, bool light, string labelKey)
        {
            // The accessible name (never shown on phones): GetIn does not warn when no strings are loaded (EditMode tests).
            var button = new Button { focusable = false, tooltip = Localization.Loc.GetIn(Localization.Loc.Language, labelKey) };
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
            // "←" (client reference "AVATARS REFERNCE", 16 Nov 2026): a head and a stem, both round-capped.
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin + r.width * 0.48f, r.yMin + r.height * 0.22f));
            p.LineTo(new Vector2(r.xMin + r.width * 0.2f, r.yMin + r.height * 0.5f));
            p.LineTo(new Vector2(r.xMin + r.width * 0.48f, r.yMin + r.height * 0.78f));
            p.Stroke();
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin + r.width * 0.2f, r.yMin + r.height * 0.5f));
            p.LineTo(new Vector2(r.xMin + r.width * 0.82f, r.yMin + r.height * 0.5f));
            p.Stroke();
        }
    }
}
