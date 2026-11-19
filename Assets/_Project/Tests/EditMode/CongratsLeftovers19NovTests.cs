using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SatsangSpark.UI;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Congratulations page, the last two leftovers (client, 19 Nov 2026): (1) no thin line in front of the mascot: the
    /// orbit swoosh showed through the transparent gaps around the arms and waist even though it was drawn behind, so it
    /// is gone; (2) the lotus divider under the subtitle is exactly mirrored and centred on the screen, not on the text.
    /// </summary>
    public class CongratsLeftovers19NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static string Body(string code, string signature) =>
            Regex.Match(code, Regex.Escape(signature) + @"\s*\{([\s\S]*?)\n        \}").Groups[1].Value;

        // ---- 1) No swoosh ----

        [Test]
        public void Stage_NoOrbitSwoosh_OnlyTheHaloRing()
        {
            var code = Source("Scripts/UI/Art/CongratsArt.cs");
            foreach (var name in new[] { "SwooshCentre", "SwooshRx", "SwooshRy", "SwooshFrom", "SwooshTo", "SwooshDrawn" })
                StringAssert.DoesNotContain(name, code, name + ": the swoosh is removed");
            var stage = Body(code, "static void DrawStage(MeshGenerationContext mgc, Rect r)");
            Assert.IsNotEmpty(stage);
            Assert.AreEqual(2, Regex.Matches(stage, @"\bArc\(p, s\.MascotCentre, s\.RingRadius").Count, "the halo ring (soft + bright stroke)");
            Assert.AreEqual(2, Regex.Matches(stage, @"\bArc\(").Count, "no other arc crosses the mascot");
        }

        // ---- 2) The divider: mirrored, centred on the screen ----

        [TestCase(20f)]
        [TestCase(17.5f)]
        [TestCase(30f)]
        public void Divider_ExactlyMirrored_AroundAWholePixelCentre(float height)
        {
            float cx = Mathf.Round(70.4f);
            CongratsArt.DividerLineX(cx, height, -1, out float leftInner, out float leftOuter);
            CongratsArt.DividerLineX(cx, height, +1, out float rightInner, out float rightOuter);
            Assert.AreEqual(cx - leftOuter, rightOuter - cx, 0.0001f, "both sides reach exactly as far");
            Assert.AreEqual(leftInner - leftOuter, rightOuter - rightInner, 0.0001f, "equal line lengths");
            StringAssert.Contains("cx = Mathf.Round(r.center.x)",
                Body(Source("Scripts/UI/Art/CongratsArt.cs"), "static void DrawDivider(MeshGenerationContext mgc, Rect r)"),
                "a whole-pixel centre: both sides anti-alias alike");
        }

        [TestCase(200f, 206f, 6f)]      // the column sits a little left: move right
        [TestCase(210f, 206f, -4f)]     // a little right: move left
        [TestCase(206f, 206f, 0f)]      // already centred
        [TestCase(205.3f, 206f, 1f)]    // whole pixels only
        public void Divider_MovesOntoTheScreenCentre(float element, float screen, float expected) =>
            Assert.AreEqual(expected, CongratsArt.ScreenCentreOffset(element, screen), 0.0001f);

        [Test]
        public void Divider_CentredOnTheScreen_NotOnTheText()
        {
            var code = Source("Scripts/UI/Art/CongratsArt.cs");
            var apply = Body(code, "public static void Apply(VisualElement root)");
            StringAssert.Contains("CentreOnScreen(e)", apply, "re-centred whenever its layout changes (rotation, tablets)");
            var centre = Body(code, "public static void CentreOnScreen(VisualElement e)");
            StringAssert.Contains("e.panel?.visualTree", centre, "measured against the whole screen");
            StringAssert.Contains("e.parent.worldBound.x + e.layout.center.x", centre, "its own translate never feeds back");
            StringAssert.Contains("new Translate(dx, 0f)", centre, "moved sideways only");
            StringAssert.Contains("align-self: center", Regex.Match(Source("UI/Resources/Screens/Congratulations.uss"),
                @"\n\.congrats__divider\s*\{([^}]*)\}").Groups[1].Value, "its own box, not stretched with the text");
        }
    }
}
