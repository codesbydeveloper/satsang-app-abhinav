using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Show / hide with a USS transition on opacity, plus an optional slight slide and scale (screens, popup, toast,
    /// banner). Hidden elements get display: none so they cannot be tapped. Without a panel (EditMode tests) or with
    /// a zero duration the change is immediate. With reduce motion only the fade remains (≤ AnimationConfig.Fade).
    /// </summary>
    public static class UiFade
    {
        public const string HiddenClass = "is-hidden";   // Theme.uss: opacity 0
        const long StartDelayMs = 16;                      // let one style pass see the start state so the transition runs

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

        static readonly ConditionalWeakTable<VisualElement, State> States = new ConditionalWeakTable<VisualElement, State>();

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

        public static bool IsShown(VisualElement el) => States.TryGetValue(el, out var s) && s.Shown;

        /// <param name="from">Start offset in px (e.g. (0, 16) = rises from 16 px below).</param>
        /// <param name="fromScale">Start scale (e.g. 0.95 for the popup card).</param>
        /// <param name="delayMs">Wait (fully transparent) before appearing, e.g. until the previous screen has faded out.</param>
        public static void In(VisualElement el, int ms, Vector2 from = default, float fromScale = 1f, int delayMs = 0)
        {
            var s = States.GetOrCreateValue(el);
            if (s.Shown) return;
            bool fadingOut = s.Pending != null;
            s.Cancel();
            s.Shown = true;
            el.style.display = DisplayStyle.Flex;
            ms = AnimationConfig.FadeMs(ms);
            if (AnimationConfig.ReduceMotion) { from = Vector2.zero; fromScale = 1f; }
            SetTransition(el, ms);

            if (el.panel == null || ms <= 0 || (fadingOut && delayMs <= 0))
            {
                el.RemoveFromClassList(HiddenClass);
                SetTransform(el, Vector2.zero, 1f);
                return;
            }
            el.AddToClassList(HiddenClass);
            SetTransform(el, from, fromScale);
            Later(el, s, StartDelayMs + Math.Max(0, delayMs), () =>
            {
                el.RemoveFromClassList(HiddenClass);
                SetTransform(el, Vector2.zero, 1f);
            });
        }

        /// <param name="to">End offset in px while fading out (e.g. (0, -8) = drifts up).</param>
        public static void Out(VisualElement el, int ms, Action done = null, Vector2 to = default, float toScale = 1f)
        {
            var s = States.GetOrCreateValue(el);
            if (!s.Shown && s.Pending == null && el.ClassListContains(HiddenClass))
            {
                Finish(el, done);   // already hidden: nothing to animate
                return;
            }
            s.Cancel();
            s.Shown = false;
            ms = AnimationConfig.FadeMs(ms);
            if (AnimationConfig.ReduceMotion) { to = Vector2.zero; toScale = 1f; }
            el.AddToClassList(HiddenClass);
            SetTransition(el, ms);

            if (el.panel == null || ms <= 0)
            {
                Finish(el, done);
                return;
            }
            SetTransform(el, to, toScale);
            Later(el, s, ms, () => Finish(el, done));
        }

        static void Finish(VisualElement el, Action done)
        {
            el.style.display = DisplayStyle.None;
            SetTransform(el, Vector2.zero, 1f);   // ready for the next In
            done?.Invoke();
        }

        static void SetTransform(VisualElement el, Vector2 offset, float scale)
        {
            el.style.translate = new Translate(offset.x, offset.y);
            el.style.scale = new Scale(new Vector2(scale, scale));
        }

        static void SetTransition(VisualElement el, int ms)
        {
            el.style.transitionProperty = new List<StylePropertyName>
                { new StylePropertyName("opacity"), new StylePropertyName("translate"), new StylePropertyName("scale") };
            var duration = new TimeValue(Math.Max(0, ms), TimeUnit.Millisecond);
            el.style.transitionDuration = new List<TimeValue> { duration, duration, duration };
            var ease = new EasingFunction(AnimationConfig.UssEase);
            el.style.transitionTimingFunction = new List<EasingFunction> { ease, ease, ease };
        }
    }
}
