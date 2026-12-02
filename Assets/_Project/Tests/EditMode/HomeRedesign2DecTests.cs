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
    /// cleaned, originals in docs/client-home-originals), background anchored to the bottom, top bar with pills, logo +
    /// greeting, the ring around Featured Today that never overlaps, the bottom bar with the selected tab, the Daily Spin
    /// popup once per session, labels hidden where the picture has them (one flag per icon), texts en + gu.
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
            CollectionAssert.IsSubsetOf(names, ClientFiles.Append("nav_home_white").ToList());
            Assert.AreEqual(6, PngColorType(Path.Combine(HomeArtFolder, "nav_home_white.png")), "the white Home tab icon is transparent");
            foreach (var script in new[] { "clean_specks.ps1", "make_nav_home_white.ps1" })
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
            StringAssert.Contains("GetVersion() => 8", import, "re-imports the art");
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
            foreach (var path in new[] { HomeIcons.Background, HomeIcons.Logo, HomeIcons.CardFrame, HomeIcons.AvatarFrame, HomeIcons.BottomBar })
                Assert.IsNotNull(Resources.Load<Texture2D>(path), path);

            Assert.AreEqual(new[] { "spin-button", "challenge-button", "quizzes-button", "news-button", "puzzles-button", "invite-button", "donate-button" },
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

        // ---- Ring: never overlapping, scales with the phone ----

        [Test]
        public void Ring_NeverOverlaps_OnEveryScreenSize()
        {
            foreach (int count in new[] { 6, 7 })
            for (int w = 300; w <= 900; w += 20)
            for (int h = (int)HomeRing.MinHeight; h <= 900; h += 20)
            {
                var layout = HomeRing.For(w, h, count);
                Assert.IsEmpty(HomeRing.Overlaps(layout), $"{count} icons in {w} x {h}");
                for (int i = 0; i < count; i++)
                {
                    Assert.GreaterOrEqual(layout.X[i] - layout.IconSize / 2f, -0.01f, "inside the ring area");
                    Assert.LessOrEqual(layout.X[i] + layout.IconSize / 2f, w + 0.01f);
                    Assert.GreaterOrEqual(layout.Y[i] - layout.IconSize / 2f, -0.01f);
                    Assert.LessOrEqual(layout.Y[i] + layout.IconSize / 2f, h + 0.01f);
                }
            }
        }

        [TestCase(360, 330)]   // small 16:9 phone
        [TestCase(404, 420)]   // 19.5:9
        [TestCase(404, 520)]   // 20:9
        [TestCase(520, 640)]   // tablet column
        public void Ring_PhoneSizes_BigIconsAndAReadableCard(float w, float h)
        {
            var layout = HomeRing.For(w, h, 7);
            Assert.IsTrue(layout.Fits);
            Assert.GreaterOrEqual(layout.IconSize, 90f, "the labels in the pictures stay readable");
            Assert.GreaterOrEqual(layout.Card.Width, w * HomeRing.MinCardShare - 0.5f);
            Assert.AreEqual(HomeRing.CardAspect, layout.Card.Width / layout.Card.Height, 0.01f, "the frame is never stretched");
            Assert.AreEqual(w / 2f, layout.Card.CenterX, 0.5f, "centred");
            Assert.AreEqual(w / 2f, layout.X[0], 0.5f, "the first icon (Daily Spin) at the top");
            Assert.Less(layout.Y[0], layout.Card.Y);
        }

        [Test]
        public void Ring_StaysAboveTheMandir_WhenThereIsRoom()
        {
            Assert.AreEqual(380f + HomeRing.MandirOverlap, HomeRing.UsableHeight(520, 404, 380), "tall phone: above the Mandir");
            Assert.AreEqual(400f, HomeRing.UsableHeight(400, 404, 200), "short phone: all the space (over the Mandir's top)");
            Assert.AreEqual(450f, HomeRing.UsableHeight(450, 404, 500), "the Mandir is below the ring anyway");
            var screen = HomeBackground.ImageRect(412, 915, HomeBackground.DefaultAspect);
            Assert.AreEqual(915f, screen.yMax, 0.01f, "anchored to the bottom");
            Assert.AreEqual(412f, screen.width, 0.01f, "as wide as the screen");
            Assert.AreEqual(HomeBackground.DefaultAspect, screen.width / screen.height, 0.001f, "never stretched");
            var landscape = HomeBackground.ImageRect(900, 400, HomeBackground.DefaultAspect);
            Assert.LessOrEqual(landscape.height * (1f - HomeBackground.MandirTopV), 400f * HomeBackground.MandirMaxHeightShare + 0.01f, "the Mandir stays whole");
            Assert.AreEqual(400f, landscape.yMax, 0.01f);
        }

        [Test]
        public void Ring_LaidOutByCode_FeaturedFrameWithItsGlowMargins()
        {
            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("HomeRing.For(r.width, height, shown.Count)", code);
            StringAssert.Contains("ring.RegisterCallback<GeometryChangedEvent>(_ => LayoutRing());", code, "re-laid out when the size changes (rotation, tablets)");
            StringAssert.Contains("featuredFrame.style.left = -HomeRing.FrameLeft * fw;", code);
            StringAssert.Contains("min-height: 330px;", Source("UI/Resources/Screens/HomeHub.uss"), "= HomeRing.MinHeight: short screens scroll");
            Assert.AreEqual(330f, HomeRing.MinHeight);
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
            foreach (var name in new[] { "home-logo", "greeting", "ring", "featured-card", "featured-frame", "bottom-nav", "nav-bar", "nav-items",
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
            StringAssert.Contains("Root.Insert(0, new HomeBackground());", code);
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
