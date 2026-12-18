using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// The Shringar (Dress Up) first page with the client's pictures (14 Dec 2026): the plum background covers the page
    /// (fixed, centred), the top bar and the title stay (light text on soft dark bands), each idol is ONE square picture
    /// card (two side by side, about 46 % of the screen width each since 16 Dec 2026; the whole card opens it, no text / button / placeholder figure of ours), the
    /// four future sections (Backgrounds removed by the client, 15 Dec 2026) are picture tiles in one row (no labels or lock icons of ours; a tap = "Coming soon"),
    /// the note and Previous Shangars restyled. Fits 360 × 640 and tall phones without scrolling (client, 16 Dec 2026).
    /// </summary>
    public class DressUpShringarArt14DecTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));
        static VisualElement Load(string path) => Resources.Load<VisualTreeAsset>(path).Instantiate();
        static string ArtDir => Path.Combine(Project, "UI/Resources");

        /// <summary>Every client picture of the page, as Resources paths (no file names written out here).</summary>
        static string[] Pictures() =>
            new[] { ShringarPage.Background, DressUpDesign.CardImage("thakorji"), DressUpDesign.CardImage("krishna") }
                .Concat(ShringarPage.SoonKeys.Select(ShringarPage.SoonImage)).ToArray();

        static string Rule(string uss, string selector)
        {
            int at = uss.IndexOf(selector + " {", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0, selector);
            return uss.Substring(at, uss.IndexOf('}', at) - at);
        }

        /// <summary>The last rule for the selector (a :active selector also ends the shared list of states before it).</summary>
        static string LastRule(string uss, string selector)
        {
            int at = uss.LastIndexOf(selector + " {", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0, selector);
            return uss.Substring(at, uss.IndexOf('}', at) - at);
        }

        static string Uss => Source("UI/Resources/Screens/DressUp.uss");

        [SetUp]
        public void LoadTexts()
        {
            Loc.Reset();
            foreach (var language in new[] { Loc.English, Loc.Gujarati })
                Loc.Load(language, Source("Localization/" + language + ".json"));
        }

        [TearDown]
        public void ForgetTexts() => Loc.Reset();

        // ---- Pictures and import ----

        [Test]
        public void SevenPictures_InTheDressUpArtFolder_WithMeta_ProjectNames()
        {
            var pictures = Pictures();
            Assert.AreEqual(7, pictures.Length);
            foreach (var p in pictures)
            {
                StringAssert.StartsWith(DressUpDesign.ArtFolder + "shringar_", p, "one folder, one prefix");
                Assert.IsTrue(File.Exists(Path.Combine(ArtDir, p + ".png")), p);
                Assert.IsTrue(File.Exists(Path.Combine(ArtDir, p + ".png.meta")), p + ": with its .meta");
                Assert.IsNotNull(Resources.Load<Texture2D>(p), p + ": loads as a 2D texture");
                var file = Path.GetFileNameWithoutExtension(p + ".png");
                Assert.IsTrue(Regex.IsMatch(file, "^[a-z0-9_]+$"), file + ": lower case, underscores, no spaces");
            }
            Assert.IsFalse(Directory.Exists(Path.Combine(ArtDir, "Art/Dress Up")), "the delivery folder with a space is gone");
        }

        [Test]
        public void Pictures_ImportLikeTheOtherClientArt()
        {
            foreach (var p in Pictures())
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath("Assets/_Project/UI/Resources/" + p + ".png");
                Assert.IsNotNull(importer, p);
                Assert.AreEqual(TextureImporterShape.Texture2D, importer.textureShape, p);
                Assert.IsTrue(importer.alphaIsTransparency, p);
                Assert.IsFalse(importer.isReadable, p + ": no Read/Write");
                Assert.IsFalse(importer.mipmapEnabled, p);
                Assert.AreEqual(TextureImporterCompression.CompressedHQ, importer.textureCompression, p + ": high quality");
                int max = p == ShringarPage.Background ? 2048 : 1024;
                Assert.AreEqual(max, importer.maxTextureSize, p);
            }
            Assert.AreEqual(2048, SatsangSpark.Editor.ArtImportSettings.ShringarBackgroundMaxSize);
            Assert.AreEqual(1024, SatsangSpark.Editor.ArtImportSettings.DressUpMaxSize);
        }

        // ---- Background, top bar, title ----

        [Test]
        public void Background_CoversThePage_FixedBehindTheScroll()
        {
            var page = Load("Screens/DressUp");
            var bg = page.Q<VisualElement>("page-bg");
            Assert.IsNotNull(bg);
            Assert.AreEqual(PickingMode.Ignore, bg.pickingMode, "never takes a tap");
            var scroll = page.Q<ScrollView>("scroll");
            Assert.AreSame(bg.parent, scroll.parent, "a sibling of the page's ScrollView: stays fixed while scrolling");
            Assert.Less(bg.parent.IndexOf(bg), bg.parent.IndexOf(scroll), "behind the page");

            var rule = Rule(Uss, ".shringar-bg");
            StringAssert.Contains("position: absolute;", rule);
            foreach (var side in new[] { "left: 0;", "top: 0;", "right: 0;", "bottom: 0;" }) StringAssert.Contains(side, rule);
            StringAssert.Contains("-unity-background-scale-mode: scale-and-crop;", rule, "cover, centred, never stretched: no stripes");

            var code = Source("Scripts/UI/Screens/DressUpScreen.cs");
            StringAssert.Contains("DressUpArt.Picture(ShringarPage.Background)", code);
            StringAssert.Contains("Root.AddToClassList(ScreenClass);", code);
            Assert.AreEqual("shringar-screen", DressUpScreen.ScreenClass);
        }

        [Test]
        public void TopBarAndTitle_Stay_LightTextOnSoftDarkBands()
        {
            var page = Load("Screens/DressUp");
            Assert.IsNotNull(page.Q<VisualElement>("top-bar"));
            Assert.IsNotNull(page.Q<Label>("sparks-balance"));
            Assert.IsNotNull(page.Q(className: "dressup-hero__title"));
            Assert.IsNotNull(page.Q(className: "dressup-hero__subtitle"));
            var uss = Uss;
            StringAssert.Contains("background-color: var(--color-shringar-band);", Rule(uss, ".shringar-screen .dressup-topbar"));
            // Since 18 Dec 2026 the title picture sits on the background itself; the subtitle keeps its own soft dark band.
            StringAssert.Contains("background-color: var(--color-transparent);", Rule(uss, ".shringar-screen .dressup-hero"));
            StringAssert.Contains("color: var(--color-shringar-title);", Rule(uss, ".shringar-screen .dressup-hero__title"));
            StringAssert.Contains("color: var(--color-shringar-gold);", Rule(uss, ".shringar-screen .dressup-hero__subtitle"));
            StringAssert.Contains("background-color: var(--color-shringar-band);", Rule(uss, ".shringar-screen .dressup-hero__subtitle"));
            StringAssert.Contains("color: var(--color-shringar-title);", Rule(uss, ".shringar-screen .dressup-topbar__app"));
            StringAssert.Contains("color: var(--color-shringar-title);", Rule(uss, ".shringar-screen .unity-button.back-arrow"), "light back arrow");
            var theme = Source("UI/Styles/Theme.uss");
            foreach (var v in new[] { "bg", "band", "panel", "panel-pressed", "edge", "title", "gold" })
                StringAssert.Contains("--color-shringar-" + v + ":", theme, v);
        }

        // ---- Idol cards ----

        [Test]
        public void CardPictures_OnePerIdol_KeyedByTheServerKey()
        {
            Assert.AreEqual(ShringarPage.CardPrefix + "thakorji", DressUpDesign.CardImage("thakorji"));
            Assert.AreEqual(ShringarPage.CardPrefix + "krishna", DressUpDesign.CardImage("KRISHNA"), "case does not matter");
            Assert.IsNull(Resources.Load<Texture2D>(DressUpDesign.CardImage("radha")), "an idol added later: the drawn card");
        }

        [Test]
        public void PictureCard_IsOnlyThePicture_WholeCardIsTheTapArea()
        {
            var picture = Resources.Load<Texture2D>(DressUpDesign.CardImage("thakorji"));
            Assert.IsNotNull(picture);
            bool opened = false;
            var card = DressUpScreen.PictureCard("thakorji", "Thakorji Shangar", picture, 306f, () => opened = true);
            Assert.IsInstanceOf<Button>(card, "the whole card is one button");
            Assert.AreEqual("idol-thakorji", card.name);
            Assert.IsTrue(card.ClassListContains(DressUpScreen.PictureCardClass));
            Assert.AreEqual(0, card.childCount, "no text, button or placeholder figure of ours: the title and Open are in the picture");
            Assert.AreEqual("", card.text);
            Assert.AreSame(picture, card.style.backgroundImage.value.texture);
            Assert.AreEqual(306f, card.style.width.value.value, 0.01f);
            Assert.AreEqual(card.style.width.value.value, card.style.height.value.value, 0.01f, "square");
            Assert.AreEqual("Thakorji Shangar", card.tooltip);
            Assert.IsFalse(opened);

            var code = Source("Scripts/UI/Screens/DressUpScreen.cs");
            StringAssert.Contains("if (picture != null)\n                return PictureCard(", code.Replace("\r\n", "\n"));
            StringAssert.Contains("() => App.Screens.Push(new DressingScreen(ProfileId, key)));", code, "a tap opens that Shangar");
            StringAssert.Contains("if (open != null) card.clicked += open;", code);
        }

        [Test]
        public void PictureCard_PressEffect_NoFrameOfOurOwn()
        {
            var uss = Uss;
            var rule = LastRule(uss, ".unity-button.shringar-card:active");
            StringAssert.Contains("scale: var(--motion-press-scale) var(--motion-press-scale);", rule, "small press effect");
            int at = uss.IndexOf(".unity-button.shringar-card,", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0);
            var normal = uss.Substring(at, uss.IndexOf('}', at) - at);
            StringAssert.Contains("border-width: 0;", normal);
            StringAssert.Contains("background-color: var(--color-transparent);", normal);
            StringAssert.Contains("-unity-background-scale-mode: scale-to-fit;", normal, "the square picture is never cropped or stretched");
            StringAssert.Contains("transition-property: scale;", normal);
            var cards = Rule(uss, ".shringar-cards");
            StringAssert.Contains("flex-direction: row;", cards, "side by side");
            StringAssert.Contains("justify-content: space-around;", cards, "centred");
        }

        [TestCase(360f, 344f, 165f)]    // 360 × 640 / 360 × 800: the page padding leaves 344
        [TestCase(393f, 377f, 180f)]
        [TestCase(412f, 396f, 189f)]
        [TestCase(600f, 504f, 249f)]    // tablet: half of its column
        [TestCase(1000f, 504f, 249f)]   // landscape
        [TestCase(300f, 240f, 117f)]    // a very narrow window: never wider than half its column
        public void CardSize_About46PercentOfTheScreen_TwoFitTheColumn(float screen, float column, float expected)
        {
            float size = ShringarPage.CardSize(screen, column);
            Assert.AreEqual(expected, size, 0.01f);
            Assert.LessOrEqual(2f * size + ShringarPage.CardGap, column, "two side by side");
            Assert.LessOrEqual(size, ShringarPage.CardMax);
            Assert.AreEqual(0f, ShringarPage.CardSize(0f, column), "before the first layout: nothing applied");
        }

        [Test]
        public void CardSize_AppliedOnlyWhenItChanges_NoLayoutLoop()
        {
            var code = Source("Scripts/UI/Screens/DressUpScreen.cs");
            StringAssert.Contains("Math.Abs(size - cardSize) <= ShringarPage.ResizeTolerance) return;", code);
            StringAssert.Contains("idolGrid.RegisterCallback<GeometryChangedEvent>(_ => SizeCards());", code);
            Assert.AreEqual(165f, ShringarPage.CardSize(360f, 344f), "the USS default before the first layout");
            var uss = Uss;
            int at = uss.IndexOf(".unity-button.shringar-card,", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0);
            var normal = uss.Substring(at, uss.IndexOf('}', at) - at);
            StringAssert.Contains("width: 165px;", normal);
            StringAssert.Contains("height: 165px;", normal);
        }

        // ---- Coming soon tiles ----

        [Test]
        public void FourSoonTiles_OneRow_InOrder_NoBackgrounds()
        {
            CollectionAssert.AreEqual(new[] { "shorts", "abhishek", "dhyan", "aarti" }, ShringarPage.SoonKeys);
            var page = Load("Screens/DressUp");
            var row = page.Q<VisualElement>("soon-row");
            Assert.IsNotNull(row);
            Assert.IsNotInstanceOf<ScrollView>(row, "all four are visible: nothing scrolls (16 Dec 2026)");
            var tiles = row.Query<Button>(className: "shringar-soon").ToList();
            Assert.AreEqual(4, tiles.Count);
            Assert.IsNull(page.Q(ShringarPage.SoonButton("backgrounds")), "removed (client, 15 Dec 2026)");
            Assert.IsNull(Resources.Load<Texture2D>(ShringarPage.SoonImage("backgrounds")), "its picture is no longer shipped");
            CollectionAssert.AreEqual(ShringarPage.SoonKeys.Select(ShringarPage.SoonButton).ToArray(), tiles.Select(t => t.name).ToArray());
            foreach (var tile in tiles)
                Assert.AreEqual(0, tile.childCount, tile.name + ": no label or lock icon of ours (both are in the picture)");
            Assert.IsNotNull(page.Q<Label>(className: "shringar-section"), "the More coming soon heading stays");
        }

        [Test]
        public void SoonTile_ShowsThePicture_NameAsTooltip()
        {
            foreach (var language in new[] { Loc.English, Loc.Gujarati })
            {
                Loc.SetLanguage(language);
                foreach (var key in ShringarPage.SoonKeys)
                {
                    var tile = new Button();
                    DressUpScreen.ShowSoonTile(tile, key);
                    var picture = Resources.Load<Texture2D>(ShringarPage.SoonImage(key));
                    Assert.IsNotNull(picture, key);
                    Assert.AreSame(picture, tile.style.backgroundImage.value.texture, key);
                    Assert.AreEqual("", tile.text, key + ": the picture carries the name");
                    Assert.AreEqual(Loc.Get(ShringarPage.SoonLabelKey(key)), tile.tooltip, key);
                    Assert.AreEqual(0, tile.childCount, key);
                }
            }
            Loc.SetLanguage(Loc.English);
            var missing = new Button();
            DressUpScreen.ShowSoonTile(missing, "garden");
            Assert.AreEqual(Loc.Get("home.coming_soon_chip"), missing.text, "a tile without a picture still says something");
        }

        [Test]
        public void SoonTiles_TapShowsComingSoon_TapTargetsLargeEnough()
        {
            var code = Source("Scripts/UI/Screens/DressUpScreen.cs");
            StringAssert.Contains("foreach (var key in ShringarPage.SoonKeys)\n                OnClick(ShringarPage.SoonButton(key), () => App.Shell.Toast(Loc.Get(\"home.coming_soon_toast\")));",
                code.Replace("\r\n", "\n"));
            var uss = Uss;
            int at = uss.IndexOf(".unity-button.shringar-soon,", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0);
            var rule = uss.Substring(at, uss.IndexOf('}', at) - at);
            string size = ShringarPage.SoonTileSize(344f).ToString("0") + "px;";
            StringAssert.Contains("width: " + size, rule, "ShringarPage.SoonTileSize at 360 dp = the stylesheet");
            StringAssert.Contains("height: " + size, rule);
            foreach (var column in new[] { 304f, 344f, 377f, 396f, 504f })
            {
                float tile = ShringarPage.SoonTileSize(column);
                Assert.GreaterOrEqual(tile, 44f, "tap target");
                Assert.LessOrEqual(tile * 4f, column + 2f * ShringarPage.PagePad, "all four across the page");
                if (column >= 344f) Assert.GreaterOrEqual(tile, ShringarPage.SoonTileMin, column + ": the spacing shrinks before the tiles (client, 16 Dec 2026)");
                if (tile > ShringarPage.SoonTileMin) Assert.LessOrEqual(tile * 4f + ShringarPage.SoonGap * 3f, column, "with room: the normal spacing");
            }
            Assert.AreEqual(90f, ShringarPage.SoonTileSize(343.99f), "360 dp with rounding: still 90");
            var row = LastRule(uss, ".shringar-soon-row");
            StringAssert.Contains($"margin: 0 -{ShringarPage.PagePad}px 6px -{ShringarPage.PagePad}px;", row, "over the page's side padding");
            StringAssert.Contains("justify-content: space-around;", row);
            StringAssert.Contains("scale: var(--motion-press-scale) var(--motion-press-scale);", LastRule(uss, ".unity-button.shringar-soon:active"));
        }

        // ---- No placeholder left ----

        [Test]
        public void NoPlaceholderLeft_OnThePage()
        {
            var uxml = Source("UI/Resources/Screens/DressUp.uxml");
            foreach (var old in new[] { "dressup-soon", "art--lock", "art--comingsoon", "art--lotus", "soon-backgrounds-icon" })
                StringAssert.DoesNotContain(old, uxml, old);
            StringAssert.DoesNotContain(".dressup-soon", Uss, "the old greyed tile styles are gone");
            var code = Source("Scripts/UI/Screens/DressUpScreen.cs");
            StringAssert.DoesNotContain("soon-backgrounds-icon", code);
            StringAssert.DoesNotContain("new[] { \"soon-backgrounds\"", code, "the tiles come from ShringarPage.SoonKeys");
            // The idols the client drew: the picture card, never the drawn placeholder (that is only for an idol without one).
            foreach (var idol in new[] { "thakorji", "krishna" })
                Assert.IsNotNull(Resources.Load<Texture2D>(DressUpDesign.CardImage(idol)), idol);
        }

        // ---- Note and Previous Shangars ----

        [Test]
        public void NoteAndPreviousShangars_Stay_InTheNewLook()
        {
            var page = Load("Screens/DressUp");
            Assert.IsNotNull(page.Q<Button>("previous-button"));
            Assert.IsNotNull(page.Q(className: "dressup-future"));
            StringAssert.Contains("#dressup.future_note", Source("UI/Resources/Screens/DressUp.uxml"));
            var uss = Uss;
            StringAssert.Contains("background-color: var(--color-shringar-panel);", Rule(uss, ".shringar-screen .dressup-future"));
            StringAssert.Contains("color: var(--color-shringar-title);", Rule(uss, ".shringar-screen .dressup-future__text"));
            StringAssert.Contains("color: var(--color-shringar-title);", Rule(uss, ".shringar-screen .dressup-link__text"));
            StringAssert.Contains("background-color: var(--color-shringar-panel-pressed);", Rule(uss, ".shringar-screen .unity-button.dressup-link:active"));
            // The cards, the tiles, then the note and Previous Shangars.
            var content = page.Q(className: "dressup-page");
            int cards = content.IndexOf(page.Q("idol-grid")), row = content.IndexOf(page.Q("soon-row"));
            int note = content.IndexOf(page.Q(className: "dressup-future")), previous = content.IndexOf(page.Q("previous-button"));
            Assert.That(cards < row && row < note && note < previous, "cards → coming soon → note → Previous Shangars");
        }

        [Test]
        public void Fits360x640_NoScrolling_NothingWiderThanTheScreen()
        {
            float Px(string selector, string property)
            {
                var m = Regex.Match(LastRule(Uss, selector), @"(?<![-\w])" + property + @": (\d+)px");
                Assert.IsTrue(m.Success, selector + " " + property);
                return float.Parse(m.Groups[1].Value);
            }
            string pad = ShringarPage.PagePad.ToString("0") + "px";
            StringAssert.Contains($"padding: 4px {pad} 8px {pad};", Rule(Uss, ".shringar-screen .dressup-page"));
            foreach (var (w, h) in new[] { (360f, 592f), (360f, 640f), (360f, 800f), (393f, 873f), (412f, 915f) })   // 592: 640 minus system bars
            {
                float column = w - 2f * ShringarPage.PagePad;
                const float line = 1.7f;   // a line of Gujarati text, generously
                // Since 18 Dec 2026: the title picture (its size from the screen, ShringarPage.TitleWidth) + its 4 dp gap; the
                // text title and ornament are hidden while the picture shows.
                float title = ShringarPage.TitleHeight(ShringarPage.TitleWidth(w, h, column));
                float hero = 4f + title + 4f + 2f * Px(".shringar-screen .dressup-hero__subtitle", "font-size") * line + 6f;
                float note = 2f * 4f + 2f + 2f * Px(".shringar-screen .dressup-future__text", "font-size") * line;
                float page = 4f + Px(".shringar-screen .dressup-topbar", "min-height") + 4f + hero
                    + 6f + ShringarPage.CardSize(w, column) + 4f + (2f + 14f * line + 4f) + ShringarPage.SoonTileSize(column) + 6f
                    + note + 6f + 44f + 8f;
                Assert.LessOrEqual(page, h, $"{w} x {h}: one screen, no scrolling");
            }
            StringAssert.Contains("justify-content: space-between;", Rule(Uss, ".shringar-screen .dressup-page"), "a tall phone spreads the free height");
            var uss = Regex.Replace(Uss, @"/\*.*?\*/", "", RegexOptions.Singleline);
            Assert.IsFalse(Regex.IsMatch(uss, @"#[0-9A-Fa-f]{3,8}\b|rgba?\("), "colours only from Theme.uss variables");
            Assert.IsFalse(uss.Contains("calc("), "USS has no calc()");
        }
    }
}
