using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Congratulations page, client feedback 19 Nov 2026 (sign-up and Add child): (1) a symmetric lotus divider, short
    /// equal lines, no stray line; (2) nothing drawn between the mascot's feet; (3) the mascot about 60–65 % of the screen
    /// width where the button still ends above the Mandir, the ring / platform / sparkles scaled with it; (4) a plump oval
    /// speech bubble with a gold border, glow and a tail at the mascot, long names and Gujarati still fit; (5) Baloo Bhai 2
    /// ExtraBold only for "Congratulations," and the name, with its OFL licence in the open-source notices.
    /// </summary>
    public class CongratsFeedback19NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static string Rule(string uss, string selector) =>
            Regex.Match(uss, @"(^|\n)" + Regex.Escape(selector) + @"(,[^{]*)?\s*\{([^}]*)\}").Groups[3].Value;

        static float Px(string rule, string property) =>
            float.Parse(Regex.Match(rule, @"(?<![-\w])" + Regex.Escape(property) + @":\s*(-?\d+(\.\d+)?)px").Groups[1].Value);

        const string Baloo = "Fonts/BalooBhai2-ExtraBold%20SDF.asset";

        // ---- 1) The lotus divider ----

        [TestCase(20f)]
        [TestCase(30f)]
        public void Divider_Symmetric_ShortEqualLines(float height)
        {
            const float cx = 70f;
            CongratsArt.DividerLineX(cx, height, -1, out float leftInner, out float leftOuter);
            CongratsArt.DividerLineX(cx, height, +1, out float rightInner, out float rightOuter);
            Assert.AreEqual(rightInner - cx, cx - leftInner, 0.001f, "mirrored inner ends");
            Assert.AreEqual(rightOuter - cx, cx - leftOuter, 0.001f, "mirrored outer ends");
            Assert.AreEqual(rightOuter - rightInner, leftInner - leftOuter, 0.001f, "equal lengths");
            Assert.LessOrEqual(rightOuter - rightInner, 40f, "short lines");
            Assert.Greater(leftInner, leftOuter, "the left line goes left only");
        }

        [Test]
        public void Divider_FitsItsBox_DrawnWithStrokes_NoStrayLine()
        {
            var rule = Rule(Source("UI/Resources/Screens/Congratulations.uss"), ".congrats__divider");
            float width = Px(rule, "width"), height = Px(rule, "height");
            Assert.LessOrEqual(CongratsArt.DividerHalfExtent(height), width / 2f, "nothing reaches past the divider's box");
            var code = Source("Scripts/UI/Art/CongratsArt.cs");
            var body = Regex.Match(code, @"static void DrawDivider\(MeshGenerationContext mgc, Rect r\)\s*\{([\s\S]*?)\n        \}").Groups[1].Value;
            StringAssert.Contains("DividerLineX(cx, r.height, side,", body, "both sides from the same mirrored function");
            StringAssert.Contains("p.Stroke();", body, "the line is a stroke");
            StringAssert.DoesNotContain("r.width", body, "the line length never depends on the box width (no long line)");
        }

        // ---- 2) Nothing between the feet ----

        [TestCase(230f)]
        [TestCase(160f)]
        [TestCase(330f)]
        public void Stage_NothingDrawnBetweenTheFeet(float stageHeight)
        {
            var r = new Rect(0f, 0f, CongratsArt.StageWidthRef * stageHeight / CongratsArt.StageRef, stageHeight);
            var s = CongratsArt.Stage(r);
            float m = s.Mascot, cx = s.MascotCentre.x;
            float platformTop = s.PlatformCentre.y - s.PlatformRy;
            // The feet zone: the lower part of the mascot's box, around its middle, down to the platform.
            bool InFeetZone(Vector2 p) => Mathf.Abs(p.x - cx) < 0.3f * m && p.y > s.MascotBottom - 0.3f * m;

            for (float d = 0f; d < 360f; d += 1f)
            {
                if (CongratsArt.RingDrawn(d))
                    Assert.IsFalse(InFeetZone(CongratsArt.OnEllipse(s.MascotCentre, s.RingRadius, s.RingRadius, d)), $"halo ring at {d}°");
                if (CongratsArt.SwooshDrawn(d))
                {
                    var p = CongratsArt.OnEllipse(s.SwooshCentre, s.SwooshRx, s.SwooshRy, d);
                    Assert.IsFalse(InFeetZone(p), $"swoosh at {d}°");
                    Assert.LessOrEqual(p.y, s.SwooshCentre.y + 0.01f, "the swoosh passes behind (its back half only)");
                }
            }
            Assert.IsFalse(CongratsArt.RingDrawn(90f), "the ring is open straight below the mascot");
            Assert.LessOrEqual(CongratsArt.PlatformGlowMaxRy, 1f, "the platform glow never rises above the platform's top edge");
            Assert.Less(platformTop, s.MascotBottom, "the feet stand on the platform");
        }

        [Test]
        public void Stage_GlowEndsAboveTheFeet_NoRectangleGlow()
        {
            var uss = Source("UI/Resources/Screens/Congratulations.uss");
            var glow = Rule(uss, ".screen--navy .congrats__glow");
            StringAssert.Contains("height: 80%", glow);
            StringAssert.Contains("top: 40%", glow, "the glow covers the upper 80 % of the stage only");
        }

        // ---- 3) A much bigger mascot ----

        [Test]
        public void Mascot_AboutSixtyTwoPercentOfTheWidth_ScaledStage()
        {
            Assert.That(CongratulationsScreen.MascotShare, Is.InRange(0.60f, 0.65f));
            float stage = CongratulationsScreen.DesiredStage(412f);
            Assert.AreEqual(0.62f * 412f, CongratulationsScreen.MascotFor(stage), 0.5f);
            Assert.AreEqual(CongratulationsScreen.StageMax, CongratulationsScreen.DesiredStage(2000f), 0.01f, "capped on tablets / landscape");
            Assert.AreEqual(CongratulationsScreen.MascotMax, CongratulationsScreen.MascotFor(CongratulationsScreen.StageMax), 1f);

            var code = Source("Scripts/UI/Screens/CongratulationsScreen.cs");
            StringAssert.Contains("StageHeight(current, bottom, mandirTop, DesiredStage(r.width))", code);
            var apply = Regex.Match(code, @"void ApplyStage\(VisualElement stage, float height\)\s*\{([\s\S]*?)\n        \}").Groups[1].Value;
            foreach (var piece in new[] { "CongratsArt.MascotRef * k", "CongratsArt.PlatformWidthRef * k", "CongratsArt.PlatformHeightRef * k",
                         "CongratsArt.SparkleRef[i] * k", "CongratsArt.StageWidthRef * k" })
                StringAssert.Contains(piece, apply, "scales with the mascot: " + piece);
        }

        [Test]
        public void TallPhone_1080x2400_MascotSixtyPercentOrMore_ButtonAboveTheMandir()
        {
            const float w = 412f, h = 843f;   // 1080 x 2400, status + navigation bar
            var mandir = SetupBackground.MandirRect(w, h, SetupBackground.DefaultAspect, CongratulationsScreen.MandirShareFor(h));
            float desired = CongratulationsScreen.DesiredStage(w);
            float stage = CongratulationsScreen.StageHeight(desired, CongratsBottom18NovTests.RestNormal + desired, mandir.y, desired);
            float share = CongratulationsScreen.MascotFor(stage) / w;
            Assert.That(share, Is.InRange(0.60f, 0.65f), $"mascot {share:P0} of the width");
            Assert.LessOrEqual(CongratsBottom18NovTests.RestNormal + stage, mandir.y - CongratulationsScreen.MandirGap + 0.01f);
        }

        [Test]
        public void StageGrowsIntoFreeSpace_ShrinksOnlyAsNeeded()
        {
            Assert.AreEqual(288f, CongratulationsScreen.StageHeight(230f, 500f, 900f, 288f), 0.01f, "room: grows to the asked size");
            Assert.AreEqual(250f, CongratulationsScreen.StageHeight(230f, 600f, 628f, 288f), 0.01f, "20 free: 20 bigger");
            Assert.AreEqual(CongratulationsScreen.StageMin, CongratulationsScreen.StageHeight(230f, 900f, 400f, 288f));
        }

        // ---- 4) The oval speech bubble ----

        [TestCase(372f, 110f, 45f)]   // phone, "Congratulations," + a short name
        [TestCase(372f, 160f, 45f)]   // a name filling the row
        [TestCase(372f, 160f, 75f)]   // a long / Gujarati name on two lines
        [TestCase(328f, 140f, 40f)]   // 720 x 1280
        [TestCase(520f, 150f, 45f)]   // tablet (content column)
        public void Bubble_TextCornersInsideTheOval(float width, float textHalfWidth, float textHalfHeight)
        {
            float pad = CongratsArt.BubblePadY(width, textHalfWidth, textHalfHeight);
            Assert.GreaterOrEqual(pad, CongratsArt.BubbleMinPad);
            float a = width / 2f - CongratsArt.BubbleInset, b = textHalfHeight + pad - CongratsArt.BubbleInset;
            float reach = Mathf.Min(textHalfWidth, a * CongratsArt.BubbleMaxReach - CongratsArt.BubbleTextMargin);
            Assert.IsTrue(CongratsArt.InsideBubble(reach, textHalfHeight, a, b), "the text block's corners are inside");
            Assert.IsTrue(CongratsArt.InsideBubble(0f, textHalfHeight + CongratsArt.BubbleTextMargin, a, b), "room above and below");
        }

        [Test]
        public void Bubble_ShortName_CompactOval()
        {
            float pad = CongratsArt.BubblePadY(372f, 120f, 45f);
            Assert.LessOrEqual(pad, 22f, "a short name keeps the bubble compact (the mascot keeps its room)");
            Assert.Greater(CongratsArt.BubblePadY(372f, 165f, 45f), pad, "a wider text gets a taller oval");
        }

        [Test]
        public void Bubble_Oval_TailPointsDownAtTheMascot()
        {
            Assert.That(CongratsArt.BubbleExponent, Is.InRange(2f, 3f), "a plump oval (2 = ellipse), never a rounded box");
            var r = new Rect(0f, 0f, 372f, 120f);
            var tip = CongratsArt.TailTip(r);
            Assert.Greater(tip.y, r.yMax, "the tail points down, below the bubble");
            Assert.Less(Mathf.Abs(tip.x - r.center.x), r.width * 0.1f, "towards the mascot in the middle");
            var uss = Source("UI/Resources/Screens/Congratulations.uss");
            Assert.GreaterOrEqual(Px(Rule(uss, ".congrats__stage"), "margin-top"), CongratsArt.TailLength - 4f, "the tail has room above the stage");
            var padding = Regex.Match(Rule(uss, ".congrats__bubble"), @"padding:\s*(\d+)px (\d+)px").Groups[2].Value;
            float side = float.Parse(padding);
            Assert.GreaterOrEqual(side / (372f / 2f), 1f - CongratsArt.BubbleMaxReach, "the text stays inside the oval at the sides");
            var code = Source("Scripts/UI/Screens/CongratulationsScreen.cs");
            StringAssert.Contains("RegisterCallback<GeometryChangedEvent>(_ => FitBubble())", code, "the oval follows the text (long names, Gujarati)");
            StringAssert.Contains("NameMinScale", code, "long names still shrink to fit");
        }

        // ---- 5) The stylish font ----

        [Test]
        public void Font_MovedNextToNotoSans_WithItsLicence()
        {
            Assert.IsTrue(File.Exists(Path.Combine(Project, "Fonts/BalooBhai2-ExtraBold.ttf")));
            Assert.IsFalse(Directory.Exists(Path.Combine(Project, "UI/Resources/Fonts")), "not under Resources (it would ship twice)");
            var licence = Resources.Load<TextAsset>("Licenses/BalooBhai2-OFL")?.text;
            StringAssert.Contains("SIL OPEN FONT LICENSE Version 1.1", licence);
            StringAssert.Contains("Baloo", licence);
            CollectionAssert.Contains(OpenSourceScreen.Notices.Select(n => n.Name).ToList(), "Baloo Bhai 2");
        }

        [Test]
        public void Font_OnlyForTheGreetingAndTheName()
        {
            var uss = Source("UI/Resources/Screens/Congratulations.uss");
            foreach (var selector in new[] { ".congrats__greeting", ".congrats__name" })
            {
                var rule = Rule(uss, selector);
                StringAssert.Contains(Baloo, rule, selector);
                StringAssert.Contains("-unity-font-style: normal", rule, selector + ": already extra bold (no synthetic bold)");
            }
            StringAssert.Contains("color: var(--color-navy)", Rule(uss, ".congrats__greeting"), "\"Congratulations,\" in navy");
            StringAssert.Contains("color: var(--color-brand-orange)", Rule(uss, ".congrats__name"), "the name in orange");
            Assert.AreEqual(2, Regex.Matches(uss, Regex.Escape(Baloo)).Count, "nowhere else on this page");
            foreach (var file in Directory.GetFiles(Path.Combine(Project, "UI"), "*.uss", SearchOption.AllDirectories))
                if (!file.EndsWith("Congratulations.uss"))
                    StringAssert.DoesNotContain("BalooBhai2", File.ReadAllText(file), file + ": nowhere else in the app");
            StringAssert.DoesNotContain("Baloo", Source("UI/Settings/PanelTextSettings.asset"), "never the app's default or fallback font");
        }

        [Test]
        public void Font_HasEveryCharacterOfTheGreeting_EnglishAndGujarati()
        {
            var baloo = PhoneFixes5NovTests.FontCharacters("BalooBhai2-ExtraBold.ttf");
            Assert.IsTrue(baloo.Contains('A') && baloo.Contains('ક'), "Latin and Gujarati");
            foreach (var lang in new[] { "en", "gu" })
            {
                var loc = JObject.Parse(Source($"Localization/{lang}.json"));
                foreach (var key in new[] { "congrats.greeting", "congrats.alone", "congrats.name_line" })
                {
                    var text = ((string)loc[key]).Replace("{0}", "");
                    var missing = text.Where(c => !char.IsWhiteSpace(c) && !baloo.Contains(c)).ToArray();
                    Assert.IsEmpty(missing, $"{lang}.{key}");
                }
            }
        }

        [Test]
        public void FontAsset_MadeLikeNotoSans_AdvancedTextGenerator()
        {
            var setup = Source("Editor/CongratsFontSetup.cs");
            StringAssert.Contains("FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true)", setup,
                "the same settings as the Noto Sans assets (GujaratiTestSetup)");
            StringAssert.Contains("[InitializeOnLoad]", setup, "made automatically when the editor loads");
            StringAssert.Contains("AssetDatabase.ImportAsset(UssPath, ImportAssetOptions.ForceUpdate)", setup, "the USS then finds it");
            StringAssert.Contains("NotoSansGujarati-Bold SDF.asset", setup, "Noto fallbacks for any missing glyph");
#if UNITY_EDITOR
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.TextCore.Text.FontAsset>("Assets/_Project/Fonts/BalooBhai2-ExtraBold SDF.asset");
            if (asset == null) Assert.Ignore("The font asset is created when the editor loads (CongratsFontSetup).");
            Assert.AreEqual(UnityEngine.TextCore.Text.AtlasPopulationMode.Dynamic, asset.atlasPopulationMode);
            Assert.IsTrue(asset.HasCharacter('ક', false, true), "Gujarati glyphs");
#endif
        }
    }
}
