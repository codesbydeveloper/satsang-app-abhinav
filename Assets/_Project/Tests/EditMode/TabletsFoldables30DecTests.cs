using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Editor;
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
    /// Tablets and foldables in portrait (30 Dec 2026): the screens of <see cref="ScreenSizes"/>, the scale rule for large
    /// tablets, Home on one screen (7 icons, and the 5 of a child's own login), folding / unfolding with the app open, and
    /// the page layouts that are planned from the page size.
    /// </summary>
    public class TabletsFoldables30DecTests
    {
        static string Source(string relative) => File.ReadAllText(Path.Combine(Application.dataPath, "_Project", relative));

        /// <summary>The layout size (USS px) of a screen in dp, as the Game view shows it.</summary>
        static Vector2 LayoutOf(ScreenSizes.Size size)
        {
            float scale = UiScale.For(size.Width, size.Height, 96f, isEditor: true);
            return new Vector2(size.Width / scale, size.Height / scale);
        }

        // ---- The editor's sizes and the scale ----

        [Test]
        public void ScreenSizes_AllTheClientsScreens_EachWithAMenuItem()
        {
            var wanted = new[] { (360, 640), (412, 915), (768, 1024), (800, 1280), (834, 1194), (1024, 1366), (344, 882), (673, 841), (841, 673), (412, 1004) };
            CollectionAssert.AreEquivalent(wanted, ScreenSizes.All.Select(s => (s.Width, s.Height)));
            Assert.AreEqual(ScreenSizes.All.Count, ScreenSizes.All.Select(s => s.Label).Distinct().Count(), "one label each");
            var menus = typeof(ScreenSizes).GetMethods(BindingFlags.Static | BindingFlags.NonPublic)
                .SelectMany(m => m.GetCustomAttributes(typeof(MenuItem), false).Cast<MenuItem>()).Select(m => m.menuItem).ToList();
            foreach (var size in ScreenSizes.All)
                Assert.AreEqual(1, menus.Count(m => m.StartsWith("Satsang Spark/Dev/Screen Size/") && m.EndsWith($" {size.Width} x {size.Height}")), size.Label);
        }

        [Test]
        public void Editor_UsesTheRealGameViewSize()
        {
            foreach (var size in ScreenSizes.All)
                Assert.AreEqual(Math.Min(size.Width, size.Height), UiScale.EditorShortDp(size.Width, size.Height), 0.01f, size.Label);
            Assert.AreEqual(412f, UiScale.EditorShortDp(1080, 2400), 0.01f, "device pixels of a phone");
            Assert.AreEqual(1024f, UiScale.EditorShortDp(2048, 2732), 0.01f, "device pixels of an iPad");
            Assert.AreEqual(600f, LayoutOf(ScreenSizes.FoldOpen).x, 0.5f, "an open Fold: a small tablet, not a wide phone");
            Assert.AreEqual(360f, LayoutOf(ScreenSizes.FoldCover).x, 0.5f);
            Assert.AreEqual(412f, LayoutOf(ScreenSizes.ZFlip).x, 0.5f);
        }

        [TestCase(2048, 2732, 264f, 850f)]   // iPad 12.9"
        [TestCase(1668, 2388, 264f, 700f)]   // iPad 11"
        [TestCase(1600, 2560, 320f, 600f)]   // 800 dp Android tablet
        [TestCase(1488, 2266, 326f, 600f)]   // iPad mini
        [TestCase(1812, 2176, 374f, 600f)]   // Galaxy Fold, open
        public void Tablets_NothingIsDrawnOversized_AndTheLayoutHasRoom(int width, int height, float dpi, float leastLayout)
        {
            float scale = UiScale.For(width, height, dpi, isEditor: false), magnification = scale / (dpi / 160f);
            Assert.LessOrEqual(magnification, UiScale.MaxMagnification + 0.001f);
            Assert.GreaterOrEqual(magnification, 1f, "never smaller than on a phone");
            Assert.GreaterOrEqual(width / scale, leastLayout - 0.5f);
            Assert.LessOrEqual(width / scale, UiScale.LargestShortSide + 0.5f);
            Assert.AreEqual(scale, UiScale.For(height, width, dpi, isEditor: false), 0.0001f, "turning the device keeps the scale");
        }

        [Test]
        public void LayoutShortSide_NeverJumpsOrShrinks_AsTheScreenGrows()
        {
            float last = UiScale.LayoutShortSide(300f);
            Assert.AreEqual(UiScale.MinShortSide, last, 0.01f);
            for (float dp = 301f; dp <= 1600f; dp++)
            {
                float now = UiScale.LayoutShortSide(dp);
                Assert.GreaterOrEqual(now, last, dp + " dp");
                Assert.LessOrEqual(now - last, 1.01f, dp + " dp");
                last = now;
            }
            Assert.AreEqual(UiScale.LargestShortSide, last, 0.01f);
        }

        // ---- Home ----

        /// <summary>Home's scene for a layout size, planned like HomeScreen.LayoutPass (inside the ring: the smaller font).</summary>
        static HomeRing.Scene Home(Vector2 size, bool child, int greetingLines, out HomeRing.Input input)
        {
            float w = size.x, h = size.y, column = Math.Min(w, HomeRing.Input.DefaultMaxWidth);
            bool compact = HomeRing.CompactTopBar(w, h);
            float name = (compact ? HomeLayout.NameFontCompact : HomeLayout.NameFont) * HomeLayout.LineHeight;
            input = new HomeRing.Input
            {
                Width = w, Height = h, TopBottom = HomeLayout.TopBarHeight(compact, name) + HomeRing.LineBlock(w),
                BarClear = HomeScreen.BarHeightFor(Math.Min(w - 2f * HomeLayout.SidePadding, HomeRing.Input.DefaultMaxWidth)),
                GreetingHeight = greetingLines * 22f * HomeLayout.LineHeight, StatusHeight = 22f, EvenlySpaced = child,
            };
            Assert.LessOrEqual(input.BarClear, h * 0.25f, "the bottom bar stays a bar");
            input.StatusWidth[(int)HomeRing.Spot.TopLeft] = 112f;
            input.StatusWidth[(int)HomeRing.Spot.TopRight] = 44f;
            if (child) input.Shown[(int)HomeRing.Spot.LowerLeft] = input.Shown[(int)HomeRing.Spot.Bottom] = false;
            var scene = HomeRing.For(input);
            if (scene.HeroAbove) return scene;
            input.GreetingHeight = greetingLines * 18f * HomeLayout.LineHeight;
            return HomeRing.For(input);
        }

        static void AssertHome(HomeRing.Scene scene, HomeRing.Input input, string what)
        {
            float w = input.Width, h = input.Height;
            Assert.IsTrue(scene.Fits, what);
            Assert.AreEqual(h, scene.ContentHeight, 0.5f, what + ": one screen, no scrolling");
            Assert.IsEmpty(HomeRing.Overlaps(scene, input.TopBottom), what + ": no overlaps, below the top bar");
            Assert.IsEmpty(HomeRing.OutsideScreen(scene, w), what + ": icons and pills inside the screen");
            Assert.IsFalse(HomeRing.CoversFlag(scene), what + ": the Mandir's flag stays visible");
            Assert.GreaterOrEqual(scene.IconSize, HomeRing.MinIconSize - 0.01f, what + ": readable icons");
            Assert.AreEqual(HomeRing.ImageAspect, scene.Image.Width / scene.Image.Height, 0.0001f, what + ": never stretched");
            Assert.AreEqual(w / 2f, scene.Image.CenterX, 0.01f, what + ": centred");
            Assert.LessOrEqual(scene.Image.Width, w + 0.01f, what);
            Assert.GreaterOrEqual(scene.Image.X + 208f / 2160f * scene.Image.Width, 8f, what + ": the gold ring whole (left)");
            Assert.LessOrEqual(scene.Image.X + 1940f / 2160f * scene.Image.Width, w - 8f, what + ": the gold ring whole (right)");
            foreach (var spot in HomeRing.Spots)
            {
                var icon = scene.Icons[(int)spot];
                if (input.Shown[(int)spot]) Assert.LessOrEqual(icon.Bottom, h - input.BarClear + 0.5f, $"{what}: {spot} above the bottom bar");
                else Assert.IsTrue(icon.IsEmpty, $"{what}: {spot} hidden");
            }
        }

        [Test]
        public void Home_EverySize_OneScreen_NoOverlaps_FlagFree([Values] bool child, [Values(1, 2)] int greetingLines)
        {
            foreach (var size in ScreenSizes.All)
            {
                var scene = Home(LayoutOf(size), child, greetingLines, out var input);
                AssertHome(scene, input, $"{size.Label}, {(child ? 5 : 7)} icons, greeting {greetingLines}");
            }
        }

        [Test]
        public void Home_IPad13_AtItsRealScale_OneScreen([Values] bool child)
        {
            float scale = UiScale.For(2048, 2732, 264f, isEditor: false);
            AssertHome(Home(new Vector2(2048f / scale, 2732f / scale), child, 1, out var input), input, "iPad 12.9 inch, device");
        }

        [Test]
        public void Home_PhonesKeepTheFullWidthPicture_TabletsGetANarrowerOne()
        {
            foreach (var size in new[] { ScreenSizes.Phone, ScreenSizes.ZFlip, ScreenSizes.FoldCover, ScreenSizes.SmallPhone })
                Assert.AreEqual(LayoutOf(size).x, Home(LayoutOf(size), false, 1, out _).Image.Width, 0.01f, size.Label);
            foreach (var size in new[] { ScreenSizes.Tablet, ScreenSizes.FoldOpen, ScreenSizes.FoldOpenTurned, ScreenSizes.IPad13 })
                Assert.Less(Home(LayoutOf(size), false, 1, out _).Image.Width, LayoutOf(size).x, size.Label);
            Assert.IsTrue(Home(LayoutOf(ScreenSizes.FoldOpenTurned), false, 1, out _).HeroBeside, "wider than tall: the logo beside the ring");
            Assert.IsFalse(Home(LayoutOf(ScreenSizes.FoldOpen), false, 1, out _).HeroBeside, "portrait: centred");
        }

        [Test]
        public void HomeBackground_FillsTheSides_OnlyBesideANarrowerPicture()
        {
            var background = new HomeBackground();
            background.Place(HomeRing.Fit(600f, 800f, 420f), HomeRing.HeaderFor(600f, 150f));
            foreach (var name in new[] { "sides", "mirror" })
                Assert.AreEqual(DisplayStyle.Flex, background.Q(name).style.display.value, name + " on a tablet");
            background.Place(HomeRing.Fit(412f, 915f), HomeRing.HeaderFor(412f, 150f));
            foreach (var name in new[] { "sides", "mirror" })
                Assert.AreEqual(DisplayStyle.None, background.Q(name).style.display.value, name + " on a phone");
        }

        [Test]
        public void Explore_SignUpBanner_ShrinksOnlyInANarrowRow()
        {
            Assert.AreEqual(HomeLayout.BannerFont, HomeLayout.BannerFontFor(430f, 392f), 0.01f, "phones: as before");
            float narrow = HomeLayout.BannerFontFor(430f, 200f);
            Assert.Less(narrow, HomeLayout.BannerFont);
            Assert.GreaterOrEqual(narrow, HomeLayout.BannerMinFont);
        }

        // ---- Folding and unfolding with the app open ----

        [Test]
        public void Bootstrap_ANewScreenSize_OnlyRescales()
        {
            var code = Source("Scripts/Core/AppBootstrap.cs");
            StringAssert.Contains("&& screen == lastScreen && Screen.dpi == lastDpi) return;", code, "size and dpi: the Fold's two screens differ");
            StringAssert.Contains("if (runtimePanel != null) runtimePanel.scale = CurrentScale();", code);
        }

        [Test]
        public void Text_ShrunkOnTheCover_IsFullSizeAgainWhenThereIsRoom()
        {
            Assert.IsTrue(TextFit.HasMoreRoom(120f, 200f));
            Assert.IsFalse(TextFit.HasMoreRoom(120f, 120f), "the same box: no loop");
            Assert.IsFalse(TextFit.HasMoreRoom(120f, 90f));
            Assert.IsFalse(TextFit.HasMoreRoom(-1f, 200f), "never shrunk");
        }

        /// <summary>The real Home in a panel: cover → open → turned → cover; the same screen, laid out again each time.</summary>
        [UnityTest]
        public IEnumerator RealHome_FoldAndUnfold_KeepsTheScreen_AndFitsEachTime()
        {
            Loc.Reset();
            foreach (var language in new[] { Loc.English, Loc.Gujarati }) Loc.Load(language, Source("Localization/" + language + ".json"));
            var auth = new AuthService(new ApiClient(new MemoryTokenStore()));
            var settings = new UserSettings(new MemoryStore(), new SignedIn());
            var app = new AppServices(new ApiClient(new MemoryTokenStore()), auth, null, settings, null, null);
            var window = ScriptableObject.CreateInstance<EditorWindow>();
            try
            {
                window.Show();
                var host = new VisualElement();
                host.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/_Project/UI/Styles/Theme.uss"));
                host.style.position = Position.Absolute;
                window.rootVisualElement.Add(host);
                var screens = new ScreenManager(host, app);
                var home = new HomeScreen();
                var root = (VisualElement)null;
                var covers = new List<Rect>();
                foreach (var size in new[] { ScreenSizes.FoldCover, ScreenSizes.FoldOpen, ScreenSizes.FoldOpenTurned, ScreenSizes.FoldCover })
                {
                    var layout = LayoutOf(size);
                    host.style.width = layout.x;
                    host.style.height = layout.y;
                    if (root == null)
                    {
                        screens.Push(home);
                        root = home.Root;
                    }
                    double until = EditorApplication.timeSinceStartup + 0.8;   // the first fade and the layout passes
                    for (int i = 0; i < 10 || EditorApplication.timeSinceStartup < until; i++) { window.Repaint(); yield return null; }

                    Assert.AreSame(home, screens.Current, size.Label + ": the same screen");
                    Assert.AreSame(root, home.Root, size.Label + ": not built again");
                    Assert.AreEqual(1, screens.Count, size.Label);
                    var page = root.worldBound;
                    Assert.AreEqual(layout.x, page.width, 1f, size.Label);
                    var scroll = root.Q<ScrollView>("scroll");
                    Assert.LessOrEqual(scroll.contentContainer.layout.height, scroll.contentViewport.layout.height + 1f, size.Label + ": nothing scrolls");
                    foreach (var icon in HomeIcons.Ring.Where(i => ChildSession.ShowsHomeIcon(i.Name, childSession: true)))
                    {
                        var box = root.Q<Button>(icon.Name).worldBound;
                        Assert.GreaterOrEqual(box.width, HomeRing.MinIconSize - 1f, $"{size.Label}: {icon.Name} readable");
                        Assert.IsTrue(box.xMin >= page.xMin - 1f && box.xMax <= page.xMax + 1f && box.yMin >= page.yMin - 1f && box.yMax <= page.yMax + 1f,
                            $"{size.Label}: {icon.Name} at {box} on the page {page}");
                    }
                    var tab = root.Q<Button>("nav-home").worldBound;
                    Assert.LessOrEqual(tab.yMax, page.yMax + 1f, size.Label + ": the bottom bar in place");
                    if (size.Label == ScreenSizes.FoldCover.Label) covers.Add(root.Q<Button>(HomeIcons.QuizzesName).worldBound);
                }
                Assert.AreEqual(covers[0].center.x, covers[1].center.x, 1f, "closed again: exactly as before");
                Assert.AreEqual(covers[0].center.y, covers[1].center.y, 1f);
                Assert.AreEqual(covers[0].width, covers[1].width, 1f);
            }
            finally
            {
                window.Close();
                Loc.Reset();
            }
        }

        /// <summary>A child's own session (nothing is sent to change settings).</summary>
        sealed class SignedIn : IAccountApi
        {
            public AuthResponse Current { get; } = new AuthResponse
            {
                account = new AccountView { accountType = "child" },
                profiles = new List<ProfileView> { new ProfileView { id = 12, username = "little_ram", avatarId = 3, isChild = true, mode = "satsang" } },
                activeProfileId = 12,
            };

            public System.Threading.Tasks.Task<ProfileView> UpdateProfile(long profileId, ProfilePatch patch) =>
                System.Threading.Tasks.Task.FromResult<ProfileView>(null);

            public System.Threading.Tasks.Task<AccountView> UpdateAccount(AccountPatch patch) =>
                System.Threading.Tasks.Task.FromResult(Current.account);
        }

        // ---- The other pages that are planned from the page size ----

        [Test]
        public void PuzzleGames_FitEverySize()
        {
            foreach (var size in ScreenSizes.All)
            {
                var page = LayoutOf(size);
                var words = WordSearchLayout.For(page.x, page.y);
                Assert.LessOrEqual(words.GridSide, Math.Min(page.x, WordSearchLayout.MaxGrid), size.Label);
                Assert.GreaterOrEqual(words.GridSide, 240f, size.Label + ": letters big enough to drag over");
                Assert.LessOrEqual(WordSearchLayout.Fixed + WordSearchLayout.PanelMin + words.GridSide, page.y + 1f, size.Label + ": Word Search on one page");
                foreach (var aspect in new[] { 0.75f, 1f, 1.5f })
                {
                    string what = $"{size.Label}, picture {aspect}";
                    var difference = DifferenceLayout.For(page.x, page.y, aspect);
                    Assert.LessOrEqual(DifferenceLayout.Height(difference), page.y + 1f, what + ": Guess the Difference on one page");
                    Assert.LessOrEqual(difference.PictureW, page.x, what);
                    var jigsaw = JigsawLayout.For(page.x, page.y, aspect, 4, 4);
                    Assert.LessOrEqual(JigsawLayout.Fixed + jigsaw.FieldH, page.y + 1f, what + ": Jigsaw on one page");
                    Assert.LessOrEqual(Math.Max(jigsaw.Board.W, jigsaw.Board.H), JigsawLayout.MaxBoard + 1f, what);
                    Assert.GreaterOrEqual(jigsaw.Board.X, -0.01f, what);
                    Assert.LessOrEqual(jigsaw.Board.X + jigsaw.Board.W, jigsaw.FieldW + 0.5f, what);
                }
            }
        }

        [Test]
        public void ShangarFirstPage_CardsAndTilesFitTheColumn()
        {
            foreach (var size in ScreenSizes.All)
            {
                var page = LayoutOf(size);
                float column = Math.Min(page.x, 520f) - 2f * ShringarPage.PagePad;
                Assert.LessOrEqual(2f * ShringarPage.CardSize(page.x, column) + ShringarPage.CardGap, column + 0.5f, size.Label);
                Assert.LessOrEqual(ShringarPage.SoonKeys.Length * ShringarPage.SoonTileSize(column), column + 2f * ShringarPage.PagePad + 0.5f, size.Label);
                Assert.LessOrEqual(ShringarPage.TitleWidth(page.x, page.y, column), column, size.Label);
            }
        }
    }
}
