using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Dress Up fixes after the phone + Unity screenshots (5 Dec 2026):
    /// (1) the ornament is symmetric: two identical straight lines from one mirrored function, the lotus in the centre;
    /// (2) Shringar header: title → ornament → subtitle with fixed gaps, never overlapping, the subtitle never cut;
    /// (3) idol cards: the description keeps its full height, the ornament below with a gap, then Open;
    /// (4) Previous Shangars: back arrow + one-line title in one row; names at most two tight lines; date + time one line.
    /// </summary>
    public class DressUpSymmetry5DecTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));
        static string Uss => Source("UI/Resources/Screens/DressUp.uss");
        static VisualElement Load(string path) => Resources.Load<VisualTreeAsset>(path).Instantiate();

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(Source($"Localization/{lang}.json")).Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        static string Rule(string uss, string selector)
        {
            int at = uss.IndexOf(selector + " {", StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0, selector);
            return uss.Substring(at, uss.IndexOf('}', at) - at);
        }

        static string OrnamentClass()
        {
            var art = Source("Scripts/UI/DressUp/DressUpArt.cs");
            int at = art.IndexOf("public sealed class DressUpOrnament", StringComparison.Ordinal);
            int end = art.IndexOf("public static class RailFade", at, StringComparison.Ordinal);
            Assert.Greater(at, 0);
            return art.Substring(at, end - at);
        }

        static string Method(string code, string signature)
        {
            int at = code.IndexOf(signature, StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0, signature);
            int open = code.IndexOf('{', at), depth = 0;
            for (int i = open; i < code.Length; i++)
            {
                if (code[i] == '{') depth++;
                else if (code[i] == '}' && --depth == 0) return code.Substring(at, i - at + 1);
            }
            Assert.Fail("unbalanced " + signature);
            return null;
        }

        // ---- 1. Symmetric ornament ----

        [TestCase(0f, 0f, 150f, 20f)]    // Shringar title
        [TestCase(0f, 0f, 120f, 16f)]    // card
        [TestCase(0f, 0f, 200f, 14f)]    // gallery footer
        [TestCase(3.5f, 2f, 151f, 16f)]  // offset, odd width
        [TestCase(10f, 0f, 97.3f, 18f)]
        public void Ornament_LeftAndRight_AreMirrored_SameLengthAndY(float x, float y, float w, float h)
        {
            var r = new Rect(x, y, w, h);
            Assert.IsTrue(DressUpOrnament.Sides(r, out var left, out var right), "wide enough for both lines");
            float cx = r.center.x;
            Assert.AreEqual(left.Length, right.Length, 0.0001f, "same length");
            Assert.AreEqual(left.Y, right.Y, 0.0001f, "same y: straight and level");
            Assert.AreEqual(r.yMin + h * DressUpOrnament.LineY, left.Y, 0.0001f);
            Assert.AreEqual(2f * cx, left.Inner + right.Inner, 0.001f, "inner ends mirrored around the lotus");
            Assert.AreEqual(2f * cx, left.Outer + right.Outer, 0.001f, "outer ends mirrored");
            Assert.AreEqual(r.xMin, left.Outer, 0.001f, "the left line starts at the left edge");
            Assert.AreEqual(r.xMax, right.Outer, 0.001f, "the right line ends at the right edge");
            Assert.Less(left.Outer, left.Inner, "left runs from the edge towards the lotus");
            Assert.Greater(right.Outer, right.Inner, "right runs from the edge towards the lotus");
            Assert.AreEqual(h * DressUpOrnament.LotusGap, cx - left.Inner, 0.001f, "same gap to the lotus on both sides");
            Assert.AreEqual(h * DressUpOrnament.LotusGap, right.Inner - cx, 0.001f);
            Assert.LessOrEqual(left.Inner, cx - h / 2f, "never runs into the lotus");
        }

        [Test]
        public void Ornament_OneMirroredFunction_ForBothSides()
        {
            var l = DressUpOrnament.Mirror(75f, 16f, 75f, 12.4f, -1);
            var r = DressUpOrnament.Mirror(75f, 16f, 75f, 12.4f, +1);
            Assert.AreEqual(75f - (l.Inner - 75f), r.Inner, 0.0001f);
            Assert.AreEqual(75f - (l.Outer - 75f), r.Outer, 0.0001f);
            Assert.AreEqual(l.Y, r.Y);
            Assert.AreEqual(l.Length, r.Length, 0.0001f);
            Assert.AreEqual(59f, l.Length, 0.0001f);
        }

        [Test]
        public void Ornament_Narrow_OnlyTheLotus()
        {
            Assert.IsFalse(DressUpOrnament.Sides(new Rect(0, 0, 40, 32), out _, out _), "the gallery's lotus slot: no lines");
        }

        [Test]
        public void Ornament_LinesAreStraightMeshStrips_LotusInItsOwnElement()
        {
            var code = OrnamentClass();
            var lines = Method(code, "void DrawLines(MeshGenerationContext mgc)");
            foreach (var bad in new[] { "painter2D", "ClosePath", "LineTo", "QuadraticCurveTo", "Lotus(" })
                StringAssert.DoesNotContain(bad, lines, "the lines never share a painted path that could close or slant into the lotus");
            StringAssert.Contains("foreach (var side in new[] { left, right }) LineStrip(mgc, side, thick, color);", lines);
            Assert.AreEqual(2, Regex.Matches(code, @"\bLineStrip\(").Count, "one definition, one call for both sides");
            var strip = Method(code, "static void LineStrip(");
            StringAssert.DoesNotContain("painter2D", strip);
            StringAssert.Contains("side.Y - thick / 2f, bottom = side.Y + thick / 2f", strip, "horizontal: the same y at both ends");
            StringAssert.Contains("lotus.generateVisualContent += DrawLotus;", code, "the lotus is its own element");
            StringAssert.Contains("DressUpArt.Lotus(p,", Method(code, "void DrawLotus(MeshGenerationContext mgc)"));
        }

        [Test]
        public void Ornament_Element_HasTheLotusChild_IgnoresTaps()
        {
            var o = new DressUpOrnament();
            Assert.AreEqual(1, o.childCount, "the lotus");
            Assert.AreEqual(Position.Absolute, o[0].style.position.value, "the lotus never moves the layout");
            Assert.AreEqual(PickingMode.Ignore, o.pickingMode);
            Assert.AreEqual(PickingMode.Ignore, o[0].pickingMode);
        }

        // ---- 2. Shringar header ----

        [Test]
        public void Header_TitleOrnamentSubtitle_InOrder()
        {
            var page = Load("Screens/DressUp");
            var hero = page.Q(className: "dressup-hero");
            Assert.IsNotNull(hero);
            // Since 18 Dec 2026 the client's title picture comes first; the text title + ornament are its fallback.
            Assert.AreEqual(4, hero.childCount);
            Assert.AreEqual("title-picture", hero[0].name);
            Assert.IsTrue(hero[1].ClassListContains("dressup-hero__title"));
            Assert.AreEqual("title-ornament", hero[2].name);
            Assert.IsTrue(hero[3].ClassListContains("dressup-hero__subtitle"));
        }

        [Test]
        public void Header_FixedGaps_NothingOverlapsOrShrinks()
        {
            var uss = Uss;
            var title = Rule(uss, ".dressup-hero__title");
            StringAssert.Contains("height: " + (DressUpDesign.HeroTitleSize * DressUpDesign.TitleLineHeight).ToString("0", CultureInfo.InvariantCulture) + "px;", title,
                "a fixed 1.1 line box: Baloo's tall spacing does not move the ornament");
            StringAssert.Contains("font-size: " + DressUpDesign.HeroTitleSize.ToString("0", CultureInfo.InvariantCulture) + "px;", title);
            StringAssert.Contains("white-space: nowrap;", title);
            var ornament = Rule(uss, ".dressup-hero__ornament");
            StringAssert.Contains("height: 20px;", ornament, "its own height");
            StringAssert.Contains("margin: 8px 0 10px 0;", ornament, "fixed gaps above and below");
            var subtitle = Rule(uss, ".dressup-hero__subtitle");
            StringAssert.Contains("width: 100%;", subtitle, "never wider than the page (it was cut on small phones)");
            StringAssert.Contains("max-width: 360px;", subtitle);
            StringAssert.Contains("white-space: normal;", subtitle, "wraps");
            Assert.IsFalse(Regex.IsMatch(subtitle, @"(?<![-\w])height:"), "no fixed height: every line shown");
            foreach (var rule in new[] { title, ornament, subtitle, Rule(uss, ".dressup-hero") })
            {
                StringAssert.Contains("flex-shrink: 0;", rule, "never squeezed");
                StringAssert.DoesNotContain("position: absolute", rule, "in the flow: nothing on top of anything");
                Assert.IsFalse(Regex.IsMatch(rule, @"margin[^;]*-\d"), "no negative margins");
                Assert.IsFalse(Regex.IsMatch(rule, @"height:\s*[\d.]+%|vh\b"), "no size from the screen height (16:9–21:9 alike)");
            }
        }

        // ---- 3. Card description ----

        [Test]
        public void Card_DescriptionKeepsItsFullHeight_OrnamentBelow_ThenOpen()
        {
            var code = Source("Scripts/UI/Screens/DressUpScreen.cs");
            int set = code.IndexOf("SetText(text, DressUpDesign.DescriptionKey(idol.key));", StringComparison.Ordinal);
            int keep = code.IndexOf("FullHeightText.Keep(text);", StringComparison.Ordinal);
            int add = code.IndexOf("body.Add(text);", StringComparison.Ordinal);
            int orn = code.IndexOf("body.Add(ornament);", StringComparison.Ordinal);
            int open = code.IndexOf("body.Add(open);", StringComparison.Ordinal);
            Assert.That(set > 0 && set < keep && keep < add && add < orn && orn < open, "text (full height) → ornament → Open, every idol");
            StringAssert.Contains("margin: var(--space-s) var(--space-m) 12px var(--space-m);", Rule(Uss, ".dressup-card__ornament"), "a gap below the text");
            foreach (var lang in new[] { "en", "gu" })
            {
                var loc = LocFile(lang);
                foreach (var key in new[] { "dressup.card_thakorji", "dressup.card_krishna" })
                    Assert.IsFalse(string.IsNullOrWhiteSpace(loc[key]), $"{lang}.{key}");
            }
        }

        [Test]
        public void Card_TextMinHeight_GrowsToTheMeasuredLines_NeverLoops()
        {
            Assert.AreEqual(62f, DressUpDesign.TextMinHeight(60f, 0f, 40f), "the box was a line short: grow");
            Assert.AreEqual(65f, DressUpDesign.TextMinHeight(60.3f, 2f, 50f), "padding counted, rounded up, 2 px slack");
            Assert.AreEqual(-1f, DressUpDesign.TextMinHeight(60f, 0f, 62f), "already tall enough: no change (no layout loop)");
            Assert.AreEqual(-1f, DressUpDesign.TextMinHeight(0f, 0f, 0f), "not measured yet");
            var code = Source("Scripts/UI/DressUp/CardTitle.cs");
            StringAssert.Contains("label.MeasureTextSize(label.text, r.width, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined)", code, "measured at its real width");
            // Set only when the box is too short, and the caller is told whether it was.
            int nothing = code.IndexOf("if (!(min > 0f)) return false;", StringComparison.Ordinal), set = code.IndexOf("label.style.minHeight = min;", StringComparison.Ordinal);
            Assert.That(nothing > 0 && nothing < set, "tall enough: nothing is set");
            Assert.AreEqual(set, code.LastIndexOf("label.style.minHeight = min;", StringComparison.Ordinal), "the only place that sets it");
            // Measured again only for another width than the measured one, once, outside the layout pass.
            StringAssert.Contains("if (grownAt > 0f && Mathf.Abs(width - grownAt) > 0.5f)", code);
            int guard = code.IndexOf("if (queued) return;", StringComparison.Ordinal), later = code.IndexOf("label.schedule.Execute(", StringComparison.Ordinal);
            int reset = code.IndexOf("label.style.minHeight = StyleKeyword.Null;", StringComparison.Ordinal);
            Assert.That(guard > 0 && guard < later && later < reset, "the reset waits for a later frame, one at a time");
        }

        /// <summary>A real label in a box that is too short: it grows to all its lines, again after a new width, then stays still.</summary>
        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator Card_Text_InAPanel_GrowsToItsLines_ThenStaysStill()
        {
            var window = UnityEngine.ScriptableObject.CreateInstance<UnityEditor.EditorWindow>();
            try
            {
                window.Show();
                var box = new VisualElement();
                box.style.position = Position.Absolute;
                box.style.height = 10f;
                var label = new Label("Dress Krishna with garments, ornaments, crowns and flutes for the festival.");
                label.style.whiteSpace = WhiteSpace.Normal;
                label.style.flexShrink = 1f;
                box.Add(label);
                window.rootVisualElement.Add(box);
                FullHeightText.Keep(label);
                int changes = 0;
                label.RegisterCallback<GeometryChangedEvent>(_ => changes++);
                foreach (float width in new[] { 120f, 200f, 90f })
                {
                    box.style.width = width;
                    for (int part = 0; part < 2; part++)
                    {
                        if (part == 1) changes = 0;
                        double until = UnityEditor.EditorApplication.timeSinceStartup + 0.4;
                        for (int i = 0; i < 10 || UnityEditor.EditorApplication.timeSinceStartup < until; i++) { window.Repaint(); yield return null; }
                    }
                    float lines = label.MeasureTextSize(label.text, label.contentRect.width, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined).y;
                    Assert.GreaterOrEqual(label.contentRect.height, lines - 1f, width + ": every line has its room");
                    Assert.AreEqual(0, changes, width + ": settled, no layout loop");
                }
            }
            finally { window.Close(); }
        }

        // ---- 4. Previous Shangars ----

        [Test]
        public void Gallery_BackArrowAndTitleInOneRow_SubtitleBelow()
        {
            var page = Load("Screens/ShangarGallery");
            var top = page.Q("top-bar");
            Assert.IsNotNull(top.Q("title-slot"), "the title sits in the top bar, next to the back arrow");
            Assert.IsNull(top.Q(className: "gallery__subtitle"), "the subtitle is below the row, not beside the arrow");
            Assert.IsNotNull(page.Q(className: "gallery__subtitle"));
            var code = Source("Scripts/UI/Screens/ShangarGalleryScreen.cs");
            StringAssert.Contains("new TightLines(\"gallery__title\", \"gallery__title-line\", 1, DressUpDesign.TitleLineHeight, DressUpDesign.GalleryTitleMinScale)", code,
                "one line, font auto-fit, line height 1.1");
            StringAssert.Contains("protected override VisualElement BackArrowHost => topBar;", code);
            var uss = Uss;
            StringAssert.Contains("white-space: nowrap;", Rule(uss, ".gallery__title-line"));
            StringAssert.DoesNotContain("white-space: normal", Rule(uss, ".gallery__title"), "never wraps");
            StringAssert.Contains("min-width: 0;", Rule(uss, ".gallery__title-slot"), "shrinks beside the arrow instead of pushing it");
        }

        static float W(string s)   // a simple measure: 10 per text element
        {
            int n = 0;
            var e = StringInfo.GetTextElementEnumerator(s);
            while (e.MoveNext()) n++;
            return n * 10f;
        }

        [Test]
        public void FitOneLine_ShrinksToFit_NeverBelowTheMinimum()
        {
            Assert.AreEqual(30f, DressUpDesign.FitOneLine("Previous Shangars", W, 200f, 30f, 0.55f), "fits: full size");
            Assert.AreEqual(30f * 136f / 170f, DressUpDesign.FitOneLine("Previous Shangars", W, 136f, 30f, 0.55f), 0.001f, "shrinks to the width");
            Assert.AreEqual(30f * 0.55f, DressUpDesign.FitOneLine("Previous Shangars", W, 20f, 30f, 0.55f), 0.001f, "never tiny");
            Assert.AreEqual(30f, DressUpDesign.FitOneLine("Previous Shangars", W, 0f, 30f, 0.55f), "not laid out yet");
        }

        [Test]
        public void WrapLines_NameAtMostTwoLines_ThenEllipsis()
        {
            Assert.AreEqual(new[] { "Diwali" }, DressUpDesign.WrapLines("  Diwali ", W, 100f, 2).ToArray());
            Assert.AreEqual(new[] { "Janmashtami", "Special look" }, DressUpDesign.WrapLines("Janmashtami Special look", W, 120f, 2).ToArray());
            var three = DressUpDesign.WrapLines("Janmashtami Special look for Thakorji", W, 120f, 2);
            Assert.AreEqual(2, three.Count, "never a third line");
            StringAssert.EndsWith(DressUpDesign.Ellipsis, three[1]);
            foreach (var line in three) Assert.LessOrEqual(W(line), 120f);
            var word = DressUpDesign.WrapLines(new string('a', 40), W, 120f, 2);
            Assert.AreEqual(2, word.Count);
            Assert.AreEqual(new string('a', 12), word[0], "a long word is cut to fill the first line");
            StringAssert.EndsWith(DressUpDesign.Ellipsis, word[1]);
            Assert.IsEmpty(DressUpDesign.WrapLines("   ", W, 120f, 2));
        }

        [Test]
        public void WrapLines_Gujarati_NeverSplitsALetterFromItsMarks()
        {
            const string name = "જન્માષ્ટમી શણગાર ઠાકોરજી";
            var lines = DressUpDesign.WrapLines(name, W, 60f, 2);
            Assert.LessOrEqual(lines.Count, 2);
            var allowed = new HashSet<string>();
            var e = StringInfo.GetTextElementEnumerator(name);
            while (e.MoveNext()) allowed.Add((string)e.Current);
            allowed.Add(DressUpDesign.Ellipsis);
            foreach (var line in lines)
            {
                var le = StringInfo.GetTextElementEnumerator(line);
                while (le.MoveNext()) Assert.IsTrue(allowed.Contains((string)le.Current) || (string)le.Current == " ", "whole letters only: " + line);
            }
        }

        [Test]
        public void Gallery_Rows_NameTwoTightLines_DateOneLine_ButtonsKeepTheirSize()
        {
            var code = Source("Scripts/UI/Screens/ShangarGalleryScreen.cs");
            StringAssert.Contains("new TightLines(\"shangar-row__title\", \"shangar-row__title-line\", DressUpDesign.RowNameLines, DressUpDesign.RowNameLineHeight)", code);
            StringAssert.Contains("new TightLines(\"shangar-row__date\", \"shangar-row__date-line\", 1, DressUpDesign.RowNameLineHeight, DressUpDesign.RowDateMinScale)", code);
            StringAssert.Contains("SparksText.ShortDate(s.createdAt)", code);
            Assert.AreEqual(2, DressUpDesign.RowNameLines);
            Assert.That(DressUpDesign.RowNameLineHeight, Is.InRange(1.05f, 1.2f), "tight");
            var uss = Uss;
            StringAssert.Contains("white-space: nowrap;", Rule(uss, ".shangar-row__date-line"), "name and date lines never wrap by themselves");
            var text = Rule(uss, ".shangar-row__text");
            StringAssert.Contains("min-width: 0;", text, "the text column gives way, not the buttons");
            StringAssert.Contains("flex-shrink: 1;", text);
            int at = uss.IndexOf(".unity-button.shangar-row__button,", StringComparison.Ordinal);
            var button = uss.Substring(at, uss.IndexOf('}', at) - at);
            foreach (var p in new[] { "width: 48px;", "height: 48px;", "min-width: 48px;", "min-height: 48px;", "flex-shrink: 0;" })
                StringAssert.Contains(p, button, "buttons keep their size");
        }

        [Test]
        public void TightLines_ShowsTheTextBeforeLayout_OptsOutOfTextFit()
        {
            var t = new TightLines("shangar-row__title", "shangar-row__title-line", 2, 1.15f) { Text = "Diwali" };
            Assert.IsTrue(t.ClassListContains("shangar-row__title"));
            Assert.AreEqual(new[] { "Diwali" }, t.ShownLines.ToArray());
            var line = t.Q<Label>();
            Assert.IsTrue(line.ClassListContains("shangar-row__title-line"));
            Assert.IsTrue(line.ClassListContains(TextFit.OptOutClass));
        }

        [Test]
        public void ShortDate_OneLine_ShortMonth_EnglishAndGujarati()
        {
            Loc.Load("en", Source("Localization/en.json"));
            Loc.Load("gu", Source("Localization/gu.json"));
            Loc.SetLanguage("en");
            try
            {
                Assert.AreEqual("2 Dec 2026, 17:22", SparksText.ShortDate(new DateTime(2026, 12, 2, 17, 22, 0, DateTimeKind.Local)));
                Assert.AreEqual("5 May 2026, 09:05", SparksText.ShortDate(new DateTime(2026, 5, 5, 9, 5, 0, DateTimeKind.Local)));
                Assert.AreEqual("", SparksText.ShortDate((DateTime?)null));
                Assert.AreEqual("", SparksText.ShortDate("not a date"));
                Loc.SetLanguage("gu");
                StringAssert.Contains(LocFile("gu")["month_short.12"], SparksText.ShortDate(new DateTime(2026, 12, 2, 17, 22, 0)));
            }
            finally { Loc.SetLanguage("en"); }
            var en = LocFile("en");
            var gu = LocFile("gu");
            foreach (var key in SparksText.ShortMonthKeys)
            {
                Assert.IsTrue(en.ContainsKey(key) && gu.ContainsKey(key), key);
                Assert.LessOrEqual(en[key].Length, 3, "English: three letters");
            }
        }
    }
}
