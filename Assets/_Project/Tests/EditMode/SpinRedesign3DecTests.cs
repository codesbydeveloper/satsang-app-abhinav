using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;
using Range = NUnit.Framework.RangeAttribute;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Daily Spin redesign (client feedback, 3 Dec 2026): a much bigger wheel (~88 % of the width, shrunk only so the
    /// Spin button ends above the Mandir on 16:9 – 21:9), a rich colour per segment (palette cycled for 2–12, never two
    /// neighbours alike) under a fixed gloss, big Baloo Bhai 2 numbers with a dark outline and a gold ornament, a thick
    /// gold rim with gem lights that twinkle during the spin and flash after it, a gold hub with the Spark, a jewel
    /// pointer, a soft glow; a glossy gold-bordered Spin button with spark lines that stays readable when disabled; the
    /// header in a gold frame; the countdown in a pill with a clock. Every art piece but the segments and numbers can be
    /// replaced by Art/spin/&lt;name&gt;.png. Reduce motion respected; the spin logic is unchanged (Home23BTests).
    /// </summary>
    public class SpinRedesign3DecTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));
        static VisualElement Load(string path) => Resources.Load<VisualTreeAsset>(path).Instantiate();
        const string Baloo = "Fonts/BalooBhai2-ExtraBold%20SDF.asset";

        static string Rule(string uss, string selector)
        {
            var m = Regex.Match(uss, Regex.Escape(selector) + @"\s*(,[^{]*)?\{([^}]*)\}");
            Assert.IsTrue(m.Success, selector);
            return m.Groups[2].Value;
        }

        // ---- 1. Size: ~88 % of the width, everything above the Mandir ----

        // Heights (dp) of everything but the stage, estimated from DailySpin.uss / Theme.uss: safe area + header (back
        // row 56, title 36 × 1.3, subtitle up to 2 lines, padding) + stage margin above; pill + button row + margins below.
        const float SafeTop = 24f;
        const float HeaderTall = 56f + 47f + 50f + 32f + 4f, HeaderCompact = 56f + 47f + 16f;
        const float BelowTall = 16f + 36f + 16f + 56f, BelowCompact = 8f + 36f + 8f + 56f;

        static (float wheel, float bottom, float mandirTop) Simulate(float width, float height)
        {
            bool compact = SpinLayout.IsCompact(height);
            float above = SafeTop + (compact ? HeaderCompact + 8f : HeaderTall + 16f);
            float below = compact ? BelowCompact : BelowTall;
            float column = Mathf.Min(width, 480f) - 32f;
            var mandir = SetupBackground.MandirRect(width, height, SetupBackground.DefaultAspect, SpinLayout.MandirShareFor(height));
            float desired = SpinLayout.DesiredWheel(width, column);
            float wheel = SpinLayout.WheelMin;   // as on the first layout (ApplyWheel(WheelMin) in OnCreate)
            for (int pass = 0; pass < 4; pass++)
            {
                float bottom = above + SpinLayout.StageHeight(wheel) + below;
                float next = SpinLayout.FitWheel(wheel, bottom, mandir.y, desired);
                if (Mathf.Abs(next - wheel) <= 1f) break;
                wheel = next;
            }
            return (wheel, above + SpinLayout.StageHeight(wheel) + below, mandir.y);
        }

        [TestCase(360f, 640f)]    // 16:9
        [TestCase(412f, 732f)]    // 16:9
        [TestCase(393f, 873f)]    // 20:9
        [TestCase(412f, 915f)]    // 20:9
        [TestCase(412f, 961f)]    // 21:9
        [TestCase(360f, 840f)]    // 21:9
        public void Wheel_Big_AndTheButtonEndsAboveTheMandir(float width, float height)
        {
            var (wheel, bottom, mandirTop) = Simulate(width, height);
            Assert.LessOrEqual(bottom, mandirTop - SpinLayout.MandirGap + 1f, $"{width}×{height}: the Spin button ends above the Mandir");
            Assert.GreaterOrEqual(wheel, SpinLayout.WheelMin);
            Assert.LessOrEqual(wheel, width * SpinLayout.WheelShare + 0.5f, "never more than 88 % of the width");
            // Estimates (sim): 360×640 ≈ 56 %, 412×732 ≈ 66 %, 412×915 ≈ 76 %, 412×961 ≈ 87 %. The Mandir wins on short phones.
            Assert.Greater(wheel, width * (SpinLayout.IsCompact(height) ? 0.55f : 0.65f), $"{width}×{height}: as big as the room allows");
        }

        [Test]
        public void Wheel_88PercentOfTheWidth_WhereThereIsRoom()
        {
            var (wheel, _, _) = Simulate(412f, 961f);   // 21:9
            Assert.Greater(wheel, 412f * 0.86f);
            Assert.AreEqual(SpinLayout.WheelMax, SpinLayout.DesiredWheel(2000f, 2000f), "tablets: capped");
            Assert.AreEqual(300f, SpinLayout.DesiredWheel(412f, 300f), "never wider than the column");
            Assert.AreEqual(412f * 0.88f, SpinLayout.DesiredWheel(412f, 448f), 0.01f);
        }

        [Test]
        public void FitWheel_IsExact_FromAnyStartingSize()
        {
            const float fixedHeight = 300f, mandirTop = 700f, desired = 400f;
            float a = SpinLayout.FitWheel(200f, fixedHeight + SpinLayout.StageHeight(200f), mandirTop, desired);
            float b = SpinLayout.FitWheel(380f, fixedHeight + SpinLayout.StageHeight(380f), mandirTop, desired);
            Assert.AreEqual(a, b, 0.05f, "one pass lands on the size (no creeping)");
            Assert.AreEqual(mandirTop - SpinLayout.MandirGap, fixedHeight + SpinLayout.StageHeight(a), 0.1f);
            Assert.AreEqual(desired, SpinLayout.FitWheel(200f, 400f, 2000f, desired), "free room: grows to the desired size only");
            Assert.AreEqual(SpinLayout.WheelMin, SpinLayout.FitWheel(300f, 2000f, 500f, desired), "never below the minimum");
            foreach (var w in new[] { 200f, 333f, 520f })
                Assert.AreEqual(w, SpinLayout.WheelForStage(SpinLayout.StageHeight(w)), 0.01f);
        }

        [Test]
        public void Screen_FitsAboveTheMandir_InCode()
        {
            var screen = Source("Scripts/UI/Screens/DailySpinScreen.cs");
            StringAssert.Contains("SpinLayout.FitWheel(wheelSize, bottom, mandirTop, desired)", screen);
            StringAssert.Contains("SetupBackground.MandirRect(", screen);
            StringAssert.Contains("background.MandirMaxShare = share", screen);
            StringAssert.Contains("SpinLayout.CompactClass", screen);
            StringAssert.Contains(".spin--compact .spin__subtitle", Source("UI/Resources/Screens/DailySpin.uss"), "short phones: no subtitle");
        }

        // ---- 2. Colours ----

        [Test]
        public void Palette_EightRichColours_AllDifferent()
        {
            var palette = AnimationConfig.SpinPalette;
            Assert.AreEqual(8, palette.Length, "purple, orange, blue, magenta, teal, blue, green, red");
            Assert.AreEqual(palette.Length, palette.Distinct().Count());
            foreach (var c in palette)
            {
                Color.RGBToHSV(c, out _, out float s, out float v);
                Assert.Greater(s, 0.6f, "rich, never pastel");
                Assert.Greater(v, 0.5f, "never muddy");
            }
        }

        [Test]
        public void Palette_CyclesForAnyCount_NeverTwoNeighboursAlike([Range(2, 12)] int count)
        {
            int size = AnimationConfig.SpinPalette.Length;
            for (int i = 0; i < count; i++)
            {
                int c = SpinRules.PaletteIndex(i, count, size);
                Assert.That(c, Is.InRange(0, size - 1));
                Assert.AreNotEqual(c, SpinRules.PaletteIndex((i + 1) % count, count, size), $"segment {i} of {count} (the last touches the first)");
            }
            if (count <= size)
                Assert.AreEqual(count, Enumerable.Range(0, count).Select(i => SpinRules.PaletteIndex(i, count, size)).Distinct().Count(), "up to 8: all different");
        }

        [Test]
        public void Segments_DrawnFromThePalette_WithGoldDividers_AndAFixedGloss()
        {
            var wheel = Source("Scripts/UI/Home/SpinWheel.cs");
            StringAssert.Contains("palette[SpinRules.PaletteIndex(i, n, palette.Length)]", wheel);
            StringAssert.Contains("Thin gold dividers", wheel);
            StringAssert.DoesNotContain("ColourIndex", wheel, "the old orange / navy alternation is gone");
            StringAssert.DoesNotContain("ColourIndex", Source("Scripts/Core/Home.cs"));
            StringAssert.Contains("SpinArt.Gloss", Source("Scripts/UI/Screens/DailySpinScreen.cs"), "the gloss never turns: light from above");

            // Light at the top, darker towards the rim, clear outside the circle.
            Assert.AreEqual(0f, SpinArt.GlossAt(0.9f, 0.9f).a, "outside the circle");
            var top = SpinArt.GlossAt(0f, -0.6f);
            var bottom = SpinArt.GlossAt(0f, 0.6f);
            Assert.Greater(top.r, bottom.r, "the sheen is on the upper half");
            Assert.Less(SpinArt.GlossAt(0.97f, 0f).r, 0.5f, "the edge darkens");
            Assert.LessOrEqual(SpinArt.GlossAt(0f, 0f).a, 0.35f, "subtle: the colours stay rich");
            Assert.AreEqual(0f, SpinArt.Edge(0f, 1f, -1f));
            Assert.AreEqual(1f, SpinArt.Edge(0f, 1f, 2f));
            Assert.AreEqual(0.5f, SpinArt.Edge(0f, 1f, 0.5f), 0.001f);
            Assert.AreEqual(1f, SpinArt.Edge(0.15f, -0.75f, -1f), "either order");
        }

        // ---- 3. Numbers ----

        [Test]
        public void Numbers_BalooBhai2_CreamWithADarkOutline_AndAnOrnament()
        {
            var uss = Source("UI/Resources/Screens/DailySpin.uss");
            var digits = Rule(uss, ".spin-wheel__digits ");
            StringAssert.Contains(Baloo, digits);
            StringAssert.Contains("color: var(--color-spin-number)", digits);
            StringAssert.Contains("-unity-font-style: normal", digits, "already extra bold");
            StringAssert.Contains("color: var(--color-spin-number-outline)", Rule(uss, ".spin-wheel__digits--outline"));
            StringAssert.Contains(Baloo, Rule(uss, ".spin__title"), "the bigger, stylish title");

            var wheel = new SpinWheel();
            var segments = new List<SpinSegment>();
            for (int i = 0; i < 8; i++) segments.Add(new SpinSegment { index = i, sparks = (i + 1) * 5 });
            wheel.SetSegments(segments);
            var numbers = wheel.Query<SpinNumber>().ToList();
            Assert.AreEqual(8, numbers.Count, "one number per segment");
            for (int i = 0; i < 8; i++)
            {
                Assert.AreEqual(SparksText.Number((i + 1) * 5), numbers[i].Text);
                var labels = numbers[i].Query<Label>().ToList();
                Assert.AreEqual(6, labels.Count, "4 outline copies + a shadow + the number");
                Assert.IsTrue(labels.All(l => l.text == numbers[i].Text));
                Assert.AreEqual(5, labels.Count(l => l.ClassListContains(SpinWheel.OutlineClass)));
                Assert.IsNotNull(numbers[i].Q<SpinOrnament>(), "a small gold ornament under each number");
            }
            wheel.SetSegments(segments.Take(3).ToList());
            Assert.AreEqual(3, wheel.Query<SpinNumber>().ToList().Count, "an admin change redraws the numbers");
        }

        [TestCase(2)]
        [TestCase(4)]
        [TestCase(8)]
        [TestCase(12)]
        public void Numbers_BigButInsideTheirSegment(int count)
        {
            float wheel = 360f;
            float radius = SpinLayout.SegmentRadius(wheel);
            for (int digits = 1; digits <= 3; digits++)
            {
                float font = SpinLayout.NumberSize(radius, count, digits);
                Assert.That(font, Is.InRange(14f, 64f));
                float at = radius * SpinLayout.NumberRadiusShare;
                float chord = 2f * at * Mathf.Sin(Mathf.PI / count);
                if (font > 14f) Assert.LessOrEqual(SpinLayout.NumberWidth(font, digits), chord, $"{count} × {digits} digits");
            }
            Assert.GreaterOrEqual(SpinLayout.NumberSize(radius, 8, 2), 28f, "8 segments of \"10\": big and bold");
            Assert.GreaterOrEqual(SpinLayout.NumberSize(radius, count, 2), SpinLayout.NumberSize(radius, 12, 2), "fewer segments: never smaller");
        }

        [Test]
        public void Numbers_StayUpright_LogicUnchanged()
        {
            var wheel = Source("Scripts/UI/Home/SpinWheel.cs");
            StringAssert.Contains("SpinRules.LabelRotation(Rotation)", wheel);
            StringAssert.Contains("foreach (var n in numbers) n.style.rotate = upright;", wheel);
            StringAssert.DoesNotContain("Random", wheel, "the server picks the segment");
            StringAssert.Contains("SpinRules.TargetRotation(index, Math.Max(1, segments.Count), Rotation, AnimationConfig.SpinWheelTurns)", wheel);
        }

        // ---- 4. Rim, hub, pointer, glow, lights, celebration ----

        [Test]
        public void Rim_Hub_Pointer_Glow_AreDrawn()
        {
            Assert.AreEqual(16, SpinLayout.LightCount(2));
            Assert.AreEqual(16, SpinLayout.LightCount(8));
            Assert.AreEqual(20, SpinLayout.LightCount(5));
            Assert.AreEqual(24, SpinLayout.LightCount(12));
            for (int n = 2; n <= 12; n++) Assert.AreEqual(0, SpinLayout.LightCount(n) % n, "the same lights on every segment");
            Assert.Greater(SpinLayout.RimWidth(360f), 14f, "a thick rim");
            Assert.AreEqual(360f * SpinLayout.HubShare, SpinLayout.HubSize(360f));
            Assert.Less(SpinLayout.WheelTop(360f), SpinLayout.PointerHeight(360f), "the pointer's head sits over the rim");

            // The glow: strongest at the rim, nothing at its edge (never a solid disc).
            float rim = 1f / SpinLayout.GlowScale;
            Assert.AreEqual(AnimationConfig.SpinGlowAlpha, SpinArt.GlowAt(rim, 0f).a, 0.001f);
            Assert.AreEqual(0f, SpinArt.GlowAt(1f, 0f).a, 0.001f);
            Assert.Less(SpinArt.GlowAt((1f + rim) / 2f, 0f).a, SpinArt.GlowAt(rim, 0f).a);

            var hub = new SpinHub();
            if (!hub.IsImage) Assert.IsNotNull(hub.Q(className: "art--logo"), "the Spark in the gold hub");
            var wheel = Source("Scripts/UI/Home/SpinWheel.cs");
            StringAssert.Contains("AnimationConfig.SpinRuby", wheel, "a jewel in the pointer");
        }

        [Test]
        public void Motion_TwinkleWhileSpinning_FlashAndBurstAfter_ReduceMotionRespected()
        {
            var wheel = Source("Scripts/UI/Home/SpinWheel.cs");
            StringAssert.Contains("lights.Show(SpinLights.Mode.Twinkle, (int)(elapsed / AnimationConfig.SpinTwinkle))", wheel);
            StringAssert.Contains("Flash();", wheel);
            Assert.AreEqual(2, Regex.Matches(wheel, Regex.Escape("if (AnimationConfig.ReduceMotion || panel == null)")).Count,
                "no turning and no flashing with reduce motion");
            var screen = Source("Scripts/UI/Screens/DailySpinScreen.cs");
            StringAssert.Contains("if (!AnimationConfig.ReduceMotion) Motion.Celebrate(hubSlot);", screen, "the burst from the wheel");
            StringAssert.Contains("Motion.Celebrate(result);", screen);
            var pulse = screen.Substring(screen.IndexOf("void StartGlowPulse()"));
            StringAssert.Contains("if (AnimationConfig.ReduceMotion) return;", pulse.Substring(0, pulse.IndexOf("glowPulse =")));
            StringAssert.Contains("glowSlot.style.opacity", pulse, "opacity only");
            Assert.Greater(AnimationConfig.SpinFlashCount, 0);
            Assert.Greater(AnimationConfig.SpinTwinkle, 50, "a twinkle, not a strobe");
        }

        // ---- 5. Button, 6. header + countdown ----

        [Test]
        public void Button_GlossyGoldBordered_WithSparkLines_ReadableWhenDisabled()
        {
            var uss = Source("UI/Resources/Screens/DailySpin.uss");
            var button = Rule(uss, ".unity-button.btn.spin__button");
            StringAssert.Contains("border-color: var(--color-festive-gold)", button);
            var disabled = Rule(uss, ".screen--navy .unity-button.btn.spin__button:disabled");
            StringAssert.Contains("opacity: 1", disabled, "never faded out");
            StringAssert.Contains("color: var(--color-spin-disabled-text)", disabled);
            StringAssert.Contains("--color-spin-disabled-text: rgba(255, 255, 255, 0.92)", Source("UI/Styles/Theme.uss"));

            var screen = Source("Scripts/UI/Screens/DailySpinScreen.cs");
            StringAssert.Contains("new StyleBackground(SpinArt.ButtonFill)", screen, "the glossy fill while it can be tapped");
            StringAssert.Contains("new SpinRays(left: true)", screen);
            StringAssert.Contains("new SpinRays(left: false)", screen);

            var root = Load("Screens/DailySpin");
            var row = root.Q("button-row");
            Assert.AreEqual(new[] { "rays-left", "spin-button", "rays-right" }, row.Children().Select(c => c.name).ToArray());
        }

        [Test]
        public void Header_GoldFrame_Countdown_InAPillWithAClock()
        {
            var uss = Source("UI/Resources/Screens/DailySpin.uss");
            StringAssert.Contains("border-color: var(--color-festive-gold)", Rule(uss, ".screen--festive .brand-header.spin__header"));
            StringAssert.Contains("font-size: var(--font-spin-title)", Rule(uss, ".spin__title"));
            var root = Load("Screens/DailySpin");
            Assert.IsTrue(root.Q("header").ClassListContains("spin__header"));
            var pill = root.Q("status-pill");
            Assert.IsNotNull(pill.Q("clock-slot"));
            Assert.AreSame(pill, root.Q("status").parent, "the countdown sits in the pill");
            StringAssert.Contains("new SpinClock()", Source("Scripts/UI/Screens/DailySpinScreen.cs"));
            StringAssert.Contains("Visibility.Hidden", Source("Scripts/UI/Screens/DailySpinScreen.cs"), "the pill keeps its room: nothing jumps");
        }

        // ---- 7. Replaceable art ----

        [Test]
        public void Art_EveryPieceReplaceableByAPicture()
        {
            CollectionAssert.AreEquivalent(new[] { "rim", "hub", "pointer", "button", "header_frame" }, SpinArt.Replaceable);
            Assert.AreEqual("Art/spin/", SpinArt.Folder);
            foreach (var name in SpinArt.Replaceable)
            {
                bool exists = File.Exists(Path.Combine(Project, "UI/Resources/Art/spin", name + ".png"));
                Assert.AreEqual(exists, SpinArt.Image(name) != null, name + ": used exactly when the picture is in the project");
            }
            var wheel = Source("Scripts/UI/Home/SpinWheel.cs");
            foreach (var use in new[] { "SpinArt.Image(SpinArt.Rim)", "SpinArt.Image(SpinArt.Hub)", "SpinArt.Image(SpinArt.Pointer)" })
                StringAssert.Contains(use, wheel);
            var screen = Source("Scripts/UI/Screens/DailySpinScreen.cs");
            StringAssert.Contains("SpinArt.Image(SpinArt.Button)", screen);
            StringAssert.Contains("SpinArt.Image(SpinArt.HeaderFrame)", screen);
            // Segments and numbers are never pictures: an admin may change the count and the values.
            StringAssert.DoesNotContain("SpinArt.Image(\"segment", wheel);
        }
    }
}
