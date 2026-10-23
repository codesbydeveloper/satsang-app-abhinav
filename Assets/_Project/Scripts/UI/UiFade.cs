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

        // Every In/Out (and every finished callback) bumps Version; a scheduled callback only acts if the version is
        // still the one it was created with. Needed because UI Toolkit re-queues an element's scheduled items when the
        // element is added to a panel again: on device, an old fade-out ran a second time after Back and hid the
        // screen it had just shown (display: none, 0×0).
        sealed class State
        {
            public bool Shown;
            public int Version;
            public IVisualElementScheduledItem Pending;
            public void Cancel() { Version++; Pending?.Pause(); Pending = null; }
        }

        static void Later(VisualElement el, State s, long delayMs, Action action)
        {
            int version = s.Version;
            s.Pending = el.schedule.Execute(() =>
            {
                if (s.Version != version) return;   // stale: superseded or already ran
                s.Version++;
                s.Pending = null;
                action();
            });
            s.Pending.ExecuteLater(delayMs);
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
            Later(el, s, StartDelayMs, () => el.RemoveFromClassList(HiddenClass));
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
            Later(el, s, ms, () => Finish(el, done));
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
