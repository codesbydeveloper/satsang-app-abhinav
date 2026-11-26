using System;
using System.Collections.Generic;
using SatsangSpark.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The Daily Spark Spin wheel (Milestone 2, chunk 2.3B): the server's segments drawn with Painter2D (orange / navy,
    /// a third colour for an odd count, a gold rim), each with its Sparks number, the layered Spark logo in the middle.
    /// The whole element rotates (style.rotate); <see cref="SpinTo"/> slows down onto the server's segment. Colours come
    /// from <see cref="AnimationConfig"/>. The pointer is a separate element that never turns (<see cref="SpinPointer"/>).
    /// </summary>
    public sealed class SpinWheel : VisualElement
    {
        public const string ClassName = "spin-wheel";
        public const string LabelClass = "spin-wheel__label";

        readonly List<Label> labels = new List<Label>();
        readonly VisualElement hub;
        IReadOnlyList<SpinSegment> segments = Array.Empty<SpinSegment>();
        IVisualElementScheduledItem running;

        /// <summary>Clockwise rotation in degrees (segment 0 starts at the top at 0).</summary>
        public float Rotation { get; private set; }

        public SpinWheel()
        {
            AddToClassList(ClassName);
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            hub = new VisualElement { pickingMode = PickingMode.Ignore };
            hub.AddToClassList("spin-wheel__hub");
            var logo = new VisualElement { pickingMode = PickingMode.Ignore };
            logo.AddToClassList("art");
            logo.AddToClassList("art--logo");
            logo.AddToClassList("spin-wheel__logo");
            hub.Add(logo);
            Add(hub);
            RegisterCallback<GeometryChangedEvent>(_ => PlaceLabels());
            RegisterCallback<DetachFromPanelEvent>(_ => Stop());
        }

        public int Count => segments.Count;

        /// <summary>The server's segments, in wheel order. Labels show the Sparks number (the same in both languages).</summary>
        public void SetSegments(IReadOnlyList<SpinSegment> list)
        {
            segments = list ?? Array.Empty<SpinSegment>();
            foreach (var l in labels) l.RemoveFromHierarchy();
            labels.Clear();
            for (int i = 0; i < segments.Count; i++)
            {
                var label = new Label(SparksText.Number(segments[i]?.sparks ?? 0)) { pickingMode = PickingMode.Ignore };
                label.AddToClassList(LabelClass);
                label.AddToClassList("text-fit--off");
                label.EnableInClassList(LabelClass + "--dark", SpinRules.ColourIndex(i, segments.Count) == 2);
                Insert(childCount - 1, label);   // under the hub
                labels.Add(label);
            }
            PlaceLabels();
            MarkDirtyRepaint();
        }

        void PlaceLabels()
        {
            var r = contentRect;
            if (r.width <= 0 || segments.Count == 0) return;
            float radius = Mathf.Min(r.width, r.height) / 2f;
            var centre = r.center;
            for (int i = 0; i < labels.Count; i++)
            {
                float deg = SpinRules.SegmentCentre(i, segments.Count);
                float rad = deg * Mathf.Deg2Rad;
                var at = centre + new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad)) * radius * 0.68f;
                var l = labels[i];
                l.style.left = at.x - LabelWidth / 2f;
                l.style.top = at.y - LabelHeight / 2f;
                l.style.width = LabelWidth;
                l.style.height = LabelHeight;
            }
            KeepLabelsUpright();
        }

        /// <summary>
        /// Every number stays horizontal on screen (never upside down on the lower half): each label turns back by the
        /// wheel's rotation around its own centre, every frame while the wheel spins and after it stops.
        /// </summary>
        void KeepLabelsUpright()
        {
            var upright = new Rotate(new Angle(SpinRules.LabelRotation(Rotation), AngleUnit.Degree));
            foreach (var l in labels) l.style.rotate = upright;
        }

        const float LabelWidth = 64f, LabelHeight = 28f;

        public void SetRotation(float degrees)
        {
            Rotation = degrees;
            style.rotate = new Rotate(new Angle(degrees, AngleUnit.Degree));
            KeepLabelsUpright();
        }

        /// <summary>
        /// Turns onto the middle of <paramref name="index"/> (the server's segmentIndex). Reduce motion: no turning, it
        /// is simply there (the result card fades in). <paramref name="done"/> runs once at the end.
        /// </summary>
        public void SpinTo(int index, Action done)
        {
            Stop();
            float target = SpinRules.TargetRotation(index, Math.Max(1, segments.Count), Rotation, AnimationConfig.SpinWheelTurns);
            if (AnimationConfig.ReduceMotion || panel == null)
            {
                SetRotation(target % 360f);
                done?.Invoke();
                return;
            }
            float from = Rotation;
            float started = Time.realtimeSinceStartup;
            running = schedule.Execute(() =>
            {
                float t = Mathf.Clamp01((Time.realtimeSinceStartup - started) * 1000f / AnimationConfig.SpinWheel);
                // Quartic ease-out: a long, calm slow-down (never a bounce).
                float eased = 1f - Mathf.Pow(1f - t, 4f);
                SetRotation(Mathf.Lerp(from, target, eased));
                if (t < 1f) return;
                Stop();
                SetRotation(target % 360f);
                done?.Invoke();
            }).Every(16);
        }

        public bool IsSpinning => running != null;

        public void Stop()
        {
            running?.Pause();
            running = null;
        }

        void Draw(MeshGenerationContext mgc)
        {
            var r = contentRect;
            int n = segments.Count;
            if (r.width <= 0 || n == 0) return;
            var p = mgc.painter2D;
            var c = r.center;
            float radius = Mathf.Min(r.width, r.height) / 2f - 4f;
            float step = SpinRules.SegmentAngle(n);
            Color[] colours = { AnimationConfig.BrandOrange, AnimationConfig.NavyCard, AnimationConfig.CongratsGold };

            for (int i = 0; i < n; i++)
            {
                // Painter2D angles: 0 = right, clockwise; segment 0 starts at the top (−90).
                float a0 = -90f + i * step, a1 = a0 + step;
                p.fillColor = colours[SpinRules.ColourIndex(i, n)];
                p.BeginPath();
                p.MoveTo(c);
                p.Arc(c, radius, new Angle(a0, AngleUnit.Degree), new Angle(a1, AngleUnit.Degree));
                p.ClosePath();
                p.Fill();
            }

            // Thin separators from the hub to the rim (open strokes: never a ClosePath onto their own start).
            p.strokeColor = new Color(AnimationConfig.CongratsGoldLight.r, AnimationConfig.CongratsGoldLight.g, AnimationConfig.CongratsGoldLight.b, 0.55f);
            p.lineWidth = 1.5f;
            for (int i = 0; i < n; i++)
            {
                float a = (-90f + i * step) * Mathf.Deg2Rad;
                p.BeginPath();
                p.MoveTo(c);
                p.LineTo(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
                p.Stroke();
            }

            // The gold rim: a soft wide ring under a thin bright one.
            p.strokeColor = new Color(AnimationConfig.CongratsGlow.r, AnimationConfig.CongratsGlow.g, AnimationConfig.CongratsGlow.b, 0.35f);
            p.lineWidth = 8f;
            p.BeginPath();
            p.Arc(c, radius, new Angle(0f, AngleUnit.Degree), new Angle(359.9f, AngleUnit.Degree));
            p.Stroke();
            p.strokeColor = AnimationConfig.CongratsGold;
            p.lineWidth = 3f;
            p.BeginPath();
            p.Arc(c, radius, new Angle(0f, AngleUnit.Degree), new Angle(359.9f, AngleUnit.Degree));
            p.Stroke();
        }
    }

    /// <summary>The fixed gold pointer above the wheel (a rounded triangle pointing down at the winning segment).</summary>
    public sealed class SpinPointer : VisualElement
    {
        public SpinPointer()
        {
            AddToClassList("spin-pointer");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += mgc =>
            {
                var r = contentRect;
                if (r.width <= 0) return;
                var p = mgc.painter2D;
                p.fillColor = AnimationConfig.CongratsGold;
                p.strokeColor = AnimationConfig.NavyDeep;
                p.lineWidth = 2f;
                p.lineJoin = LineJoin.Round;
                p.BeginPath();
                p.MoveTo(new Vector2(r.xMin + 2f, r.yMin + 2f));
                p.LineTo(new Vector2(r.xMax - 2f, r.yMin + 2f));
                p.LineTo(new Vector2(r.center.x, r.yMax - 2f));
                p.ClosePath();
                p.Fill();
            };
        }
    }
}
