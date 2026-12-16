using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Explore Home = the game-style Home (client, 3 Dec 2026): the same HomeScreen / Home.uxml / HomeRing (no copy),
    /// switched to Explore by ExploreHomeScreen.IsExplore. Top bar: avatar, nickname, "Explore mode" chip, local Explore
    /// Sparks, Rank (Soon), no Streak pill; the orange sign-up banner under the greeting; Daily Spin / Invite Friends /
    /// Dressup locked (→ sign-up prompt); News public; Donate behind the parental gate; More = Explore Settings; the old
    /// Explore cards removed. Texts en + gu (Gujarati for the client's review).
    /// </summary>
    public class ExploreHome3DecTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Repo => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));
        static VisualElement Load(string path) => Resources.Load<VisualTreeAsset>(path).Instantiate();

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(Source($"Localization/{lang}.json")).Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        /// <summary>Gujarati texts of Explore Home: written by us, for the client's review (MILESTONES.md).</summary>
        public static readonly string[] GujaratiNeedsClientReview =
        {
            "explore.locked_title", "explore.locked_message", "explore.locked_signup", "explore.locked_later",
        };

        // ---- One Home, no copy ----

        [Test]
        public void ExploreHome_IsTheGameStyleHome_NotACopy()
        {
            Assert.IsTrue(typeof(HomeScreen).IsAssignableFrom(typeof(ExploreHomeScreen)));
            var code = Source("Scripts/UI/Screens/ExploreHomeScreen.cs");
            StringAssert.Contains("class ExploreHomeScreen : HomeScreen", code);
            StringAssert.Contains("protected override bool IsExplore => true;", code);
            StringAssert.DoesNotContain("UxmlPath", code, "the same Home.uxml");
            StringAssert.Contains("public override bool AutoBackArrow => false;", code, "still the root screen");
            Assert.IsFalse(File.Exists(Path.Combine(Project, "UI/Resources/Screens/ExploreHome.uxml")), "the old Explore markup is gone");
            Assert.IsFalse(File.Exists(Path.Combine(Project, "UI/Resources/Screens/ExploreHome.uss")));
            StringAssert.Contains("protected virtual bool IsExplore => false;", Source("Scripts/UI/Screens/HomeScreen.cs"));
            StringAssert.Contains("case StartScreen.ExploreHome: screen = new ExploreHomeScreen(); break;", Source("Scripts/Core/AppServices.cs"), "start route unchanged");
        }

        [Test]
        public void OldExploreCards_Removed()
        {
            var home = Load("Screens/Home");
            foreach (var name in new[] { "sparks-tile", "leaderboard-tile", "news-card", "mode-pill", "nickname" })
                Assert.IsNull(home.Q(name), name);
            Assert.IsNull(home.Q(className: "explore-tiles"));
            var en = LocFile("en");
            foreach (var key in new[] { "explore.leaderboard", "explore.coming_m2", "explore.coming_m2_short" })
                Assert.IsFalse(en.ContainsKey(key), key + " is no longer used");
            foreach (var file in Directory.GetFiles(Path.Combine(Project, "Scripts"), "*.cs", SearchOption.AllDirectories))
                StringAssert.DoesNotContain("explore.coming_m2", File.ReadAllText(file), file);
        }

        // ---- Top bar ----

        [Test]
        public void TopBar_ExploreChip_LocalSparks_NoStreak()
        {
            var home = Load("Screens/Home");
            var chip = home.Q<Label>("explore-chip");
            Assert.IsNotNull(chip);
            Assert.AreEqual("#explore.chip", chip.text);
            Assert.IsTrue(chip.ClassListContains("chip--explore"));
            Assert.AreEqual(DisplayStyle.None, chip.style.display.value, "hidden on the signed-in Home");
            Assert.AreSame(home.Q("badges"), chip.parent, "in the place of the age-group chip");

            Assert.IsFalse(ExploreHomeRules.ShowsStreakPill(explore: true), "the streak needs an account");
            Assert.IsTrue(ExploreHomeRules.ShowsStreakPill(explore: false));
            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("ExploreHomeRules.ShowsStreakPill(IsExplore)", code);
            StringAssert.Contains("ExploreHomeRules.Sparks(profile)", code, "the Sparks pill: the local Explore Sparks");
            StringAssert.Contains("username.text = profile.nickname;", code);
            StringAssert.Contains("if (pill.style.display == DisplayStyle.None) continue;", code, "the hidden pill is not fitted");
        }

        [Test]
        public void ExploreSparks_EarnedMinusSpent_NeverNegative()
        {
            Assert.AreEqual(0, ExploreHomeRules.Sparks(null));
            var p = new ExploreProgress();
            Assert.AreEqual(0, ExploreHomeRules.Sparks(p));
            p.sparks.Add(new ExploreSparks { amount = 30 });
            p.sparks.Add(new ExploreSparks { amount = 25 });
            Assert.AreEqual(55, ExploreHomeRules.Sparks(p));
            p.purchases.Add(new ExplorePurchase { sparks = 20 });
            Assert.AreEqual(35, ExploreHomeRules.Sparks(p));
            p.purchases.Add(new ExplorePurchase { sparks = 100 });
            Assert.AreEqual(0, ExploreHomeRules.Sparks(p), "never below 0");
            p.sparks = null;
            p.purchases = null;
            Assert.AreEqual(0, ExploreHomeRules.Sparks(p), "an old record without lists");
        }

        [Test]
        public void Pills_TwoInExplore_EachHalfOfTheRow()
        {
            Assert.AreEqual((412f - 16f - 24f) / 3f, HomeLayout.PillWidth(412f), 0.01f, "three on the signed-in Home");
            Assert.AreEqual((412f - 16f - 16f) / 2f, HomeLayout.PillWidth(412f, 2), 0.01f, "two in Explore");
            Assert.Greater(HomeLayout.PillTextRoom(360f, false, 2), HomeLayout.PillTextRoom(360f, false, 3));
            Assert.AreEqual(HomeLayout.PillWidth(400f, 1), HomeLayout.PillWidth(400f, 0), 0.01f, "never divides by 0");
        }

        // ---- Sign-up banner ----

        [Test]
        public void Banner_UnderTheGreeting_HiddenOnTheSignedInHome_OpensSignUp()
        {
            var home = Load("Screens/Home");
            var banner = home.Q<Button>("signup-banner");
            Assert.IsNotNull(banner);
            Assert.AreEqual(DisplayStyle.None, banner.style.display.value);
            Assert.AreEqual("#explore.banner", home.Q<Label>("signup-banner-text").text);
            Assert.IsTrue(banner.ClassListContains("brand-fill-orange"));
            Assert.IsNotNull(banner.Q(className: "art--spark-white"), "the client's white Spark, no circle");
            var content = home.Q("hub-content");
            Assert.AreEqual(content.IndexOf(home.Q("greeting-row")) + 1, content.IndexOf(banner), "right after the greeting");

            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("signupBanner = OnClick(\"signup-banner\", OpenSignUp);", code);
            StringAssert.Contains("void OpenSignUp() => App.Screens.Push(new AboutYouScreen());", code, "the existing sign-up flow");
            StringAssert.Contains("GreetingHeight = HomeLayout.Stack(greetHeight, bannerHeight)", code, "the scene keeps room for the banner");
            var uss = Source("UI/Resources/Screens/HomeHub.uss");
            StringAssert.Contains("padding: 8px 12px 8px 12px;", uss, "= HomeLayout.BannerPadY / BannerPadX");
            StringAssert.Contains("font-size: 14px;", uss.Substring(uss.IndexOf(".home-explore-banner > .explore-banner__text {", StringComparison.Ordinal)), "= HomeLayout.BannerFont");
        }

        [Test]
        public void BannerHeight_SlimGrowsWithTheText_AtMostThreeLines()
        {
            Assert.AreEqual(HomeLayout.BannerMinHeight, HomeLayout.BannerHeight(100f, 380f), "one short line: slim");
            float two = HomeLayout.BannerHeight(500f, 380f);
            Assert.Greater(two, HomeLayout.BannerMinHeight);
            Assert.AreEqual(3f * HomeLayout.BannerFont * HomeLayout.LineHeight + 2f * HomeLayout.BannerPadY, HomeLayout.BannerHeight(5000f, 200f), 0.01f, "never more than 3 lines");
            Assert.AreEqual(HomeLayout.BannerMinHeight, HomeLayout.BannerHeight(0f, 380f));
            Assert.AreEqual(0f, HomeLayout.Stack(0f, 0f));
            Assert.AreEqual(40f, HomeLayout.Stack(0f, 40f));
            Assert.AreEqual(60f + HomeRing.HeroGap + 40f, HomeLayout.Stack(60f, 40f));
        }

        [Test]
        public void Phones_WithTheBanner_NothingOverlaps_IconsInside_FlagFree()
        {
            foreach (var (w, h) in new[] { (360f, 800f), (393f, 873f), (412f, 915f), (360f, 640f) })
            foreach (var fs in new[] { 1f, 1.15f, 1.3f })
            {
                bool compact = HomeRing.CompactTopBar(w, h);
                float top = 4f + Math.Max(compact ? HomeLayout.AvatarFrameCompact : HomeLayout.AvatarFrame, (HomeLayout.NameFont * HomeLayout.LineHeight + HomeLayout.ChipBlock) * fs) + 4f;
                float pill = compact ? HomeLayout.PillHeightCompact : HomeLayout.PillHeight;
                top += HomeLayout.PillsShift(w, h, top, pill) + pill;
                float banner = HomeLayout.BannerHeight(430f * fs, Math.Min(w, 520f) - 2f * HomeRing.SideMargin);
                var input = new HomeRing.Input
                {
                    Width = w, Height = h, BarClear = HomeScreen.BarHeightFor(Math.Min(w, 520f) - 16f), TopBottom = top,
                    GreetingHeight = HomeLayout.Stack(2f * 22f * 1.35f * fs, banner), StatusHeight = 22f * fs,
                };
                foreach (var soon in new[] { HomeRing.Spot.TopRight, HomeRing.Spot.Left, HomeRing.Spot.LowerRight }) input.StatusWidth[(int)soon] = 44f * fs;
                var scene = HomeRing.For(input);
                string what = $"{w} x {h}, font {fs}";
                Assert.IsEmpty(HomeRing.Overlaps(scene, input.TopBottom), what + ": greeting + banner clear of the icons, logo and card");
                Assert.IsEmpty(HomeRing.OutsideScreen(scene, w), what);
                Assert.IsFalse(HomeRing.CoversFlag(scene), what);
            }
        }

        // ---- Ring and bottom bar ----

        [Test]
        public void Ring_LockedNeedAnAccount_NewsPublic_SoonAsBefore()
        {
            foreach (var name in new[] { HomeIcons.SpinName, HomeIcons.InviteName, HomeIcons.DressUpTab })
                Assert.IsTrue(ExploreHomeRules.NeedsAccount(name), name);
            foreach (var name in new[] { HomeIcons.NewsName, HomeIcons.DonateName, "challenge-button", "quizzes-button", "puzzles-button", "nav-home", "nav-more" })
                Assert.IsFalse(ExploreHomeRules.NeedsAccount(name), name);
            Assert.AreEqual(HomeScreen.TabDressUp, HomeIcons.DressUpTab);
            Assert.IsTrue(HomeIcons.Ring.Any(i => i.Name == HomeIcons.InviteName));
            foreach (var soon in new[] { "challenge-button" })
                Assert.IsTrue(HomeIcons.Ring.First(i => i.Name == soon).ComingSoon, soon + ": Soon, as on the signed-in Home");
            Assert.AreEqual("#home.coming_soon_chip", Load("Screens/Home").Q<Label>("featured-status").text, "Featured Today = Soon");

            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("if (IsExplore && ExploreHomeRules.NeedsAccount(icon.Name)) AddLock(button, \"home-ring__lock\");", code);
            StringAssert.Contains("if (IsExplore && ExploreHomeRules.NeedsAccount(icon.Name)) AddLock(button, \"home-nav__lock\");", code);
            StringAssert.Contains("if (IsExplore && ExploreHomeRules.NeedsAccount(icon.Name)) { AskSignUp(); return; }", code);
            StringAssert.Contains("new ArtElement(\"lock\", 0)", code, "the small lock");
            StringAssert.Contains("if (IsExplore) App.Screens.Push(new ParentalGateScreen(Open));", code, "Donate: the parental gate (age unknown)");
            StringAssert.Contains("if (IsExplore && icon.Name == TabMore) { App.Screens.Push(new ExploreSettingsScreen()); return; }", code, "More = Explore Settings");
            StringAssert.Contains("long PlayingId => IsExplore ? 0 : App.Settings.ActiveProfile?.id ?? 0;", code, "no spin, streak or popup without an account");
            StringAssert.Contains(".home-lock {", Source("UI/Resources/Screens/HomeHub.uss"));
        }

        [Test]
        public void SignUpPrompt_ExploreTexts()
        {
            var code = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("App.Shell.Confirm(Loc.Get(\"explore.locked_title\"), Loc.Get(\"explore.locked_message\"),", code);
            StringAssert.Contains("if (signUp && !IsDestroyed) OpenSignUp();", code);
        }

        // ---- Texts ----

        [Test]
        public void Texts_EnAndGu_SameKeys_GujaratiMarkedForReview()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            foreach (var key in GujaratiNeedsClientReview.Concat(new[] { "explore.chip", "explore.banner", "explore.sparks" }))
            {
                Assert.IsTrue(en.ContainsKey(key), "en: " + key);
                Assert.IsTrue(gu.ContainsKey(key), "gu: " + key);
                Assert.IsFalse(string.IsNullOrWhiteSpace(gu[key]), "gu: " + key);
            }
            Assert.AreEqual("Create a free account", en["explore.locked_title"]);
            Assert.AreEqual("Create a free account to save your progress — get 100 Sparks", en["explore.banner"]);
            StringAssert.Contains("ExploreHome3DecTests.GujaratiNeedsClientReview", File.ReadAllText(Path.Combine(Repo, "MILESTONES.md")));
        }
    }
}
