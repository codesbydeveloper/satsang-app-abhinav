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
    ///   .diya-loader                                        → breathing diya (loading)
    /// </summary>
    public static class Decorations
    {
        public static void Apply(VisualElement root)
        {
            root.Query(className: "card").ForEach(e => ShadowLayer.Attach(e));
            root.Query(className: "toast").ForEach(e => ShadowLayer.Attach(e));
            root.Query(className: "choice-card").ForEach(e =>
            {
                ShadowLayer.Attach(e);
                ShadowLayer.Attach(e, ShadowLayer.Kind.Glow);
            });
            root.Query(className: "btn").ForEach(e =>
            {
                if (e.ClassListContains("btn--text") || e.ClassListContains("btn--link")) return;
                ShadowLayer.Attach(e, e.ClassListContains("btn--secondary")
                    ? ShadowLayer.Kind.SecondaryButton
                    : ShadowLayer.Kind.PrimaryButton);
            });
            root.Query(className: ArtLibrary.SlotClass).ForEach(ArtLibrary.Apply);
            root.Query(className: AmbientBackground.ClassName).ForEach(AmbientBackground.Attach);
            root.Query(className: DiyaLoader.ClassName).ForEach(DiyaLoader.Attach);
            root.Query<ScrollView>().ForEach(ScrollStyle.Apply);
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
        public const string IdleClass = "app-scroll--idle";   // bar faded out
        const int HideAfterMs = 900;

        public static void Apply(ScrollView scroll)
        {
            if (scroll.ClassListContains(ClassName)) return;
            scroll.AddToClassList(ClassName);
            scroll.mode = ScrollViewMode.Vertical;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;   // only when the content is taller than the screen
            scroll.elasticity = 0.12f;
            UpdateTouchBehavior(scroll);
            scroll.RegisterCallback<AttachToPanelEvent>(_ => UpdateTouchBehavior(scroll));   // reduce motion may have changed

            var bar = scroll.verticalScroller;
            bar.AddToClassList(IdleClass);
            IVisualElementScheduledItem hide = null;
            bar.valueChanged += _ =>
            {
                bar.RemoveFromClassList(IdleClass);
                if (scroll.panel == null) return;
                hide ??= bar.schedule.Execute(() => bar.AddToClassList(IdleClass));
                hide.ExecuteLater(HideAfterMs);
            };
        }

        static void UpdateTouchBehavior(ScrollView scroll) =>
            scroll.touchScrollBehavior = AnimationConfig.ReduceMotion
                ? ScrollView.TouchScrollBehavior.Clamped
                : ScrollView.TouchScrollBehavior.Elastic;
    }
}
