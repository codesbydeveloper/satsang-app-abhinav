using System.IO;
using System.Linq;
using NUnit.Framework;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// The back arrow never floats over scrolled content (18 Nov 2026, Explore info): screens without a navy header that
    /// scroll get the arrow in its own row at the top of the scrolling content (it scrolls away with it); in a navy header
    /// it already scrolls with the header; only a screen that does not scroll keeps it fixed at the top-left.
    /// </summary>
    public class BackArrowScroll18NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");

        [TestCase("ExploreInfo")]
        [TestCase("ExploreSetup")]
        [TestCase("Mode")]
        [TestCase("Language")]
        public void NoHeader_Scrolls_ArrowRowInsideTheScrollContent(string screen)
        {
            var root = Resources.Load<VisualTreeAsset>("Screens/" + screen).Instantiate();
            Assert.IsNull(root.Q(className: "brand-header"), screen + ": no navy header");
            BackArrow.AttachTo(root, () => { });
            var scroll = root.Q<ScrollView>();
            var arrow = root.Q<Button>(className: BackArrow.ArrowClass);
            Assert.IsNotNull(arrow);
            Assert.AreSame(scroll, arrow.GetFirstAncestorOfType<ScrollView>(), "scrolls with the content");
            var row = scroll.contentContainer[0];
            Assert.IsTrue(row.ClassListContains(BackArrow.RowClass), "its own row, first in the content");
            Assert.AreSame(row, arrow.parent);
            Assert.IsTrue(root.ClassListContains(BackArrow.ScrollsClass));
            Assert.IsFalse(root.ClassListContains(BackArrow.ScreenClass), "not the fixed variant");
        }

        [Test]
        public void HeaderScreens_ArrowInTheHeader_NoScrollScreens_Fixed()
        {
            var withHeader = new VisualElement();
            var scroll = new ScrollView();
            var header = new VisualElement();
            header.AddToClassList("brand-header");
            scroll.Add(header);
            withHeader.Add(scroll);
            BackArrow.AttachTo(withHeader, () => { });
            Assert.AreSame(header, withHeader.Q<Button>(className: BackArrow.ArrowClass).parent, "in the header: scrolls with it");
            Assert.IsNull(withHeader.Q(className: BackArrow.RowClass));

            var still = new VisualElement();
            BackArrow.AttachTo(still, () => { });
            Assert.IsTrue(still.ClassListContains(BackArrow.ScreenClass), "nothing scrolls: fixed, the content below it");
            Assert.AreSame(still, still.Q<Button>(className: BackArrow.ArrowClass).parent);
        }

        [Test]
        public void Theme_RowKeepsTheWholeTapArea()
        {
            var theme = File.ReadAllText(Path.Combine(Project, "UI/Styles/Theme.uss"));
            var row = System.Text.RegularExpressions.Regex.Match(theme, @"\n\.back-arrow-row \{([^}]*)\}").Groups[1].Value;
            StringAssert.Contains("height: 48px", row, "room for the 44 dp arrow");
            StringAssert.DoesNotContain("margin-bottom: -", row, "nothing overlaps the arrow");
            StringAssert.Contains(".screen--back-scrolls .screen__content", theme);
        }
    }
}
