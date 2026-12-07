using System;
using SatsangSpark.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The Daily Spark Spin wheel (Milestone 2, chunk 2.3B; the client's final art, 7 Dec 2026): ONE picture with all eight
    /// segments (<see cref="SpinArt.Wheel"/>, values in <see cref="SpinRules.WheelValues"/>) just inside the light-up ring
    /// (the drawn gold rim with its gem lights). The whole element rotates around its exact centre (style.rotate);
    /// <see cref="SpinTo"/> slows down onto the segment showing the server's reward while the lights twinkle, then flash.
    /// The hub, pointer and glow are separate elements that never turn (<see cref="SpinHub"/>, <see cref="SpinPointer"/>,
    /// <see cref="SpinArt.Glow"/>). Sizes come from <see cref="SpinLayout"/>, colours and timings from
    /// <see cref="AnimationConfig"/>.
    /// </summary>
    public sealed class SpinWheel : VisualElement
    {
        public const string ClassName = "spin-wheel";
        public const string PictureClass = "spin-wheel__picture";

        readonly VisualElement picture;
        readonly VisualElement rimImage;
        readonly SpinLights lights;
        IVisualElementScheduledItem running, flashing;

        /// <summary>Clockwise rotation in degrees (at 0 the picture stands as drawn: "5" starts at the top).</summary>
        public float Rotation { get; private set; }

        /// <summary>True when the client's rim picture replaces the drawn rim and its lights.</summary>
        public bool RimIsImage { get; }

        public SpinWheel()
        {
            AddToClassList(ClassName);
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;

            picture = new VisualElement { pickingMode = PickingMode.Ignore };   // under the lights
            picture.AddToClassList(PictureClass);
            picture.style.backgroundImage = new StyleBackground(SpinArt.Image(SpinArt.Wheel));
            Add(picture);

            rimImage = new VisualElement { pickingMode = PickingMode.Ignore };
            rimImage.AddToClassList("spin-wheel__rim-image");
            var rim = SpinArt.Image(SpinArt.Rim);
            RimIsImage = rim != null;
            if (RimIsImage) rimImage.style.backgroundImage = new StyleBackground(rim);
            else rimImage.style.display = DisplayStyle.None;
            Add(rimImage);

            lights = new SpinLights();
            if (RimIsImage) lights.style.display = DisplayStyle.None;   // the picture brings its own gems
            Add(lights);

            RegisterCallback<GeometryChangedEvent>(_ => PlacePicture());
            RegisterCallback<DetachFromPanelEvent>(_ => Stop());
        }

        /// <summary>The wheel's size (dp; square). Radii of the rim and the coloured part follow from it.</summary>
        float Size => Mathf.Min(contentRect.width, contentRect.height);

        /// <summary>The picture fills the ring's inside exactly, centred (so it turns around its exact centre).</summary>
        void PlacePicture()
        {
            float size = Size;
            if (size <= 0 || float.IsNaN(size)) return;
            float d = SpinLayout.SegmentRadius(size) * 2f;
            picture.style.left = contentRect.center.x - d / 2f;
            picture.style.top = contentRect.center.y - d / 2f;
            picture.style.width = d;
            picture.style.height = d;
        }

        public void SetRotation(float degrees)
        {
            Rotation = degrees;
            style.rotate = new Rotate(new Angle(degrees, AngleUnit.Degree));
        }

        /// <summary>
        /// Turns onto the middle of the segment showing <paramref name="reward"/> (the server's Sparks) while the rim lights
        /// twinkle, then the lights flash a few times. Reduce motion: no turning, no twinkle, it is simply there (the
        /// result card fades in). <paramref name="done"/> runs once, when the wheel stands still.
        /// </summary>
        public void SpinTo(int reward, Action done)
        {
            Stop();
            float target = SpinRules.WheelTarget(reward, Rotation, AnimationConfig.SpinWheelTurns);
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
            if (RimIsImage) return;
            float size = Size;
            if (size <= 0 || float.IsNaN(size)) return;
            var p = mgc.painter2D;
            var c = contentRect.center;
            float inner = SpinLayout.SegmentRadius(size);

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

            Mode mode = Mode.Still;
            int phase;

            public SpinLights()
            {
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
                if (size <= 0 || float.IsNaN(size)) return;
                var p = mgc.painter2D;
                var c = r.center;
                float rim = SpinLayout.RimWidth(size);
                float radius = SpinLayout.SegmentRadius(size) + rim / 2f;
                float dot = rim * 0.24f;
                int count = SpinLayout.LightCount(SpinRules.WheelValues.Length);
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

    /// <summary>The centre hub: the client's picture (<see cref="SpinArt.Hub"/>). It never turns.</summary>
    public sealed class SpinHub : VisualElement
    {
        public SpinHub()
        {
            AddToClassList("spin-hub");
            pickingMode = PickingMode.Ignore;
            style.backgroundImage = new StyleBackground(SpinArt.Image(SpinArt.Hub));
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
    /// The Daily Spin's pictures in <c>UI/Resources/Art/spin</c>: the client's final wheel, hub and title (7 Dec 2026),
    /// plus the optional ones that replace a drawn piece when the file exists (<see cref="Replaceable"/>). Also the
    /// generated textures: the soft outer glow and the glossy button fill.
    /// </summary>
    public static class SpinArt
    {
        public const string Folder = "Art/spin/";
        /// <summary>All eight segments in one picture / the centre hub / the title.</summary>
        public const string Wheel = "spin_wheel_full", Hub = "spin_center_ring", Title = "spin_title_logo";
        public static readonly string[] Final = { Wheel, Hub, Title };
        public const string Rim = "rim", Pointer = "pointer", Button = "button";
        public static readonly string[] Replaceable = { Rim, Pointer, Button };

        /// <summary>9-slice border (texture pixels) for the stretched button picture.</summary>
        public const int ButtonSlice = 40;

        /// <summary>The client's picture, or null when it is not in the project (then the drawn version is used).</summary>
        public static Texture2D Image(string name) => HomeArt.Load(Folder + name);

        static Texture2D glow, button;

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
    /// Sizes of the Daily Spin (pure, tested). The wheel takes <see cref="WheelShare"/> of the screen width (target on
    /// 18:9 and 20:9 phones, 3 Dec 2026). To make room the Mandir picture may sit lower on this screen (its bottom hidden
    /// under the screen edge, at most <see cref="MaxDropShare"/> of the picture); the Spin button may reach into the
    /// Mandir's sky but always ends <see cref="FlagGap"/> above the flag's tip. Only then does the wheel shrink (16:9).
    /// </summary>
    public static class SpinLayout
    {
        public const float WheelShare = 0.88f;
        public const float WheelMin = 200f, WheelMax = 520f;
        /// <summary>Free space between the Spin button (or the winners line) and the tip of the Mandir's flag.</summary>
        public const float FlagGap = 8f;
        /// <summary>The Mandir picture may sit at most this share of its own height lower (its bottom off screen).</summary>
        public const float MaxDropShare = 0.10f;
        /// <summary>Below this screen height (dp; 16:9 and 18:9 phones) the compact header (.spin--compact: no subtitle).</summary>
        public const float CompactBelow = 900f;
        public const string CompactClass = "spin--compact";
        /// <summary>The least gap between the header and the stage (the glow above the wheel never reaches the header).</summary>
        public const float StageGap = 8f;

        public const float RimShare = 0.085f;            // rim width / wheel radius
        /// <summary>Hub element / wheel size. The ring fills ~89 % of its picture, so it shows at ~25 % of the wheel.</summary>
        public const float HubShare = 0.28f;
        /// <summary>The title picture: at most this share of the screen's width and height (the wheel comes first), and
        /// the file's width / height.</summary>
        public const float TitleShare = 0.80f, TitleMaxHeight = 0.09f, TitleAspect = 3f;
        /// <summary>The title's row: the back arrow's 44 dp on both sides and a little air next to the picture.</summary>
        public const float TitleSide = 44f + 8f;
        /// <summary>Below this height / width (16:9 phones) the tight gaps of .spin--short.</summary>
        public const float ShortBelow = 1.9f;
        public const string ShortClass = "spin--short";
        public const float GlowScale = 1.16f;            // the glow element / wheel size

        /// <summary>The title's width on a screen; <paramref name="row"/> = the width of its row, arrow included.</summary>
        public static float TitleWidth(float screenWidth, float screenHeight, float row) =>
            Mathf.Max(0f, Mathf.Min(screenWidth * TitleShare, Mathf.Min(row - 2f * TitleSide, screenHeight * TitleMaxHeight * TitleAspect)));

        /// <summary>The wheel a screen <paramref name="screenWidth"/> wide asks for, never wider than its column.</summary>
        public static float DesiredWheel(float screenWidth, float columnWidth) =>
            Mathf.Min(columnWidth, Mathf.Clamp(screenWidth * WheelShare, WheelMin, WheelMax));

        /// <summary>
        /// The wheel size that puts the content's bottom (<paramref name="contentBottom"/>, measured at
        /// <paramref name="currentWheel"/>) <see cref="FlagGap"/> above <paramref name="flagTop"/>: it grows into free
        /// space up to <paramref name="desired"/> and shrinks only as needed, never below <see cref="WheelMin"/>.
        /// </summary>
        public static float FitWheel(float currentWheel, float contentBottom, float flagTop, float desired)
        {
            // The whole stage (gap + pointer overhang + wheel) moves the content below it: fit the stage, then find the wheel.
            float stage = StageHeight(currentWheel) - (contentBottom - (flagTop - FlagGap));
            return Mathf.Clamp(WheelForStage(stage), WheelMin, Mathf.Max(WheelMin, desired));
        }

        /// <summary>
        /// The wheel and how far the Mandir picture sits lower (dp): first the picture moves down (up to
        /// <see cref="MaxDropShare"/> of <paramref name="imageHeight"/>) so the wheel can have <paramref name="desired"/>;
        /// only what is still missing shrinks the wheel. <paramref name="flagTop"/> = the flag's tip with no drop.
        /// </summary>
        public static (float wheel, float drop) Plan(float currentWheel, float contentBottom, float flagTop, float imageHeight, float desired)
        {
            float bottomAtDesired = contentBottom - StageHeight(currentWheel) + StageHeight(desired);
            float drop = Mathf.Clamp(bottomAtDesired - (flagTop - FlagGap), 0f, MaxDropShare * Mathf.Max(0f, imageHeight));
            return (FitWheel(currentWheel, contentBottom, flagTop + drop, desired), drop);
        }

        /// <summary>The wheel whose stage is <paramref name="stage"/> tall (the inverse of <see cref="StageHeight"/>).</summary>
        public static float WheelForStage(float stage)
        {
            float lo = 0f, hi = Mathf.Max(stage, 1f);
            for (int i = 0; i < 40; i++)
            {
                float mid = (lo + hi) / 2f;
                if (StageHeight(mid) > stage) hi = mid; else lo = mid;
            }
            return lo;
        }

        public static bool IsShort(float screenWidth, float screenHeight) => screenHeight < screenWidth * ShortBelow;
        public static bool IsCompact(float screenHeight) => screenHeight < CompactBelow;

        public static float RimWidth(float wheel) => wheel / 2f * RimShare;
        public static float SegmentRadius(float wheel) => wheel / 2f - 2f - RimWidth(wheel);
        public static float HubSize(float wheel) => wheel * HubShare;
        public static float PointerWidth(float wheel) => Mathf.Clamp(wheel * 0.12f, 30f, 56f);
        public static float PointerHeight(float wheel) => PointerWidth(wheel) * 1.3f;
        /// <summary>The wheel's top in the stage: the pointer's head sits over the rim.</summary>
        public static float WheelTop(float wheel) => PointerHeight(wheel) * 0.42f;
        /// <summary>How far the glow reaches above the stage box (it must stay clear of the header).</summary>
        public static float GlowOverhang(float wheel) => Mathf.Max(0f, (wheel * GlowScale - wheel) / 2f - WheelTop(wheel));
        /// <summary>The gap above the stage box: at least <see cref="StageGap"/>, more if the glow would reach the header.</summary>
        public static float StageMargin(float wheel) => Mathf.Max(StageGap, GlowOverhang(wheel) + 2f);
        /// <summary>The stage box (pointer overhang + wheel).</summary>
        public static float StageBox(float wheel) => WheelTop(wheel) + wheel;
        /// <summary>All the height the stage takes in the column: its top gap + its box.</summary>
        public static float StageHeight(float wheel) => StageMargin(wheel) + StageBox(wheel);

        /// <summary>Gem lights on the rim: a whole number per segment, at least 16.</summary>
        public static int LightCount(int segments) =>
            segments <= 0 ? 16 : segments * Mathf.CeilToInt(16f / segments);
    }
}
