using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Opacity fade for screens and overlays. Hidden elements get display: none so they cannot be tapped.
    /// Without a panel (EditMode tests) or with a zero duration the change is immediate.
    /// </summary>
    public static class UiFade
    {
        public const string HiddenClass = "is-hidden";   // Theme.uss: opacity 0
        const long StartDelayMs = 16;                      // let one style pass see opacity 0 so the transition runs

        sealed class State
        {
            public bool Shown;
            public IVisualElementScheduledItem Pending;
            public void Cancel() { Pending?.Pause(); Pending = null; }
        }

        static readonly ConditionalWeakTable<VisualElement, State> States = new ConditionalWeakTable<VisualElement, State>();

        public static bool IsShown(VisualElement el) => States.TryGetValue(el, out var s) && s.Shown;

        public static void In(VisualElement el, int ms)
        {
            var s = States.GetOrCreateValue(el);
            if (s.Shown) return;
            bool fadingOut = s.Pending != null;
            s.Cancel();
            s.Shown = true;
            el.style.display = DisplayStyle.Flex;
            SetDuration(el, ms);

            if (el.panel == null || ms <= 0 || fadingOut)
            {
                el.RemoveFromClassList(HiddenClass);
                return;
            }
            el.AddToClassList(HiddenClass);
            s.Pending = el.schedule.Execute(() => { s.Pending = null; el.RemoveFromClassList(HiddenClass); });
            s.Pending.ExecuteLater(StartDelayMs);
        }

        public static void Out(VisualElement el, int ms, Action done = null)
        {
            var s = States.GetOrCreateValue(el);
            if (!s.Shown && s.Pending == null && el.ClassListContains(HiddenClass))
            {
                Finish(el, done);   // already hidden: nothing to animate
                return;
            }
            s.Cancel();
            s.Shown = false;
            el.AddToClassList(HiddenClass);
            SetDuration(el, ms);

            if (el.panel == null || ms <= 0)
            {
                Finish(el, done);
                return;
            }
            s.Pending = el.schedule.Execute(() => { s.Pending = null; Finish(el, done); });
            s.Pending.ExecuteLater(ms);
        }

        static void Finish(VisualElement el, Action done)
        {
            el.style.display = DisplayStyle.None;
            done?.Invoke();
        }

        static void SetDuration(VisualElement el, int ms)
        {
            el.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("opacity") };
            el.style.transitionDuration = new List<TimeValue> { new TimeValue(Math.Max(0, ms), TimeUnit.Millisecond) };
            el.style.transitionTimingFunction = new List<EasingFunction> { new EasingFunction(EasingMode.EaseOut) };
        }
    }
}
