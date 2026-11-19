using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Congratulations bottom section like the reference (client feedback, 18 Nov 2026; sign-up and Add child): the
    /// subtitle (20, bold, white, centred), the lotus divider and a centred orange pill "Let's start →" (66 %, 52 tall,
    /// gradient, thin gold border, glow) tightly together; everything ends above the Mandir on 720 x 1280, 1080 x 1920 and
    /// 1080 x 2400 portrait (compact sizes on short phones, the mascot's stage shrinks, the Mandir capped at 24 % on short phones only).
    /// </summary>
    public class CongratsBottom18NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static string Rule(string uss, string selector) =>
            Regex.Match(uss, @"(^|\n)" + Regex.Escape(selector) + @"(,[^{]*)?\s*\{([^}]*)\}").Groups[3].Value;

        static float Px(string rule, string property) =>
            float.Parse(Regex.Match(rule, @"(?<![-\w])" + Regex.Escape(property) + @":\s*(\d+(\.\d+)?)px").Groups[1].Value);

        [Test]
        public void Button_CentredPill_OnlyOnThisPage()
        {
            var root = Resources.Load<VisualTreeAsset>("Screens/Congratulations").Instantiate();
            var start = root.Q<Button>("start-button");
            Assert.IsTrue(start.parent.ClassListContains("congrats__start-row"), "a row centres it");
            foreach (var c in new[] { "btn", "btn--arrow", "brand-fill-orange", "brand-glow-card" })
                Assert.IsTrue(start.ClassListContains(c), c);

            var uss = Source("UI/Resources/Screens/Congratulations.uss");
            StringAssert.Contains("justify-content: center", Rule(uss, ".congrats__start-row"));
            var pill = Rule(uss, ".congrats__start-row > .unity-button.btn.congrats__start");
            StringAssert.Contains("width: 66%", pill, "about 60–65 % of the screen");
            Assert.AreEqual(52f, Px(pill, "height"));
            Assert.AreEqual(26f, Px(pill, "border-radius"), "a pill: half the height");
            StringAssert.Contains("border-color: var(--color-festive-gold)", pill, "thin gold border");
            StringAssert.DoesNotContain("align-self", pill, "never centred by align-self (ButtonWidthTests)");
            StringAssert.Contains("align-self: stretch", Rule(Source("UI/Styles/Theme.uss"), ".unity-button.btn"), "other screens: full width");
        }

        [Test]
        public void Subtitle_Divider_Button_TightTogether()
        {
            var uss = Source("UI/Resources/Screens/Congratulations.uss");
            var subtitle = Rule(uss, ".screen--navy .body.congrats__subtitle");
            Assert.AreEqual(20f, Px(subtitle, "font-size"), "slightly bigger than body (18)");
            StringAssert.Contains("NotoSans-Bold", subtitle);
            StringAssert.Contains("color: var(--color-on-navy)", subtitle);
            StringAssert.Contains("-unity-text-align: middle-center", subtitle);
            var divider = Rule(uss, ".congrats__divider");
            StringAssert.Contains("margin: 8px 0 0 0", divider, "small gap above, none below");
            Assert.AreEqual(8f, Px(Rule(uss, ".congrats__start-row"), "margin-top"), "the same small gap before the button");
        }

        // Estimated heights of everything but the stage (dp), from the USS (19 Nov 2026: oval bubble in Baloo Bhai 2, tighter
        // gaps, the chip tucked under the platform): normal and compact. The screen measures the real layout at run time.
        internal const float RestNormal = 330f, RestCompact = 295f;

        [TestCase(360f, 568f)]   // 720 x 1280 (xhdpi), status + navigation bar
        [TestCase(412f, 660f)]   // 1080 x 1920 (420 dpi), status + navigation bar
        [TestCase(412f, 843f)]   // 1080 x 2400, status + navigation bar
        public void EverythingEndsAboveTheMandir(float w, float h)
        {
            var mandir = SetupBackground.MandirRect(w, h, SetupBackground.DefaultAspect, CongratulationsScreen.MandirShareFor(h));
            float rest = CongratulationsScreen.IsCompact(h) ? RestCompact : RestNormal;
            float desired = CongratulationsScreen.DesiredStage(w);
            float stage = CongratulationsScreen.StageHeight(desired, rest + desired, mandir.y, desired);
            Assert.LessOrEqual(stage, desired, "never bigger than the screen width asks for");
            Assert.Greater(stage, CongratulationsScreen.StageMin, "the stage shrinks only as far as needed");
            Assert.LessOrEqual(rest + stage, mandir.y - CongratulationsScreen.MandirGap + 0.01f, "the button ends above the Mandir");
            Assert.GreaterOrEqual(mandir.y, 0f);
        }

        [Test]
        public void StageHeight_Clamped()
        {
            Assert.AreEqual(CongratulationsScreen.StageMax, CongratulationsScreen.StageHeight(244f, 300f, 900f), "room to spare: full size");
            Assert.AreEqual(204f, CongratulationsScreen.StageHeight(244f, 640f, 608f), 0.01f, "40 too low: 40 smaller");
            Assert.AreEqual(CongratulationsScreen.StageMin, CongratulationsScreen.StageHeight(244f, 900f, 400f), "never below the minimum");
        }

        [Test]
        public void TallPhones_MandirNotCapped_ShortPhones_Compact()
        {
            var full = SetupBackground.ImageRect(412f, 900f, SetupBackground.DefaultAspect);
            var capped = SetupBackground.ImageRect(412f, 900f, SetupBackground.DefaultAspect, CongratulationsScreen.MandirShareFor(900f));
            Assert.AreEqual(full.width, capped.width, 0.01f, "a tall phone keeps the full-width picture");
            Assert.IsTrue(CongratulationsScreen.IsCompact(660f));
            Assert.IsFalse(CongratulationsScreen.IsCompact(843f));
            var uss = Source("UI/Resources/Screens/Congratulations.uss");
            StringAssert.Contains("font-size: 18px", Rule(uss, ".screen--navy.congrats--compact .body.congrats__subtitle"));
            var code = Source("Scripts/UI/Screens/CongratulationsScreen.cs");
            StringAssert.Contains("background.MandirMaxShare = share;", code);
            StringAssert.Contains("LayoutTopIn(start, Root)", code, "layout positions: the entrance animation never skews the fit");
        }
    }
}
