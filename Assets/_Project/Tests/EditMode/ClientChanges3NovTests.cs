using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Client changes of 3 Nov 2026: named avatars (a), the avatar grid (b), App vs Content language (c), the mascot
    /// Congratulations (d), Sign Up in 4 steps (e); texts in en + gu and nothing personal in logs (f).
    /// </summary>
    public class ClientChanges3NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(Source($"Localization/{lang}.json")).Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        // ---- (a) Avatars: 1–10 named animals, 11–16 people, names in en + gu ----

        [Test]
        public void Avatars_NamedById_AnimalsThenPeople()
        {
            Assert.AreEqual(16, AvatarImage.Keys.Length);
            Assert.AreEqual("shadow", AvatarImage.Keys[0]);
            Assert.AreEqual("coco", AvatarImage.Keys[9]);
            Assert.AreEqual("young_boy", AvatarImage.Keys[10]);
            Assert.AreEqual("lady", AvatarImage.Keys[15]);
            for (int id = 1; id <= 16; id++) Assert.AreEqual(id <= 10 ? "animal" : "human", AvatarImage.KindOf(id), id.ToString());
        }

        [Test]
        public void Avatars_EveryName_InEnglishAndGujarati()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            var expected = new[] { "Shadow", "Frosty", "Waddles", "Turbo", "Blaze", "Zippy", "Bamboo", "Ace", "Mango", "Coco",
                "Young Boy", "Young Man", "Gentleman", "Young Girl", "Young Woman", "Lady" };
            for (int id = 1; id <= 16; id++)
            {
                var key = AvatarImage.NameKey(id);
                Assert.AreEqual(expected[id - 1], en[key], key);
                Assert.IsTrue(gu.TryGetValue(key, out var g) && g.Any(c => c >= '઀' && c <= '૿'), key + ": Gujarati script");
            }
        }

        // ---- (b) Avatar grid: cream card, round picture + navy name pill, orange glow + check, Continue → ----

        static AvatarPicker Grid(out VisualElement grid)
        {
            grid = new VisualElement();
            var picker = new AvatarPicker(grid);
            picker.SetAvatars(Enumerable.Range(1, 16).Select(id => new AvatarView { id = id, kind = AvatarImage.KindOf(id) }).ToList());
            return picker;
        }

        [Test]
        public void AvatarGrid_EveryTile_PictureThenNamePill()
        {
            Loc.Load(Loc.English, Source("Localization/en.json"));
            Loc.SetLanguage(Loc.English);
            var picker = Grid(out var grid);
            var tiles = grid.Query<Button>(className: AvatarPicker.TileClass).ToList();
            Assert.AreEqual(16, tiles.Count);
            for (int i = 0; i < 16; i++)
            {
                var children = tiles[i].Children().ToList();
                Assert.IsTrue(children[0].ClassListContains(AvatarPicker.RingClass), "the round picture first");
                Assert.IsNotNull(children[0].Q<AvatarImage>());
                Assert.IsNotNull(children[0].Q(className: "avatar-tile__check"));
                var name = (Label)children[1];
                Assert.IsTrue(name.ClassListContains(AvatarPicker.NameClass), "then the name pill");
                Assert.AreEqual(Loc.Get(AvatarImage.NameKey(i + 1)), name.text);
            }
            Assert.AreEqual("Shadow", picker.NameShown(1));
            Assert.AreEqual("Lady", picker.NameShown(16));
            Assert.AreEqual(4, AvatarPicker.Columns(340), "4 per row on phones");
        }

        [Test]
        public void AvatarGrid_Selection_OrangeRingGlowAndCheck_InUss()
        {
            var theme = Source("UI/Styles/Theme.uss");
            StringAssert.Contains("--color-cream: #FFF6E5", theme);
            StringAssert.Contains("background-color: var(--color-cream)", Rule(theme, ".card.avatar-card"));
            var pill = Rule(theme, ".avatar-tile__name");
            StringAssert.Contains("background-color: var(--color-navy)", pill);
            StringAssert.Contains("color: var(--color-on-navy)", pill);
            StringAssert.Contains("border-color: var(--color-gold)", Rule(theme, ".avatar-tile--selected .avatar-tile__ring"));
            StringAssert.Contains("opacity: 1", Rule(theme, ".avatar-tile--selected .avatar-tile__check"));
            StringAssert.Contains("opacity: 1", Rule(theme, ".avatar-tile--selected .avatar-tile__ring > .shadow-layer--glow"));

            var picker = Grid(out var grid);
            picker.Select(5);
            Assert.AreEqual(1, grid.Query(className: AvatarPicker.SelectedClass).ToList().Count);
            Assert.IsTrue(picker.IsSelected(5));
        }

        [TestCase("ProfileSetup")]
        [TestCase("ExploreSetup")]
        [TestCase("AddChild")]
        [TestCase("EditChild")]
        public void AvatarGrid_SameCreamCard_OnEveryScreen(string screen)
        {
            var uxml = Source($"UI/Resources/Screens/{screen}.uxml");
            StringAssert.IsMatch(@"class=""card [^""]*avatar-card[^""]*"">\s*<ui:VisualElement name=""avatar-grid""", uxml);
        }

        [Test]
        public void ContinueArrow_DrawnRightOfTheCentredLabel()
        {
            CollectionAssert.Contains(ArtLibrary.Keys, "arrow");
            // content 300 wide from x = 24, label 80 wide → label ends at 24 + 190 = 214, arrow 8 dp later
            Assert.AreEqual(24 + 190 + ButtonArrow.Gap, ButtonArrow.ArrowLeft(24, 300, 80), 0.01f);
            Assert.AreEqual(24 + 300 + ButtonArrow.Gap, ButtonArrow.ArrowLeft(24, 300, 999), 0.01f, "a too-wide label is clamped");
            var button = new Button { text = "Continue" };
            button.AddToClassList("btn");
            button.AddToClassList(ButtonArrow.ClassName);
            ButtonArrow.Attach(button);
            ButtonArrow.Attach(button);
            Assert.AreEqual(1, button.Query(className: ButtonArrow.ArrowClass).ToList().Count, "attached once");
            Assert.AreEqual("Continue", button.text, "the label stays a normal localized text");
            StringAssert.Contains("btn--arrow", Source("UI/Resources/Screens/ExploreSetup.uxml"));
        }

        /// <summary>The body of the USS rule that starts with <paramref name="selector"/> (possibly one of a selector list).</summary>
        static string Rule(string uss, string selector) =>
            Regex.Match(uss, @"(^|\n)" + Regex.Escape(selector) + @"(,[^{]*)?\s*\{([^}]*)\}").Groups[3].Value;
    }
}
