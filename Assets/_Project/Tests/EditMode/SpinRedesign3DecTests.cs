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

        // ---- 1. Size: 88 % of the width on 18:9 / 20:9 (3 Dec 2026), never over the flag, never over the header ----

        // Heights (dp) of everything but the stage, estimated from DailySpin.uss / Theme.uss: safe area 24 + header (back
        // row 56, title 34 / 30 × 1.3, padding 8 + 8, border 2 + 2, subtitle 4 + 2 lines only from 900 dp); below: the
        // countdown pill (8 + 36), the winners line (8 + 32, when shown) and the button row (8 + 56).
        const float SafeTop = 24f;
        const float HeaderTall = 56f + 44f + 16f + 4f + 52f, HeaderCompact = 56f + 39f + 16f + 4f;
        const float Below = 8f + 36f + 8f + 56f, WinnersLine = 8f + 32f;

        struct Fit { public float wheel, bottom, flagTop, drop, imageHeight; }

        static Fit Simulate(float width, float height, bool winners = false)
        {
            float above = SafeTop + (SpinLayout.IsCompact(height) ? HeaderCompact : HeaderTall);
            float below = Below + (winners ? WinnersLine : 0f);
            float column = Mathf.Min(width, 480f) - 32f;
            float share = SetupBackground.MandirMaxHeightShare;
            var image = SetupBackground.ImageRect(width, height, SetupBackground.DefaultAspect, share);
            float flagTop = SetupBackground.FlagTop(width, height, SetupBackground.DefaultAspect, share);
            float desired = SpinLayout.DesiredWheel(width, column);
            float wheel = SpinLayout.WheelMin, drop = 0f;   // as on the first layout (ApplyWheel(WheelMin) in OnCreate)
            for (int pass = 0; pass < 4; pass++)
            {
                float bottom = above + SpinLayout.StageHeight(wheel) + below;
                var (next, d) = SpinLayout.Plan(wheel, bottom, flagTop, image.height, desired);
                drop = d;
                if (Mathf.Abs(next - wheel) <= 1f) break;
                wheel = next;
            }
            return new Fit
            {
                wheel = wheel, bottom = above + SpinLayout.StageHeight(wheel) + below, drop = drop, imageHeight = image.height,
                flagTop = SetupBackground.FlagTop(width, height, SetupBackground.DefaultAspect, share, drop),
            };
        }

        [TestCase(412f, 824f, false)]    // 18:9
        [TestCase(360f, 720f, false)]    // 18:9
        [TestCase(393f, 873f, false)]    // 20:9
        [TestCase(412f, 915f, false)]    // 20:9
        [TestCase(412f, 824f, true)]     // 18:9 with the winners line
        [TestCase(412f, 915f, true)]     // 20:9 with the winners line
        public void Wheel_88Percent_On18And20To9(float width, float height, bool winners)
        {
            var fit = Simulate(width, height, winners);
            Assert.GreaterOrEqual(fit.wheel, width * 0.87f, $"{width}×{height}: the target 88 % (estimated layout)");
            Assert.LessOrEqual(fit.bottom, fit.flagTop - SpinLayout.FlagGap + 1f, "never over the flag / spire");
            Assert.LessOrEqual(fit.drop, SpinLayout.MaxDropShare * fit.imageHeight + 0.01f, "the Mandir only partly hidden");
        }

        [TestCase(360f, 640f)]    // 16:9
        [TestCase(412f, 732f)]    // 16:9
        [TestCase(412f, 961f)]    // 21:9
        [TestCase(360f, 840f)]    // 21:9
        public void OtherRatios_FitAboveTheFlag_WheelSmallerOn16To9(float width, float height)
        {
            foreach (var winners in new[] { false, true })
            {
                var fit = Simulate(width, height, winners);
                Assert.LessOrEqual(fit.bottom, fit.flagTop - SpinLayout.FlagGap + 1f, $"{width}×{height}: never over the flag");
                Assert.GreaterOrEqual(fit.wheel, SpinLayout.WheelMin);
                Assert.LessOrEqual(fit.wheel, width * SpinLayout.WheelShare + 0.5f, "never more than 88 % of the width");
                // Estimates: 360×640 ≈ 67 % (56 % with the winners line), 412×732 ≈ 76 % (66 %); 21:9 has room for 88 %.
                Assert.Greater(fit.wheel, width * (height / width < 1.9f ? 0.55f : 0.85f), $"{width}×{height}");
            }
        }

        [Test]
        public void Wheel_DesiredSize_CappedByColumnAndTablets()
        {
            Assert.AreEqual(SpinLayout.WheelMax, SpinLayout.DesiredWheel(2000f, 2000f), "tablets: capped");
            Assert.AreEqual(300f, SpinLayout.DesiredWheel(412f, 300f), "never wider than the column");
            Assert.AreEqual(412f * 0.88f, SpinLayout.DesiredWheel(412f, 448f), 0.01f);
        }

        [Test]
        public void Plan_MandirMovesDownFirst_ThenTheWheelShrinks()
        {
            const float flagTop = 700f, imageHeight = 700f, desired = 380f, below = 140f;   // drop cap = 70
            float limit = flagTop - SpinLayout.FlagGap;
            float BottomAt(float above, float wheel) => above + SpinLayout.StageHeight(wheel) + below;

            // Room for the desired wheel: no drop.
            var (w0, d0) = SpinLayout.Plan(200f, BottomAt(100f, 200f), flagTop, imageHeight, desired);
            Assert.AreEqual(desired, w0, 0.05f);
            Assert.AreEqual(0f, d0);

            // A little short (< 70): only the picture moves down; the wheel keeps the desired size.
            float above1 = limit - SpinLayout.StageHeight(desired) - below + 40f;   // 40 dp short
            var (w1, d1) = SpinLayout.Plan(200f, BottomAt(above1, 200f), flagTop, imageHeight, desired);
            Assert.AreEqual(40f, d1, 0.05f);
            Assert.AreEqual(desired, w1, 0.05f);

            // Very short (> 70): the picture moves the most it may, then the wheel shrinks to the flag.
            float above2 = above1 + 60f;   // 100 dp short
            var (w2, d2) = SpinLayout.Plan(200f, BottomAt(above2, 200f), flagTop, imageHeight, desired);
            Assert.AreEqual(SpinLayout.MaxDropShare * imageHeight, d2, 0.05f);
            Assert.Less(w2, desired);
            Assert.AreEqual(limit + d2, BottomAt(above2, w2), 0.1f, "the content ends right above the flag");

            // The same answer from any starting size (exact, no creeping).
            var (w3, d3) = SpinLayout.Plan(320f, BottomAt(above2, 320f), flagTop, imageHeight, desired);
            Assert.AreEqual(w2, w3, 0.05f);
            Assert.AreEqual(d2, d3, 0.05f);
        }

        [Test]
        public void FitWheel_IsExact_FromAnyStartingSize()
        {
            const float fixedHeight = 300f, flagTop = 700f, desired = 400f;
            float a = SpinLayout.FitWheel(200f, fixedHeight + SpinLayout.StageHeight(200f), flagTop, desired);
            float b = SpinLayout.FitWheel(380f, fixedHeight + SpinLayout.StageHeight(380f), flagTop, desired);
            Assert.AreEqual(a, b, 0.05f, "one pass lands on the size (no creeping)");
            Assert.AreEqual(flagTop - SpinLayout.FlagGap, fixedHeight + SpinLayout.StageHeight(a), 0.1f);
            Assert.AreEqual(desired, SpinLayout.FitWheel(200f, 400f, 2000f, desired), "free room: grows to the desired size only");
            Assert.AreEqual(SpinLayout.WheelMin, SpinLayout.FitWheel(300f, 2000f, 500f, desired), "never below the minimum");
            foreach (var w in new[] { 200f, 333f, 520f })
                Assert.AreEqual(w, SpinLayout.WheelForStage(SpinLayout.StageHeight(w)), 0.01f);
        }

        [TestCase(200f)]
        [TestCase(300f)]
        [TestCase(362.6f)]
        [TestCase(520f)]
        public void Stage_GlowNeverReachesTheHeader(float wheel)
        {
            Assert.GreaterOrEqual(SpinLayout.StageMargin(wheel), SpinLayout.GlowOverhang(wheel), "the glow stays below the header");
            Assert.GreaterOrEqual(SpinLayout.StageMargin(wheel), SpinLayout.StageGap);
            Assert.AreEqual(SpinLayout.StageMargin(wheel) + SpinLayout.StageBox(wheel), SpinLayout.StageHeight(wheel), 0.001f);
            Assert.GreaterOrEqual(SpinLayout.WheelTop(wheel), 0f, "the pointer sits inside the stage box, under the header");
        }

        [Test]
        public void Background_FlagTipAndDrop()
        {
            Assert.AreEqual(1195f / 1672f, SetupBackground.FlagTopV, 0.0001f, "the flag's tip in bg_festive.png");
            Assert.Greater(SetupBackground.FlagTopV, SetupBackground.MandirTopV, "the flag lies inside the Mandir part");
            var plain = SetupBackground.ImageRect(412f, 824f, SetupBackground.DefaultAspect);
            var lower = SetupBackground.ImageRect(412f, 824f, SetupBackground.DefaultAspect, SetupBackground.MandirMaxHeightShare, 50f);
            Assert.AreEqual(plain.y + 50f, lower.y, 0.01f, "the picture sits lower");
            Assert.AreEqual(plain.size, lower.size, "same size: never stretched");
            Assert.AreEqual(plain.y + plain.height * SetupBackground.FlagTopV, SetupBackground.FlagTop(412f, 824f, SetupBackground.DefaultAspect), 0.01f);
            Assert.AreEqual(0f, SpinLayout.Plan(300f, 100f, 2000f, 700f, 300f).drop, "other screens / free room: the Mandir stays whole");
        }

        [Test]
        public void Screen_FitsAboveTheFlag_InCode()
        {
            var screen = Source("Scripts/UI/Screens/DailySpinScreen.cs");
            StringAssert.Contains("SpinLayout.Plan(wheelSize, bottom, flagTop, image.height, desired)", screen);
            StringAssert.Contains("background.MandirDrop = drop", screen);
            StringAssert.Contains("SetupBackground.FlagTop(", screen);
            StringAssert.Contains("stage.style.marginTop = SpinLayout.StageMargin(size)", screen);
            StringAssert.Contains("SpinLayout.CompactClass", screen);
            var uss = Source("UI/Resources/Screens/DailySpin.uss");
            StringAssert.Contains(".spin--compact .spin__subtitle", uss, "short phones: no subtitle");
            StringAssert.Contains("font-size: var(--font-spin-title-compact)", uss);
            StringAssert.DoesNotContain("MandirDrop", Source("Scripts/UI/Screens/CongratulationsScreen.cs"), "only this screen lowers the Mandir");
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
                Assert.AreEqual(SpinNumber.Offsets.Length + 1, labels.Count, "a shadow + 8 outline copies + the number");
                Assert.AreEqual(10, labels.Count);
                Assert.IsTrue(labels.All(l => l.text == numbers[i].Text));
                Assert.AreEqual(9, labels.Count(l => l.ClassListContains(SpinWheel.OutlineClass)));
                Assert.IsNotNull(numbers[i].Q<SpinOrnament>(), "a small gold ornament under each number");
            }
            wheel.SetSegments(segments.Take(3).ToList());
            Assert.AreEqual(3, wheel.Query<SpinNumber>().ToList().Count, "an admin change redraws the numbers");
        }

        // ---- Numbers centred in their segments with a clear gap (polish, 3 Dec 2026) ----

        static IEnumerable<int[]> DigitPatterns(int count)
        {
            for (int d = 1; d <= 3; d++) yield return Enumerable.Repeat(d, count).ToArray();
            // Mixed, like "100" next to "5" and "25" next to "20".
            yield return Enumerable.Range(0, count).Select(i => i % 3 == 0 ? 3 : i % 3 == 1 ? 1 : 2).ToArray();
        }

        [Test]
        public void Numbers_SitInTheMiddleOfTheirSegment_62To65PercentOut()
        {
            Assert.That(SpinLayout.NumberRadiusShare, Is.InRange(0.62f, 0.65f));
            var code = Source("Scripts/UI/Home/SpinWheel.cs");
            StringAssert.Contains("float labelRadius = inner * SpinLayout.NumberRadiusShare;", code);
            StringAssert.Contains("SpinRules.SegmentCentre(i, segments.Count)", code, "the middle of its segment");
            StringAssert.Contains("SpinLayout.NumberSizeFor(inner, digits)", code, "sized from every neighbour pair");
            StringAssert.Contains("ornament.style.width = font * SpinLayout.OrnamentWidthShare", code, "the ornament stays under each number, scaled");
        }

        [TestCase(300f)]
        [TestCase(360f)]
        [TestCase(440f)]
        public void Numbers_NeighboursKeepAClearGap_InEveryRestingPosition(float wheel)
        {
            float radius = SpinLayout.SegmentRadius(wheel);
            float at = radius * SpinLayout.NumberRadiusShare;
            float hub = SpinLayout.HubSize(wheel) / 2f;
            for (int count = 2; count <= 12; count++)
            foreach (var digits in DigitPatterns(count))
            {
                float font = SpinLayout.NumberSizeFor(radius, digits);
                Assert.That(font, Is.InRange(16f, 110f));
                float block = font * (SpinLayout.DigitsLineHeight + SpinLayout.OrnamentShare);
                Assert.GreaterOrEqual(at - block / 2f, hub, $"{count}: clear of the hub");
                Assert.LessOrEqual(at + block / 2f, radius, $"{count}: inside the rim");
                if (font <= 16f) continue;   // the smallest size: nothing left to shrink
                float step = 360f / count;
                // The wheel rests with a segment's middle (after a spin) or its edge (before one) under the pointer.
                for (int m = 0; m < 2; m++)
                for (int i = 0; i < count; i++)
                {
                    int j = (i + 1) % count;
                    Vector2 P(int k) { float t = ((k + 0.5f) * step + m * step / 2f) * Mathf.Deg2Rad; return new Vector2(Mathf.Sin(t), -Mathf.Cos(t)) * at; }
                    var d = P(j) - P(i);
                    float w = (SpinLayout.InkWidthEm(digits[i]) + SpinLayout.InkWidthEm(digits[j])) / 2f * font;
                    float h = SpinLayout.InkHeightEm * font;
                    bool apart = Mathf.Abs(d.x) - w >= SpinLayout.NumberGap - 0.05f || Mathf.Abs(d.y) - h >= SpinLayout.NumberGap - 0.05f;
                    Assert.IsTrue(apart, $"wheel {wheel}, {count} segments, {string.Join(",", digits)}: numbers {i} and {j} would touch");
                }
            }
        }

        [Test]
        public void Numbers_Big_ShrinkOnlyAsFarAsTheGapNeeds()
        {
            float radius = SpinLayout.SegmentRadius(360f);   // ≈ 88 % of a 412 dp phone
            float at = radius * SpinLayout.NumberRadiusShare;
            float cap = radius * SpinLayout.NumberFill / (SpinLayout.DigitInkHeight + SpinLayout.OrnamentShare);
            // Few segments: room for the full size (digits + ornament ≈ 45 % of the radius).
            foreach (var count in new[] { 2, 4 })
            {
                float font = SpinLayout.NumberSize(radius, count, 2);
                Assert.AreEqual(SpinLayout.NumberFill * radius, font * (SpinLayout.DigitInkHeight + SpinLayout.OrnamentShare), 0.06f * radius, count + " segments");
            }
            // More segments: exactly as small as the closest pair needs, never smaller.
            foreach (var count in new[] { 6, 8, 10, 12 })
            {
                var digits = DigitPatterns(count).Last();
                float needed = float.MaxValue;
                for (int i = 0; i < count; i++)
                    needed = Mathf.Min(needed, SpinLayout.MaxFontForGap(at, count, digits[i], digits[(i + 1) % count]));
                Assert.AreEqual(Mathf.Clamp(Mathf.Min(needed, cap), 16f, 110f), SpinLayout.NumberSizeFor(radius, digits), 0.3f, count + " segments");
            }
            Assert.GreaterOrEqual(SpinLayout.NumberSize(radius, 8, 2), 40f, "8 segments of \"10\": still big and bold");
            Assert.GreaterOrEqual(SpinLayout.NumberSize(radius, 4, 2), SpinLayout.NumberSize(radius, 12, 2), "fewer segments: never smaller");
            Assert.Greater(SpinLayout.OutlineWidth(70f), 3.5f, "a thick outline");
            Assert.AreEqual(9, SpinNumber.Offsets.Length, "a drop shadow + an outline all round");
            Assert.Greater(SpinNumber.Offsets[0].y, 2f, "copy 0 = the drop shadow, below the digits");
        }

        [Test]
        public void Segments_StrongRadialGradient_BrightCentreDeepEdge()
        {
            foreach (var colour in AnimationConfig.SpinPalette)
            {
                Color.RGBToHSV(SpinArt.SegmentShade(colour, 0.25f), out _, out _, out float centre);
                Color.RGBToHSV(SpinArt.SegmentShade(colour, 0.45f), out _, out _, out float middle);
                Color.RGBToHSV(SpinArt.SegmentShade(colour, 1f), out _, out _, out float edge);
                Assert.Greater(centre, middle, "brighter near the hub");
                Assert.Greater(middle, edge + 0.2f, "clearly deeper at the rim");
                Assert.AreEqual(colour, SpinArt.SegmentShade(colour, 0.45f), "the pure colour in between");
                Assert.AreEqual(1f, SpinArt.SegmentShade(colour, 0f).a);
            }
            Assert.GreaterOrEqual(SpinArt.ShadeBands, 20, "smooth: no visible steps");
            StringAssert.Contains("p.fillColor = SpinArt.SegmentShade(colour, t);", Source("Scripts/UI/Home/SpinWheel.cs"));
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
