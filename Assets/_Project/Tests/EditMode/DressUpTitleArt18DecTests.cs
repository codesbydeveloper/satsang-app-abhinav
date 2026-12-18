using System.IO;
using System.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.UI.Screens;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// New client art for the Shringar (Dress Up) first page (18 Dec 2026): a new background picture under the old name
    /// (same GUID, cover), and the gold "DRESSUP" title picture in place of the text title + ornament: about 75 % of the
    /// screen width, aspect kept (about 3 : 1), in the flow between the top bar and the cards (never over them). Gujarati
    /// shows the English picture until a Gujarati copy (same name + _gu) is added. File names come from ShringarPage only.
    /// </summary>
    public class DressUpTitleArt18DecTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));
        static VisualElement Load(string path) => Resources.Load<VisualTreeAsset>(path).Instantiate();
        static string ResourcesDir => Path.Combine(Project, "UI/Resources");
        static string AssetPath(string resource) => "Assets/_Project/UI/Resources/" + resource + ".png";

        static string Rule(string uss, string selector)
        {
            int at = uss.IndexOf(selector + " {", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0, selector);
            return uss.Substring(at, uss.IndexOf('}', at) - at);
        }

        static string Uss => Source("UI/Resources/Screens/DressUp.uss");

        // ---- Background ----

        [Test]
        public void Background_IsTheNewPicture_UnderTheOldName_Cover()
        {
            var bg = Resources.Load<Texture2D>(ShringarPage.Background);
            Assert.IsNotNull(bg, "the background loads as a 2D texture");
            Assert.AreEqual(9f / 16f, bg.width / (float)bg.height, 0.01f, "the new 2160 × 3840 picture (portrait 9 : 16)");
            Assert.AreEqual(2048, ((TextureImporter)AssetImporter.GetAtPath(AssetPath(ShringarPage.Background))).maxTextureSize);

            var folder = Path.Combine(ResourcesDir, DressUpDesign.ArtFolder);
            var leftovers = Directory.GetFiles(folder).Select(Path.GetFileName)
                .Where(f => Path.GetFileNameWithoutExtension(f.Replace(".meta", "")).EndsWith("_new")).ToArray();
            CollectionAssert.IsEmpty(leftovers, "the delivered copy and its .meta are gone: one background file");

            StringAssert.Contains("DressUpArt.Picture(ShringarPage.Background)", Source("Scripts/UI/Screens/DressUpScreen.cs"));
            StringAssert.Contains("-unity-background-scale-mode: scale-and-crop;", Rule(Uss, ".shringar-bg"), "cover: fills the screen, never stretched");
        }

        // ---- Title picture: file and import ----

        [Test]
        public void TitlePicture_InTheDressUpArtFolder_LoadsWithItsShape()
        {
            StringAssert.StartsWith(DressUpDesign.ArtFolder, ShringarPage.Title);
            Assert.IsTrue(File.Exists(Path.Combine(ResourcesDir, ShringarPage.Title + ".png")));
            Assert.IsTrue(File.Exists(Path.Combine(ResourcesDir, ShringarPage.Title + ".png.meta")), "with its .meta");
            var title = Resources.Load<Texture2D>(ShringarPage.Title);
            Assert.IsNotNull(title, "loads as a 2D texture");
            Assert.AreEqual(ShringarPage.TitleAspect, title.width / (float)title.height, 0.02f, "about 3 : 1");
            Assert.AreEqual(3f, ShringarPage.TitleAspect, 0.01f);
        }

        [Test]
        public void TitlePicture_ImportsLikeTheOtherTitleArt_Sprite2048()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetPath(ShringarPage.Title));
            Assert.IsNotNull(importer);
            Assert.AreEqual(TextureImporterType.Sprite, importer.textureType, "a sprite, like the Daily Spin titles");
            Assert.AreEqual(TextureImporterShape.Texture2D, importer.textureShape);
            Assert.IsTrue(importer.alphaIsTransparency, "transparent");
            Assert.IsFalse(importer.isReadable, "no Read/Write");
            Assert.IsFalse(importer.mipmapEnabled);
            Assert.AreEqual(TextureImporterCompression.CompressedHQ, importer.textureCompression, "high quality");
            Assert.AreEqual(2048, importer.maxTextureSize);
            Assert.AreEqual(2048, SatsangSpark.Editor.ArtImportSettings.ShringarTitleMaxSize);
            StringAssert.StartsWith(SatsangSpark.Editor.ArtImportSettings.ShringarTitlePrefix, AssetPath(ShringarPage.Title));
            StringAssert.StartsWith(SatsangSpark.Editor.ArtImportSettings.ShringarTitlePrefix, AssetPath(ShringarPage.Title + ShringarPage.GujaratiSuffix),
                "a Gujarati copy gets the same settings");
            Assert.GreaterOrEqual(new SatsangSpark.Editor.ArtImportSettings().GetVersion(), 15u, "re-imports the art");
        }

        // ---- Title picture on the page ----

        [Test]
        public void Page_ShowsTheTitlePicture_BetweenTopBarAndCards()
        {
            var page = Load("Screens/DressUp");
            var picture = page.Q<VisualElement>("title-picture");
            Assert.IsNotNull(picture);
            Assert.IsTrue(picture.ClassListContains("shringar-title"));
            Assert.AreEqual(PickingMode.Ignore, picture.pickingMode, "never takes a tap");
            var hero = page.Q(className: "dressup-hero");
            Assert.AreSame(hero, picture.parent, "in the header block, first");
            Assert.AreEqual(0, hero.IndexOf(picture));

            // In the flow, after the top bar and before the cards: it can never cover either.
            var content = page.Q(className: "dressup-page");
            int top = content.IndexOf(page.Q("top-bar")), header = content.IndexOf(hero), cards = content.IndexOf(page.Q("idol-grid"));
            Assert.That(top < header && header < cards, "top bar → title → cards");
            var rule = Rule(Uss, ".shringar-title");
            StringAssert.DoesNotContain("position: absolute", rule);
            StringAssert.DoesNotContain("margin: -", rule, "no negative margins");
            StringAssert.Contains("flex-shrink: 0;", rule);
            StringAssert.Contains("-unity-background-scale-mode: scale-to-fit;", rule, "never stretched");
            StringAssert.DoesNotContain("position: absolute", Rule(Uss, ".shringar-screen .dressup-hero"));
        }

        [Test]
        public void Screen_ShowsThePicture_HidesTheTextTitle_ResizesFromTheScreen()
        {
            var code = Source("Scripts/UI/Screens/DressUpScreen.cs");
            StringAssert.Contains("var picture = TitlePicture(Loc.Language);", code);
            StringAssert.Contains("titleText.style.display = has ? DisplayStyle.None : DisplayStyle.Flex;", code, "the text title only as the fallback");
            StringAssert.Contains("titleOrnament.style.display = has ? DisplayStyle.None : DisplayStyle.Flex;", code);
            StringAssert.Contains("ShringarPage.TitleWidth(Root.layout.width, Root.layout.height", code, "sized from the screen, not the page");
            StringAssert.Contains("ShringarPage.TitleHeight(width, titleAspect)", code, "the picture's own shape");
            StringAssert.Contains("ShowTitle();       // a Gujarati title picture", code, "redrawn when the app language changes");

            // The fallback text title is still in the markup (key in en + gu).
            StringAssert.Contains("#dressup.shringar_title", Source("UI/Resources/Screens/DressUp.uxml"));
        }

        [Test]
        public void TitleSize_About75PercentOfTheWidth_AspectKept()
        {
            foreach (var (w, h) in new[] { (360f, 800f), (393f, 873f), (412f, 915f) })
            {
                float column = w - 2f * ShringarPage.PagePad;
                float width = ShringarPage.TitleWidth(w, h, column);
                Assert.That(width / w, Is.InRange(0.70f, 0.75f), $"{w} x {h}: about 75 % of the width");
                float height = ShringarPage.TitleHeight(width);
                Assert.AreEqual(ShringarPage.TitleAspect, width / height, 0.01f, $"{w} x {h}: aspect kept");
                Assert.LessOrEqual(height, h * ShringarPage.TitleHeightShare + 0.1f);
            }
            // Short phones: smaller, so the page still fits one screen (DressUpShringarArt14DecTests.Fits360x640_…).
            float small = ShringarPage.TitleWidth(360f, 592f, 344f);
            Assert.That(small, Is.InRange(180f, 270f));
            // Tablets / landscape: never wider than TitleMax or the column.
            Assert.AreEqual(ShringarPage.TitleMax, ShringarPage.TitleWidth(1000f, 4000f, 520f));
            Assert.AreEqual(200f, ShringarPage.TitleWidth(360f, 4000f, 200f));
            // A texture's own shape wins; no size before the first layout.
            Assert.AreEqual(100f, ShringarPage.TitleHeight(400f, 4f));
            Assert.AreEqual(0f, ShringarPage.TitleWidth(float.NaN, float.NaN, float.NaN));
            Assert.AreEqual(0f, ShringarPage.TitleHeight(0f));
        }

        // ---- Gujarati ----

        [Test]
        public void Gujarati_TriesItsOwnCopyFirst_ThenTheEnglishPicture()
        {
            CollectionAssert.AreEqual(new[] { ShringarPage.Title }, ShringarPage.TitleCandidates(Loc.English));
            CollectionAssert.AreEqual(new[] { ShringarPage.Title + ShringarPage.GujaratiSuffix, ShringarPage.Title },
                ShringarPage.TitleCandidates(Loc.Gujarati));
            Assert.AreEqual("_gu", ShringarPage.GujaratiSuffix);
        }

        [Test]
        public void Gujarati_WithoutItsOwnPicture_ShowsTheEnglishTitle()
        {
            var english = DressUpScreen.TitlePicture(Loc.English);
            Assert.IsNotNull(english);
            Assert.AreSame(Resources.Load<Texture2D>(ShringarPage.Title), english);
            var gujaratiCopy = Resources.Load<Texture2D>(ShringarPage.Title + ShringarPage.GujaratiSuffix);
            var gujarati = DressUpScreen.TitlePicture(Loc.Gujarati);
            Assert.IsNotNull(gujarati, "Gujarati always has a title picture");
            if (gujaratiCopy == null) Assert.AreSame(english, gujarati, "no Gujarati picture yet: the English one");
            else Assert.AreSame(gujaratiCopy, gujarati, "the Gujarati picture once it is added");
        }

        // ---- Readability on the new picture ----

        [Test]
        public void LooseTexts_OnSoftDarkBands_PanelsStay()
        {
            var uss = Uss;
            StringAssert.Contains("background-color: var(--color-shringar-band);", Rule(uss, ".shringar-screen .dressup-hero__subtitle"));
            StringAssert.Contains("background-color: var(--color-shringar-band);", Rule(uss, ".shringar-screen .dressup-section"),
                "the section label and the offline note (one rule)");
            StringAssert.Contains("background-color: var(--color-shringar-band);", Rule(uss, ".shringar-screen .dressup-topbar"));
            StringAssert.Contains("background-color: var(--color-shringar-panel);", Rule(uss, ".shringar-screen .dressup-future"));
            StringAssert.Contains("--color-shringar-bg: #6F0E3C;", Source("UI/Styles/Theme.uss"), "sampled from the new picture");
        }
    }
}
