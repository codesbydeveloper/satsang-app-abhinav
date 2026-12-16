using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.UIElements.Experimental;
using Random = System.Random;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The shared animation helpers (calm, ease-out, small distances). They only animate opacity, translate, scale and
    /// rotate, never block taps, and clear their inline styles when done so USS (e.g. :disabled) keeps working.
    /// With reduce motion, or without a panel (EditMode tests), they jump to the end state or use a short fade.
    /// Timings and colours: AnimationConfig. Screen / popup / toast transitions: UiFade (used by ScreenManager, AppShell).
    /// </summary>
    public static class Motion
    {
        /// <summary>Full-screen layer above the screens (AppShell) for celebrations.</summary>
        public static VisualElement FxLayer { get; set; }

        // ---- Tween core: one running tween per (element, channel); a new one replaces the old ----

        sealed class Run
        {
            public bool Cancelled;
            public ValueAnimation<float> Animation;
            public IVisualElementScheduledItem Delay;
            public void Cancel()
            {
                Cancelled = true;
                Delay?.Pause();
                if (Animation != null && Animation.isRunning) Animation.Stop();
            }
        }

        static readonly ConditionalWeakTable<VisualElement, Dictionary<string, Run>> Runs =
            new ConditionalWeakTable<VisualElement, Dictionary<string, Run>>();

        /// <summary>Animates t from 0 to 1 over <paramref name="ms"/>. Without a panel or with ms ≤ 0 it applies t = 1 at once.</summary>
        public static void Tween(VisualElement el, string channel, int ms, Action<float> apply, Action done = null,
            int delayMs = 0, Func<float, float> ease = null)
        {
            Stop(el, channel);
            if (el.panel == null || ms <= 0)
            {
                apply(1f);
                done?.Invoke();
                return;
            }

            var runs = Runs.GetOrCreateValue(el);
            var run = new Run();
            runs[channel] = run;
            apply(0f);

            void Begin()
            {
                if (run.Cancelled) return;
                run.Animation = el.experimental.animation
                    .Start(0f, 1f, ms, (_, v) => { if (!run.Cancelled) apply(v); })
                    .Ease(ease ?? AnimationConfig.EaseOut)
                    .KeepAlive();
                run.Animation.OnCompleted(() =>
                {
                    if (run.Cancelled) return;
                    if (runs.TryGetValue(channel, out var current) && current == run) runs.Remove(channel);
                    apply(1f);
                    done?.Invoke();
                });
            }

            if (delayMs > 0)
            {
                run.Delay = el.schedule.Execute(Begin);
                run.Delay.ExecuteLater(delayMs);
            }
            else Begin();
        }

        public static void Stop(VisualElement el, string channel)
        {
            if (Runs.TryGetValue(el, out var runs) && runs.TryGetValue(channel, out var run))
            {
                run.Cancel();
                runs.Remove(channel);
            }
        }

        static void ClearTransform(VisualElement el)
        {
            el.style.opacity = StyleKeyword.Null;
            el.style.translate = StyleKeyword.Null;
            el.style.scale = StyleKeyword.Null;
            el.style.rotate = StyleKeyword.Null;
        }

        static void SetTranslate(VisualElement el, float x, float y) => el.style.translate = new Translate(x, y);
        static void SetScale(VisualElement el, float s) => el.style.scale = new Scale(new Vector2(s, s));

        // ---- Fades and slides ----

        public static void FadeIn(VisualElement el, int ms = AnimationConfig.Fade, int delayMs = 0, Action done = null) =>
            Tween(el, "fade", AnimationConfig.FadeMs(ms), t => el.style.opacity = t,
                () => { el.style.opacity = StyleKeyword.Null; done?.Invoke(); }, delayMs);

        public static void FadeOut(VisualElement el, int ms = AnimationConfig.Fade, Action done = null) =>
            Tween(el, "fade", AnimationConfig.FadeMs(ms), t => el.style.opacity = 1f - t, done);

        /// <summary>Fades in while rising a few px. Reduce motion: fade only.</summary>
        public static void SlideUp(VisualElement el, float distance = AnimationConfig.StaggerSlide, int ms = AnimationConfig.Screen,
            int delayMs = 0, Action done = null)
        {
            if (AnimationConfig.ReduceMotion) { FadeIn(el, ms, 0, done); return; }
            Tween(el, "enter", ms, t =>
            {
                el.style.opacity = t;
                SetTranslate(el, 0, distance * (1f - t));
            }, () => { ClearTransform(el); done?.Invoke(); }, delayMs);
        }

        /// <summary>Elements appear one after another (60 ms apart). Reduce motion: one quick fade for all.</summary>
        public static void Stagger(IEnumerable<VisualElement> elements, int baseDelayMs = 0)
        {
            int i = 0;
            foreach (var el in elements)
            {
                if (AnimationConfig.ReduceMotion) FadeIn(el, delayMs: baseDelayMs);
                else SlideUp(el, delayMs: baseDelayMs + Math.Min(i, AnimationConfig.StaggerMaxItems - 1) * AnimationConfig.StaggerStep);
                i++;
            }
        }

        /// <summary>The direct children of every .screen__content (a child with .stagger-group contributes its own children).
        /// Add .no-stagger to an element (or the content) to opt out.</summary>
        public static IEnumerable<VisualElement> StaggerTargets(VisualElement screenRoot)
        {
            foreach (var content in screenRoot.Query(className: "screen__content").ToList())
            {
                if (content.ClassListContains("no-stagger")) continue;
                foreach (var child in content.Children())
                {
                    if (child.ClassListContains("no-stagger")) continue;
                    if (child.ClassListContains("stagger-group"))
                        foreach (var inner in child.Children()) yield return inner;
                    else yield return child;
                }
            }
        }

        // ---- Feedback ----

        /// <summary>A press pulse for elements that are not buttons (buttons do this in USS on :active).</summary>
        public static void Press(VisualElement el)
        {
            if (AnimationConfig.ReduceMotion) return;
            Tween(el, "press", AnimationConfig.Press * 2, t =>
            {
                float k = t < 0.5f ? t * 2f : (1f - t) * 2f;   // down, then back up
                SetScale(el, 1f - (1f - AnimationConfig.PressScale) * k);
            }, () => el.style.scale = StyleKeyword.Null, ease: x => x);
        }

        /// <summary>
        /// Game-style tap (Home ring and bottom bar, 2 Dec 2026): dips to <see cref="AnimationConfig.HomeTapScale"/> and
        /// springs back with a small overshoot. Never delays the action. Reduce motion: nothing.
        /// </summary>
        /// <param name="rest">The element's own scale (Gujarati Home pictures: HomeIcons.GujaratiScales); it ends there again.</param>
        public static void TapBounce(VisualElement el, float rest = 1f)
        {
            if (AnimationConfig.ReduceMotion) return;
            const float down = 0.35f;
            Tween(el, "tap", AnimationConfig.HomeTap, t =>
            {
                float s;
                if (t < down) s = Mathf.Lerp(1f, AnimationConfig.HomeTapScale, t / down);
                else
                {
                    float u = (t - down) / (1f - down);   // 0 → 1: back up, a little past 1, settle
                    s = 1f + (AnimationConfig.HomeTapScale - 1f) * Mathf.Cos(u * Mathf.PI * 1.5f) * (1f - u);
                }
                SetScale(el, s * rest);
            }, () => SetRestScale(el, rest), ease: x => x);
        }

        /// <summary>An element's lasting scale (1 = the stylesheet's own value again).</summary>
        public static void SetRestScale(VisualElement el, float scale)
        {
            if (Mathf.Approximately(scale, 1f)) el.style.scale = StyleKeyword.Null;
            else SetScale(el, scale);
        }

        /// <summary>Scales up from 0.6 while fading in (selection check mark, small icons). Reduce motion: fade.</summary>
        public static void Bloom(VisualElement el, int ms = AnimationConfig.Select)
        {
            if (AnimationConfig.ReduceMotion) { FadeIn(el, ms); return; }
            Tween(el, "bloom", ms, t =>
            {
                el.style.opacity = t;
                SetScale(el, Mathf.Lerp(AnimationConfig.BloomStartScale, 1f, t));
            }, () => ClearTransform(el));
        }

        /// <summary>Card selection: the gold border and glow come from USS (.choice-card--selected); the check mark blooms in.</summary>
        public static void GlowSelect(VisualElement card)
        {
            var check = card.Q(className: "choice-card__check");
            if (check != null) Bloom(check);
        }

        /// <summary>Popup card: 0.95 → 1 with fade.</summary>
        public static void PopIn(VisualElement el, int ms = AnimationConfig.Popup)
        {
            if (AnimationConfig.ReduceMotion) { FadeIn(el, ms); return; }
            Tween(el, "pop", ms, t =>
            {
                el.style.opacity = t;
                SetScale(el, Mathf.Lerp(AnimationConfig.PopupStartScale, 1f, t));
            }, () => ClearTransform(el));
        }

        /// <summary>A win pops in: fades in while growing a little past its size, then settles. Reduce motion: fade.</summary>
        public static void PopWin(VisualElement el)
        {
            Stop(el, "fade");   // a fade-out of the last win may still run
            if (AnimationConfig.ReduceMotion) { FadeIn(el); return; }
            Tween(el, "pop", AnimationConfig.SpinWinPop, t =>
            {
                el.style.opacity = Mathf.Clamp01(t * 3f);
                SetScale(el, Mathf.LerpUnclamped(AnimationConfig.SpinWinPopStart, 1f, BackOut(t)));
            }, () => ClearTransform(el), ease: x => x);
        }

        /// <summary>0 → 1 with a small overshoot (about 10 %) before it settles.</summary>
        public static float BackOut(float t)
        {
            const float c = 1.70158f;
            float u = t - 1f;
            return 1f + (c + 1f) * u * u * u + c * u * u;
        }

        /// <summary>Wrong answer: a small damped side-to-side move. Never a red flash. Reduce motion: a short dim.</summary>
        public static void GentleShake(VisualElement el)
        {
            if (AnimationConfig.ReduceMotion)
            {
                Tween(el, "shake", AnimationConfig.Fade * 2, t => el.style.opacity = 1f - 0.35f * Mathf.Sin(t * Mathf.PI),
                    () => el.style.opacity = StyleKeyword.Null, ease: x => x);
                return;
            }
            Tween(el, "shake", AnimationConfig.Shake, t =>
            {
                float x = Mathf.Sin(t * Mathf.PI * 4f) * AnimationConfig.ShakeDistance * (1f - t);
                SetTranslate(el, x, 0);
            }, () => el.style.translate = StyleKeyword.Null, ease: x => x);
        }

        /// <summary>Counts a number up in a label (Sparks). Reduce motion: shows the final value at once.</summary>
        public static void CountUp(Label label, int from, int to, int ms = AnimationConfig.CountUp, string format = "N0")
        {
            if (AnimationConfig.ReduceMotion) ms = 0;
            Tween(label, "count", ms, t => label.text = Mathf.RoundToInt(Mathf.Lerp(from, to, t)).ToString(format));
        }

        /// <summary>Counts up with a localized text for each value, e.g. n => Loc.Get("reward.amount", n) ("+{0}").</summary>
        public static void CountUp(Label label, int from, int to, Func<int, string> text, int ms = AnimationConfig.CountUp)
        {
            if (AnimationConfig.ReduceMotion) ms = 0;
            Tween(label, "count", ms, t => label.text = text(Mathf.RoundToInt(Mathf.Lerp(from, to, t))));
        }

        // ---- Loops ----

        /// <summary>
        /// A slow, calm breath (scale 1 → 1.05 and soft opacity) while the element is on screen. Returns a handle to stop
        /// it. Reduce motion: no breathing (static).
        /// </summary>
        public static IDisposable Breathe(VisualElement el, float scale = AnimationConfig.BreatheScale, float minOpacity = 0.85f,
            int periodMs = AnimationConfig.Breathe)
        {
            long elapsed = 0;
            var item = el.schedule.Execute(state =>
            {
                if (AnimationConfig.ReduceMotion || !IsDisplayed(el))
                {
                    ClearTransform(el);
                    return;
                }
                elapsed += state.deltaTime;
                float phase = (elapsed % periodMs) / (float)periodMs;
                float k = 0.5f - 0.5f * Mathf.Cos(phase * Mathf.PI * 2f);   // 0 → 1 → 0, smooth
                SetScale(el, Mathf.Lerp(1f, scale, k));
                el.style.opacity = Mathf.Lerp(minOpacity, 1f, k);
            }).Every(33);
            return new Handle(() => { item.Pause(); ClearTransform(el); });
        }

        /// <summary>
        /// A gentle hop with a small sway (the Congratulations mascot waving): rises <see cref="AnimationConfig.MascotHop"/>
        /// px and tilts ± <see cref="AnimationConfig.MascotTilt"/>° once per period, eased, never bouncy. Reduce motion: still.
        /// </summary>
        public static IDisposable Bounce(VisualElement el, float hop = AnimationConfig.MascotHop, float tilt = AnimationConfig.MascotTilt,
            int periodMs = AnimationConfig.MascotBounce)
        {
            long elapsed = 0;
            var item = el.schedule.Execute(state =>
            {
                if (AnimationConfig.ReduceMotion || !IsDisplayed(el))
                {
                    ClearTransform(el);
                    el.style.rotate = StyleKeyword.Null;
                    return;
                }
                elapsed += state.deltaTime;
                float phase = (elapsed % periodMs) / (float)periodMs;
                float up = 0.5f - 0.5f * Mathf.Cos(phase * Mathf.PI * 2f);   // 0 → 1 → 0, smooth
                SetTranslate(el, 0f, -hop * up);
                el.style.rotate = new Rotate(new Angle(tilt * Mathf.Sin(phase * Mathf.PI * 4f)));   // two sways per hop
            }).Every(33);
            return new Handle(() => { item.Pause(); ClearTransform(el); el.style.rotate = StyleKeyword.Null; });
        }

        sealed class Handle : IDisposable
        {
            Action stop;
            public Handle(Action stop) { this.stop = stop; }
            public void Dispose() { stop?.Invoke(); stop = null; }
        }

        static bool IsDisplayed(VisualElement el)
        {
            if (el.panel == null) return false;
            for (var e = el; e != null; e = e.parent)
                if (e.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        // ---- Shimmer: one golden sweep across an element (titles) ----

        public static void Shimmer(VisualElement host, int delayMs = 0)
        {
            if (AnimationConfig.ReduceMotion || host.panel == null) return;
            var band = new ShimmerBand();
            host.Add(band);
            host.style.overflow = Overflow.Hidden;
            Tween(band, "shimmer", AnimationConfig.Shimmer, t =>
            {
                float w = float.IsNaN(host.layout.width) ? 0f : host.layout.width;   // NaN before the first layout
                float bandWidth = Mathf.Max(40f, w * 0.35f);
                band.style.width = bandWidth;
                SetTranslate(band, Mathf.Lerp(-bandWidth * 1.5f, w + bandWidth * 0.5f, t), 0);
            }, () =>
            {
                band.RemoveFromHierarchy();
                host.style.overflow = StyleKeyword.Null;
            }, delayMs, AnimationConfig.EaseInOut);
        }

        sealed class ShimmerBand : VisualElement
        {
            public ShimmerBand()
            {
                pickingMode = PickingMode.Ignore;
                style.position = Position.Absolute;
                style.top = -8;
                style.bottom = -8;
                style.rotate = new Rotate(new Angle(18f, AngleUnit.Degree));
                generateVisualContent += Draw;
            }

            void Draw(MeshGenerationContext mgc)
            {
                var r = contentRect;
                if (r.width <= 0) return;
                var p = mgc.painter2D;
                const int strips = 9;
                float sw = r.width / strips;
                for (int i = 0; i < strips; i++)
                {
                    float k = Mathf.Sin((i + 0.5f) / strips * Mathf.PI);   // soft in the middle
                    var c = AnimationConfig.GoldGlow;
                    c.a = 0.45f * k * k;
                    p.fillColor = c;
                    p.BeginPath();
                    p.MoveTo(new Vector2(i * sw, r.yMin));
                    p.LineTo(new Vector2((i + 1) * sw, r.yMin));
                    p.LineTo(new Vector2((i + 1) * sw, r.yMax));
                    p.LineTo(new Vector2(i * sw, r.yMax));
                    p.ClosePath();
                    p.Fill();
                }
            }
        }

        // ---- Celebrate: soft golden glow + petal burst (Sparks earned, correct answer, Sabha completed …) ----

        static readonly Random Rng = new Random(108);

        /// <summary>Glow and petals from the centre of <paramref name="anchor"/>, drawn on <see cref="FxLayer"/>.
        /// Reduce motion: only the glow fades in and out.</summary>
        public static void Celebrate(VisualElement anchor)
        {
            var layer = FxLayer;
            if (layer == null || layer.panel == null || anchor.panel == null) return;
            var centre = layer.WorldToLocal(anchor.worldBound.center);

            var glow = new ArtElement("glow", 220f);
            Place(glow, centre, 220f);
            layer.Add(glow);
            Tween(glow, "celebrate", AnimationConfig.Celebrate, t =>
            {
                glow.style.opacity = Mathf.Sin(t * Mathf.PI) * 0.9f;
                if (!AnimationConfig.ReduceMotion) SetScale(glow, Mathf.Lerp(0.6f, 1.25f, t));
            }, glow.RemoveFromHierarchy, ease: x => x);

            if (AnimationConfig.ReduceMotion) return;
            for (int i = 0; i < AnimationConfig.CelebratePetals; i++)
            {
                float size = 14f + (float)Rng.NextDouble() * 10f;
                var petal = new ArtElement(i % 4 == 0 ? "spark" : "petal", size);
                Place(petal, centre, size);
                layer.Add(petal);
                float angle = (i / (float)AnimationConfig.CelebratePetals) * Mathf.PI * 2f + (float)Rng.NextDouble() * 0.4f;
                float distance = 90f + (float)Rng.NextDouble() * 70f;
                float spin = -120f + (float)Rng.NextDouble() * 240f;
                float lift = 20f + (float)Rng.NextDouble() * 30f;
                Tween(petal, "celebrate", AnimationConfig.Celebrate, t =>
                {
                    float e = AnimationConfig.EaseOut(t);
                    SetTranslate(petal, Mathf.Cos(angle) * distance * e, Mathf.Sin(angle) * distance * e - lift * e + 30f * t * t);
                    petal.style.rotate = new Rotate(new Angle(spin * t, AngleUnit.Degree));
                    petal.style.opacity = t < 0.15f ? t / 0.15f : 1f - (t - 0.15f) / 0.85f;
                }, petal.RemoveFromHierarchy, ease: x => x);
            }
        }

        static void Place(VisualElement el, Vector2 centre, float size)
        {
            el.pickingMode = PickingMode.Ignore;
            el.style.position = Position.Absolute;
            el.style.left = centre.x - size / 2f;
            el.style.top = centre.y - size / 2f;
        }
    }
}
