using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// The official Spark logo everywhere (client, 19 Nov 2026: "On the delete confirmation page, the spark symbol is not
    /// the official one"). Slots without their own PNG or drawing (the "Your account has been deleted" mark, Coming soon,
    /// any new key) show the official logo image centred on a soft circle, never the drawn four-point star; every
    /// <c>spark</c> slot already loads the logo; the drawn star is left only as the stand-in for a missing logo.png /
    /// mascot.png (both are in the project).
    /// </summary>
    public class OfficialSpark19NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        [TestCase("farewell")]
        [TestCase("comingsoon")]
        public void PlaceholderCircle_ShowsTheOfficialLogoImage(string key)
        {
            Assert.IsNull(Resources.Load<Texture2D>(ArtLibrary.ResourcesFolder + "/" + key), key + ": no PNG yet, so the placeholder is used");
            Assert.IsTrue(PlaceholderArt.ShowsLogo(key));

            var slot = new ArtElement(key, 104f);
            var logo = slot.Q(className: ArtLibrary.LogoInCircleClass);
            Assert.IsNotNull(logo, "the official logo sits on the circle");
            Assert.IsTrue(logo.ClassListContains("art--" + ArtLibrary.LogoKey), "the logo slot (logo.png and its sharp copies)");
            Assert.IsNotNull(logo.style.backgroundImage.value.texture, "the official logo image is loaded, not drawn");
            Assert.AreEqual(PickingMode.Ignore, logo.pickingMode);
        }

        [Test]
        public void OwnDrawings_NeverGetALogo_AndEveryAppSlotIsCovered()
        {
            foreach (var key in PlaceholderArt.OwnDrawing)
                Assert.IsFalse(PlaceholderArt.ShowsLogo(key), key);
            var code = Source("Scripts/UI/Art/PlaceholderArt.cs");
            foreach (var key in PlaceholderArt.OwnDrawing)
                StringAssert.Contains("case \"" + key + "\":", code, key + " has its own drawing");
        }

        [Test]
        public void DrawnStar_OnlyAsTheStandInForAMissingLogoOrMascot()
        {
            var code = Source("Scripts/UI/Art/PlaceholderArt.cs");
            var calls = Regex.Matches(code, @"case ""([^""]+)"":[^\n]*\n\s*Spark\(p,").Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
            CollectionAssert.AreEquivalent(new[] { "logo", "mascot" }, calls, "the drawn star only stands in for a missing PNG");
            Assert.AreEqual(2, Regex.Matches(code, @"\bSpark\(p,").Count, "no other drawn star");
            foreach (var png in new[] { "logo", "mascot" })
                Assert.IsNotNull(Resources.Load<Texture2D>(ArtLibrary.ResourcesFolder + "/" + png), png + ".png is in the project: the stand-in never shows");

            var farewell = Regex.Match(code, @"case ""farewell"":[\s\S]*?break;").Value;
            StringAssert.DoesNotContain("Spark(", farewell, "account deleted: the circle only, the logo image on it");
            StringAssert.Contains("if (PlaceholderArt.ShowsLogo(key)) AddLogo(el);", Source("Scripts/UI/Art/ArtLibrary.cs"));
        }

        [Test]
        public void Logo_CentredInTheCircle_AspectKept_WithPadding()
        {
            var theme = Source("UI/Styles/Theme.uss");
            var rule = Regex.Match(theme, @"\n\.art > \.art\.art__logo\s*\{([^}]*)\}").Groups[1].Value;
            StringAssert.Contains("position: absolute", rule);
            foreach (var side in new[] { "left", "top", "right", "bottom" })
                StringAssert.Contains(side + ": 17%", rule, "equal padding on every side: centred");
            StringAssert.Contains("background-size: contain", Regex.Match(theme, @"\n\.art\s*\{([^}]*)\}").Groups[1].Value, "aspect ratio kept");
        }

        [Test]
        public void EverySparkSlot_IsTheOfficialArt()
        {
            StringAssert.Contains("if (key == SparkKey) key = LogoKey;", Source("Scripts/UI/Art/ArtLibrary.cs"), "chips, loader, busy badge, sparkles");
            Assert.AreEqual("client/spark_white_clear", ArtLibrary.SparkWhiteResource, "the client's white Spark on navy / orange");
            Assert.IsNotNull(Resources.Load<Texture2D>(ArtLibrary.ResourcesFolder + "/" + ArtLibrary.SparkWhiteResource));
        }
    }
}
