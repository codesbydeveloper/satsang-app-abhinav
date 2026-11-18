using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// The avatar picker looks the same everywhere (18 Nov 2026; reference "AVATARS REFERNCE"): in Explore setup (a navy,
    /// festive screen) it is the same cream panel with a soft shadow as in Sign Up and Add child, not a navy card.
    /// </summary>
    public class ExploreAvatarPanel18NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        [TestCase("ExploreSetup")]
        [TestCase("ProfileSetup")]
        [TestCase("AddChild")]
        public void SamePanelMarkup_SamePicker(string screen)
        {
            StringAssert.IsMatch(@"class=""card profile-setup__avatars avatar-card"">\s*<ui:VisualElement name=""avatar-grid""",
                Source($"UI/Resources/Screens/{screen}.uxml"));
            StringAssert.Contains("new AvatarPicker(Q<VisualElement>(\"avatar-grid\"))", Source($"Scripts/UI/Screens/{screen}Screen.cs"));
        }

        [Test]
        public void OnNavyAndFestive_CreamPanel_NotANavyCard()
        {
            var theme = Source("UI/Styles/Theme.uss");
            var rule = Regex.Match(theme, @"\n\.screen--navy \.card\.avatar-card,\s*\n\.screen--festive\.screen--navy \.card\.avatar-card \{([^}]*)\}").Groups[1].Value;
            StringAssert.Contains("background-color: var(--color-cream)", rule, "beats .screen--navy .card and the festive card rule");
            Assert.Greater(theme.LastIndexOf(".screen--festive.screen--navy .card.avatar-card"), theme.LastIndexOf(".screen--festive.screen--navy .card {"),
                "after the festive card rule");
        }

        [Test]
        public void OnNavy_TheAvatarPanelKeepsItsSoftShadow_OtherNavyCardsDoNot()
        {
            var root = new VisualElement();
            root.AddToClassList("screen--navy");
            var panel = new VisualElement();
            panel.AddToClassList("card");
            panel.AddToClassList(Decorations.AvatarCardClass);
            var other = new VisualElement();
            other.AddToClassList("card");
            root.Add(panel);
            root.Add(other);
            Decorations.Apply(root);
            Assert.IsNotNull(panel.Q<ShadowLayer>(), "soft shadow like Sign Up");
            Assert.IsNull(other.Q<ShadowLayer>(), "other navy cards: unchanged");
        }
    }
}
