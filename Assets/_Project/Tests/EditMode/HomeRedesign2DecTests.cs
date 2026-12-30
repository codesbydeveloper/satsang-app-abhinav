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

        /// <summary>
        /// The client's later pictures (12 Dec 2026), renamed to the project's names: the Gujarati copies (the English
        /// icon's name + "_gu"; Home: its selected, orange look) and the News &amp; Updates icon (+ its Gujarati copy, 14 Dec 2026).
        /// </summary>
        static readonly string[] LaterClientFiles =
        {
            "icon_spin_gu", "icon_challenge_gu", "icon_quizzes_gu", "icon_invite_gu", "icon_donate_gu", "icon_puzzles_gu",
            "nav_home_gu", "nav_learn_gu", "nav_play_gu", "nav_dressup_gu", "nav_more_gu", "icon_news",
            "icon_news_gu",   // the Gujarati News & Updates picture (14 Dec 2026)
            "nav_home_white_gu",   // the Gujarati white, unselected Home tab (15 Dec 2026)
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
            CollectionAssert.IsSubsetOf(names, ClientFiles.Concat(LaterClientFiles).Append("nav_home_white").Append("home_logo_dark_bg").Append("home_header").ToList());
            Assert.AreEqual(6, PngColorType(Path.Combine(HomeArtFolder, "nav_home_white.png")), "the white Home tab icon is transparent");
            foreach (var later in LaterClientFiles)
            {
                Assert.IsTrue(File.Exists(Path.Combine(HomeArtFolder, later + ".png")), later);
                Assert.IsTrue(File.Exists(Path.Combine(HomeArtFolder, later + ".png.meta")), later + ": with its .meta");
                int type = PngColorType(Path.Combine(HomeArtFolder, later + ".png"));
                Assert.IsTrue(type == 6 || type == 4, later + ": transparent background (alpha channel)");
            }
            foreach (var script in new[] { "clean_specks.ps1", "make_nav_home_white.ps1", "make_logo_dark_bg.ps1", "make_home_header.ps1" })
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
            // At least the version that brought the Home art (later art bumps it again: never an exact number here).
            Assert.GreaterOrEqual(new SatsangSpark.Editor.ArtImportSettings().GetVersion(), 11u, "re-imports the art");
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
            foreach (var path in new[] { HomeIcons.Background, HomeIcons.Header, HomeIcons.Logo, HomeIcons.LogoOriginal, HomeIcons.CardFrame, HomeIcons.AvatarFrame, HomeIcons.BottomBar })
                Assert.IsNotNull(Resources.Load<Texture2D>(path), path);

            Assert.AreEqual(new[] { "spin-button", "challenge-button", "quizzes-button", "news-button", "invite-button", "puzzles-button", "donate-button" },
                HomeIcons.Ring.Select(i => i.Name).ToArray());
            Assert.AreEqual(new[] { "challenge-button" },
                HomeIcons.Ring.Where(i => i.ComingSoon).Select(i => i.Name).ToArray(), "Quizzes and Puzzles are open since M3");
            Assert.AreEqual(new[] { "nav-home", "nav-learn", "nav-play", "nav-dressup", "nav-more" }, HomeIcons.Nav.Select(i => i.Name).ToArray());
            Assert.AreEqual(new[] { "nav-play" }, HomeIcons.Nav.Where(i => i.ComingSoon).Select(i => i.Name).ToArray(), "Learn has its PDFs and Sabhas; Play waits for Bhakti Blast");
            var news = HomeIcons.Ring.Single(i => i.Name == HomeIcons.NewsName);
            Assert.IsTrue(news.TextInImage, "News: the client's picture with its label (12 Dec 2026)");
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

        // ---- The scene on real phones (phone test, 2 Dec 2026): the whole ring, icons inside the screen, Donate above
        //      the flag, pills on one line, the greeting in two lines; 360 × 800, 393 × 873, 412 × 915 at font 1.0–1.3 ----

        static readonly (float W, float H)[] PhoneSizes = { (360f, 800f), (393f, 873f), (412f, 915f) };
        static readonly float[] FontScales = { 1f, 1.15f, 1.3f };

        /// <summary>
        /// A phone's measured sizes at an Android font scale <paramref name="fs"/>: the top bar (avatar row ≥ 91 dp, text
        /// rows grow with the font; compact on 16:9), the greeting in 2 lines of 22 dp text, the status pills, and the
        /// bottom bar's height from its width (the bar sits on the screen edge).
        /// </summary>
        static HomeRing.Input Phone(float w, float h, float fs = 1f, float spinPill = 112f, int greetingLines = 2)
        {
            bool compact = HomeRing.CompactTopBar(w, h);
            float name = (compact ? HomeLayout.NameFontCompact : HomeLayout.NameFont) * HomeLayout.LineHeight;
            float row = Math.Max(compact ? HomeLayout.AvatarFrameCompact : HomeLayout.AvatarFrame, (name + HomeLayout.ChipBlock) * fs);
            float pill = (compact ? 36f : 44f) * Math.Max(1f, fs * 0.9f);
            float top = (compact ? row + 4f * (fs - 1f) : 4f + row + 4f) + pill + HomeRing.LineBlock(w);   // the divider line right below the pills
            var input = new HomeRing.Input
            {
                Width = w, Height = h, BarClear = HomeScreen.BarHeightFor(Math.Min(w, 520f) - 16f), TopBottom = top,
                GreetingHeight = greetingLines * 22f * 1.35f * fs, StatusHeight = 22f * fs,
            };
            input.StatusWidth[(int)HomeRing.Spot.TopLeft] = spinPill * fs;
            foreach (var soon in new[] { HomeRing.Spot.TopRight, HomeRing.Spot.Left, HomeRing.Spot.LowerRight }) input.StatusWidth[(int)soon] = 44f * fs;
            return input;
        }

        [Test]
        public void Background_OnlyHomeBg_AsWideAsTheScreen_SkyAbove_NoStrips()
        {
            var app = Source("Scripts/UI/AppScreen.cs");
            StringAssert.Contains("if (Look == ScreenLook.Navy && !FestiveBackground && NavyGradient)", app);
            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("protected override bool NavyGradient => false;", code);
            StringAssert.Contains("public override bool FestiveBackground => false;", code, "no festive background on Home");
            StringAssert.Contains("hubContent.Insert(0, background);", code, "first child of the scene: scrolls with the icons");
            StringAssert.Contains("background.Place(scene.Image, HomeRing.HeaderFor(w, topBottom));", code);
            var bg = Source("Scripts/UI/Art/HomeBackground.cs");
            StringAssert.Contains("Length.Percent(100), Length.Percent(100)", bg, "the picture exactly once in its own rect: UVs 0–1");
            StringAssert.Contains("Repeat.NoRepeat", bg);
            StringAssert.Contains("texture.wrapMode = TextureWrapMode.Clamp;", bg);
            StringAssert.DoesNotContain("backgroundPosition", bg, "no stretched edge strips");
            StringAssert.Contains("AnimationConfig.HomeSkyTop", bg, "the room above: the picture's own top-row sky colours");
            Assert.AreEqual(9, AnimationConfig.HomeSkyTop.Length);
            var screen = Load("Screens/Home");
            Assert.IsNull(screen.Q(className: BrandArt.BackgroundClass), "no navy gradient in the markup");
            Assert.IsNull(screen.Q(className: "setup-background"), "no festive background");
            Assert.IsNull(screen.Q(className: "ambient-background"));

            foreach (var (w, h) in PhoneSizes)
            {
                var img = HomeRing.Fit(w, h);
                Assert.AreEqual(w, img.Width, 0.01f, "as wide as the screen: the whole gold ring shows");
                Assert.AreEqual(0f, img.X, 0.01f);
                Assert.AreEqual(h, img.Bottom, 0.01f, "anchored to the bottom");
                Assert.AreEqual(HomeRing.ImageAspect, img.Width / img.Height, 0.0001f, "never stretched");
            }
        }

        [Test]
        public void Phones_AllFontScales_OneScreen_NothingOverlaps_IconsInside_FlagFree_RingWhole()
        {
            foreach (var (w, h) in PhoneSizes)
            foreach (var fs in FontScales)
            foreach (var spin in new[] { 0f, 112f, 150f })
            {
                string what = $"{w} x {h}, font {fs}, spin pill {spin}";
                var input = Phone(w, h, fs, spin);
                var scene = HomeRing.For(input);
                Assert.IsTrue(scene.Fits, what);
                Assert.AreEqual(h, scene.ContentHeight, 0.01f, what + ": one screen, no scrolling");
                Assert.IsEmpty(HomeRing.Overlaps(scene, input.TopBottom), what);
                Assert.IsEmpty(HomeRing.OutsideScreen(scene, w), what + ": every icon 10 dp inside, no pill clipped");
                Assert.IsFalse(HomeRing.CoversFlag(scene), what + ": the Mandir's flag and spire tip stay visible");
                // Only the largest font may push the foot of the steps behind the bar (instead of scrolling).
                Assert.LessOrEqual(scene.MandirBase, h - input.BarClear + (fs > 1.2f ? HomeRing.MaxDropV * scene.Image.Height : 0f) + 0.5f, what + ": the Mandir whole above the bar");
                // The gold ring with its side ornaments (x 208–1940 of 2160) inside the screen with a margin.
                Assert.GreaterOrEqual(scene.Image.X + 208f / 2160f * scene.Image.Width, 8f, what + ": ring whole (left)");
                Assert.LessOrEqual(scene.Image.X + 1940f / 2160f * scene.Image.Width, w - 8f, what + ": ring whole (right)");
                Assert.IsTrue(scene.HeroAbove, what + ": logo + greeting above the ring, Featured Today in its centre");
                float ring = 2f * HomeRing.RingRadiusX * scene.Image.Width;
                Assert.GreaterOrEqual(scene.Card.Width, 0.53f * ring, what + ": a big Featured Today");
                Assert.GreaterOrEqual(scene.Logo.Width, (fs > 1.2f ? HomeRing.LogoMinShare : 0.22f) * w, what + ": a readable logo below the divider line, even with two lines of greeting");
            }
        }

        [Test]
        public void Icons_ScaleWithTheWidth_OnTheRing_DonateAboveTheFlag()
        {
            foreach (var (w, h) in PhoneSizes)
            {
                var scene = HomeRing.For(Phone(w, h));
                Assert.AreEqual(HomeRing.IconForWidth(w, w), scene.IconSize, 0.01f, "the icons follow the screen width");
                Assert.GreaterOrEqual(scene.IconSize, HomeRing.MinIconShare * w);
                foreach (var spot in HomeRing.Spots)
                {
                    HomeRing.PointOf(scene.Image, spot, out float x, out float y);
                    var icon = scene.Icons[(int)spot];
                    Assert.AreEqual(x, icon.CenterX, 0.01f, $"{w} {spot}: on the ring");
                    if (spot != HomeRing.Spot.Bottom) Assert.AreEqual(y, icon.CenterY, 0.01f, $"{w} {spot}: on the ring");
                }
                var left = HomeRing.Visible(scene.Icons[(int)HomeRing.Spot.Left]);
                Assert.AreEqual(HomeRing.SideMarginFor(w), left.X, 0.5f, "Quizzes: the side margin, not touching the edge");
                var donate = HomeRing.Visible(scene.Icons[(int)HomeRing.Spot.Bottom]);
                float flagTop = scene.Image.Y + HomeRing.FlagTopV * scene.Image.Height;
                Assert.AreEqual(flagTop - HomeRing.FlagGap, donate.Bottom, 0.01f, "Donate (with its label) ends right above the flag");
                Assert.AreEqual(scene.Image.X + HomeRing.RingCenterX * scene.Image.Width, donate.CenterX, 0.01f, "still bottom-centre");
            }
            Assert.That(HomeRing.SideMargin, Is.InRange(8f, 12f));
            Assert.AreEqual(2300f / 3840f, HomeRing.FlagTopV, 0.0001f, "the flag pole's tip, measured in home_bg");
            HomeRing.Box I(HomeRing.Scene s, HomeRing.Spot spot) => s.Icons[(int)spot];
            var s20 = HomeRing.For(Phone(412, 915));
            Assert.Less(I(s20, HomeRing.Spot.TopLeft).CenterX, I(s20, HomeRing.Spot.TopRight).CenterX);
            Assert.Less(I(s20, HomeRing.Spot.TopLeft).CenterY, I(s20, HomeRing.Spot.Left).CenterY, "Daily Spin top-left, Quizzes left");
            Assert.AreEqual(I(s20, HomeRing.Spot.Left).CenterY, I(s20, HomeRing.Spot.Right).CenterY, 0.01f, "Quizzes left, News right");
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
        public void Scene_NeverOverlaps_OnEveryScreenSize_ShortScreensScroll()
        {
            for (int w = 320; w <= 1000; w += 80)
            for (int h = 480; h <= 1400; h += 80)
            foreach (var fs in new[] { 1f, 1.3f })
            {
                string what = $"{w} x {h}, font {fs}";
                var input = Phone(w, h, fs);
                var scene = HomeRing.For(input);
                Assert.IsTrue(scene.Fits, what);
                Assert.IsEmpty(HomeRing.Overlaps(scene, input.TopBottom), what);
                Assert.IsEmpty(HomeRing.OutsideScreen(scene, w), what);
                Assert.IsFalse(HomeRing.CoversFlag(scene), what);
                Assert.GreaterOrEqual(scene.ContentHeight, h - 0.01f, what);
                Assert.AreEqual(scene.ContentHeight + scene.Drop, scene.Image.Bottom, 0.01f, what + ": the picture moves with the scene");
            }
            Assert.Greater(HomeRing.For(Phone(915, 412)).ContentHeight, 412f, "landscape: scrolls instead of overlapping");
            Assert.IsTrue(HomeRing.CompactTopBar(412, 732), "16:9");
            Assert.IsFalse(HomeRing.CompactTopBar(412, 824), "18:9");
            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("Root.EnableInClassList(CompactClass, compact);", code);
            StringAssert.Contains("var scene = HomeRing.For(input);", code);
            StringAssert.Contains("hubContent.style.height = scene.ContentHeight;", code);
            StringAssert.Contains("featuredFrame.style.left = -HomeRing.FrameLeft * fw;", code);
        }

        [Test]
        public void Pills_NeverWrap_ShrinkALittleInstead()
        {
            Assert.AreEqual(1f, HomePills.FitScale(100f, 80f), "fits: full size");
            Assert.AreEqual(0.78f, HomePills.FitScale(80f, 100f), 0.011f, "a little smaller");
            Assert.AreEqual(HomePills.MinScale, HomePills.FitScale(10f, 100f), "never below 60 %");
            // Each pill gets a third of the row; its texts (estimated at 0.58 em per character, × font scale) must fit on
            // one line next to the icon: the full form shrunk to ≥ 75 %, else the short form (the number next to its
            // icon) shrunk to ≥ 60 %, on every test phone at every font scale.
            float Need(string[] words, float fs)
            {
                float n = 0f;
                foreach (var word in words) n += word.Length * 0.58f * (word == "Soon" ? 11f : 15f) * fs + (word == "Soon" ? 14f : 0f) + 4f;
                return n;
            }
            var pills = new[]
            {
                (Full: new[] { "1,250", "Sparks" }, Short: new[] { "1,250" }),
                (Full: new[] { "Rank", "Soon" }, Short: new[] { "Rank" }),
            };
            foreach (var (w, _) in PhoneSizes)
            foreach (var fs in FontScales)
            {
                float pill = (w - 16f - 3f * 8f) / 3f;
                Assert.GreaterOrEqual(pill, 80f, "the min width fits three pills");
                float available = pill - 2f * 8f - 4f - 24f - 4f;   // padding, border, icon + its margin
                foreach (var p in pills)
                {
                    bool full = HomePills.Choose(available, Need(p.Full, fs), Need(p.Short, fs), out float scale);
                    float needed = full ? Need(p.Full, fs) : Need(p.Short, fs);
                    Assert.LessOrEqual(needed * scale, available + 0.5f, $"{w} dp, font {fs}: \"{string.Join(" ", full ? p.Full : p.Short)}\" on one line ({scale:0.00})");
                    Assert.GreaterOrEqual(scale, full ? HomePills.FullMinScale - 0.011f : HomePills.MinScale, "readable");
                }
            }
            Assert.IsTrue(HomePills.Choose(76f, Need(new[] { "110", "Sparks" }, 1f), Need(new[] { "110" }, 1f), out _), "412 dp: \"110 Sparks\"");            var uss = Source("UI/Resources/Screens/HomeHub.uss");
            var text = uss.Substring(uss.IndexOf(".home-pill__text {", StringComparison.Ordinal));
            StringAssert.Contains("white-space: nowrap;", text.Substring(0, text.IndexOf('}')), "never wraps");
            var pillRule = uss.Substring(uss.IndexOf(".unity-button.chip.home-pill:hover:focus {", StringComparison.Ordinal));
            pillRule = pillRule.Substring(0, pillRule.IndexOf('}'));
            StringAssert.Contains("flex-basis: 0;", pillRule, "a third of the row each: never wider");
            StringAssert.Contains("min-width: 80px;", pillRule);
            var root = Load("Screens/Home");
            Assert.AreEqual("#explore.sparks", root.Q<Label>("sparks-unit").text, "\"110 Sparks\" on one line");
            foreach (var pill in new[] { "sparks-chip", "rank-pill", "streak-pill" })
                foreach (var label in root.Q(pill).Query<Label>().ToList())
                    Assert.IsTrue(label.ClassListContains(TextFit.OptOutClass), pill + ": fitted by HomeScreen.FitPill (one line), not TextFit");
            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains(": HomePills.Choose(room, neededFull, neededShort, out scale);", code);
            StringAssert.Contains("pill.EnableInClassList(ShortPillClass, !full);", code);
            Assert.IsTrue(root.Q<Label>("sparks-unit").ClassListContains("home-pill__full"));
            StringAssert.Contains("FitPills(column, compact, plan, apply);", code, "fitted in the layout pass, never in a geometry callback");
        }

        [Test]
        public void Greeting_AtMostTwoLines_SmallerFontForLongNames()
        {
            Assert.AreEqual(22f, HomeGreetingFit.SizeFor(22f, 200f, 300f), "short: full size");
            float size = HomeGreetingFit.SizeFor(22f, 900f, 300f);
            Assert.Less(size, 22f);
            Assert.LessOrEqual(900f * size / 22f, 2f * 300f * 0.85f + 0.5f, "two lines");
            Assert.AreEqual(22f * HomeGreetingFit.MinScale, HomeGreetingFit.SizeFor(22f, 5000f, 300f), 0.01f, "never tiny");
            Assert.AreEqual(2, HomeGreetingFit.MaxLines);
            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("size = HomeGreetingFit.SizeFor(baseSize, oneLine, available);", code);
            StringAssert.Contains("height = HomeLayout.GreetingHeight(oneLine * size / baseSize, available, size);", code, "the height from the font, not measured back");
            Assert.IsTrue(Load("Screens/Home").Q<Label>("greeting").ClassListContains(TextFit.OptOutClass));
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
        // ---- No recursive layout (fix 2 Dec 2026: "Layout update is struggling", top row and bottom bar gone) ----

        [Test]
        public void Layout_OnlyTheVisibleSizeTriggersIt_ScheduledOncePerSize()
        {
            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            int callbacks = code.Split(new[] { "RegisterCallback<GeometryChangedEvent>" }, StringSplitOptions.None).Length - 1;
            Assert.AreEqual(1, callbacks, "the only geometry callback: the visible size");
            StringAssert.Contains("scroll.contentViewport.RegisterCallback<GeometryChangedEvent>(_ => OnViewportSize());", code);
            StringAssert.Contains("if (!HomeLayout.SizeChanged(lastWidth, lastHeight, view.width, view.height)) return;", code, "same size: nothing");
            StringAssert.Contains("if (layoutQueued || Root == null || IsDestroyed) return;", code, "one pass per frame");
            StringAssert.Contains("Root.schedule.Execute(() =>", code, "the pass runs on the next frame, never inside a layout callback");
            foreach (var gone in new[] { "void LayoutScene(", "void FitPill(", "void FitGreeting(", "topBlock.layout", "greetingRow.layout", "bottomNav.worldBound", "item.Pill.layout" })
                StringAssert.DoesNotContain(gone, code, gone + ": nothing the pass changes is read back");
            StringAssert.DoesNotContain("bottomNav.style.display", code, "the bottom bar is never hidden");

            Assert.IsTrue(HomeLayout.SizeChanged(float.NaN, float.NaN, 412, 822), "the first size");
            Assert.IsFalse(HomeLayout.SizeChanged(412, 822, 412.3f, 821.8f), "within the tolerance: the same size");
            Assert.IsTrue(HomeLayout.SizeChanged(412, 822, 822, 412), "rotation");
        }

        [Test]
        public void Layout_SecondPassAtTheSameSize_ChangesNothing_GuardWarnsOnce()
        {
            // Pure part: the same inputs give exactly the same scene (no hidden state between passes).
            foreach (var (w, h) in PhoneSizes.Concat(new[] { (412f, 822f), (412f, 732f), (600f, 960f) }))
            foreach (var fs in FontScales)
            {
                var first = Flatten(HomeRing.For(Phone(w, h, fs)));
                var second = Flatten(HomeRing.For(Phone(w, h, fs)));
                Assert.IsTrue(HomeLayout.Same(first, second), $"{w} x {h}, font {fs}: a second pass changes nothing");
            }
            Assert.IsTrue(HomeLayout.Same(new List<float> { 1f, 2f }, new List<float> { 1.2f, 2f }));
            Assert.IsFalse(HomeLayout.Same(new List<float> { 1f, 2f }, new List<float> { 1f, 3f }));
            Assert.IsFalse(HomeLayout.Same(new List<float> { 1f }, new List<float> { 1f, 2f }));
            // The screen: the guard re-plans one frame later and logs once if the plan moved; it never re-applies.
            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("var again = LayoutPass(apply: false);", code);
            StringAssert.Contains("HomeLayout.Same(appliedPlan, again)", code);
            StringAssert.Contains("unstableWarned = true;", code, "logged once");
            StringAssert.Contains("Debug.LogWarning(\"Home: a second layout pass at the same size would change the layout (not applied)\");", code);
        }

        static List<float> Flatten(HomeRing.Scene s)
        {
            var list = new List<float> { s.ContentHeight, s.IconSize, s.GreetingWidth, s.HeroAbove ? 1f : 0f };
            void Box(HomeRing.Box b) { list.Add(b.X); list.Add(b.Y); list.Add(b.Width); list.Add(b.Height); }
            Box(s.Image);
            foreach (var b in s.Icons) Box(b);
            foreach (var b in s.Status) Box(b);
            Box(s.Card);
            Box(s.Logo);
            Box(s.Greeting);
            return list;
        }

        [Test]
        public void Layout_ComputedSizes_MatchTheStylesheet()
        {
            var uss = Source("UI/Resources/Screens/HomeHub.uss");
            string Rule(string selector)
            {
                var r = uss.Substring(uss.IndexOf(selector + " {", StringComparison.Ordinal));
                return r.Substring(0, r.IndexOf('}'));
            }
            StringAssert.Contains($"width: {HomeLayout.AvatarFrame}px;", Rule(".home-top__avatar-frame"));
            StringAssert.Contains($"width: {HomeLayout.AvatarFrameCompact}px;", Rule(".home--compact .home-top__avatar-frame"));
            StringAssert.Contains($"min-height: {HomeLayout.PillHeight}px;", uss.Substring(uss.IndexOf(".unity-button.chip.home-pill:hover:focus {", StringComparison.Ordinal)));
            StringAssert.Contains($"min-height: {HomeLayout.PillHeightCompact}px;", Rule(".home--compact .unity-button.chip.home-pill"));
            StringAssert.Contains($"width: {HomeLayout.MusicButton}px;", uss.Substring(uss.IndexOf(".unity-button.home-tap.home-top__music:hover:focus {", StringComparison.Ordinal)));
            StringAssert.Contains($"width: {HomeLayout.PillIcon}px;", uss.Substring(uss.IndexOf(".home-pill > .home-glyph {", StringComparison.Ordinal)));
            StringAssert.Contains("width: 18px;", Rule(".home-greeting__line"), "= HomeLayout.GreetingDecoration");
            StringAssert.Contains("width: 12px;", Rule(".home-greeting__sparkle"), "= HomeLayout.GreetingDecoration");
            StringAssert.Contains("padding: var(--space-xs) var(--space-s) 0 var(--space-s);", Rule(".home-top-block"), "TopPadding 4, SidePadding 8");
            Assert.AreEqual(4f + 91f + 4f + 44f, HomeLayout.TopBarHeight(false, 20f), "the avatar frame decides the row");
            Assert.AreEqual(4f + (70f + 26f) + 4f + 44f, HomeLayout.TopBarHeight(false, 70f), "a taller name makes the row taller");
            Assert.AreEqual(70f + 36f, HomeLayout.TopBarHeight(true, 27f), "16:9: no padding of its own");
            StringAssert.Contains("padding-top: 0;", Rule(".home--compact .home-top-block"));
            StringAssert.Contains("margin-top: 0;", Rule(".home--compact .home-top__pills"));
            StringAssert.Contains($"top: {HomeLayout.NameTopCompact}px;", Rule(".home--compact .home-top__music"));
            Assert.AreEqual((412f - 16f - 24f) / 3f, HomeLayout.PillWidth(412f), 0.01f);
        }

        [Test]
        public void TopRowAndBottomBar_InTheMarkup_PlacedByThePass()
        {
            var root = Load("Screens/Home");
            var top = root.Q("top-block");
            foreach (var name in new[] { "profile-card", "avatar-frame", "avatar-slot", "username", "badges", "music-button", "sparks-chip", "rank-pill", "streak-pill" })
                Assert.IsNotNull(top.Q(name), name + ": the top row");
            var dock = root.Q("nav-dock");
            Assert.IsNotNull(dock.Q("bottom-nav"));
            Assert.IsNotNull(dock.Q("nav-bar"));
            Assert.IsNotNull(dock.Q("nav-items"));
            Assert.AreEqual(root.Q("nav-dock").parent, root.Q("scroll").parent, "the bar is outside the scrolling scene, fixed at the bottom");
            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("if (apply) LayoutBar(barWidth, barHeight);", code, "the bar's size from the screen width");
            StringAssert.Contains("float topBottom = TopBlockHeight(column, compact, out float nameSize);", code, "the top bar's height computed, not read back");
            StringAssert.Contains("profileCard.style.display = hasProfile ? DisplayStyle.Flex : DisplayStyle.None;", code, "hidden only in the parent area");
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
            StringAssert.Contains("HomeArt.Show(homeLogo, HomeIcons.Logo)", code);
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
            // 76 dp on 2 Dec 2026, 20 % bigger since 16 Dec 2026: the size comes from the layout code, in step with the stylesheet.
            var frame = uss.Substring(uss.IndexOf("\n.home-top__avatar-frame {", StringComparison.Ordinal));
            frame = frame.Substring(0, frame.IndexOf('}'));
            StringAssert.Contains($"width: {HomeLayout.AvatarFrame}px;", frame, "a bigger avatar frame");
            StringAssert.Contains($"height: {HomeLayout.AvatarFrame}px;", frame);
            Assert.Greater(HomeLayout.AvatarFrame, 76f, "bigger than the first game-style Home");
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
            StringAssert.Contains("ShowIconPicture(item.Picture, item.Icon, AppLanguage, item.Icon.Name == selectedTab)", code, "selected look, app language");
            Assert.AreEqual("Art/home/nav_home", HomeIcons.Nav[0].PictureIn(SatsangSpark.Localization.Loc.English, true, null));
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

        // ---- Streak label, News label (phone check, 2 Dec 2026) ----

        [Test]
        public void StreakPill_AlwaysTheFullText_OneLine_ShrunkLikeSparks()
        {
            // "3 Day Streak", never "3" alone: shrunk to fit its third of the row, on every test phone at every font scale.
            float Need(string text, float fs) => text.Length * 0.58f * 15f * fs + 4f;
            foreach (var (w, _) in PhoneSizes)
            foreach (var fs in FontScales)
            foreach (var text in new[] { "3 Day Streak", "12 Day Streak", "Start a streak" })
            {
                float available = (w - 16f - 3f * 8f) / 3f - 2f * 8f - 4f - 24f - 4f;
                Assert.IsTrue(HomePills.FitAlwaysFull(available, Need(text, fs), out float scale), "always the full form");
                Assert.LessOrEqual(Need(text, fs) * scale, available + 0.5f, $"{w} dp, font {fs}: \"{text}\" on one line ({scale:0.00})");
                Assert.GreaterOrEqual(scale, HomePills.AlwaysFullMinScale);
                if (fs == 1f && w >= 393f && text != "Start a streak") Assert.GreaterOrEqual(scale, 0.55f, $"{w} dp: \"{text}\" readable ({scale:0.00})");
            }
            Assert.AreEqual(1f, HomePills.FitAlwaysFull(120f, 100f, out float roomy) ? roomy : 0f, "fits: full size");
            var root = Load("Screens/Home");
            Assert.IsNull(root.Q<Label>("streak-pill-number"), "no number-only form any more");
            Assert.IsFalse(root.Q<Label>("streak-pill-text").ClassListContains("home-pill__short"));
            Assert.IsTrue(root.Q<Label>("streak-pill-text").ClassListContains(TextFit.OptOutClass), "fitted by FitPills, not TextFit");
            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("? HomePills.FitAlwaysFull(room, neededFull, out scale)", code);
            StringAssert.Contains("pill == streakPillButton", code);
            StringAssert.Contains("SetText(streakPill, \"home.streak_pill\", SparksText.Number(current));", code);
            StringAssert.Contains("{0}", LocFile("gu")["home.streak_pill"], "Gujarati: the number + its words");
        }

        [Test]
        public void PictureLessIcon_LabelUnderTheFrame_NeverOverIt()
        {
            // News had no picture until 12 Dec 2026; the drawn frame stays as the fallback for an icon without one.
            var pictureLess = new HomeIcons.Icon("x", null, "home.section_news", textInImage: false);
            Assert.IsTrue(pictureLess.ShowsOwnLabel);
            var uss = Source("UI/Resources/Screens/HomeHub.uss");
            string Rule(string selector)
            {
                int at = uss.IndexOf(selector + " {", StringComparison.Ordinal);
                Assert.GreaterOrEqual(at, 0, selector);
                return uss.Substring(at, uss.IndexOf('}', at) - at);
            }
            float Pct(string rule, string prop)
            {
                int at = rule.IndexOf("\n    " + prop + ":", StringComparison.Ordinal);
                Assert.GreaterOrEqual(at, 0, prop);
                var value = rule.Substring(at + prop.Length + 6).Split(';')[0].Trim().TrimEnd('%');
                return float.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
            }
            var picture = Rule(".home-ring__item--framed > .home-ring__picture");
            var label = Rule(".home-ring__item--framed > .home-ring__label");
            Assert.LessOrEqual(Pct(picture, "top") + Pct(picture, "height"), Pct(label, "top"), "the label starts below the frame");
            StringAssert.Contains("bottom: auto;", label, "not pinned over the frame's bottom");
            StringAssert.Contains("white-space: normal;", Rule(".home-ring__label"), "wraps at spaces (two lines at most)");
            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("button.AddToClassList(FramedClass);", code);
            StringAssert.Contains("const string FramedClass = \"home-ring__item--framed\";", code);
            StringAssert.Contains("style.fontSize = Mathf.Clamp(scene.IconSize * 0.11f, 9f, 13f);", code, "smaller font, like the client's labels");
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
