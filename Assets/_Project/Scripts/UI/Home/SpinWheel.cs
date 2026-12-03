using System;
using System.Collections.Generic;
using SatsangSpark.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The Daily Spark Spin wheel (Milestone 2, chunk 2.3B; redesign from client feedback, 3 Dec 2026). The server's
    /// segments are always drawn in code (an admin may change their number and values): each its own rich colour from
    /// <see cref="AnimationConfig.SpinPalette"/> (<see cref="SpinRules.PaletteIndex"/>), thin gold dividers, a big bold
    /// number in Baloo Bhai 2 (cream-gold, dark outline and shadow, upright, a small gold ornament under it). The thick gold
    /// rim with its gem lights is drawn too, unless the client's <c>Art/spin/rim.png</c> exists (<see cref="SpinArt"/>).
    /// The whole element rotates (style.rotate); <see cref="SpinTo"/> slows down onto the server's segment while the rim
    /// lights twinkle, then flashes. The hub, pointer, gloss and glow are separate elements that never turn
    /// (<see cref="SpinHub"/>, <see cref="SpinPointer"/>, <see cref="SpinArt.Gloss"/>, <see cref="SpinArt.Glow"/>).
    /// Sizes come from <see cref="SpinLayout"/>, colours and timings from <see cref="AnimationConfig"/>.
    /// </summary>
    public sealed class SpinWheel : VisualElement
    {
        public const string ClassName = "spin-wheel";
        public const string NumberClass = "spin-wheel__number";
        public const string DigitsClass = "spin-wheel__digits";
        public const string OutlineClass = "spin-wheel__digits--outline";

        readonly List<SpinNumber> numbers = new List<SpinNumber>();
        readonly VisualElement rimImage;
        readonly SpinLights lights;
        IReadOnlyList<SpinSegment> segments = Array.Empty<SpinSegment>();
        IVisualElementScheduledItem running, flashing;

        /// <summary>Clockwise rotation in degrees (segment 0 starts at the top at 0).</summary>
        public float Rotation { get; private set; }

        /// <summary>True when the client's rim picture replaces the drawn rim and its lights.</summary>
        public bool RimIsImage { get; }

        public SpinWheel()
        {
            AddToClassList(ClassName);
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;

            rimImage = new VisualElement { pickingMode = PickingMode.Ignore };
            rimImage.AddToClassList("spin-wheel__rim-image");
            var rim = SpinArt.Image(SpinArt.Rim);
            RimIsImage = rim != null;
            if (RimIsImage) rimImage.style.backgroundImage = new StyleBackground(rim);
            else rimImage.style.display = DisplayStyle.None;
            Add(rimImage);

            lights = new SpinLights(this);
            if (RimIsImage) lights.style.display = DisplayStyle.None;   // the picture brings its own gems
            Add(lights);

            RegisterCallback<GeometryChangedEvent>(_ => PlaceNumbers());
            RegisterCallback<DetachFromPanelEvent>(_ => Stop());
        }

        public int Count => segments.Count;

        /// <summary>The wheel's size (dp; square). Radii of the rim and the coloured part follow from it.</summary>
        float Size => Mathf.Min(contentRect.width, contentRect.height);

        /// <summary>The server's segments, in wheel order. Numbers show the Sparks (the same in both languages).</summary>
        public void SetSegments(IReadOnlyList<SpinSegment> list)
        {
            segments = list ?? Array.Empty<SpinSegment>();
            foreach (var n in numbers) n.RemoveFromHierarchy();
            numbers.Clear();
            for (int i = 0; i < segments.Count; i++)
            {
                var number = new SpinNumber(SparksText.Number(segments[i]?.sparks ?? 0));
                Insert(i, number);   // under the rim picture and the lights
                numbers.Add(number);
            }
            lights.MarkDirtyRepaint();
            PlaceNumbers();
            MarkDirtyRepaint();
        }

        void PlaceNumbers()
        {
            float size = Size;
            if (size <= 0 || float.IsNaN(size) || segments.Count == 0) return;
            var centre = contentRect.center;
            float inner = SpinLayout.SegmentRadius(size);
            int digits = 1;
            foreach (var n in numbers) digits = Math.Max(digits, n.Text.Length);
            float font = SpinLayout.NumberSize(inner, segments.Count, digits);
            float labelRadius = inner * SpinLayout.NumberRadiusShare;
            for (int i = 0; i < numbers.Count; i++)
            {
                float rad = SpinRules.SegmentCentre(i, segments.Count) * Mathf.Deg2Rad;
                var at = centre + new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad)) * labelRadius;
                numbers[i].Place(at, font);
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
            foreach (var n in numbers) n.style.rotate = upright;
        }

        public void SetRotation(float degrees)
        {
            Rotation = degrees;
            style.rotate = new Rotate(new Angle(degrees, AngleUnit.Degree));
            KeepLabelsUpright();
        }

        /// <summary>
        /// Turns onto the middle of <paramref name="index"/> (the server's segmentIndex) while the rim lights twinkle,
        /// then the lights flash a few times. Reduce motion: no turning, no twinkle, it is simply there (the result card
        /// fades in). <paramref name="done"/> runs once, when the wheel stands still.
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
                float elapsed = (Time.realtimeSinceStartup - started) * 1000f;
                float t = Mathf.Clamp01(elapsed / AnimationConfig.SpinWheel);
                // Quartic ease-out: a long, calm slow-down (never a bounce).
                float eased = 1f - Mathf.Pow(1f - t, 4f);
                SetRotation(Mathf.Lerp(from, target, eased));
                lights.Show(SpinLights.Mode.Twinkle, (int)(elapsed / AnimationConfig.SpinTwinkle));
                if (t < 1f) return;
                Stop();
                SetRotation(target % 360f);
                Flash();
                done?.Invoke();
            }).Every(16);
        }

        /// <summary>The celebration on the rim: all lights flash on / off <see cref="AnimationConfig.SpinFlashCount"/> times.</summary>
        void Flash()
        {
            if (AnimationConfig.ReduceMotion || panel == null) { lights.Show(SpinLights.Mode.Still, 0); return; }
            int step = 0;
            lights.Show(SpinLights.Mode.Flash, 0);
            flashing = schedule.Execute(() =>
            {
                step++;
                if (step >= AnimationConfig.SpinFlashCount * 2)
                {
                    flashing?.Pause();
                    flashing = null;
                    lights.Show(SpinLights.Mode.Still, 0);
                    return;
                }
                lights.Show(SpinLights.Mode.Flash, step);
            }).Every(AnimationConfig.SpinFlash / 2);
        }

        public bool IsSpinning => running != null;

        public void Stop()
        {
            running?.Pause();
            running = null;
            flashing?.Pause();
            flashing = null;
            lights?.Show(SpinLights.Mode.Still, 0);
        }

        void Draw(MeshGenerationContext mgc)
        {
            int n = segments.Count;
            float size = Size;
            if (size <= 0 || float.IsNaN(size) || n == 0) return;
            var p = mgc.painter2D;
            var c = contentRect.center;
            float inner = SpinLayout.SegmentRadius(size);
            float step = SpinRules.SegmentAngle(n);
            var palette = AnimationConfig.SpinPalette;

            // The segments: solid rich colours (the gloss / radial shading is the fixed overlay above the wheel).
            for (int i = 0; i < n; i++)
            {
                // Painter2D angles: 0 = right, clockwise; segment 0 starts at the top (−90).
                float a0 = -90f + i * step, a1 = a0 + step;
                p.fillColor = palette[SpinRules.PaletteIndex(i, n, palette.Length)];
                p.BeginPath();
                p.MoveTo(c);
                p.Arc(c, inner + 1f, new Angle(a0, AngleUnit.Degree), new Angle(a1, AngleUnit.Degree));
                p.ClosePath();
                p.Fill();
            }

            // Thin gold dividers from the hub to the rim (open strokes: never a ClosePath onto their own start).
            p.lineCap = LineCap.Round;
            p.strokeColor = AnimationConfig.CongratsGold;
            p.lineWidth = Mathf.Max(1.5f, size * 0.006f);
            for (int i = 0; i < n; i++)
            {
                float a = (-90f + i * step) * Mathf.Deg2Rad;
                p.BeginPath();
                p.MoveTo(c);
                p.LineTo(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * inner);
                p.Stroke();
            }

            if (RimIsImage) return;

            // The thick gold rim: a dark base, the gold band, a bright highlight near its outer edge, a dark inner edge.
            float rim = SpinLayout.RimWidth(size);
            float mid = inner + rim / 2f;
            Ring(p, c, mid, rim, AnimationConfig.SpinGoldDark);
            Ring(p, c, mid, rim * 0.74f, AnimationConfig.CongratsGold);
            Ring(p, c, inner + rim * 0.72f, rim * 0.16f, new Color(AnimationConfig.SpinGoldLight.r, AnimationConfig.SpinGoldLight.g, AnimationConfig.SpinGoldLight.b, 0.85f));
            Ring(p, c, inner + 0.75f, 1.5f, AnimationConfig.SpinGoldDark);
        }

        /// <summary>A full circle stroke (no ClosePath, so no seam spike).</summary>
        internal static void Ring(Painter2D p, Vector2 c, float radius, float width, Color colour)
        {
            p.strokeColor = colour;
            p.lineWidth = width;
            p.BeginPath();
            p.Arc(c, radius, new Angle(0f, AngleUnit.Degree), new Angle(359.9f, AngleUnit.Degree));
            p.Stroke();
        }

        /// <summary>A filled circle.</summary>
        internal static void Disc(Painter2D p, Vector2 c, float radius, Color colour)
        {
            p.fillColor = colour;
            p.BeginPath();
            p.Arc(c, radius, new Angle(0f, AngleUnit.Degree), new Angle(360f, AngleUnit.Degree));
            p.ClosePath();
            p.Fill();
        }

        /// <summary>The gem lights on the drawn rim (they turn with the wheel). Still: all softly lit; Twinkle: every other
        /// one lit, swapping; Flash: all on / all off.</summary>
        sealed class SpinLights : VisualElement
        {
            public enum Mode { Still, Twinkle, Flash }

            readonly SpinWheel wheel;
            Mode mode = Mode.Still;
            int phase;

            public SpinLights(SpinWheel wheel)
            {
                this.wheel = wheel;
                pickingMode = PickingMode.Ignore;
                AddToClassList("spin-wheel__lights");
                generateVisualContent += Draw;
            }

            public void Show(Mode m, int p)
            {
                if (m == mode && p == phase) return;
                mode = m;
                phase = p;
                MarkDirtyRepaint();
            }

            bool Lit(int i) => mode switch
            {
                Mode.Twinkle => (i + phase) % 2 == 0,
                Mode.Flash => phase % 2 == 0,
                _ => true,
            };

            void Draw(MeshGenerationContext mgc)
            {
                var r = contentRect;
                float size = Mathf.Min(r.width, r.height);
                if (size <= 0 || float.IsNaN(size) || wheel.Count == 0) return;
                var p = mgc.painter2D;
                var c = r.center;
                float rim = SpinLayout.RimWidth(size);
                float radius = SpinLayout.SegmentRadius(size) + rim / 2f;
                float dot = rim * 0.24f;
                int count = SpinLayout.LightCount(wheel.Count);
                var light = AnimationConfig.SpinGoldLight;
                for (int i = 0; i < count; i++)
                {
                    float a = (-90f + (i + 0.5f) * 360f / count) * Mathf.Deg2Rad;
                    var at = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                    if (Lit(i))
                    {
                        Disc(p, at, dot * 1.9f, new Color(light.r, light.g, light.b, mode == Mode.Still ? 0.25f : 0.45f));   // soft halo
                        Disc(p, at, dot, light);
                        Disc(p, at, dot * 0.45f, Color.white);
                    }
                    else
                    {
                        Disc(p, at, dot, AnimationConfig.SpinGoldDark);
                        Disc(p, at, dot * 0.45f, new Color(light.r, light.g, light.b, 0.5f));
                    }
                }
            }
        }
    }

    /// <summary>
    /// One upright Sparks number on the wheel: the digits in Baloo Bhai 2 ExtraBold (cream-gold), a dark outline made of
    /// four offset copies plus a soft drop shadow (no reliance on text-outline support), and a small gold ornament under it.
    /// </summary>
    public sealed class SpinNumber : VisualElement
    {
        readonly List<Label> copies = new List<Label>();
        readonly Label main;
        readonly SpinOrnament ornament;
        static readonly Vector2[] Offsets = { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(0, 2.2f) };

        public string Text { get; }

        public SpinNumber(string text)
        {
            Text = text ?? string.Empty;
            pickingMode = PickingMode.Ignore;
            AddToClassList(SpinWheel.NumberClass);
            var digits = new VisualElement { pickingMode = PickingMode.Ignore };
            digits.AddToClassList("spin-wheel__digits-stack");
            foreach (var _ in Offsets)
            {
                var copy = MakeLabel();
                copy.AddToClassList(SpinWheel.OutlineClass);
                digits.Add(copy);
                copies.Add(copy);
            }
            main = MakeLabel();
            digits.Add(main);
            Add(digits);
            ornament = new SpinOrnament();
            Add(ornament);
        }

        Label MakeLabel()
        {
            var l = new Label(Text) { pickingMode = PickingMode.Ignore };
            l.AddToClassList(SpinWheel.DigitsClass);
            l.AddToClassList("text-fit--off");
            return l;
        }

        /// <summary>Centres the number (digits + ornament) on <paramref name="at"/> at font size <paramref name="font"/>.</summary>
        public void Place(Vector2 at, float font)
        {
            float w = SpinLayout.NumberWidth(font, Text.Length);
            float digitsH = font * SpinLayout.DigitsLineHeight;
            float ornH = SpinLayout.OrnamentHeight(font);
            float h = digitsH + ornH;
            style.left = at.x - w / 2f;
            style.top = at.y - h / 2f;
            style.width = w;
            style.height = h;
            float d = Mathf.Max(1.2f, font * 0.055f);
            main.style.fontSize = font;
            main.style.height = digitsH;
            for (int i = 0; i < copies.Count; i++)
            {
                var c = copies[i];
                c.style.fontSize = font;
                c.style.height = digitsH;
                c.style.translate = new Translate(Offsets[i].x * d, Offsets[i].y * d);
                c.style.opacity = i == copies.Count - 1 ? 0.55f : 1f;   // the drop shadow is softer than the outline
            }
            ornament.style.width = font * 0.95f;
            ornament.style.height = ornH;
            ornament.MarkDirtyRepaint();
        }
    }

    /// <summary>The small gold ornament under each number: a diamond with a dot and a short tapered line on each side.</summary>
    public sealed class SpinOrnament : VisualElement
    {
        public SpinOrnament()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("spin-wheel__ornament");
            generateVisualContent += mgc =>
            {
                var r = contentRect;
                if (r.width <= 0 || r.height <= 0) return;
                var p = mgc.painter2D;
                var c = r.center;
                float s = r.height * 0.42f;
                p.lineJoin = LineJoin.Round;
                p.fillColor = AnimationConfig.CongratsGold;
                p.strokeColor = AnimationConfig.SpinNumberOutline;
                p.lineWidth = Mathf.Max(1f, s * 0.22f);
                p.BeginPath();
                p.MoveTo(c + new Vector2(0, -s));
                p.LineTo(c + new Vector2(s * 0.8f, 0));
                p.LineTo(c + new Vector2(0, s));
                p.LineTo(c + new Vector2(-s * 0.8f, 0));
                p.ClosePath();
                p.Fill();
                p.Stroke();
                p.lineCap = LineCap.Round;
                p.strokeColor = AnimationConfig.CongratsGold;
                p.lineWidth = Mathf.Max(1f, s * 0.35f);
                foreach (var side in new[] { -1f, 1f })
                {
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(side * s * 1.5f, 0));
                    p.LineTo(c + new Vector2(side * (r.width / 2f - s * 0.4f), 0));
                    p.Stroke();
                    SpinWheel.Disc(p, c + new Vector2(side * s * 1.15f, 0), s * 0.22f, AnimationConfig.CongratsGold);
                }
            };
        }
    }

    /// <summary>
    /// The gold centre hub with the Spark (never turns). The client's <c>Art/spin/hub.png</c> replaces the whole hub
    /// (gold and Spark) when it exists.
    /// </summary>
    public sealed class SpinHub : VisualElement
    {
        public bool IsImage { get; }

        public SpinHub()
        {
            AddToClassList("spin-hub");
            pickingMode = PickingMode.Ignore;
            var image = SpinArt.Image(SpinArt.Hub);
            IsImage = image != null;
            if (IsImage)
            {
                style.backgroundImage = new StyleBackground(image);
                AddToClassList("spin-hub--image");
                return;
            }
            generateVisualContent += Draw;
            var logo = new VisualElement { pickingMode = PickingMode.Ignore };
            logo.AddToClassList("art");
            logo.AddToClassList("art--logo");
            logo.AddToClassList("spin-hub__logo");
            Add(logo);
        }

        void Draw(MeshGenerationContext mgc)
        {
            var r = contentRect;
            float radius = Mathf.Min(r.width, r.height) / 2f;
            if (radius <= 0 || float.IsNaN(radius)) return;
            var p = mgc.painter2D;
            var c = r.center;
            SpinWheel.Disc(p, c, radius, AnimationConfig.SpinGoldDark);
            SpinWheel.Disc(p, c, radius * 0.9f, AnimationConfig.CongratsGold);
            // A bright arc on the upper left: the gold catches the light.
            p.lineCap = LineCap.Round;
            p.strokeColor = AnimationConfig.SpinGoldLight;
            p.lineWidth = radius * 0.1f;
            p.BeginPath();
            p.Arc(c, radius * 0.8f, new Angle(200f, AngleUnit.Degree), new Angle(280f, AngleUnit.Degree));
            p.Stroke();
            SpinWheel.Disc(p, c, radius * 0.68f, AnimationConfig.SpinGoldDark);
            SpinWheel.Disc(p, c, radius * 0.64f, AnimationConfig.NavyDeep);
        }
    }

    /// <summary>
    /// The fixed gold jewel pointer at the top of the wheel, pointing down at the winning segment: a gold drop with a
    /// ruby. The client's <c>Art/spin/pointer.png</c> replaces it when it exists.
    /// </summary>
    public sealed class SpinPointer : VisualElement
    {
        public SpinPointer()
        {
            AddToClassList("spin-pointer");
            pickingMode = PickingMode.Ignore;
            var image = SpinArt.Image(SpinArt.Pointer);
            if (image != null)
            {
                style.backgroundImage = new StyleBackground(image);
                AddToClassList("spin-pointer--image");
                return;
            }
            generateVisualContent += mgc =>
            {
                var r = contentRect;
                if (r.width <= 0) return;
                var p = mgc.painter2D;
                float w = r.width;
                var top = new Vector2(r.center.x, r.yMin + w / 2f);
                float head = w / 2f - 2f;
                p.lineJoin = LineJoin.Round;
                p.lineWidth = 2f;
                p.strokeColor = AnimationConfig.SpinGoldDark;
                p.fillColor = AnimationConfig.CongratsGold;
                // The tip, then the round head over its top.
                p.BeginPath();
                p.MoveTo(new Vector2(r.xMin + w * 0.14f, top.y + head * 0.3f));
                p.LineTo(new Vector2(r.xMax - w * 0.14f, top.y + head * 0.3f));
                p.LineTo(new Vector2(r.center.x, r.yMax - 2f));
                p.ClosePath();
                p.Fill();
                p.Stroke();
                SpinWheel.Disc(p, top, head, AnimationConfig.CongratsGold);
                SpinWheel.Ring(p, top, head, 2f, AnimationConfig.SpinGoldDark);
                SpinWheel.Disc(p, top, head * 0.52f, AnimationConfig.SpinRuby);
                SpinWheel.Ring(p, top, head * 0.52f, 1.5f, AnimationConfig.SpinGoldDark);
                SpinWheel.Disc(p, top + new Vector2(-head * 0.17f, -head * 0.17f), head * 0.16f, new Color(1f, 1f, 1f, 0.85f));
            };
        }
    }

    /// <summary>The little spark lines beside the Spin button: three short gold rays fanning out (mirrored on the left).</summary>
    public sealed class SpinRays : VisualElement
    {
        public SpinRays(bool left)
        {
            AddToClassList("spin__rays");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += mgc =>
            {
                var r = contentRect;
                if (r.width <= 0 || r.height <= 0) return;
                var p = mgc.painter2D;
                float dir = left ? -1f : 1f;
                var from = new Vector2(left ? r.xMax - 4f : r.xMin + 4f, r.center.y);
                p.lineCap = LineCap.Round;
                p.strokeColor = AnimationConfig.CongratsGold;
                p.lineWidth = 2.5f;
                foreach (var deg in new[] { -32f, 0f, 32f })
                {
                    float a = deg * Mathf.Deg2Rad;
                    var d = new Vector2(Mathf.Cos(a) * dir, Mathf.Sin(a));
                    float len = deg == 0f ? r.width * 0.62f : r.width * 0.48f;
                    p.BeginPath();
                    p.MoveTo(from + d * 4f);
                    p.LineTo(from + d * (4f + len));
                    p.Stroke();
                }
            };
        }
    }

    /// <summary>The small clock in the countdown pill (a circle with two hands).</summary>
    public sealed class SpinClock : VisualElement
    {
        public SpinClock()
        {
            AddToClassList("spin__clock");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += mgc =>
            {
                var r = contentRect;
                float radius = Mathf.Min(r.width, r.height) / 2f - 1.5f;
                if (radius <= 0) return;
                var p = mgc.painter2D;
                var c = r.center;
                SpinWheel.Ring(p, c, radius, 2f, AnimationConfig.CongratsGold);
                p.lineCap = LineCap.Round;
                p.lineWidth = 2f;
                p.BeginPath();
                p.MoveTo(c);
                p.LineTo(c + new Vector2(0, -radius * 0.6f));
                p.Stroke();
                p.BeginPath();
                p.MoveTo(c);
                p.LineTo(c + new Vector2(radius * 0.45f, 0));
                p.Stroke();
            };
        }
    }

    /// <summary>
    /// The Daily Spin's replaceable pictures (client art, optional): drop <c>UI/Resources/Art/spin/&lt;name&gt;.png</c> and it
    /// is used instead of the drawn version, with no code change. Segments and numbers are always drawn in code (admin
    /// values). Also the generated textures: the gloss over the wheel, the soft outer glow and the glossy button fill.
    /// </summary>
    public static class SpinArt
    {
        public const string Folder = "Art/spin/";
        public const string Rim = "rim", Hub = "hub", Pointer = "pointer", Button = "button", HeaderFrame = "header_frame";
        public static readonly string[] Replaceable = { Rim, Hub, Pointer, Button, HeaderFrame };

        /// <summary>9-slice borders (texture pixels) for the stretched pictures: the button and the header frame.</summary>
        public const int ButtonSlice = 40, HeaderSlice = 48;

        /// <summary>The client's picture, or null when it is not in the project (then the drawn version is used).</summary>
        public static Texture2D Image(string name) => HomeArt.Load(Folder + name);

        static Texture2D gloss, glow, button;

        /// <summary>
        /// The fixed shading over the coloured part (light from above): a soft light centre, a gloss on the upper half
        /// and a gentle darkening towards the rim; transparent outside the circle.
        /// </summary>
        public static Texture2D Gloss => gloss != null ? gloss : gloss = Make(256, GlossAt);

        /// <summary>The gloss at x, y (−1…1, y = −1 at the top): white light above, dark towards the rim, clear outside.</summary>
        public static Color GlossAt(float x, float y)
        {
            float d = Mathf.Sqrt(x * x + y * y);
            if (d > 1f) return Color.clear;
            float edge = Mathf.Clamp01((1f - d) * 128f);   // about one pixel of anti-aliasing
            float centre = 0.16f * (1f - Edge(0f, 0.55f, d));
            float sheen = 0.13f * Edge(0.15f, -0.75f, y);   // y = −1 at the top
            float white = centre + sheen;
            float dark = 0.30f * Edge(0.5f, 1f, d);
            float a = Mathf.Clamp01(white + dark);
            if (a <= 0f) return Color.clear;
            float k = white / (white + dark);
            return new Color(k, k, k, a * edge);
        }

        /// <summary>The soft gold glow around the wheel (strongest at the rim, fading to nothing; never a solid disc).</summary>
        public static Texture2D Glow => glow != null ? glow : glow = Make(256, GlowAt);

        /// <summary>The glow at x, y (−1…1): full under the wheel, fading to nothing at the edge.</summary>
        public static Color GlowAt(float x, float y)
        {
            float d = Mathf.Sqrt(x * x + y * y);
            float rim = 1f / SpinLayout.GlowScale;
            float a = d <= rim ? 1f : Mathf.Pow(Mathf.Clamp01(1f - (d - rim) / (1f - rim)), 2f);
            var g = AnimationConfig.CongratsGlow;
            return new Color(g.r, g.g, g.b, a * AnimationConfig.SpinGlowAlpha);
        }

        /// <summary>The glossy orange fill of the Spin button: light at the top, deeper at the bottom, a soft shine band.</summary>
        public static Texture2D ButtonFill => button != null ? button : button = BrandArt.Gradient(1, 64, t =>
        {
            var c = t < 0.5f
                ? Color.Lerp(AnimationConfig.OrangeLight, AnimationConfig.BrandOrange, t * 2f)
                : Color.Lerp(AnimationConfig.BrandOrange, AnimationConfig.PrimaryPressed, (t - 0.5f) * 2f);
            float shine = t < 0.45f ? 0.22f * (1f - t / 0.45f) : 0f;
            return Color.Lerp(c, Color.white, shine);
        });

        /// <summary>GLSL-style smoothstep: 0 at <paramref name="from"/>, 1 at <paramref name="to"/> (either order), smooth
        /// in between. (Unity's Mathf.SmoothStep interpolates between two values instead.)</summary>
        public static float Edge(float from, float to, float x)
        {
            if (Mathf.Approximately(from, to)) return x < from ? 0f : 1f;
            float t = Mathf.Clamp01((x - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        /// <summary>A square texture; <paramref name="at"/> gets x, y in −1…1 with y = −1 at the TOP of the UI.</summary>
        static Texture2D Make(int size, Func<float, float, Color> at)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            float half = (size - 1) / 2f;
            for (int py = 0; py < size; py++)
            for (int px = 0; px < size; px++)
                tex.SetPixel(px, py, at((px - half) / half, -(py - half) / half));   // texture rows start at the bottom
            tex.Apply(false, true);
            return tex;
        }
    }

    /// <summary>
    /// Sizes of the Daily Spin (pure, tested): the wheel takes <see cref="WheelShare"/> of the screen width where the
    /// header, wheel, countdown and Spin button still end above the Mandir; otherwise it shrinks only as far as needed.
    /// </summary>
    public static class SpinLayout
    {
        public const float WheelShare = 0.88f;
        public const float WheelMin = 200f, WheelMax = 520f;
        /// <summary>Free space between the Spin button and the top of the Mandir (its flag).</summary>
        public const float MandirGap = 8f;
        /// <summary>Below this screen height (dp; 16:9 phones) the compact look (.spin--compact) and a smaller Mandir.</summary>
        public const float CompactBelow = 800f;
        public const float CompactMandirShare = 0.24f;
        public const string CompactClass = "spin--compact";

        public const float RimShare = 0.085f;            // rim width / wheel radius
        public const float HubShare = 0.24f;             // hub diameter / wheel size
        public const float GlowScale = 1.16f;            // the glow element / wheel size
        public const float NumberRadiusShare = 0.64f;    // numbers sit at this share of the coloured radius
        public const float DigitsLineHeight = 1.25f, DigitWidth = 0.6f;

        /// <summary>The wheel a screen <paramref name="screenWidth"/> wide asks for, never wider than its column.</summary>
        public static float DesiredWheel(float screenWidth, float columnWidth) =>
            Mathf.Min(columnWidth, Mathf.Clamp(screenWidth * WheelShare, WheelMin, WheelMax));

        /// <summary>
        /// The wheel size that puts the content's bottom (<paramref name="contentBottom"/>, measured at
        /// <paramref name="currentWheel"/>) <see cref="MandirGap"/> above <paramref name="mandirTop"/>: it grows into free
        /// space up to <paramref name="desired"/> and shrinks only as needed, never below <see cref="WheelMin"/>.
        /// </summary>
        public static float FitWheel(float currentWheel, float contentBottom, float mandirTop, float desired)
        {
            // The whole stage (wheel + the pointer's overhang) moves the content below it: fit the stage, then find the wheel.
            float stage = StageHeight(currentWheel) - (contentBottom - (mandirTop - MandirGap));
            return Mathf.Clamp(WheelForStage(stage), WheelMin, Mathf.Max(WheelMin, desired));
        }

        /// <summary>The wheel whose stage is <paramref name="stage"/> tall (the inverse of <see cref="StageHeight"/>).</summary>
        public static float WheelForStage(float stage)
        {
            float lo = 0f, hi = Mathf.Max(stage, 1f);
            for (int i = 0; i < 30; i++)
            {
                float mid = (lo + hi) / 2f;
                if (StageHeight(mid) > stage) hi = mid; else lo = mid;
            }
            return lo;
        }

        public static bool IsCompact(float screenHeight) => screenHeight < CompactBelow;

        public static float MandirShareFor(float screenHeight) =>
            IsCompact(screenHeight) ? CompactMandirShare : SetupBackground.MandirMaxHeightShare;

        public static float RimWidth(float wheel) => wheel / 2f * RimShare;
        public static float SegmentRadius(float wheel) => wheel / 2f - 2f - RimWidth(wheel);
        public static float HubSize(float wheel) => wheel * HubShare;
        public static float PointerWidth(float wheel) => Mathf.Clamp(wheel * 0.12f, 30f, 56f);
        public static float PointerHeight(float wheel) => PointerWidth(wheel) * 1.3f;
        /// <summary>The wheel's top in the stage: the pointer's head sits over the rim.</summary>
        public static float WheelTop(float wheel) => PointerHeight(wheel) * 0.42f;
        public static float StageHeight(float wheel) => wheel + WheelTop(wheel);

        /// <summary>Gem lights on the rim: a whole number per segment, at least 16.</summary>
        public static int LightCount(int segments) =>
            segments <= 0 ? 16 : segments * Mathf.CeilToInt(16f / segments);

        /// <summary>
        /// The numbers' font size: as big as the segment allows — limited by the chord at the numbers' radius (the text's
        /// width, <paramref name="digits"/> characters) and by the radius itself — between 14 and 64.
        /// </summary>
        public static float NumberSize(float segmentRadius, int count, int digits)
        {
            if (segmentRadius <= 0 || count <= 0) return 14f;
            float at = segmentRadius * NumberRadiusShare;
            float chord = 2f * at * Mathf.Sin(Mathf.PI / Mathf.Max(2, count));
            float byWidth = chord * 0.78f / (DigitWidth * Mathf.Max(1, digits) + 0.3f);
            float byRadius = segmentRadius * 0.22f;
            return Mathf.Clamp(Mathf.Min(byWidth, byRadius), 14f, 64f);
        }

        public static float NumberWidth(float font, int digits) => font * (DigitWidth * Mathf.Max(1, digits) + 0.6f);
        public static float OrnamentHeight(float font) => Mathf.Max(8f, font * 0.3f);
    }
}
