using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SatsangSpark.UI;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// The lotus divider under "Your profile is ready…" (client, 19 Nov 2026, checked at 18:9): a long slanted thin line
    /// on the left went up into the lotus. Cause: the lotus petals were closed with ClosePath() after the path had already
    /// returned to its start point; that zero-length edge made Painter2D draw a long spike. Now the divider is ONLY the small
    /// filled lotus, centred, with one straight 24 dp line on each side (equal length, equal gap, same y), drawn by one
    /// mirrored function.
    /// </summary>
    public class CongratsDivider19NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static string Body(string code, string signature) =>
            Regex.Match(code, Regex.Escape(signature) + @"\s*\{([\s\S]*?)\n        \}").Groups[1].Value;

        [TestCase(70f, 14f, 20f)]
        [TestCase(70f, 15f, 17.5f)]
        [TestCase(206f, 9f, 30f)]
        public void LeftAndRight_Mirrored_SameLength_SameY(float cx, float y, float height)
        {
            CongratsArt.DividerSegment(cx, y, height, -1, out Vector2 leftInner, out Vector2 leftOuter);
            CongratsArt.DividerSegment(cx, y, height, +1, out Vector2 rightInner, out Vector2 rightOuter);

            Assert.AreEqual(Vector2.Distance(leftInner, leftOuter), Vector2.Distance(rightInner, rightOuter), 0.0001f, "same length");
            Assert.AreEqual(CongratsArt.DividerLine, Vector2.Distance(rightInner, rightOuter), 0.0001f, "24 dp each");
            Assert.AreEqual(24f, CongratsArt.DividerLine);
            foreach (var point in new[] { leftInner, leftOuter, rightInner, rightOuter })
                Assert.AreEqual(y, point.y, 0.0001f, "straight, horizontal, the same y on both sides");
            Assert.AreEqual(cx - leftInner.x, rightInner.x - cx, 0.0001f, "the same gap from the lotus");
            Assert.AreEqual(cx - leftOuter.x, rightOuter.x - cx, 0.0001f, "mirrored outer ends");
            Assert.Less(leftOuter.x, leftInner.x, "the left line goes left only");
            Assert.Greater(rightOuter.x, rightInner.x, "the right line goes right only");
        }

        [Test]
        public void OnlyTheLotusAndTwoLines_NoStrayPath()
        {
            var code = Source("Scripts/UI/Art/CongratsArt.cs");
            var draw = Body(code, "static void DrawDivider(MeshGenerationContext mgc, Rect r)");
            Assert.IsNotEmpty(draw);
            StringAssert.Contains("DividerSegment(cx, y, r.height, side, out Vector2 inner, out Vector2 outer);", draw, "one mirrored function");
            Assert.AreEqual(1, Regex.Matches(draw, @"p\.LineTo\(").Count, "one line per side, nothing else");
            Assert.AreEqual(1, Regex.Matches(draw, @"p\.Stroke\(\);").Count);
            Assert.AreEqual(1, Regex.Matches(draw, @"\bLotus\(").Count, "the lotus once, centred");
            StringAssert.Contains("Lotus(p, new Vector2(cx,", draw, "on the centre line");
            StringAssert.DoesNotContain("Fill()", draw, "no diamonds or wedges");
            StringAssert.DoesNotContain("ClosePath", draw);
            StringAssert.DoesNotContain("r.width", draw, "the lines never depend on the box width");
        }

        [Test]
        public void Lotus_NoZeroLengthClosingEdge_PetalsMirrored()
        {
            var code = Source("Scripts/UI/Art/CongratsArt.cs");
            var lotus = Body(code, "public static void Lotus(Painter2D p, Vector2 b, float s, Color fill, Color edge)");
            Assert.IsNotEmpty(lotus);
            StringAssert.DoesNotContain("ClosePath", lotus, "each petal already ends on its start point");
            StringAssert.Contains("if (edge.a <= 0f) continue;", lotus, "fill only for the divider");
            StringAssert.Contains("LineJoin.Round", lotus, "no miter spikes where an outline is drawn");
            StringAssert.DoesNotContain("ClosePath", Body(code, "public static void Sparkle(Painter2D p, Vector2 c, float r, Color color)"),
                "the sparkle also ends on its start point");

            var angles = Regex.Match(lotus, @"float\[\] angles = \{([^}]*)\}").Groups[1].Value.Split(',');
            Assert.AreEqual(5, angles.Length);
            float A(int i) => float.Parse(angles[i].Trim().TrimEnd('f'));
            Assert.AreEqual(-180f, A(0) + A(1), 0.001f, "outer petals mirrored around straight up (−90°)");
            Assert.AreEqual(-180f, A(2) + A(3), 0.001f, "inner petals mirrored");
            Assert.AreEqual(-90f, A(4), 0.001f, "the middle petal points straight up");
        }
    }
}
