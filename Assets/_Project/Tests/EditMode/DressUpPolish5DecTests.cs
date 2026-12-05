using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Dress Up polish after the Unity screenshots (5 Dec 2026, compared with docs/dressup-mockup-*.png):
    /// (1) the gold ornament lines are one continuous strip each side (no dashes), fading at the outer ends, lotus centre;
    /// (2) the Shringar card titles fit one line when possible, else two tight lines (1.1 line height);
    /// (3) every category button of the dressing screen is reachable: sized from the column's height, else it scrolls
    /// with a soft fade at the bottom.
    /// </summary>
    public class DressUpPolish5DecTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));
        static VisualElement Load(string path) => Resources.Load<VisualTreeAsset>(path).Instantiate();

        static string OrnamentClass()
        {
            var art = Source("Scripts/UI/DressUp/DressUpArt.cs");
            int at = art.IndexOf("public sealed class DressUpOrnament", StringComparison.Ordinal);
            int end = art.IndexOf("public static class RailFade", at, StringComparison.Ordinal);
            Assert.Greater(at, 0);
            Assert.Greater(end, at);
            return art.Substring(at, end - at);
        }

        // ---- 1. Ornaments ----

        [Test]
        public void Ornament_ContinuousMeshLines_NoStrokes_NoDashes()
        {
            var code = OrnamentClass();
            StringAssert.DoesNotContain("Stroke()", code, "strokes drew dashes on some GPUs");
            StringAssert.DoesNotContain("lineWidth", code);
            StringAssert.Contains("mgc.Allocate(6, StripIndices.Length)", code, "one solid strip per side");
            StringAssert.Contains("LineStrip(mgc, r.xMin, cx - gap, y, thick, color, fadeAtStart: true);", code);
            StringAssert.Contains("LineStrip(mgc, cx + gap, r.xMax, y, thick, color, fadeAtStart: false);", code);
            StringAssert.Contains("DressUpArt.Lotus(p,", code, "a small lotus in the centre");
        }

        [Test]
        public void Ornament_FadesAtTheOuterEnds_SolidNearTheLotus_Thin()
        {
            Assert.AreEqual(0f, DressUpOrnament.AlphaAt(0f), 0.0001f, "transparent at the outer end");
            Assert.AreEqual(1f, DressUpOrnament.AlphaAt(DressUpOrnament.FadeShare), 0.0001f);
            Assert.AreEqual(1f, DressUpOrnament.AlphaAt(1f), 0.0001f, "solid next to the lotus");
            float last = -1f;
            for (float t = 0f; t <= 1f; t += 0.05f)
            {
                float a = DressUpOrnament.AlphaAt(t);
                Assert.GreaterOrEqual(a, last, "a smooth fade, never a gap");
                last = a;
            }
            Assert.AreEqual(1.5f, DressUpOrnament.Thickness(14f), 0.0001f, "thin");
            Assert.AreEqual(1.8f, DressUpOrnament.Thickness(20f), 0.0001f);
        }

        [Test]
        public void Ornament_UsedOnEveryTitleAndTheFooter()
        {
            var shringar = Source("Scripts/UI/Screens/DressUpScreen.cs");
            StringAssert.Contains("Q<VisualElement>(\"title-ornament\").Add(new DressUpOrnament());", shringar);
            StringAssert.Contains("ornament.Add(new DressUpOrnament());", shringar, "card ornament");
            StringAssert.Contains("Q<VisualElement>(\"title-ornament\").Add(new DressUpOrnament());", Source("Scripts/UI/Screens/DressingScreen.cs"));
            StringAssert.Contains("Q<VisualElement>(\"footer-ornament\").Add(new DressUpOrnament());", Source("Scripts/UI/Screens/ShangarGalleryScreen.cs"));
        }

        // ---- 2. Card titles ----

        static float Width(string s) => s.Length * 11f;   // a simple measure at the base size

        [Test]
        public void CardTitle_OneLineWhenItFits_ShrinksALittle()
        {
            var fits = DressUpDesign.FitTitle("Thakorji Shangar", Width, 180f, 23f);
            Assert.AreEqual(1, fits.Lines);
            Assert.AreEqual(23f, fits.Size, 0.01f);
            Assert.IsNull(fits.Second);

            var tight = DressUpDesign.FitTitle("Thakorji Shangar", Width, 150f, 23f);
            Assert.AreEqual(1, tight.Lines, "≥ 80 %: still one line");
            Assert.AreEqual(23f * 150f / 176f, tight.Size, 0.01f);
        }

        [Test]
        public void CardTitle_TwoTightLines_SplitAtTheLastSpace_NeverTiny()
        {
            var two = DressUpDesign.FitTitle("Thakorji Shangar", Width, 100f, 23f);
            Assert.AreEqual(2, two.Lines);
            Assert.AreEqual("Thakorji", two.First);
            Assert.AreEqual("Shangar", two.Second);
            Assert.AreEqual(23f, two.Size, 0.01f, "each line fits at full size");

            var gu = DressUpDesign.FitTitle("ઠાકોરજી શણગાર", Width, 60f, 23f);
            Assert.AreEqual(2, gu.Lines);
            Assert.AreEqual("ઠાકોરજી", gu.First);
            Assert.AreEqual("શણગાર", gu.Second);

            var narrow = DressUpDesign.FitTitle("Thakorji Shangar", Width, 30f, 23f);
            Assert.AreEqual(23f * DressUpDesign.TitleMinScale, narrow.Size, 0.01f, "never below 60 %");
            Assert.AreEqual(1, DressUpDesign.FitTitle("Shringar", Width, 30f, 23f).Lines, "one word: one line");
            Assert.AreEqual(23f, DressUpDesign.FitTitle("Krishna Shangar", Width, 0f, 23f).Size, "not laid out yet");
        }

        [Test]
        public void CardTitle_LinesAre1Point1Tall_NoWrap_SizeFromTheStylesheet()
        {
            Assert.AreEqual(1.1f, DressUpDesign.TitleLineHeight, 0.001f);
            var code = Source("Scripts/UI/DressUp/CardTitle.cs");
            StringAssert.Contains("l.style.height = Mathf.Ceil(plan.Size * DressUpDesign.TitleLineHeight);", code);
            StringAssert.Contains("TextFit.OptOutClass", code);
            StringAssert.Contains("new CardTitle { Text = Loc.Get(\"dressup.idol_title\"", Source("Scripts/UI/Screens/DressUpScreen.cs"));
            var uss = Source("UI/Resources/Screens/DressUp.uss");
            StringAssert.IsMatch(@"\.dressup-card__title \{[^}]*font-size: " + DressUpDesign.CardTitleSize.ToString("0") + "px;", uss);
            StringAssert.IsMatch(@"\.dressup-card__title-line \{[^}]*white-space: nowrap;", uss);
        }

        // ---- 4. Card description never clipped (the ornament covered its last line) ----

        static string Rule(string uss, string selector)
        {
            int at = uss.IndexOf(selector + " {", StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0, selector);
            return uss.Substring(at, uss.IndexOf('}', at) - at);
        }

        [Test]
        public void CardText_FullHeight_DividerBelowWithAGap_ThenOpen()
        {
            var uss = Source("UI/Resources/Screens/DressUp.uss");
            foreach (var selector in new[] { ".dressup-card__title", ".dressup-card__text", ".dressup-card__ornament", ".dressup-card__open" })
                StringAssert.Contains("flex-shrink: 0;", Rule(uss, selector), selector + " never shrinks: the card grows instead");
            var text = Rule(uss, ".dressup-card__text");
            StringAssert.Contains("width: 100%;", text, "measured at the body's own width: no wrapped line lost");
            StringAssert.Contains("white-space: normal;", text, "wraps (English and Gujarati), never cut");
            StringAssert.DoesNotContain("height:", text, "no fixed height");
            StringAssert.DoesNotContain("overflow: hidden", text);
            var ornament = Rule(uss, ".dressup-card__ornament");
            StringAssert.Contains("margin: var(--space-s) var(--space-m) 12px var(--space-m);", ornament, "a small gap below the description");
            StringAssert.DoesNotContain("position: absolute", ornament, "in the flow, below the text: never over it");
            var body = Rule(uss, ".dressup-card__body");
            StringAssert.Contains("flex-basis: 0;", body);
            StringAssert.Contains("min-width: 0;", body);

            // Order in the card body: title, description, ornament, Open.
            var code = Source("Scripts/UI/Screens/DressUpScreen.cs");
            int title = code.IndexOf("body.Add(title);", StringComparison.Ordinal);
            int desc = code.IndexOf("body.Add(text);", StringComparison.Ordinal);
            int orn = code.IndexOf("body.Add(ornament);", StringComparison.Ordinal);
            int open = code.IndexOf("body.Add(open);", StringComparison.Ordinal);
            Assert.That(title > 0 && title < desc && desc < orn && orn < open, "title → description → ornament → Open");
            Assert.IsFalse(Regex.IsMatch(Rule(uss, ".dressup-card__pic"), @"(?<![-\w])height:\s*\d"), "the picture never fixes the card's height");
        }

        // ---- 3. Category rail ----

        [Test]
        public void Rail_BigButtonsWhenThereIsRoom()
        {
            var big = DressUpDesign.RailFor(900f, 10);
            Assert.AreEqual(DressUpDesign.RailCircleMax, big.Circle);
            Assert.IsFalse(big.Scrolls);
        }

        [TestCase(330f)]   // 16:9 phone stage
        [TestCase(420f)]
        [TestCase(520f)]   // 20:9
        [TestCase(600f)]   // 21:9 / tablet
        [TestCase(760f)]
        public void Rail_AllButtonsFit_OrTheColumnScrolls(float height)
        {
            foreach (int count in new[] { 6, 8, 10 })
            {
                var s = DressUpDesign.RailFor(height, count);
                Assert.That(s.Circle, Is.InRange(DressUpDesign.RailCircleMin, DressUpDesign.RailCircleMax));
                Assert.GreaterOrEqual(s.Width, 60f, "labels stay readable");
                Assert.GreaterOrEqual(s.Font, 8.5f);
                if (!s.Scrolls) Assert.LessOrEqual(count * DressUpDesign.RailEntryHeight(s.Circle), height, $"{count} fit in {height}");
                else Assert.AreEqual(DressUpDesign.RailCircleMin, s.Circle, "scrolls only at the smallest size");
            }
        }

        [Test]
        public void Rail_SmallerButtons_BeforeScrolling()
        {
            var mid = DressUpDesign.RailFor(560f, 8);
            Assert.Less(mid.Circle, DressUpDesign.RailCircleMax, "shrinks to fit");
            Assert.IsFalse(mid.Scrolls);
            Assert.IsTrue(DressUpDesign.RailFor(330f, 10).Scrolls, "16:9 with 10 entries: scrolls with the fade");
        }

        [Test]
        public void Rail_SizedFromItsHeight_FadeShowsMoreBelow_TapsPassThrough()
        {
            var code = Source("Scripts/UI/Screens/DressingScreen.cs");
            StringAssert.Contains("rail.RegisterCallback<GeometryChangedEvent>(_ => SizeRail());", code);
            StringAssert.Contains("var size = DressUpDesign.RailFor(h, count);", code);
            StringAssert.Contains("railScroll.verticalScroller.valueChanged += _ => UpdateRailFade();", code);
            var page = Load("Screens/Dressing");
            var fade = page.Q("rail-fade");
            Assert.IsNotNull(fade);
            Assert.AreEqual(PickingMode.Ignore, fade.pickingMode, "taps reach the buttons under the fade");
            Assert.IsNotNull(page.Q("rail-fade-chevron"));
            Assert.IsInstanceOf<ScrollView>(page.Q("rail"), "the column scrolls when the buttons do not all fit");
            var uss = Source("UI/Resources/Screens/DressUp.uss");
            StringAssert.IsMatch(@"\.dressing__rail \.unity-scroll-view__content-container \{[^}]*padding: 2px 0 24px 0;", uss, "the last button clears the fade");
            var tex = RailFade.Texture;
            Assert.IsTrue(tex.isReadable, "generated readable (tiny), so its pixels can be checked");
            Assert.Greater(tex.GetPixel(0, 0).a, 0.9f, "opaque at the bottom");
            Assert.Less(tex.GetPixel(0, tex.height - 1).a, 0.05f, "transparent at the top");
        }
    }
}
