using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// The Thakorji dressing screen with the client's pictures (15 Dec 2026, <see cref="DressingPage"/>): the full-page
    /// background, one picture per category in the side column (nine, in the client's order; Backgrounds and Special Effects
    /// locked until they have items), the open one with a glowing gold outline and a little larger. Krishna keeps the drawn
    /// look. The idol still fills the stage height on 360 × 640 and tall phones, clear of the column.
    /// </summary>
    public class DressUpThakorjiArt15DecTests
    {
        const string Idol = "thakorji";

        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative)).Replace("\r\n", "\n");
        static string Uss => Source("UI/Resources/Screens/DressUp.uss");

        static readonly string[] NineKeys =
        {
            "upper_wear", "lower_wear", "headwear", "shoes", "earrings", "bracelets", "accessories", "backgrounds", "special_effects",
        };

        static DressUpCategory Cat(string key, int layer, int items = 0)
        {
            var c = new DressUpCategory { key = key, layerOrder = layer, items = new List<DressUpItem>() };
            for (int i = 1; i <= items; i++) c.items.Add(new DressUpItem { id = layer * 100 + i, sortOrder = i });
            return c;
        }

        /// <summary>The server's Thakorji: seven categories in layer order (lowest layer first).</summary>
        static DressUpIdol Thakorji(params DressUpCategory[] more) => new DressUpIdol
        {
            key = Idol,
            categories = new List<DressUpCategory>
            {
                Cat("lower_wear", 1), Cat("upper_wear", 2), Cat("shoes", 3), Cat("bracelets", 4), Cat("earrings", 5), Cat("accessories", 6), Cat("headwear", 7),
            }.Concat(more).ToList(),
        };

        static IEnumerable<string> Pictures() =>
            NineKeys.Select(k => DressingPage.CategoryImage(Idol, k)).Append(DressingPage.Background(Idol));

        static string Rule(string selector)
        {
            var uss = Uss;
            int at = uss.IndexOf("\n" + selector + " {", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0, selector);
            return uss.Substring(at, uss.IndexOf('}', at) - at);
        }

        static string Px(float v) => v.ToString("0") + "px;";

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
        public void TenPictures_Exist_ImportedLikeTheOtherClientArt()
        {
            var pictures = Pictures().ToList();
            Assert.AreEqual(10, pictures.Count);
            foreach (var p in pictures)
            {
                Assert.IsNotNull(Resources.Load<Texture2D>(p), p);
                var importer = (TextureImporter)AssetImporter.GetAtPath("Assets/_Project/UI/Resources/" + p + ".png");
                Assert.IsNotNull(importer, p);
                Assert.AreEqual(TextureImporterShape.Texture2D, importer.textureShape, p);
                Assert.IsTrue(importer.alphaIsTransparency, p);
                Assert.IsFalse(importer.isReadable, p + ": no Read/Write");
                Assert.IsFalse(importer.mipmapEnabled, p);
                Assert.AreEqual(TextureImporterCompression.CompressedHQ, importer.textureCompression, p);
                Assert.AreEqual(p == DressingPage.Background(Idol) ? 2048 : 512, importer.maxTextureSize, p);
            }
        }

        // ---- The column ----

        [Test]
        public void NineCategoryPictures_InTheClientsOrder_LastTwoLocked()
        {
            var rail = DressUpDesign.Rail(Thakorji(), pictures: true);
            CollectionAssert.AreEqual(NineKeys, rail.Select(e => e.Key).ToArray());
            CollectionAssert.AreEqual(new[] { "backgrounds", "special_effects" }, rail.Where(e => e.Locked).Select(e => e.Key).ToArray());
            Assert.IsTrue(rail.Take(7).All(e => e.Category != null), "the server's categories open their items");
            foreach (var e in rail)
                Assert.IsNotNull(DressUpArt.Picture(DressingPage.CategoryImage(Idol, e.Key)), e.Key + " has a picture");
        }

        [Test]
        public void LockedCategories_OpenOnceTheServerHasItems()
        {
            var empty = DressUpDesign.Rail(Thakorji(Cat("special_effects", 8), Cat("backgrounds", 0)), pictures: true);
            CollectionAssert.AreEqual(NineKeys, empty.Select(e => e.Key).ToArray(), "never twice");
            Assert.AreEqual(2, empty.Count(e => e.Locked), "a category without items stays locked");
            var ready = DressUpDesign.Rail(Thakorji(Cat("special_effects", 8, items: 2), Cat("backgrounds", 0, items: 1)), pictures: true);
            CollectionAssert.AreEqual(NineKeys, ready.Select(e => e.Key).ToArray(), "same order");
            Assert.AreEqual(0, ready.Count(e => e.Locked));
        }

        [Test]
        public void LockedNames_EnglishAndGujarati()
        {
            Loc.SetLanguage(Loc.English);
            Assert.AreEqual("Backgrounds", Loc.Get(DressUpDesign.LockedLabelKey("backgrounds")));
            Assert.AreEqual("Special Effects", Loc.Get(DressUpDesign.LockedLabelKey("special_effects")));
            Loc.SetLanguage(Loc.Gujarati);
            Assert.AreEqual("પૃષ્ઠભૂમિ", Loc.Get(DressUpDesign.LockedLabelKey("backgrounds")));
            Assert.AreEqual("ખાસ અસરો", Loc.Get(DressUpDesign.LockedLabelKey("special_effects")));
        }

        [Test]
        public void PictureButton_OnlyThePicture_NoLabelOrLockOfOurs()
        {
            foreach (var entry in DressUpDesign.Rail(Thakorji(), pictures: true))
            {
                var picture = DressUpArt.Picture(DressingPage.CategoryImage(Idol, entry.Key));
                var button = DressingScreen.PictureButton(entry, picture, "Name", false, false, () => { }, () => { });
                Assert.AreEqual("cat-" + entry.Key, button.name);
                Assert.AreSame(picture, button.style.backgroundImage.value.texture);
                Assert.AreEqual("", button.text);
                Assert.AreEqual("Name", button.tooltip);
                Assert.IsNull(button.Q<Label>(), "the name is in the picture");
                Assert.IsNull(button.Q<ArtElement>(), "the lock is in the picture");
            }
        }

        [Test]
        public void LockedOnes_SayComingSoon_NeverOpen()
        {
            foreach (var entry in DressUpDesign.Rail(Thakorji(), pictures: true))
            {
                int opened = 0, soon = 0;
                DressingScreen.TapOf(entry, () => opened++, () => soon++)();
                Assert.AreEqual(entry.Locked ? 0 : 1, opened, entry.Key);
                Assert.AreEqual(entry.Locked ? 1 : 0, soon, entry.Key);
            }
            var code = Source("Scripts/UI/Screens/DressingScreen.cs");
            StringAssert.Contains("var tap = TapOf(entry, open, comingSoon);", code);
            StringAssert.Contains("() => Open(entry.Key), () => App.Shell.Toast(Loc.Get(\"home.coming_soon_toast\"))));", code);
        }

        [Test]
        public void Selected_GoldOutlineWithGlow_ALittleLarger()
        {
            var rail = DressUpDesign.Rail(Thakorji(), pictures: true);
            var picture = DressUpArt.Picture(DressingPage.CategoryImage(Idol, rail[0].Key));
            var on = DressingScreen.PictureButton(rail[0], picture, "", true, true, null, null);
            var off = DressingScreen.PictureButton(rail[1], picture, "", false, false, null, null);
            var locked = DressingScreen.PictureButton(rail.Last(), picture, "", true, true, null, null);
            Assert.IsTrue(on.ClassListContains(DressingScreen.PictureSelectedClass));
            Assert.IsFalse(off.ClassListContains(DressingScreen.PictureSelectedClass));
            Assert.IsFalse(locked.ClassListContains(DressingScreen.PictureSelectedClass), "a locked one is never the open category");
            Assert.IsNotNull(on.Q(className: "dressing-pic__worn"), "an item is worn: the small dot");
            Assert.IsNull(off.Q(className: "dressing-pic__worn"));
            Assert.IsNull(locked.Q(className: "dressing-pic__worn"));

            Assert.Greater(DressingPage.SelectedTile, DressingPage.Tile);
            Assert.Greater(DressingPage.SmallSelectedTile, DressingPage.SmallTile);
            StringAssert.Contains("width: " + Px(DressingPage.SelectedTile), Rule(".unity-button.dressing-pic.dressing-pic--selected"));
            StringAssert.Contains("width: " + Px(DressingPage.SmallSelectedTile), Rule(".dressing--small-pictures .unity-button.dressing-pic.dressing-pic--selected"));
            StringAssert.Contains("display: flex;", Rule(".dressing-pic--selected > .dressing-pic__ring"));
            StringAssert.Contains("border-color: var(--color-dressing-select);", RingRule());
            StringAssert.Contains("var(--color-dressing-select-glow)", Rule(".dressing-pic__glow"));
            StringAssert.Contains("left: -" + Px(DressingPage.GlowOutset), Rule(".dressing-pic__glow"));
        }

        /// <summary>The ring's own rule (its selector also ends the shared "hidden until selected" list before it).</summary>
        static string RingRule()
        {
            var uss = Uss;
            int at = uss.LastIndexOf("\n.dressing-pic__ring {", System.StringComparison.Ordinal);
            return uss.Substring(at, uss.IndexOf('}', at) - at);
        }

        // ---- Sizes ----

        [Test]
        public void Sizes_MatchTheStylesheet_SelectedOneAndItsGlowFitTheColumn()
        {
            foreach (var (tile, column) in new[] { (DressingPage.SelectedTile, DressingPage.Column), (DressingPage.SmallSelectedTile, DressingPage.SmallColumn) })
            {
                Assert.LessOrEqual(tile + 2f * DressingPage.GlowOutset, column, "the glow is never cut at the sides");
            }
            StringAssert.Contains("width: " + Px(DressingPage.Column), Rule(".dressing--pictures .dressing__rail"));
            StringAssert.Contains("width: " + Px(DressingPage.SmallColumn), Rule(".dressing--pictures.dressing--small-pictures .dressing__rail-fade"));
            var small = Rule(".dressing--small-pictures .unity-button.dressing-pic");
            StringAssert.Contains("width: " + Px(DressingPage.SmallTile), small);
            StringAssert.Contains("height: " + Px(DressingPage.SmallTile), small);
            var normal = Rule(".unity-button.dressing-pic:hover:focus,\n.unity-button.dressing-pic:active");
            Assert.GreaterOrEqual(DressingPage.SmallTile, 44f, "tap target");
            Assert.IsFalse(Regex.IsMatch(normal, @"(?<![-\w])(width|height):"), "a hovered or focused picture keeps its size");
            StringAssert.Contains("width: " + Px(DressingPage.Tile), Rule(".unity-button.dressing-pic"));
            StringAssert.Contains("height: " + Px(DressingPage.Tile), Rule(".unity-button.dressing-pic"));
            StringAssert.Contains("-unity-background-scale-mode: scale-to-fit;", normal, "never stretched or cropped");

            Assert.IsTrue(DressingPage.Small(360f, 640f));
            Assert.IsTrue(DressingPage.Small(360f, 800f), "narrow");
            Assert.IsTrue(DressingPage.Small(412f, 700f), "short");
            Assert.IsFalse(DressingPage.Small(412f, 915f));
            Assert.IsFalse(DressingPage.Small(0f, 0f), "not laid out yet");
            var uss = Regex.Replace(Uss, @"/\*.*?\*/", "", RegexOptions.Singleline);
            Assert.IsFalse(Regex.IsMatch(uss, @"#[0-9A-Fa-f]{3,8}\b|rgba?\("), "colours only from Theme.uss variables");
        }

        [TestCase(360f, 640f, 250f)]
        [TestCase(360f, 800f, 440f)]
        [TestCase(393f, 873f, 480f)]
        [TestCase(412f, 915f, 520f)]
        public void Figure_FillsTheStageHeight_ClearOfTheColumn(float width, float height, float stage)
        {
            float column = DressingPage.Small(width, height) ? DressingPage.SmallColumn : DressingPage.Column;
            float w = width - 16f;
            // The stage as in DressUp.uss: 8 dp margins, the column 4 dp from the right, Save 92 dp at 8 dp from the left.
            var area = new FigureArea { Width = w, Height = stage, RailLeft = w - 4f - column, SaveRight = 100f, SaveTop = stage - 72f };
            var p = FigureFit.Place(2048, 2048, new FigureBounds(0.35f, 0.08f, 0.30f, 0.88f), area);
            Assert.AreEqual(stage * (1f - 2f * FigureFit.MarginShare), p.FigureHeight, 0.01f, "as tall as the stage allows");
            Assert.LessOrEqual(p.FigureRight, area.RailLeft - FigureFit.Gap + 0.01f, "never under the pictures");
            Assert.GreaterOrEqual(p.FigureLeft, area.SaveRight + FigureFit.Gap - 0.01f, "never under Save");
        }

        // ---- The page ----

        [Test]
        public void Background_IsThePagesOwn_NeverInFrontOfTheContent()
        {
            var page = Resources.Load<VisualTreeAsset>("Screens/Dressing").Instantiate();
            Assert.IsNull(page.Q("page-bg"), "no separate element that could cover the content");
            StringAssert.Contains("Root.style.backgroundImage = new StyleBackground(background);", Source("Scripts/UI/Screens/DressingScreen.cs"));
            StringAssert.Contains("-unity-background-scale-mode: scale-and-crop;", Rule(".dressup-screen.dressing--pictures"), "cover");
            Assert.IsInstanceOf<ScrollView>(page.Q("rail"), "the column scrolls");
            var stage = Rule(".dressing--pictures .dressing__stage");
            StringAssert.Contains("overflow: visible;", stage, "the column and Save are never inside a mask");
            StringAssert.Contains("overflow: hidden;", Rule(".dressing--pictures .dressing__preview"), "only the preview cuts the canvas");
        }

        // ---- The real screen, laid out (bug 15 Dec 2026: only the background and the title showed) ----

        sealed class FakeApi : IDressUpApi
        {
            public DressUpCatalog Catalog;
            public Task<DressUpCatalog> GetDressUpCatalog() => Task.FromResult(Catalog);
            public Task<DressUpState> GetDressUp(long profileId) => Task.FromResult(State());
            public Task<DressUpBuyResult> BuyDressUpItem(long profileId, long itemId, string transactionId) => Task.FromResult<DressUpBuyResult>(null);
            public Task<ShangarResponse> SaveShangar(long profileId, ShangarRequest request) => Task.FromResult<ShangarResponse>(null);
            public Task<ShangarDeleted> DeleteShangar(long profileId, long shangarId) => Task.FromResult<ShangarDeleted>(null);
        }

        static DressUpState State() => new DressUpState
        {
            profileId = 7, sparks = 100, ownedItemIds = new List<long>(), purchasedItemIds = new List<long>(), shangars = new List<Shangar>(),
        };

        static DressUpIdol WithItems(string key)
        {
            var idol = Thakorji();
            idol.key = key;
            idol.name = new DressUpName { en = key, gu = key };
            foreach (var c in idol.categories)
            {
                c.name = new DressUpName { en = c.key, gu = c.key };
                for (int i = 1; i <= 5; i++)
                    c.items.Add(new DressUpItem { id = c.layerOrder * 100 + i, sortOrder = i, name = new DressUpName { en = "Item", gu = "Item" } });
            }
            return idol;
        }

        static void AssertOnScreen(VisualElement el, Rect screen, string label)
        {
            Assert.IsNotNull(el, label);
            Assert.AreEqual(DisplayStyle.Flex, el.resolvedStyle.display, label + ": shown");
            var r = el.worldBound;
            Assert.Greater(r.width, 20f, label + ": width");
            Assert.Greater(r.height, 20f, label + ": height");
            Assert.GreaterOrEqual(r.xMin, screen.xMin - 1f, label + ": left edge");
            Assert.LessOrEqual(r.xMax, screen.xMax + 1f, label + ": right edge");
            Assert.GreaterOrEqual(r.yMin, screen.yMin - 1f, label + ": top edge");
            Assert.LessOrEqual(r.yMax, screen.yMax + 1f, label + ": bottom edge");
        }

        [UnityTest]
        public IEnumerator RealScreen_StageColumnAndItems_AreOnThePage(
            [Values("thakorji", "krishna")] string idol, [Values(0, 1, 2)] int phone)
        {
            var size = new[] { new Vector2(360f, 640f), new Vector2(412f, 822f), new Vector2(412f, 915f) }[phone];
            var catalog = new DressUpCatalog { idols = new List<DressUpIdol> { WithItems(idol) } };
            var plain = new MemoryStore();
            plain.Set(DressUpService.CatalogKey, JsonConvert.SerializeObject(catalog));
            var service = new DressUpService(new FakeApi { Catalog = catalog }, plain, new DressUpCache(new MemoryStore()),
                new RewardAttempts(new MemoryStore(), () => "tx"));
            var api = new ApiClient(new MemoryTokenStore());
            var auth = new AuthService(api);
            var app = new AppServices(api, auth, null, new UserSettings(new MemoryStore(), auth), null, null);
            typeof(AppServices).GetProperty(nameof(AppServices.DressUp)).GetSetMethod(true).Invoke(app, new object[] { service });

            var window = ScriptableObject.CreateInstance<EditorWindow>();
            try
            {
                window.Show();
                var host = new VisualElement();
                host.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/_Project/UI/Styles/Theme.uss"));
                host.style.position = Position.Absolute;
                host.style.width = size.x;
                host.style.height = size.y;
                window.rootVisualElement.Add(host);
                var screen = new DressingScreen(7, idol);
                new ScreenManager(host, app).Push(screen);
                var root = screen.Root;
                for (int i = 0; i < 60 && !(root.Q("stage").layout.height > 0f && root.Q("rail").layout.height > 0f); i++)
                {
                    window.Repaint();
                    yield return null;
                }
                for (int i = 0; i < 5; i++) { window.Repaint(); yield return null; }   // the size classes and the second layout

                var page = root.worldBound;
                Assert.AreEqual(size.y, page.height, 1f, "the screen fills the phone");
                var stage = root.Q("stage");
                AssertOnScreen(stage, page, "stage");
                Assert.GreaterOrEqual(stage.layout.height, 199f, "room for the idol");
                var rail = root.Q<ScrollView>("rail");
                AssertOnScreen(rail, page, "category column");
                Assert.AreEqual(9, rail.childCount, "nine categories");
                foreach (var button in rail.Children())
                {
                    Assert.Greater(button.layout.width, 40f, button.name);
                    Assert.Greater(button.layout.height, 40f, button.name);
                }
                AssertOnScreen(rail.Children().First(), page, "the first category");
                Assert.AreEqual(idol == Idol ? 9 : 0, rail.Query(className: DressingScreen.PictureClass).ToList().Count, "the client's pictures");
                Assert.AreEqual(idol == Idol, root.style.backgroundImage.value.texture != null, "the page background");
                var strip = root.Q<ScrollView>("strip");
                AssertOnScreen(strip, page, "items row");
                Assert.AreEqual(5, strip.childCount, "the open category's items");
                Assert.Greater(strip.Children().First().layout.width, 20f);
                AssertOnScreen(root.Q("panel"), page, "bottom panel");
                foreach (var name in new[] { "save-button", "previous-button", "download-button", "shorts-button" })
                    AssertOnScreen(root.Q(name), page, name);
                Assert.LessOrEqual(stage.worldBound.yMax, root.Q("panel").worldBound.yMin + 1f, "the panel is below the stage");
            }
            finally { window.Close(); }
        }

        [Test]
        public void PlaceholderIdol_IsNotMeasuredWithItsHalo_SoItIsNotTiny()
        {
            var area = new FigureArea { Width = 396f, Height = 470f, RailLeft = 396f - 94f, SaveRight = 100f, SaveTop = 398f };
            // The server's placeholder base (dressupPlaceholders.js): a doll at 85 % on a halo fading from 90 % to the corners,
            // with an opaque caption at the top left.
            const int n = 256;
            byte Alpha(int i)
            {
                float x = (i % n + 0.5f) / n, y = (i / n + 0.5f) / n;
                if (x > 0.05f && x < 0.35f && y > 0.015f && y < 0.045f && i % n % 8 != 0) return 255;   // the caption's letters
                float halfHalo = Mathf.Max(0f, 0.9f * (1f - Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.45f)) / 0.55f));
                bool In(float l, float t, float w, float h) => x >= l && x <= l + w && y >= t && y <= t + h;
                bool figure = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.22f)) <= 0.075f || In(0.47f, 0.28f, 0.06f, 0.04f)
                    || In(0.36f, 0.31f, 0.28f, 0.25f) || In(0.21f, 0.32f, 0.06f, 0.24f) || In(0.73f, 0.32f, 0.06f, 0.24f)
                    || In(0.39f, 0.55f, 0.09f, 0.36f) || In(0.52f, 0.55f, 0.09f, 0.36f);
                return (byte)(255f * (figure ? 1f - 0.15f * (1f - halfHalo) : halfHalo));
            }
            var measured = FigureFit.SolidBounds(n, n, Alpha, bottomUp: false);
            Assert.AreEqual(0.21f, measured.X, 0.01f, "the arms (separate, but not small) belong to the figure: " + measured);
            Assert.AreEqual(0.145f, measured.Y, 0.01f, "from the head, not the caption: " + measured);
            Assert.AreEqual(0.58f, measured.W, 0.015f, measured.ToString());
            Assert.AreEqual(0.765f, measured.H, 0.015f, measured.ToString());
            Assert.AreEqual(1f, FigureFit.VisibleBounds(n, n, Alpha, bottomUp: false).W, 0.2f, "the halo alone reaches almost across the canvas");

            var halo = FigureFit.Place(2048, 2048, FigureBounds.Whole, area);
            var doll = FigureFit.Place(2048, 2048, measured, area);
            Assert.Greater(doll.Scale, halo.Scale * 1.6f, "much larger than with the halo");
            Assert.LessOrEqual(doll.FigureRight, area.RailLeft);
            StringAssert.Contains("result = FigureFit.SolidBounds(", Source("Scripts/UI/DressUp/DressUpImages.cs"), "one rule for every base picture, no placeholder flag");
        }

        [Test]
        public void Krishna_KeepsItsLook()
        {
            Assert.IsNull(DressUpArt.Picture(DressingPage.Background("krishna")), "no pictures yet: the arch and the round buttons");
            Assert.IsNotNull(DressUpArt.Picture(DressingPage.Background("Thakorji")), "case does not matter");
            var rail = DressUpDesign.Rail(new DressUpIdol { key = "krishna", categories = new List<DressUpCategory> { Cat("headwear", 7), Cat("shoes", 3), Cat("flute", 8) } });
            CollectionAssert.AreEqual(new[] { "shoes", "headwear", "flute", "backgrounds", "special_effects" }, rail.Select(e => e.Key).ToArray(), "its order is unchanged");
            var code = Source("Scripts/UI/Screens/DressingScreen.cs");
            StringAssert.Contains("pictures = background != null;", code);
            StringAssert.Contains("else DressUpArt.ApplyStage(", code);
        }
    }
}
