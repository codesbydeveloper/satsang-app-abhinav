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
    /// Spin button ends above the Mandir on 16:9 – 21:9), a thick gold rim with gem lights that twinkle during the spin and
    /// flash after it, a jewel pointer, a soft glow; a glossy gold-bordered Spin button with spark lines that stays
    /// readable when disabled; the countdown in a pill with a clock. Reduce motion respected.
    /// Since 7 Dec 2026 the segments, hub and title are the client's pictures (SpinFinalArt7DecTests).
    /// </summary>
    public class SpinRedesign3DecTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));
        static VisualElement Load(string path) => Resources.Load<VisualTreeAsset>(path).Instantiate();

        static string Rule(string uss, string selector)
        {
            var m = Regex.Match(uss, Regex.Escape(selector) + @"\s*(,[^{]*)?\{([^}]*)\}");
            Assert.IsTrue(m.Success, selector);
            return m.Groups[2].Value;
        }

        // ---- 1. Size: 88 % of the width on 18:9 / 20:9 (3 Dec 2026), never over the flag, never over the header ----

        // Heights (dp) of everything but the stage, estimated from DailySpin.uss / Theme.uss. Above: the status bar 24, the
        // content's top padding, the title (at least the arrow's 44), the subtitle (4 + 2 lines, only from 900 dp). Below:
        // the countdown pill, the winners line (when shown) and the button row (56), each with its top gap.
        const float StatusBar = 24f, Subtitle = 4f + 48f;
        const float Below = 8f + 36f + 8f + 56f, WinnersLine = 8f + 32f;
        // .spin--short: tighter, and the pointer reaches 16 dp up under the title's arch.
        const float ShortTuck = 16f, ShortBelow = 4f + 30f + 4f + 56f, ShortWinnersLine = 4f + 28f;

        struct Fit { public float wheel, bottom, flagTop, drop, imageHeight; }

        static Fit Simulate(float width, float height, bool winners = false)
        {
            bool compact = SpinLayout.IsCompact(height), isShort = SpinLayout.IsShort(width, height);
            float column = Mathf.Min(width, 480f) - 32f;
            float above = StatusBar + (isShort ? 4f : compact ? 8f : 24f)
                + Mathf.Max(44f, SpinLayout.TitleWidth(width, height, column) / SpinLayout.TitleAspect)
                + (compact ? 0f : Subtitle) - (isShort ? ShortTuck : 0f);
            float below = isShort ? ShortBelow + (winners ? ShortWinnersLine : 0f) : Below + (winners ? WinnersLine : 0f);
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

        [TestCase(360f, 720f, false)]    // 18:9
        [TestCase(360f, 720f, true)]     // 18:9 with the winners line
        [TestCase(412f, 824f, false)]    // 18:9
        [TestCase(393f, 873f, false)]    // 20:9
        [TestCase(412f, 915f, false)]    // 20:9
        [TestCase(412f, 915f, true)]     // 20:9 with the winners line
        public void Wheel_88Percent_On18And20To9(float width, float height, bool winners)
        {
            var fit = Simulate(width, height, winners);
            Assert.GreaterOrEqual(fit.wheel, width * 0.87f, $"{width}×{height}: the target 88 % (estimated layout)");
            Assert.LessOrEqual(fit.bottom, fit.flagTop - SpinLayout.FlagGap + 1f, "never over the flag / spire");
            Assert.LessOrEqual(fit.drop, SpinLayout.MaxDropShare * fit.imageHeight + 0.01f, "the Mandir only partly hidden");
        }

        [TestCase(360f, 640f)]    // 16:9
        [TestCase(412f, 824f)]    // 18:9
        [TestCase(412f, 732f)]    // 16:9
        [TestCase(412f, 961f)]    // 21:9
        [TestCase(360f, 840f)]    // 21:9
        public void OtherRatios_FitAboveTheFlag_WheelAtLeast80Percent(float width, float height)
        {
            foreach (var winners in new[] { false, true })
            {
                var fit = Simulate(width, height, winners);
                Assert.LessOrEqual(fit.bottom, fit.flagTop - SpinLayout.FlagGap + 1f, $"{width}×{height}: never over the flag");
                Assert.GreaterOrEqual(fit.wheel, SpinLayout.WheelMin);
                Assert.LessOrEqual(fit.wheel, width * SpinLayout.WheelShare + 0.5f, "never more than 88 % of the width");
                Assert.GreaterOrEqual(fit.wheel, width * 0.80f, $"{width}×{height}, winners {winners}: at least 80 % everywhere");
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
            StringAssert.Contains("SpinLayout.IsShort(r.width, r.height)", screen);
            StringAssert.Contains("margin-bottom: -16px", Rule(uss, ".spin--short .spin__header"), "= ShortTuck");
            StringAssert.Contains("min-height: 30px", Rule(uss, ".spin--short .spin__status-pill"), "= ShortBelow");
            StringAssert.Contains("min-height: 28px", Rule(uss, ".spin--short .spin__winners"), "= ShortWinnersLine");
            StringAssert.Contains(".spin--compact .spin__subtitle", uss, "short phones: no subtitle");
            StringAssert.DoesNotContain("MandirDrop", Source("Scripts/UI/Screens/CongratulationsScreen.cs"), "only this screen lowers the Mandir");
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
        public void Header_NoBox_Countdown_InAPillWithAClock()
        {
            var uss = Source("UI/Resources/Screens/DailySpin.uss");
            var root = Load("Screens/DailySpin");
            var header = root.Q("header");
            Assert.AreEqual(new[] { "spin__header" }, header.GetClasses().ToArray(), "no navy card, no gold frame behind the title");
            Assert.IsNull(root.Q(className: "brand-header"));
            StringAssert.DoesNotContain("brand-header", uss);
            var row = root.Q("title-row");
            Assert.AreEqual(3, row.childCount, "arrow slot, title, the same width free: the title is centred");
            Assert.AreEqual("back-slot", row[0].name);
            Assert.AreEqual("title-logo", row[1].name);
            var rowRule = Rule(uss, ".spin__title-row");
            StringAssert.Contains("align-items: center", rowRule, "the arrow is vertically centred with the title");
            StringAssert.Contains("justify-content: space-between", rowRule);
            StringAssert.Contains("width: 44px", Rule(uss, ".spin__back-slot"), "the same tap area");
            var code = Source("Scripts/UI/Screens/DailySpinScreen.cs");
            StringAssert.Contains("BackArrowHost => Q<VisualElement>(\"back-slot\")", code);
            StringAssert.Contains("new[] { stage, glowSlot, wheelSlot, hubSlot, pointerSlot }", code, "the wheel never takes the arrow's taps");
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
            CollectionAssert.AreEquivalent(new[] { "rim", "pointer", "button" }, SpinArt.Replaceable);
            Assert.AreEqual("Art/spin/", SpinArt.Folder);
            foreach (var name in SpinArt.Replaceable)
            {
                bool exists = File.Exists(Path.Combine(Project, "UI/Resources/Art/spin", name + ".png"));
                Assert.AreEqual(exists, SpinArt.Image(name) != null, name + ": used exactly when the picture is in the project");
            }
            var wheel = Source("Scripts/UI/Home/SpinWheel.cs");
            foreach (var use in new[] { "SpinArt.Image(SpinArt.Rim)", "SpinArt.Image(SpinArt.Pointer)" })
                StringAssert.Contains(use, wheel);
            var screen = Source("Scripts/UI/Screens/DailySpinScreen.cs");
            StringAssert.Contains("SpinArt.Image(SpinArt.Button)", screen);
        }
    }
}
