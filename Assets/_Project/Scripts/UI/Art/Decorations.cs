using System;
using System.Runtime.CompilerServices;
using SatsangSpark.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Applies the design system to a UI tree by class name, so every screen follows it without extra code
    /// (AppScreen and AppShell call this once when they are built):
    ///   .card, .choice-card, .btn (not --text/--link), .toast → soft warm shadow
    ///   .choice-card                                        → gold glow layer (visible when --selected)
    ///   .art.art--KEY                                       → Om's image or a vector placeholder (ArtLibrary)
    ///   .ambient-background                                 → slow floating golden petals
    ///   .spark-loader                                        → breathing Spark (loading)
    ///   .brand-background / .brand-glow / .brand-fill-orange → navy gradient, orange glow, orange fill (BrandArt)
    ///   .path-card / .path-icon / .path-card__waves          → the path cards' fill, icons and waves (PathArt)
    ///   inside .screen--navy: cards and choice cards get an orange glow instead of the warm shadow / gold glow
    ///   TextField                                           → no mobile input box (SoftKeyboard)
    /// </summary>
    public static class Decorations
    {
        /// <summary>The cream panel of the avatar picker (UXML: class="card ... avatar-card").</summary>
        public const string AvatarCardClass = "avatar-card";

        /// <summary>Option cards selected like the path cards: orange border, orange glow, orange tick (Theme.uss).</summary>
        public const string OrangeChoiceClass = "choice-card--orange";

        public static void Apply(VisualElement root)
        {
            root.Query(className: "card").ForEach(e =>
            {
                // Cards on navy have no warm shadow, except the cream avatar panel (the same on every screen, 18 Nov 2026).
                if (!Brand.IsNavy(e) || e.ClassListContains(AvatarCardClass)) ShadowLayer.Attach(e);
            });
            root.Query(className: "toast").ForEach(e => ShadowLayer.Attach(e));
            root.Query(className: "choice-card").ForEach(e =>
            {
                bool navy = Brand.IsNavy(e);
                if (!navy) ShadowLayer.Attach(e);
                // Orange option cards (Loyadham Online Classes, 21 Nov 2026) glow orange like the path cards, on any background.
                bool orange = navy || e.ClassListContains(OrangeChoiceClass);
                ShadowLayer.Attach(e, orange ? ShadowLayer.Kind.BrandGlow : ShadowLayer.Kind.Glow);
            });
            root.Query(className: "brand-glow-card").ForEach(e => ShadowLayer.Attach(e, ShadowLayer.Kind.BrandGlow));
            BrandArt.Apply(root);
            PathArt.Apply(root);   // path cards: gradient fill, Om / Tilak Chandlo icons, glowing waves
            root.Query(className: "btn").ForEach(e =>
            {
                if (e.ClassListContains("btn--text") || e.ClassListContains("btn--link")) return;
                ShadowLayer.Attach(e, e.ClassListContains("btn--secondary")
                    ? ShadowLayer.Kind.SecondaryButton
                    : ShadowLayer.Kind.PrimaryButton);
            });
            root.Query<Button>(className: ButtonArrow.ClassName).ForEach(ButtonArrow.Attach);
            root.Query(className: ArtLibrary.SlotClass).ForEach(ArtLibrary.Apply);
            root.Query(className: AmbientBackground.ClassName).ForEach(AmbientBackground.Attach);
            root.Query(className: SparkLoader.ClassName).ForEach(SparkLoader.Attach);
            root.Query<ScrollView>().ForEach(ScrollStyle.Apply);
            root.Query(className: ChoiceLayout.ListClass).ForEach(ChoiceLayout.Attach);
            root.Query<Label>().ForEach(TextFit.Attach);
            root.Query<Button>().ForEach(TextFit.Attach);
            SoftKeyboard.ConfigureAll(root);   // no Unity mobile input box (the one shared helper)
        }
    }

    /// <summary>
    /// Choice cards (Language, Mode …): stacked one per row on phones; side by side as equal-height tiles only when
    /// the list has at least <see cref="TilesMinWidth"/> px (tablets, landscape), so every word fits.
    /// USS has no media queries, so the class .choice-list--tiles is switched here from the real width.
    /// </summary>
    public static class ChoiceLayout
    {
        public const string ListClass = "choice-list";
        public const string TilesClass = "choice-list--tiles";
        public const float TilesMinWidth = 440f;   // phones are ≤ ~382 px here (412 − 2 × 24 padding); tablets ≥ 472

        public static bool UseTiles(float availableWidth) => availableWidth >= TilesMinWidth;

        public static void Attach(VisualElement list)
        {
            // Measured on the parent: the list's own width changes with its tile margins (no flip-flopping).
            void Update()
            {
                var parent = list.parent;
                if (parent == null) return;
                float width = parent.contentRect.width;
                if (float.IsNaN(width) || width <= 0) return;
                list.EnableInClassList(TilesClass, UseTiles(width));
            }
            list.RegisterCallback<GeometryChangedEvent>(_ => Update());
            list.RegisterCallback<AttachToPanelEvent>(_ => list.parent?.RegisterCallback<GeometryChangedEvent>(__ => Update()));
        }
    }

    /// <summary>
    /// No word ever breaks in the middle (English or Gujarati): text wraps only at spaces. If a single word is wider
    /// than its label or button, the font shrinks a little (down to 72 %) until the word fits. Applied to every Label
    /// and Button by Decorations; re-checked when the size or the language changes.
    /// No layout loop (30 Dec 2026): a box is often as wide as its own text, so a smaller font makes a smaller (or, once
    /// the text needs fewer lines, a wider) box, which calls <see cref="Fit"/> again. So per screen width and text the font
    /// only gets smaller, at most <see cref="MaxSteps"/> times, and starts again from full size at most once; a layout
    /// callback changes it at most once, everything after that waits for a later frame.
    /// </summary>
    public static class TextFit
    {
        public const float MinScale = 0.72f;
        /// <summary>Elements with this class fit their text themselves (e.g. the path cards' line 3, <see cref="PathLine3"/>).</summary>
        public const string OptOutClass = "text-fit--off";
        const float FitTolerance = 1.5f;   // px of measuring/rounding slack
        static readonly char[] Separators = { ' ', '\n', '\t', '​' };

        /// <summary>A word may be this much wider than its box (the box is rounded to whole pixels).</summary>
        const float WordSlack = 0.5f;
        const int MaxSteps = 3;

        sealed class State
        {
            public float BaseSize = -1f;    // the size without us (the stylesheet's, or the one another part set)
            public float Size = -1f;        // the size we set, -1 = none
            public float ShrunkAt = -1f;    // the box's width when we set it
            public float Outer = -1f;       // the screen's width and the text that Steps and Restarts count for
            public string Text;
            public int Steps, Restarts;
            public bool Restart, Queued;
        }

        /// <summary>
        /// A text shrunk for a box <paramref name="shrunkAt"/> wide starts again from its full size once the box is clearly
        /// wider (a foldable was opened, or the first layout was not the final one).
        /// </summary>
        public static bool HasMoreRoom(float shrunkAt, float available) => shrunkAt > 0f && available > shrunkAt + 8f;

        static readonly ConditionalWeakTable<TextElement, State> States = new ConditionalWeakTable<TextElement, State>();

        /// <summary>Font size so that the longest word (measured at <paramref name="baseSize"/>) fits <paramref name="available"/>.</summary>
        public static float TargetSize(float baseSize, float longestWordAtBase, float available)
        {
            if (longestWordAtBase <= available + FitTolerance || longestWordAtBase <= 0 || available <= 0) return baseSize;
            float size = baseSize * available / longestWordAtBase * 0.98f;
            size = Mathf.Max(baseSize * MinScale, size);
            return Mathf.Floor(size * 2f) / 2f;   // half-px steps: no endless re-layout
        }

        public static void Attach(TextElement t)
        {
            if (t.ClassListContains(OptOutClass)) return;
            if (States.TryGetValue(t, out _)) return;
            var state = States.GetOrCreateValue(t);
            t.RegisterCallback<GeometryChangedEvent>(_ => Fit(t, state, inLayout: true));

            // New text: start again from the theme size, then check once it is laid out.
            Action onLanguage = () =>
            {
                if (t.style.fontSize.keyword != StyleKeyword.Null) t.style.fontSize = StyleKeyword.Null;
                state.Text = null;
                t.schedule.Execute(() => Fit(t, state, inLayout: false)).ExecuteLater(16);
            };
            t.RegisterCallback<AttachToPanelEvent>(_ => Loc.LanguageChanged += onLanguage);
            t.RegisterCallback<DetachFromPanelEvent>(_ => Loc.LanguageChanged -= onLanguage);
            if (t.panel != null) Loc.LanguageChanged += onLanguage;
        }

        /// <summary>One <see cref="Fit"/> on a later frame, outside the layout pass.</summary>
        static void Queue(TextElement t, State state, long delayMs = 0)
        {
            if (state.Queued) return;
            state.Queued = true;
            t.schedule.Execute(() =>
            {
                state.Queued = false;
                Fit(t, state, inLayout: false);
            }).ExecuteLater(delayMs);
        }

        /// <summary>The width of the text's screen (outside a screen: of the outermost element). It never depends on a text.</summary>
        static float ScreenWidth(VisualElement e)
        {
            while (e.hierarchy.parent != null && !e.ClassListContains("screen")) e = e.hierarchy.parent;
            return e.layout.width;
        }

        static float WidthOf(TextElement t, string text) =>
            t.MeasureTextSize(text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;

        static void Fit(TextElement t, State state, bool inLayout)
        {
            if (t.panel == null || string.IsNullOrEmpty(t.text)) return;
            float available = t.contentRect.width;
            float current = t.resolvedStyle.fontSize;
            if (float.IsNaN(available) || available <= 1f || current <= 0) return;

            var inline = t.style.fontSize;
            bool ours = inline.keyword != StyleKeyword.Null && state.Size > 0f && Mathf.Approximately(inline.value.value, state.Size);
            if (!ours)
            {
                state.BaseSize = current;
                state.Size = state.ShrunkAt = -1f;
                state.Restart = false;
            }

            float outer = ScreenWidth(t);
            bool newText = t.text != state.Text;
            if (newText || Mathf.Abs(outer - state.Outer) > 0.5f)
            {
                state.Text = t.text;
                state.Outer = outer;
                state.Steps = state.Restarts = 0;
                state.Restart = ours && newText;
            }
            if (ours && !state.Restart && state.Restarts == 0 && HasMoreRoom(state.ShrunkAt, available))
            {
                state.Restarts = 1;
                state.Restart = true;
            }
            if (state.Restart)
            {
                if (inLayout) { Queue(t, state); return; }
                state.Restart = false;
                state.Steps = 0;
                state.ShrunkAt = -1f;
                state.Size = state.BaseSize;
                t.style.fontSize = state.BaseSize;
                Queue(t, state, 16);   // once the full size is laid out (also when the box stays the same)
                return;
            }

            // Measured with the font of the last layout, wanted at the size that is set now.
            float now = ours ? state.Size : current, scale = now / current;

            // Whole text on one line: nothing can break, leave it alone. This also matters for elements that size to
            // their own text (e.g. a "Terms" link): their width equals the text width, give or take rounding, and
            // shrinking them would shrink their box, then the text again, down to the minimum.
            bool fits = WidthOf(t, t.text) * scale <= available + FitTolerance;
            float longest = 0f;
            if (!fits)
            {
                // Several lines: the longest word must really fit. A word even one pixel too wide broke ("Downloa / d Image"
                // on a Galaxy Fold's cover), so none of FitTolerance here.
                foreach (var word in t.text.Split(Separators, StringSplitOptions.RemoveEmptyEntries))
                    longest = Mathf.Max(longest, WidthOf(t, word));
                fits = longest * scale <= available + WordSlack;
            }
            if (fits)
            {
                if (ours && now >= state.BaseSize - 0.01f)   // full size again: the stylesheet decides
                {
                    t.style.fontSize = StyleKeyword.Null;
                    state.Size = -1f;
                }
                return;
            }

            if (state.Steps >= MaxSteps) return;
            if (inLayout && state.Steps > 0) { Queue(t, state); return; }   // our own change laid out again: never in the same pass
            float target = TargetSize(state.BaseSize, longest * state.BaseSize / current + FitTolerance, available);
            if (target >= now - 0.01f) return;   // only ever smaller
            state.Steps++;
            state.Size = target;
            state.ShrunkAt = available;
            t.style.fontSize = target;
        }
    }

    /// <summary>
    /// Mobile scrolling for every ScrollView (applied by Decorations): vertical only (no horizontal scrolling or bar,
    /// content never wider than the screen), elastic touch scrolling (rubber-band at the ends; clamped with reduce
    /// motion), and a thin rounded bar in theme colours that shows only while scrolling (looks: Theme.uss).
    /// These are ScrollView properties, not USS, which is why they are set here.
    /// </summary>
    public static class ScrollStyle
    {
        public const string ClassName = "app-scroll";

        /// <summary>
        /// The one exception to "vertical only" (Dress Up item strip, contract mockup 5 Dec 2026): a ScrollView with this
        /// class scrolls sideways (a strip of cards), still without scroll bars. Never for a screen's main content.
        /// </summary>
        public const string HorizontalClass = "app-scroll--horizontal";

        /// <summary>
        /// Vertical only, no scroll bars at all (phone test 5 Nov 2026: Sign Up, Settings, Parent area …); scrolling
        /// works by touch (elastic, clamped with reduce motion) and the mouse wheel in the editor.
        /// </summary>
        public static void Apply(ScrollView scroll)
        {
            if (scroll.ClassListContains(ClassName)) return;
            scroll.AddToClassList(ClassName);
            scroll.mode = scroll.ClassListContains(HorizontalClass) ? ScrollViewMode.Horizontal : ScrollViewMode.Vertical;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.elasticity = 0.12f;
            UpdateTouchBehavior(scroll);
            scroll.RegisterCallback<AttachToPanelEvent>(_ => UpdateTouchBehavior(scroll));   // reduce motion may have changed
        }

        static void UpdateTouchBehavior(ScrollView scroll) =>
            scroll.touchScrollBehavior = AnimationConfig.ReduceMotion
                ? ScrollView.TouchScrollBehavior.Clamped
                : ScrollView.TouchScrollBehavior.Elastic;
    }
}
