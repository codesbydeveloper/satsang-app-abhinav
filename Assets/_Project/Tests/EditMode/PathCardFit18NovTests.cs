using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Two fixes from the Unity test video (18 Nov 2026): path card line 3 on one line (slightly smaller) or broken only
    /// at a "•" (en + gu), the glowing lines below the text, the lotus halo never cut off; and Settings → "Open Parent
    /// area" in full brand orange at normal opacity, like "Forgot password?".
    /// </summary>
    public class PathCardFit18NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static string Rule(string uss, string selector) =>
            Regex.Match(uss, @"(^|\n)" + Regex.Escape(selector) + @"(,[^{]*)?\s*\{([^}]*)\}").Groups[3].Value;

        const char Nb = PathLine3.NoBreakSpace;

        [TestCase("Games • Puzzles • Quizzes & More")]
        [TestCase("Sabhas • Games • Puzzles & More")]
        [TestCase("રમતો • પઝલ • ક્વિઝ અને વધુ")]
        [TestCase("સભાઓ • રમતો • પઝલ અને વધુ")]
        public void Line3_BreaksOnlyAfterABullet_ItemsWhole(string text)
        {
            var normalized = PathLine3.Normalize(text);
            Assert.AreEqual(text, normalized.Replace(Nb, ' '), "looks the same");
            Assert.AreEqual(normalized, PathLine3.Normalize(normalized), "idempotent");
            var pieces = PathLine3.Pieces(normalized);
            Assert.AreEqual(3, pieces.Length, "the only break opportunities are after the bullets");
            for (int i = 0; i < pieces.Length - 1; i++)
                StringAssert.EndsWith(Nb + "•", pieces[i], "the bullet stays with its item");
            StringAssert.DoesNotContain("•", pieces[pieces.Length - 1]);
        }

        [Test]
        public void Line3_Normalize_CollapsesSpaces_LeavesOtherTextAlone()
        {
            Assert.AreEqual("A" + Nb + "B" + Nb + "• C", PathLine3.Normalize("A  B •C"));
            Assert.AreEqual("No bullets here", PathLine3.Normalize("No bullets here"));
            Assert.IsNull(PathLine3.Normalize(null));
        }

        [Test]
        public void Line3_OneLineIfAlmostFits_ElseWrapsAtBaseSize()
        {
            Assert.AreEqual(13f, PathLine3.Size(13f, 200f, 90f, 210f), "fits: unchanged");
            float smaller = PathLine3.Size(13f, 230f, 90f, 210f);
            Assert.Less(smaller, 13f, "slightly smaller");
            Assert.GreaterOrEqual(smaller, 13f * PathLine3.MinOneLineScale, "never much smaller");
            Assert.LessOrEqual(230f * smaller / 13f, 210f, "and then on one line");
            Assert.AreEqual(13f, PathLine3.Size(13f, 400f, 120f, 210f), "far too long: wraps at the bullets, full size");
            Assert.Less(PathLine3.Size(13f, 400f, 260f, 210f), 13f, "an item wider than the card shrinks (like TextFit)");
        }

        [Test]
        public void Line3_FitsItself_NotTextFit()
        {
            StringAssert.Contains("root.Query<Label>(className: PathLine3.ClassName).ForEach(PathLine3.Attach);", Source("Scripts/UI/Art/PathArt.cs"));
            StringAssert.Contains("if (t.ClassListContains(OptOutClass)) return;", Source("Scripts/UI/Art/Decorations.cs"));
            var label = new Label("Games • Puzzles • Quizzes & More");
            label.AddToClassList(PathLine3.ClassName);
            PathLine3.Attach(label);
            Assert.IsTrue(label.ClassListContains(TextFit.OptOutClass));
            var line3 = Rule(Source("UI/Styles/Theme.uss"), ".path-list .path-card__line3");
            StringAssert.Contains("font-size: 13px", line3, "slightly smaller than --font-small (14)");
        }

        [Test]
        public void Waves_BelowTheText_HaloInsideItsBox()
        {
            var card = Rule(Source("UI/Styles/Theme.uss"), ".path-list > .unity-button.choice-card.path-card");
            var padding = Regex.Match(card, @"padding:\s*\S+\s+\S+\s+(\d+)px\s+(\d+)px;");
            Assert.IsTrue(padding.Success, "padding: top right bottom left");
            Assert.GreaterOrEqual(float.Parse(padding.Groups[1].Value), PathCardWaves.BandHeight, "bottom padding keeps the lines below the text");
            Assert.GreaterOrEqual(float.Parse(padding.Groups[2].Value), 12f, "room on the left for the halo");
            Assert.Less(PathIcon.HaloRadius, 0.5f, "the halo never reaches the icon box edge");
            var code = Source("Scripts/UI/Art/PathArt.cs");
            foreach (Match m in Regex.Matches(code, @"Wave\((\d+)f, (\d+)f, (\d+)f, (\d+)f,"))
                for (int g = 1; g <= 4; g++)
                    Assert.LessOrEqual(float.Parse(m.Groups[g].Value) + 3f, PathCardWaves.BandHeight, "every line (with its glow) in the bottom band");
        }

        [Test]
        public void Settings_OpenParentArea_FullOrange_NormalOpacity_Tappable()
        {
            var uss = Source("UI/Resources/Screens/Settings.uss");
            var rule = Rule(uss, ".settings__note > .unity-button.btn.settings__link");
            StringAssert.Contains("color: var(--color-primary)", rule, "full brand orange, like Forgot password?");
            StringAssert.Contains("opacity: 1", rule);
            StringAssert.Contains("min-height: 44px", rule, "44 dp tap height");
            StringAssert.Contains(".settings__note > .unity-button.btn.settings__link:focus", uss, "no faded focus state");
            StringAssert.Contains("OnClick(\"child-language-link\", OpenParentArea)", Source("Scripts/UI/Screens/SettingsScreen.cs"));
        }
    }
}
