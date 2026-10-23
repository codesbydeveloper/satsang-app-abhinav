using System.Linq;
using NUnit.Framework;
using SatsangSpark.DevTools;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.TextCore.Text;

namespace SatsangSpark.Tests
{
    public class GujaratiTextTests
    {
        [Test]
        public void SampleLines_UseExpectedCodePoints()
        {
            // ક + ્ + ષ  and  જ + ્ + ઞ : conjuncts are typed with the virama, not as precomposed glyphs.
            StringAssert.StartsWith("ક્ષ", GujaratiTextTest.SampleLines[0]);
            StringAssert.Contains("જ્ઞ", GujaratiTextTest.SampleLines[0]);
            Assert.AreEqual("સ્વામિનારાયણ", GujaratiTextTest.SampleLines[1]);
            Assert.AreEqual(8, GujaratiTextTest.SampleLines.Length);
        }

        [Test]
        public void SampleLines_ContainNoReplacementOrControlCharacters()
        {
            foreach (var line in GujaratiTextTest.SampleLines)
                Assert.IsFalse(line.Any(c => c == '�' || (char.IsControl(c) && c != '\n')), line);
        }

        [Test]
        public void SafeArea_NoCutout_GivesZeroInsets()
        {
            var i = SafeArea.ComputeInsets(new Rect(0, 0, 1080, 2400), new Vector2(1080, 2400), new Vector2(1080, 2400));
            Assert.AreEqual(0, i.Left); Assert.AreEqual(0, i.Top); Assert.AreEqual(0, i.Right); Assert.AreEqual(0, i.Bottom);
        }

        [Test]
        public void SafeArea_NotchAndGestureBar_ConvertToPanelUnits()
        {
            // 1080x2400 phone, 100px notch at the top, 50px gesture bar at the bottom; panel is half the pixel size.
            var safe = new Rect(0, 50, 1080, 2400 - 50 - 100);
            var i = SafeArea.ComputeInsets(safe, new Vector2(1080, 2400), new Vector2(540, 1200));
            Assert.AreEqual(50, i.Top, 0.001f);
            Assert.AreEqual(25, i.Bottom, 0.001f);
            Assert.AreEqual(0, i.Left, 0.001f);
            Assert.AreEqual(0, i.Right, 0.001f);
        }

        [Test]
        public void SafeArea_LandscapeCutoutOnLeft()
        {
            var safe = new Rect(120, 0, 2400 - 120, 1080);
            var i = SafeArea.ComputeInsets(safe, new Vector2(2400, 1080), new Vector2(2400, 1080));
            Assert.AreEqual(120, i.Left, 0.001f);
            Assert.AreEqual(0, i.Right, 0.001f);
        }

        [Test]
        public void SafeArea_ZeroScreen_DoesNotDivideByZero()
        {
            var i = SafeArea.ComputeInsets(new Rect(0, 0, 0, 0), Vector2.zero, new Vector2(100, 100));
            Assert.AreEqual(0, i.Top);
        }

#if UNITY_EDITOR
        [TestCase("NotoSansGujarati-Regular SDF")]
        [TestCase("NotoSansGujarati-Bold SDF")]
        public void GujaratiFontAsset_HasEveryGujaratiCharacterInSamples(string assetName)
        {
            var font = UnityEditor.AssetDatabase.LoadAssetAtPath<FontAsset>($"Assets/_Project/Fonts/{assetName}.asset");
            if (font == null) Assert.Ignore("Run Satsang Spark > Dev > Build Gujarati Test Scene first.");

            var gujarati = GujaratiTextTest.SampleLines.SelectMany(l => l).Where(c => c >= '઀' && c <= '૿').Distinct();
            var missing = gujarati.Where(c => !font.HasCharacter(c, false, true)).ToArray();
            Assert.IsEmpty(missing, "Missing: " + string.Join(" ", missing.Select(c => $"U+{(int)c:X4}")));
        }
#endif
    }
}
