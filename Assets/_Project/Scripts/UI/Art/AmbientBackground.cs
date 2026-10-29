using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Random = System.Random;

namespace SatsangSpark.UI
{
    /// <summary>
    /// A few golden dots and petals drifting slowly upwards at low opacity, behind a screen's content. Reusable:
    /// put &lt;ui:VisualElement class="ambient-background" /&gt; as the first child of a screen. Cheap: 9 small
    /// static meshes moved by translate ~30 times a second, only while on screen. Reduce motion: they stay still.
    /// On navy brand screens (inside .screen--navy) they are slow, soft orange embers instead.
    /// </summary>
    public static class AmbientBackground
    {
        public const string ClassName = "ambient-background";

        sealed class Particle
        {
            public VisualElement Element;
            public float X, Phase, Speed, Sway, Size;
        }

        public static void Attach(VisualElement host)
        {
            if (host.childCount > 0) return;   // already attached
            host.pickingMode = PickingMode.Ignore;
            var rng = new Random(host.name?.GetHashCode() ?? 7);
            var particles = new List<Particle>();
            bool embers = Brand.IsNavy(host);
            for (int i = 0; i < AnimationConfig.AmbientParticles; i++)
            {
                float size = 6f + (float)rng.NextDouble() * 10f;
                var el = new ArtElement(embers ? "ember" : i % 3 == 0 ? "petal" : "glow", size);
                el.style.position = Position.Absolute;
                el.style.left = 0;
                el.style.top = 0;
                el.style.opacity = (embers ? 0.25f : 0.12f) + (float)rng.NextDouble() * (embers ? 0.3f : 0.2f);   // embers: a little brighter on navy
                host.Add(el);
                particles.Add(new Particle
                {
                    Element = el,
                    Size = size,
                    X = (float)rng.NextDouble(),
                    Phase = (float)rng.NextDouble(),
                    Speed = 1f / Mathf.Lerp(AnimationConfig.AmbientCycleMin, AnimationConfig.AmbientCycleMax, (float)rng.NextDouble()),
                    Sway = 8f + (float)rng.NextDouble() * 14f,
                });
            }

            long elapsed = 0;
            void Layout(bool moving)
            {
                float w = host.layout.width, h = host.layout.height;
                if (float.IsNaN(w) || w <= 0 || h <= 0) return;
                foreach (var p in particles)
                {
                    float t = moving ? (p.Phase + elapsed * p.Speed) % 1f : p.Phase;
                    float y = h + p.Size - t * (h + 2 * p.Size);               // bottom → top
                    float x = p.X * w + Mathf.Sin((t + p.Phase) * Mathf.PI * 2f) * p.Sway;
                    p.Element.style.translate = new Translate(x, y);
                }
            }

            host.RegisterCallback<GeometryChangedEvent>(_ => Layout(!AnimationConfig.ReduceMotion));
            host.schedule.Execute(state =>
            {
                if (AnimationConfig.ReduceMotion) return;
                elapsed += state.deltaTime;
                Layout(true);
            }).Every(33);
        }
    }

    /// <summary>The loading indicator: the official Spark, softly breathing in a warm halo (never a spinner).</summary>
    public static class SparkLoader
    {
        public const string ClassName = "spark-loader";

        public static void Attach(VisualElement host)
        {
            if (host.Q(className: "spark-loader__art") != null) return;
            host.pickingMode = PickingMode.Ignore;
            var halo = new ArtElement("glow", 0);
            halo.AddToClassList("spark-loader__halo");
            var art = new ArtElement("spark", 0);
            art.AddToClassList("spark-loader__art");
            host.Add(halo);
            host.Add(art);
            Motion.Breathe(halo, scale: 1.18f, minOpacity: 0.45f);
            Motion.Breathe(art, scale: 1.04f, minOpacity: 0.9f);
        }
    }
}
