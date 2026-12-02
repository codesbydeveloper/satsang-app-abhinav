using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Networking;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Game-style Home (client mockup + client art in Art/home, 2 Dec 2026): the client's pictures (renamed, specks
    /// cleaned, originals in docs/client-home-originals), home_bg visible (not under the navy gradient) and anchored so the
    /// Mandir sits whole on the bottom bar, the icons on its gold ring around a big Featured Today, gold status pills under
    /// the labels, one screen on 18:9 / 20:9 (16:9 scales down evenly), the white-text logo copy on a soft dark glow, top
    /// bar with pills, greeting, the bottom bar with the selected tab, the Daily Spin popup once per session, labels hidden
    /// where the picture has them (one flag per icon), texts en + gu.
    /// </summary>
    public class HomeRedesign2DecTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Repo => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));
        static string HomeArtFolder => Path.Combine(Project, "UI/Resources/Art/home");

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(Source($"Localization/{lang}.json")).Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        static VisualElement Load(string path) => Resources.Load<VisualTreeAsset>(path).Instantiate();

        /// <summary>Gujarati texts of the redesign: written by us, for the client's review (MILESTONES.md).</summary>
        public static readonly string[] GujaratiNeedsClientReview =
        {
            "common.close", "home.greeting_morning", "home.greeting_afternoon", "home.greeting_evening", "home.spin_free",
            "home.streak_pill", "home.streak_pill_none", "home.rank_pill", "home.soon_chip", "home.featured_title",
            "home.section_challenge", "home.section_quizzes", "home.section_puzzles", "home.nav_home", "home.nav_learn",
            "home.nav_play", "home.nav_dressup", "home.nav_more",
        };

        static readonly string[] ClientFiles =
        {
            "icon_spin", "icon_challenge", "icon_quizzes", "icon_invite", "icon_donate", "icon_puzzles", "nav_home", "nav_play",
            "nav_learn", "nav_dressup", "nav_more", "home_bg", "home_logo", "home_middle_frame", "home_avatar_frame", "home_bottom_bar",
        };

        // ---- Art ----

        /// <summary>PNG colour type (IHDR byte 25): 6 = RGBA, 4 = grey + alpha.</summary>
        static int PngColorType(string path)
        {
            var bytes = File.ReadAllBytes(path);
            Assert.Greater(bytes.Length, 26, path + ": a real PNG, not a Git LFS pointer (git lfs pull)");
            Assert.AreEqual(0x89, bytes[0], path + ": PNG signature");
            return bytes[25];
        }

        [TestCaseSource(nameof(ClientFiles))]
        public void ClientArt_RenamedInArtHome_OriginalKeptInDocs(string name)
        {
            Assert.IsTrue(File.Exists(Path.Combine(HomeArtFolder, name + ".png")), name);
            Assert.IsTrue(File.Exists(Path.Combine(Repo, "docs/client-home-originals", name + ".png")), name + ": the untouched original");
            int type = PngColorType(Path.Combine(HomeArtFolder, name + ".png"));
            if (name == "home_bg") return;   // the full-screen picture has no transparency (not needed)
            Assert.IsTrue(type == 6 || type == 4, name + ": transparent background (alpha channel)");
        }

        [Test]
        public void ClientArt_NoOldFileNames_ScriptsKept_WhiteHomeIconMade()
        {
            var names = Directory.GetFiles(HomeArtFolder, "*.png").Select(Path.GetFileNameWithoutExtension).ToList();
            Assert.IsFalse(names.Any(n => n.Contains("ChatGPT") || n.Contains(" ")), "clear names only: " + string.Join(", ", names));
            CollectionAssert.IsSubsetOf(names, ClientFiles.Append("nav_home_white").Append("home_logo_dark_bg").ToList());
            Assert.AreEqual(6, PngColorType(Path.Combine(HomeArtFolder, "nav_home_white.png")), "the white Home tab icon is transparent");
            foreach (var script in new[] { "clean_specks.ps1", "make_nav_home_white.ps1", "make_logo_dark_bg.ps1" })
                Assert.IsTrue(File.Exists(Path.Combine(Repo, "docs/client-home-originals", script)), script + ": the one-time script is kept with the originals");
            Assert.IsFalse(Directory.Exists(Path.Combine(Project, "UI/Resources/Art/home/originals")), "originals never in Assets");
        }

        [Test]
        public void Import_Background2048_Icons512_NoMipmaps_AlphaKept()
        {
            var import = Source("Editor/ArtImportSettings.cs");
            StringAssert.Contains("HomeBackgroundMaxSize = 2048", import);
            StringAssert.Contains("HomeIconMaxSize = 512", import);
            StringAssert.Contains("assetPath.StartsWith(HomeFolder) ? HomeMaxSize(assetPath)", import);
            StringAssert.Contains("importer.mipmapEnabled = false;", import);
            StringAssert.Contains("importer.alphaIsTransparency = true;", import);
            StringAssert.Contains("GetVersion() => 9", import, "re-imports the art");
            StringAssert.Contains("*.png filter=lfs", File.ReadAllText(Path.Combine(Repo, ".gitattributes")), "PNGs in Git LFS");
        }

        [Test]
        public void Icons_EveryPictureExists_FlagsPerIcon()
        {
            foreach (var icon in HomeIcons.Ring.Concat(HomeIcons.Nav))
            {
                if (icon.Picture != null) Assert.IsNotNull(Resources.Load<Texture2D>(icon.Picture), icon.Name + ": " + icon.Picture);
                if (icon.SelectedPicture != null) Assert.IsNotNull(Resources.Load<Texture2D>(icon.SelectedPicture), icon.Name);
                // The client's pictures carry their (English) label: our own label is hidden so it never shows twice.
                Assert.AreEqual(icon.Picture == null, icon.ShowsOwnLabel, icon.Name);
            }
            foreach (var path in new[] { HomeIcons.Background, HomeIcons.Logo, HomeIcons.LogoOriginal, HomeIcons.CardFrame, HomeIcons.AvatarFrame, HomeIcons.BottomBar })
                Assert.IsNotNull(Resources.Load<Texture2D>(path), path);

            Assert.AreEqual(new[] { "spin-button", "challenge-button", "quizzes-button", "news-button", "invite-button", "puzzles-button", "donate-button" },
                HomeIcons.Ring.Select(i => i.Name).ToArray());
            Assert.AreEqual(new[] { "challenge-button", "quizzes-button", "puzzles-button" },
                HomeIcons.Ring.Where(i => i.ComingSoon).Select(i => i.Name).ToArray(), "Coming Soon until M3");
            Assert.AreEqual(new[] { "nav-home", "nav-learn", "nav-play", "nav-dressup", "nav-more" }, HomeIcons.Nav.Select(i => i.Name).ToArray());
            Assert.AreEqual(new[] { "nav-learn", "nav-play" }, HomeIcons.Nav.Where(i => i.ComingSoon).Select(i => i.Name).ToArray());
            var news = HomeIcons.Ring.Single(i => i.Name == HomeIcons.NewsName);
            Assert.IsFalse(news.TextInImage, "News has no client picture: our own en / gu label");
        }

        [Test]
        public void Icons_SwitchingToTextFreePictures_IsOneFlag()
        {
            var withText = new HomeIcons.Icon("x", "Art/home/icon_spin", "home.section_spin", textInImage: true);
            var textFree = new HomeIcons.Icon("x", "Art/home/icon_spin", "home.section_spin", textInImage: false);
            Assert.IsFalse(withText.ShowsOwnLabel, "label in the picture: ours hidden");
            Assert.IsTrue(textFree.ShowsOwnLabel, "text-free picture: our localized label");
            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("bool own = item.Icon.ShowsOwnLabel;", code);
            StringAssert.Contains("if (own) SetText(label, item.Icon.LabelKey);", code);
        }

        // ---- The scene: home_bg "cover" as the only background, icons on its gold ring, logo + greeting + card inside ----

        /// <summary>
        /// A phone's measured sizes: top bar ≈ 132 dp (compact on 16:9: ≈ 108 dp and the bar on the screen edge), a
        /// one-line greeting inside the ring, the bar's height from its width.
        /// </summary>
        static HomeRing.Input Phone(float w, float h, float spinPill = 112f, float greeting = 26f)
        {
            bool compact = HomeRing.CompactTopBar(w, h);
            float bar = HomeScreen.BarHeightFor(Math.Min(w, 520f) - 16f) + (compact ? 0f : 8f);
            var input = new HomeRing.Input { Width = w, Height = h, BarClear = bar, TopBottom = compact ? 108f : 132f, GreetingHeight = greeting };
            input.StatusWidth[(int)HomeRing.Spot.TopLeft] = spinPill;
            foreach (var soon in new[] { HomeRing.Spot.TopRight, HomeRing.Spot.Left, HomeRing.Spot.LowerRight }) input.StatusWidth[(int)soon] = 44f;
            return input;
        }

        static void AssertCovers(HomeRing.Scene scene, float w, string what)
        {
            var img = scene.Image;
            Assert.AreEqual(HomeRing.ImageAspect, img.Width / img.Height, 0.0001f, what + ": never stretched");
            Assert.LessOrEqual(img.X, 0.001f, what + ": no gap on the left");
            Assert.GreaterOrEqual(img.Right, w - 0.001f, what + ": no gap on the right");
            Assert.LessOrEqual(img.Y, 0.001f, what + ": no gap at the top");
            Assert.AreEqual(scene.ContentHeight, img.Bottom, 0.01f, what + ": anchored to the bottom, no gap there");
            Assert.AreEqual(w / 2f, img.CenterX, 0.01f, what + ": centred, the overflow cropped evenly");
            float scale = Math.Max(w / 2160f, scene.ContentHeight / 3840f);
            Assert.AreEqual(2160f * scale, img.Width, 0.01f, what + ": scale = max(screenW / imgW, screenH / imgH)");
        }

        [Test]
        public void Background_OnlyHomeBg_CoverInOneRect_NoStripsNoFill()
        {
            // First build: the navy gradient lay over home_bg. Second build: the picture was narrower than the screen
            // and its edge pixels were stretched into the gaps (stripes, a vertical line behind the greeting).
            var app = Source("Scripts/UI/AppScreen.cs");
            StringAssert.Contains("if (Look == ScreenLook.Navy && !FestiveBackground && NavyGradient)", app);
            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("protected override bool NavyGradient => false;", code);
            StringAssert.Contains("public override bool FestiveBackground => false;", code, "no festive background on Home");
            StringAssert.Contains("hubContent.Insert(0, background);", code, "first child of the scene: behind everything, scrolls with the icons");
            StringAssert.Contains("background.Place(scene.Image);", code);
            var bg = Source("Scripts/UI/Art/HomeBackground.cs");
            StringAssert.Contains("style.overflow = Overflow.Hidden;", bg, "the cover overflow is clipped, not squeezed");
            StringAssert.Contains("Length.Percent(100), Length.Percent(100)", bg, "the picture exactly once in its own rect: UVs 0–1");
            StringAssert.Contains("Repeat.NoRepeat", bg);
            StringAssert.Contains("texture.wrapMode = TextureWrapMode.Clamp;", bg);
            StringAssert.DoesNotContain("backgroundColor", bg, "no fill colour behind the picture");
            StringAssert.DoesNotContain("backgroundPosition", bg, "no stretched edge strips");
            StringAssert.Contains("importer.wrapMode = UnityEngine.TextureWrapMode.Clamp;", Source("Editor/ArtImportSettings.cs"));
            Assert.IsNotNull(Resources.Load<Texture2D>(HomeIcons.Background), "home_bg loads from Resources/Art/home");
            var screen = Load("Screens/Home");
            Assert.IsNull(screen.Q(className: BrandArt.BackgroundClass), "no navy gradient in the markup");
            Assert.IsNull(screen.Q(className: "setup-background"), "no festive background");
            Assert.IsNull(screen.Q(className: "ambient-background"));
        }

        [TestCase(412, 732, TestName = "Scene_16to9")]
        [TestCase(412, 824, TestName = "Scene_18to9")]
        [TestCase(412, 892, TestName = "Scene_19_5to9")]
        [TestCase(412, 916, TestName = "Scene_20to9")]
        [TestCase(412, 961, TestName = "Scene_21to9")]
        [TestCase(360, 640, TestName = "Scene_Small16to9")]
        [TestCase(360, 840, TestName = "Scene_Small21to9")]
        public void Scene_Cover_NoGapsOnAnyEdge_OneScreen_MandirWhole(float w, float h)
        {
            foreach (var spin in new[] { 0f, 112f, 150f })
            foreach (var greeting in new[] { 0f, 26f, 52f })
            {
                string what = $"{w} x {h}, spin pill {spin}, greeting {greeting}";
                var input = Phone(w, h, spin, greeting);
                var scene = HomeRing.For(input);
                AssertCovers(scene, w, what);
                Assert.AreEqual(h, scene.ContentHeight, 0.01f, what + ": one screen, no scrolling");
                Assert.IsTrue(scene.Fits, what);
                Assert.IsEmpty(HomeRing.Overlaps(scene, input.TopBottom), what);
                Assert.LessOrEqual(scene.MandirBase, h - input.BarClear + 0.5f, what + ": the Mandir is whole above the bottom bar");
                Assert.GreaterOrEqual(scene.IconSize, HomeRing.MinIconShare * w - 0.01f, what);
                Assert.LessOrEqual(scene.IconSize, HomeRing.IconShare * w + 0.01f, what);
            }
            if (h / w >= 1.95f && w >= 400f) Assert.AreEqual(HomeRing.IconShare * w, HomeRing.For(Phone(w, h)).IconSize, 0.01f, "18:9 and taller: icons 26 % of the width (narrower phones may go a little smaller)");
        }

        [Test]
        public void Scene_IconsSitOnTheGoldRing_SameCoverTransform()
        {
            // Every icon at its point of the ring in the cover-placed picture. Where the cover crop cuts the ring's side
            // ornaments off (18:9 and taller), Quizzes / News are pulled in just enough to be whole (same height).
            foreach (var (w, h) in new[] { (412f, 732f), (412f, 824f), (412f, 916f), (412f, 961f) })
            {
                var scene = HomeRing.For(Phone(w, h));
                Assert.AreEqual(HomeRing.Cover(w, h).X, scene.Image.X, 0.01f, "the same cover transform as the picture");
                Assert.AreEqual(HomeRing.Cover(w, h).Y, scene.Image.Y, 0.01f);
                float minX = scene.IconSize * (0.5f - HomeRing.IconVisibleLeft) + HomeRing.EdgeMargin;
                foreach (var spot in HomeRing.Spots)
                {
                    HomeRing.PointOf(scene.Image, spot, out float x, out float y);
                    var icon = scene.Icons[(int)spot];
                    Assert.AreEqual(y, icon.CenterY, 0.01f, $"{w} x {h} {spot}: on the ring (height)");
                    Assert.AreEqual(Math.Max(minX, Math.Min(w - minX, x)), icon.CenterX, 0.01f, $"{w} x {h} {spot}: on the ring");
                    if (spot != HomeRing.Spot.Left && spot != HomeRing.Spot.Right) Assert.AreEqual(x, icon.CenterX, 0.01f, $"{w} x {h} {spot}: exactly on the ring");
                    Assert.GreaterOrEqual(HomeRing.Visible(icon).X, -0.01f, spot + ": never cut off");
                    Assert.LessOrEqual(HomeRing.Visible(icon).Right, w + 0.01f, spot + ": never cut off");
                }
            }

            var scene20 = HomeRing.For(Phone(412, 916));
            HomeRing.Box I(HomeRing.Spot s) => scene20.Icons[(int)s];
            Assert.Less(I(HomeRing.Spot.TopLeft).CenterX, I(HomeRing.Spot.TopRight).CenterX);
            Assert.Less(I(HomeRing.Spot.TopLeft).CenterY, I(HomeRing.Spot.Left).CenterY, "Daily Spin top-left, Quizzes left");
            Assert.AreEqual(I(HomeRing.Spot.Left).CenterY, I(HomeRing.Spot.Right).CenterY, 0.01f, "Quizzes left, News right");
            Assert.Less(I(HomeRing.Spot.LowerLeft).CenterY, I(HomeRing.Spot.Bottom).CenterY, "Donate bottom-centre");
            Assert.AreEqual(scene20.Image.X + HomeRing.RingCenterX * scene20.Image.Width, I(HomeRing.Spot.Bottom).CenterX, 0.01f);
            Assert.AreEqual(HomeRing.Spot.TopLeft, HomeIcons.Ring.Single(i => i.Name == HomeIcons.SpinName).Spot);
            Assert.AreEqual(HomeRing.Spot.TopRight, HomeIcons.Ring.Single(i => i.Name == "challenge-button").Spot);
            Assert.AreEqual(HomeRing.Spot.Left, HomeIcons.Ring.Single(i => i.Name == "quizzes-button").Spot);
            Assert.AreEqual(HomeRing.Spot.Right, HomeIcons.Ring.Single(i => i.Name == HomeIcons.NewsName).Spot);
            Assert.AreEqual(HomeRing.Spot.LowerLeft, HomeIcons.Ring.Single(i => i.Name == "invite-button").Spot);
            Assert.AreEqual(HomeRing.Spot.LowerRight, HomeIcons.Ring.Single(i => i.Name == "puzzles-button").Spot);
            Assert.AreEqual(HomeRing.Spot.Bottom, HomeIcons.Ring.Single(i => i.Name == HomeIcons.DonateName).Spot);
            Assert.AreEqual(7, HomeIcons.Ring.Select(i => i.Spot).Distinct().Count(), "one icon per spot");
        }

        [Test]
        public void Scene_LogoGreetingAndCard_InsideTheRing_NeverStretched()
        {
            foreach (var (w, h) in new[] { (412f, 732f), (412f, 824f), (412f, 916f), (412f, 961f), (600f, 960f) })
            {
                var scene = HomeRing.For(Phone(w, h));
                var img = scene.Image;
                float cx = img.X + HomeRing.RingCenterX * img.Width, ring = 2f * HomeRing.RingRadiusX * img.Width;
                float inTop = img.Y + HomeRing.InsideTopV * img.Height, inBottom = img.Y + HomeRing.InsideBottomV * img.Height;
                string what = $"{w} x {h}";
                foreach (var box in new[] { scene.LogoVisible, scene.Greeting, scene.Card })
                {
                    Assert.AreEqual(cx, box.CenterX, 0.01f, what + ": centred in the ring");
                    Assert.GreaterOrEqual(box.Y, inTop - 0.01f, what + ": inside the ring (top)");
                    Assert.LessOrEqual(box.Bottom, inBottom + 0.01f, what + ": inside the ring (bottom)");
                }
                Assert.Less(scene.LogoVisible.Bottom, scene.Greeting.Y, what + ": logo, then the greeting");
                Assert.Less(scene.Greeting.Bottom, scene.Card.Y, what + ": then Featured Today");
                Assert.AreEqual(HomeRing.CardAspect, scene.Card.Width / scene.Card.Height, 0.01f, what + ": the frame is never stretched");
                Assert.AreEqual(HomeRing.LogoAspect, scene.Logo.Width / scene.Logo.Height, 0.01f, what + ": the logo is never stretched");
                Assert.LessOrEqual(scene.Card.Width, HomeRing.CardRingShare * ring + 0.01f, what + ": at most 60 % of the ring");
                Assert.GreaterOrEqual(scene.Card.Width, HomeRing.CardMinRingShare * ring - 0.01f, what);
                Assert.GreaterOrEqual(scene.Logo.Width, HomeRing.LogoMinShare * Math.Min(w, 520f) - 0.01f, what);
            }
            var s20 = HomeRing.For(Phone(412, 916));
            Assert.GreaterOrEqual(s20.Card.Width, 0.5f * 2f * HomeRing.RingRadiusX * s20.Image.Width, "20:9: a big card");
        }

        [Test]
        public void Scene_NeverOverlaps_OnEveryScreenSize()
        {
            for (int w = 320; w <= 1000; w += 80)
            for (int h = 480; h <= 1400; h += 80)
            foreach (var spin in new[] { 0f, 150f })
            {
                var input = Phone(w, h, spin, 52f);
                var scene = HomeRing.For(input);
                AssertCovers(scene, w, $"{w} x {h}");
                Assert.IsTrue(scene.Fits, $"{w} x {h}");
                Assert.IsEmpty(HomeRing.Overlaps(scene, input.TopBottom), $"{w} x {h}, spin pill {spin}");
                Assert.GreaterOrEqual(scene.ContentHeight, h - 0.01f);
            }
        }

        [Test]
        public void Scene_ShorterThan16to9_ScrollsWithThePicture_CompactTopBarOn16to9()
        {
            var input = Phone(915, 412);   // a tablet in landscape
            var scene = HomeRing.For(input);
            Assert.Greater(scene.ContentHeight, 412f, "the ring needs room below the top bar: it scrolls");
            AssertCovers(scene, 915, "landscape");
            Assert.IsEmpty(HomeRing.Overlaps(scene, input.TopBottom));
            Assert.IsTrue(HomeRing.CompactTopBar(412, 732), "16:9");
            Assert.IsFalse(HomeRing.CompactTopBar(412, 824), "18:9");
            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("Root.EnableInClassList(CompactClass, HomeRing.CompactTopBar(view.width, view.height));", code);
            StringAssert.Contains("var scene = HomeRing.For(input);", code);
            StringAssert.Contains("hubContent.style.height = scene.ContentHeight;", code);
            StringAssert.Contains("featuredFrame.style.left = -HomeRing.FrameLeft * fw;", code);
            StringAssert.Contains(".home--compact .home-nav-dock", Source("UI/Resources/Screens/HomeHub.uss"), "16:9: the bar on the edge, the Mandir whole");
        }

        [Test]
        public void StatusPills_GoldUnderTheLabel()
        {
            var uss = Source("UI/Resources/Screens/HomeHub.uss");
            StringAssert.Contains(".home-ring__under {", uss);
            StringAssert.Contains("top: 90%;", uss, "= HomeRing.StatusTop: directly under the label in the picture");
            Assert.AreEqual(0.90f, HomeRing.StatusTop, 0.0001f);
            var status = uss.Substring(uss.IndexOf(".home-status {", StringComparison.Ordinal));
            status = status.Substring(0, status.IndexOf('}'));
            StringAssert.Contains("background-color: var(--color-festive-gold);", status, "a gold pill");
            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("item.Pill.AddToClassList(\"home-status\");", code);
            StringAssert.Contains("if (icon.ComingSoon) SetText(item.Pill, \"home.soon_chip\");", code, "Soon is a pill under the label too");
            StringAssert.Contains("spinStatus = item.Pill;", code, "Free Spin Ready! / Next spin in …");
            StringAssert.Contains("item.Pill.style.fontSize = PillFont * pillScale;", code);
            StringAssert.DoesNotContain("home-ring__soon", code + uss, "no chip on top of the icon any more");
            Assert.AreEqual(1f, HomeRing.StatusScaleFor(412), 0.001f);
        }

        /// <summary>Pixels of "Satsang" (x 700–1774, y 120–560 of the 1774 × 887 logo) that are still dark navy.</summary>
        static int DarkNavyPixels(string path)
        {
            var tex = new Texture2D(2, 2);
            try
            {
                Assert.IsTrue(tex.LoadImage(File.ReadAllBytes(path)), path);
                int count = 0;
                for (int y = 120; y < 560; y += 2)
                for (int x = 700; x < tex.width; x += 2)
                {
                    var c = (Color32)tex.GetPixel(x, tex.height - 1 - y);   // texture rows start at the bottom
                    if (c.a > 128 && c.b - Math.Max(c.r, c.g) > 30 && c.r < 120) count++;
                }
                return count;
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        [Test]
        public void Logo_HomeShowsTheWhiteSatsangCopy_OriginalKept_SoftDarkGlow()
        {
            Assert.AreEqual("Art/home/home_logo_dark_bg", HomeIcons.Logo, "Home shows the copy");
            Assert.AreEqual("Art/home/home_logo", HomeIcons.LogoOriginal);
            var copy = Path.Combine(HomeArtFolder, "home_logo_dark_bg.png");
            var original = Path.Combine(HomeArtFolder, "home_logo.png");
            Assert.AreEqual(6, PngColorType(copy), "transparency kept");
            Assert.Greater(DarkNavyPixels(original), 1000, "the client's original has navy \"Satsang\" letters (unchanged)");
            Assert.AreEqual(0, DarkNavyPixels(copy), "no navy left in \"Satsang\" (the g's descender too)");
            Assert.IsNotNull(Resources.Load<Texture2D>(HomeIcons.Logo));
            Assert.IsTrue(File.Exists(Path.Combine(Repo, "docs/client-home-originals/make_logo_dark_bg.ps1")), "the one-time script is kept");
            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("HomeArt.Show(homeLogo, HomeIcons.Logo);", code);
            StringAssert.DoesNotContain("HomeIcons.LogoOriginal", code, "never the navy original on Home");
            StringAssert.Contains("logoShade.style.backgroundImage = new StyleBackground(HomeArt.LogoShade);", code);
            Assert.Greater(AnimationConfig.HomeLogoShade.a, 0.3f, "dark enough to read on the bright parts");
            Assert.Less(AnimationConfig.HomeLogoShade.a, 0.8f, "a soft glow, never a solid patch");
            StringAssert.Contains("\"home_logo_dark_bg.png\"", Source("Editor/ArtImportSettings.cs"), "imported like the logo (1024)");
        }

        [Test]
        public void TopBar_BiggerAvatar_PillsWithIcons_GreetingWithLinesAndSparkles()
        {
            var uss = Source("UI/Resources/Screens/HomeHub.uss");
            StringAssert.Contains("width: 76px;", uss, "a bigger avatar frame");
            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("OnClick(\"rank-pill\", ComingSoon).Insert(0, new HomeGlyph(HomeGlyph.Kind.Trophy));", code);
            StringAssert.Contains("streakPillButton.Insert(0, new HomeGlyph(HomeGlyph.Kind.Flame));", code);
            StringAssert.Contains("new HomeGlyph(HomeGlyph.Kind.Sparkle)", code);
            StringAssert.Contains("greetingRow.style.width = scene.GreetingWidth;", code, "inside the ring, between the side icons");
            var root = Load("Screens/Home");
            Assert.IsNotNull(root.Q("sparks-chip").Q(className: "art--spark"), "Sparks: the Spark icon");
            var row = root.Q("greeting-row");
            Assert.AreEqual(2, row.Query(className: "home-greeting__line").ToList().Count, "a gold line on both sides");
            Assert.IsNotNull(row.Q("greeting-sparkle-left"));
            Assert.IsNotNull(row.Q("greeting-sparkle-right"));
            Assert.AreEqual(row, root.Q<Label>("greeting").parent);
            var text = uss.Substring(uss.IndexOf(".home-greeting__text", StringComparison.Ordinal));
            text = text.Substring(0, text.IndexOf('}'));
            StringAssert.Contains("NotoSans-Bold", text, "bold");
        }
        // ---- Motion ----

        [Test]
        public void Motion_GlowPulseAndTapBounce_RespectReduceMotion()
        {
            var motion = Source("Scripts/UI/Motion/Motion.cs");
            var tap = motion.Substring(motion.IndexOf("public static void TapBounce", StringComparison.Ordinal));
            tap = tap.Substring(0, tap.IndexOf("\n        }", StringComparison.Ordinal));
            StringAssert.Contains("if (AnimationConfig.ReduceMotion) return;", tap);
            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("Motion.TapBounce(button);", code);
            StringAssert.Contains("Motion.Breathe(item.Glow, AnimationConfig.HomePulseScale", code, "the ready spin glows (Breathe: still with reduce motion, paused off screen)");
            StringAssert.Contains("spinPulse?.Dispose();", code);
            Assert.Less(AnimationConfig.HomeTapScale, 1f);
            Assert.LessOrEqual(AnimationConfig.HomePulseScale, 1.05f, "gentle, never bouncy");
        }

        // ---- Daily Spin popup ----

        [Test]
        public void SpinPopup_OncePerProfilePerSession_NeverParentAreaOrOffline()
        {
            var session = new SpinPopupSession();
            var ready = new SpinStatus { available = true };
            Assert.IsFalse(session.TryClaim(0, ready, offline: false), "parent area: no playing profile");
            Assert.IsFalse(session.TryClaim(5, ready, offline: true), "offline: a spin needs the server");
            Assert.IsFalse(session.TryClaim(5, new SpinStatus { available = false }, false), "not ready");
            Assert.IsFalse(session.TryClaim(5, null, false), "not known yet");
            Assert.IsTrue(session.TryClaim(5, ready, false), "opens once");
            Assert.IsFalse(session.TryClaim(5, ready, false), "not again in the same session after closing");
            Assert.IsTrue(session.TryClaim(6, ready, false), "another child on this device gets its own");
            session.Reset();
            Assert.IsTrue(session.TryClaim(5, ready, false));

            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("await home.RefreshSpin(id);", code, "decided on the server's answer");
            StringAssert.Contains("SpinPopupSession.Current.TryClaim(id, App.Home?.CachedSpin(id), Offline)", code);
            StringAssert.Contains("App.Screens.Current != this", code, "only while Home is on top");
        }

        // ---- Top bar, greeting ----

        [TestCase(5, HomeGreeting.Morning)]
        [TestCase(11, HomeGreeting.Morning)]
        [TestCase(12, HomeGreeting.Afternoon)]
        [TestCase(16, HomeGreeting.Afternoon)]
        [TestCase(17, HomeGreeting.Evening)]
        [TestCase(23, HomeGreeting.Evening)]
        [TestCase(2, HomeGreeting.Evening)]
        public void Greeting_ByLocalTime(int hour, string key) => Assert.AreEqual(key, HomeGreeting.KeyFor(hour));

        [Test]
        public void Markup_TopBarPillsLogoRingBarAndPopups()
        {
            var root = Load("Screens/Home");
            var top = root.Q("profile-card");
            foreach (var name in new[] { "avatar-frame", "avatar-slot", "username", "badges", "music-button", "sparks-chip", "rank-pill", "streak-pill" })
                Assert.IsNotNull(top.Q(name), name);
            foreach (var name in new[] { "home-logo", "logo-shade", "greeting", "greeting-row", "ring", "featured-card", "featured-frame", "nav-dock", "bottom-nav", "nav-bar", "nav-items",
                         "streak-popup", "more-sheet", "celebration-popup" })
                Assert.IsNotNull(root.Q(name), name);
            Assert.AreEqual("#home.featured_title", root.Q("featured-card").Q<Label>(className: "home-featured__title").text);
            Assert.AreEqual("#home.coming_soon_chip", root.Q<Label>("featured-status").text, "Coming Soon until quizzes exist (M3)");
            Assert.IsNull(root.Q("news-list"), "the old card list is gone");
            Assert.IsNull(root.Q("spin-card"));
            Assert.IsNull(root.Q("dressup-card"));

            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("OnClick(\"streak-pill\", OpenStreak)", code);
            StringAssert.Contains("OnClick(\"rank-pill\", ComingSoon)", code);
            StringAssert.Contains("OnClick(\"music-button\", OpenMusic)", code);
            StringAssert.Contains("HomeGreeting.KeyFor(DateTime.Now)", code);
            StringAssert.Contains("hubContent.Insert(0, background);", code);
            StringAssert.Contains("public override bool FestiveBackground => false;", code);
        }

        // ---- Bottom bar ----

        [Test]
        public void BottomBar_SelectedTab_HomeOrange_OthersOnTheOrangePill()
        {
            Assert.AreEqual("Art/home/nav_home", HomeIcons.Nav[0].SelectedPicture, "Home selected = the client's orange button");
            Assert.AreEqual("Art/home/nav_home_white", HomeIcons.Nav[0].Picture, "Home unselected = the white house");
            var uss = Source("UI/Resources/Screens/HomeHub.uss");
            StringAssert.Contains(".home-nav__item--selected > .home-nav__pill", uss, "other tabs: the orange glowing pill when selected");
            StringAssert.Contains(".home-nav__item--selected.home-nav__item--home > .home-nav__pill", uss, "never under the orange Home button");
            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("pill.AddToClassList(BrandArt.OrangeFillClass);", code);
            StringAssert.Contains("selected && item.Icon.SelectedPicture != null ? item.Icon.SelectedPicture : item.Icon.Picture", code);
            StringAssert.Contains("case TabDressUp:", code);
            StringAssert.Contains("App.Screens.Push(new DressUpScreen());", code);
            var onShow = code.Substring(code.IndexOf("protected override void OnShow()", StringComparison.Ordinal));
            onShow = onShow.Substring(0, onShow.IndexOf("\n        }", StringComparison.Ordinal));
            StringAssert.Contains("SelectTab(TabHome);", onShow, "back from Dress Up / More: Home is the tab again");
            Assert.AreEqual(412f / HomeScreen.BarPillWidth / HomeScreen.BarAspect * HomeScreen.BarPillHeight, HomeScreen.BarHeightFor(412f), 0.01f);
            Assert.Greater(HomeScreen.BarHeightFor(412f), 56f, "a comfortable tap height on phones");
            Assert.Less(HomeScreen.BarHeightFor(520f), 90f, "capped by the 520 dp column on tablets");
        }

        [Test]
        public void More_SettingsFeedbackSparksMusicSwitchAvatarSoon()
        {
            var sheet = Load("Screens/Home").Q("more-sheet");
            foreach (var name in new[] { "settings-button", "feedback-button", "my-sparks-button", "music-row", "switch-button", "avatar-soon", "preview-button" })
                Assert.IsNotNull(sheet.Q<Button>(name), name);
            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("SettingsScreen.Open(App)", code, "a parent's child still needs the Parent PIN (SettingsScreen.Open)");
            StringAssert.Contains("new ParentHomeScreen(asSwitcher: true)", code);
            StringAssert.Contains("switchButton.style.display = buttons.Switch", code, "Switch player only for a parent's child");
            StringAssert.Contains("BuildMode.DevOnly(OnClick(\"preview-button\"", code, "UI preview never in release builds");
            StringAssert.Contains("if (IsOpen(moreSheet)) { CloseMore(); return true; }", code, "Android Back closes the sheet first");
        }

        // ---- Texts ----

        [Test]
        public void Texts_EnAndGu_SameKeys_GujaratiMarkedForReview()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            foreach (var key in GujaratiNeedsClientReview)
            {
                Assert.IsTrue(en.ContainsKey(key), "en: " + key);
                Assert.IsFalse(string.IsNullOrWhiteSpace(gu[key]), "gu: " + key);
                Assert.AreEqual(en[key].Contains("{0}"), gu[key].Contains("{0}"), key);
            }
            Assert.AreEqual("Good Morning, {0}", en["home.greeting_morning"]);
            Assert.AreEqual("Free Spin Ready!", en["home.spin_free"]);
            Assert.AreEqual("{0} Day Streak", en["home.streak_pill"]);
            Assert.AreEqual("Featured Today", en["home.featured_title"]);
            StringAssert.Contains("Home redesign", File.ReadAllText(Path.Combine(Repo, "MILESTONES.md")), "the Gujarati review item");
        }
    }
}
