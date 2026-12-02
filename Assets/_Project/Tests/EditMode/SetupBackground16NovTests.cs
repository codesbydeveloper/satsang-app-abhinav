using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Festive background, client change of 16 Nov 2026 (reference "REFERENCE FOR BG"); Part 5b (18 Nov 2026): the
    /// client's picture itself (covers the width, bottom-anchored so the Mandir is whole, the gap above it in the picture's
    /// own navy, fixed while the content scrolls, a few subtle twinkling Sparks) on Sign Up steps after the email code,
    /// Path, Explore setup, Add child and Congratulations (the end of setup). Client, 19 Nov 2026: also on the startup
    /// screens (Language on first launch, Welcome, Login, Forgot password, Sign Up steps 1–2, Verify email); never on
    /// Who is playing?, Settings or other inner screens (their plain look, cards and spacing are unchanged). Milestone 2
    /// (chunk 2.3B): the client asked for it on Home too (and its My Sparks / Daily Spin / News / Feedback screens).
    /// </summary>
    public class SetupBackground16NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        // Home had it from chunk 2.3B until 2 Dec 2026; it now has the client's own Home picture (HomeBackground,
        // HomeRedesign2DecTests).
        static readonly string[] Festive = { "ProfileSetup", "Mode", "ExploreSetup", "ExploreInfo", "AddChild", "Congratulations" };

        /// <summary>Startup screens (client, 19 Nov 2026). Language: first launch only (see its own test).</summary>
        static readonly string[] Startup = { "Welcome", "Login", "ForgotPassword", "AboutYou", "Register", "VerifyEmail" };

        /// <summary>Light startup screens: navy header card, then white form cards (on the light panel).</summary>
        static readonly string[] LightStartup = { "Login", "ForgotPassword", "AboutYou", "Register", "VerifyEmail" };

        static readonly string[] NotFestive = { "ParentHome", "ExploreHome", "Settings", "ParentArea", "ExploreSettings",
            "ContentLanguage", "CountryPicker", "EditChild", "ChangePassword", "DeleteAccount", "MyReferral", "OpenSource" };

        const float Aspect = 941f / 1672f;   // the client's picture

        [TestCaseSource(nameof(Festive))]
        public void FestiveScreens_UseTheBackground(string screen) =>
            StringAssert.Contains("public override bool FestiveBackground => true;", Source($"Scripts/UI/Screens/{screen}Screen.cs"));

        [TestCaseSource(nameof(NotFestive))]
        public void HomeWhoIsPlayingSettingsAndInnerScreens_Unchanged(string screen) =>
            StringAssert.DoesNotContain("FestiveBackground", Source($"Scripts/UI/Screens/{screen}Screen.cs"));

        // ---- Startup screens (client, 19 Nov 2026) ----

        [TestCaseSource(nameof(Startup))]
        public void StartupScreens_UseTheBackground(string screen) =>
            StringAssert.Contains("public override bool FestiveBackground => true;", Source($"Scripts/UI/Screens/{screen}Screen.cs"));

        [Test]
        public void Language_FestiveOnFirstLaunchOnly_NeverFromSettings()
        {
            StringAssert.Contains("public override bool FestiveBackground => firstLaunch;", Source("Scripts/UI/Screens/LanguageScreen.cs"));
            StringAssert.Contains("new LanguageScreen(firstLaunch: true)", Source("Scripts/Core/AppServices.cs"), "the first-launch start screen");
            foreach (var settings in new[] { "SettingsScreen", "ExploreSettingsScreen" })
            {
                var code = Source($"Scripts/UI/Screens/{settings}.cs");
                StringAssert.Contains("new LanguageScreen(firstLaunch: false)", code, settings + ": the plain look");
                StringAssert.DoesNotContain("new LanguageScreen(firstLaunch: true)", code);
            }
        }

        [TestCaseSource(nameof(LightStartup))]
        public void LightStartupScreens_NavyHeader_WhiteCardsStaySolid(string screen)
        {
            StringAssert.Contains("ScreenLook.Light", Source($"Scripts/UI/Screens/{screen}Screen.cs"), "light screen: content goes on the light panel");
            var uxml = Source($"UI/Resources/Screens/{screen}.uxml");
            StringAssert.Contains("brand-header brand-fill-navy", uxml, "the navy header stays on the picture (translucent, gold edge)");
            var theme = Source("UI/Styles/Theme.uss");
            Assert.IsEmpty(Rule(theme, ".screen--festive .card").Trim(), "white form cards are never made translucent");
            Assert.IsEmpty(Rule(theme, ".screen--festive.screen--light .card").Trim());
        }

        [TestCaseSource(nameof(StartupWithLanguage))]
        public void StartupScreens_EveryButtonScrolls_ClearanceKeepsTheMandirFree(string screen)
        {
            var uxml = Source($"UI/Resources/Screens/{screen}.uxml");
            int scrollEnd = uxml.LastIndexOf("</ui:ScrollView>");
            Assert.Greater(scrollEnd, 0, "a ScrollView: long screens scroll, the background (its sibling) stays fixed");
            StringAssert.Contains("screen__content", uxml, "the festive clearance applies");
            foreach (Match m in Regex.Matches(uxml, "<ui:Button "))
                Assert.Less(m.Index, scrollEnd, "no fixed footer button over the Mandir on short screens");
            var own = Source($"UI/Resources/Screens/{screen}.uss");
            foreach (Match rule in Regex.Matches(own, @"\.[\w-]*__content[^{]*\{([^}]*)\}"))
                StringAssert.DoesNotMatch(@"padding(-bottom)?\s*:", rule.Groups[1].Value, "never undoes the clearance");
        }

        static readonly string[] StartupWithLanguage = Startup.Concat(new[] { "Language" }).ToArray();

        [Test]
        public void NavyStartupCards_TranslucentNavy_GoldEdge_SelectionAndSignUpKept()
        {
            var theme = Source("UI/Styles/Theme.uss");
            foreach (var selector in new[] { ".screen--festive .language__content .unity-button.choice-card", ".screen--festive .unity-button.welcome-card" })
            {
                var rule = Rule(theme, selector);
                StringAssert.Contains("background-color: var(--color-festive-card)", rule, selector);
                StringAssert.Contains("border-color: var(--color-setup-header-border)", rule, selector + ": the thin golden edge");
            }
            StringAssert.Contains("border-color: var(--color-brand-orange)",
                Rule(theme, ".screen--festive .language__content .unity-button.choice-card.choice-card--selected"), "the ticked language keeps its orange edge");
            StringAssert.Contains("background-color: var(--color-brand-orange)",
                Rule(theme, ".screen--festive .unity-button.welcome-card.welcome-card--primary"), "Sign Up stays orange");
            StringAssert.Contains("background-color: var(--color-navy-pressed)", Rule(theme, ".screen--festive .unity-button.welcome-card:active"));
            Assert.IsEmpty(Rule(theme, ".screen--festive.screen--navy .unity-button.choice-card").Trim(),
                "scoped to Language: Path and Explore setup keep their cards");
        }

        [Test]
        public void KeyboardOpen_BackgroundStaysFixed()
        {
            var forms = Source("Scripts/UI/Forms.cs");
            var avoider = forms.Substring(forms.IndexOf("public static class KeyboardAvoider"));
            StringAssert.Contains("content.style.paddingBottom = covered;", avoider, "only the scrolled content makes room");
            foreach (var moves in new[] { "screenRoot", "SetupBackground", ".style.height", ".style.top", ".style.bottom", "translate" })
                StringAssert.DoesNotContain(moves, avoider, "the keyboard never resizes or moves the screen (or its background)");
            var safeArea = Source("Scripts/UI/SafeArea.cs");
            var bars = Regex.Match(safeArea, @"int bars = ([^;]*);").Groups[1].Value;
            StringAssert.Contains("systemBars", bars);
            StringAssert.DoesNotContain("ime", bars, "the safe area never includes the keyboard: the screen keeps its height");
        }

        [Test]
        public void AppScreen_AddsItOnce_BehindEverything_NavyBackdrop()
        {
            var code = Source("Scripts/UI/AppScreen.cs");
            StringAssert.Contains("public virtual bool FestiveBackground => false;", code);
            StringAssert.Contains("SetupBackground.AttachTo(Root, lightScreen: Look != ScreenLook.Navy)", code);
            StringAssert.Contains("FestiveBackground ? ScreenLook.Navy : Look", code, "navy behind the picture: no light strip at the edges");

            var root = new VisualElement();
            var scroll = new ScrollView();
            root.Add(scroll);
            var bg = SetupBackground.AttachTo(root, lightScreen: false);
            Assert.AreSame(bg, root[0], "first child: behind the content");
            Assert.AreSame(root, bg.parent, "a sibling of the ScrollView: stays fixed while the content scrolls");
            Assert.IsNull(bg.GetFirstAncestorOfType<ScrollView>());
            Assert.IsTrue(root.ClassListContains(SetupBackground.FestiveClass));
            Assert.AreEqual(PickingMode.Ignore, bg.pickingMode, "never takes a tap");
            Assert.AreEqual(AnimationConfig.SetupTopFill, bg.style.backgroundColor.value, "the gap above the picture in its own navy");
            int stars = bg.Query(className: "art--spark").ToList().Count;
            Assert.That(stars, Is.InRange(4, 12), "a few subtle twinkling Sparks");
        }

        [Test]
        public void LightScreens_ContentBelowTheHeader_OnOnePanel()
        {
            var root = new VisualElement();
            var content = new VisualElement();
            content.AddToClassList("screen__content");
            var header = new VisualElement();
            header.AddToClassList("brand-header");
            var card = new VisualElement();
            var button = new Button();
            content.Add(header);
            content.Add(card);
            content.Add(button);
            root.Add(content);

            SetupBackground.AttachTo(root, lightScreen: true);
            Assert.AreSame(header, content[0], "the navy header stays on the picture");
            var panel = content[1];
            Assert.IsTrue(panel.ClassListContains(SetupBackground.PanelClass));
            Assert.AreSame(panel, card.parent);
            Assert.AreSame(panel, button.parent);
            Assert.AreEqual(2, content.childCount);

            SetupBackground.WrapInPanels(root);
            Assert.AreEqual(1, content.Query(className: SetupBackground.PanelClass).ToList().Count, "wrapped once");
        }

        [TestCase(412f, 915f)]    // phone
        [TestCase(360f, 640f)]    // small phone (shorter than the picture: its empty sky is cropped at the top)
        [TestCase(412f, 1300f)]   // tall phone (gap at the top)
        [TestCase(600f, 960f)]    // tablet portrait
        public void Portrait_CoversTheWidth_BottomAnchored_NeverStretched(float w, float h)
        {
            var r = SetupBackground.ImageRect(w, h, Aspect);
            Assert.AreEqual(h, r.yMax, 0.01f, "on the bottom edge");
            Assert.AreEqual(0f, r.x, 0.01f);
            Assert.AreEqual(w, r.width, 0.01f, "as wide as the screen: no side gaps");
            Assert.AreEqual(Aspect, r.width / r.height, 0.001f, "never stretched");
            var m = SetupBackground.MandirRect(w, h, Aspect);
            Assert.GreaterOrEqual(m.y, 0f, "the Mandir is always whole");
            Assert.AreEqual(h, m.yMax, 0.01f);
        }

        [TestCase(900f, 600f)]    // tablet landscape
        [TestCase(800f, 360f)]    // phone landscape
        public void Landscape_MandirCapped_Centred_Whole(float w, float h)
        {
            var r = SetupBackground.ImageRect(w, h, Aspect);
            Assert.AreEqual(h, r.yMax, 0.01f, "on the bottom edge");
            Assert.AreEqual(Aspect, r.width / r.height, 0.001f, "never stretched");
            Assert.AreEqual(w / 2f, r.center.x, 0.01f, "centred");
            var m = SetupBackground.MandirRect(w, h, Aspect);
            Assert.GreaterOrEqual(m.y, 0f, "the Mandir is whole");
            Assert.LessOrEqual(m.height, h * SetupBackground.MandirMaxHeightShare + 0.01f);
        }

        [Test]
        public void NormalPhone_ContentClearance_LeavesTheMandirVisible()
        {
            var theme = Source("UI/Styles/Theme.uss");
            StringAssert.Contains("padding-bottom: var(--festive-mandir-clearance)", Rule(theme, ".screen--festive .screen__content"));
            var clearance = float.Parse(Regex.Match(theme, @"--festive-mandir-clearance:\s*(\d+)px").Groups[1].Value);
            var m = SetupBackground.MandirRect(412f, 915f, Aspect);
            Assert.GreaterOrEqual(clearance, m.height * 0.6f, "most of the Mandir stays clear at the end of the content");
            Assert.Less(clearance, 915f * 0.3f, "content keeps the upper / middle area");
        }

        [Test]
        public void Code_OnlyThePicture_NoDrawnMandir_MotionSlowAndLight()
        {
            var code = Source("Scripts/UI/Art/SetupBackground.cs");
            StringAssert.Contains("AnimationConfig.ReduceMotion", code);
            StringAssert.Contains("if (!IsDisplayed()) return;", code, "paused off screen");
            Assert.AreEqual(1, Regex.Matches(code, @"Resources\.Load<").Count, "one texture: the client's picture");
            StringAssert.Contains("\"Art/client/bg_festive\"", code);
            foreach (var gone in new[] { "DrawSky", "DrawGlow", "DrawMandir", "MandirAlpha", "Rays", "Arc" })
                StringAssert.DoesNotContain(gone, code, "the drawn sky / rays / arcs / Mandir mesh are gone");
            Assert.GreaterOrEqual(AnimationConfig.SetupTwinkleMin, 2000, "slow twinkle");
            Assert.LessOrEqual(AnimationConfig.SetupStarMax, 0.7f, "subtle stars");
            var tick = Regex.Match(code, @"void Tick\(TimerState state\)\s*\{([\s\S]*?)\n        \}").Groups[1].Value;
            StringAssert.DoesNotContain("new ", tick, "no allocation per tick");
            Assert.IsFalse(File.Exists(Path.Combine(Project, "UI/Resources/Art/client/Mandir.jpeg")), "the old cut-out is not shipped");
        }

        [Test]
        public void PictureImport_2048_Compressed_NoMipmaps()
        {
            var importer = Source("Editor/ArtImportSettings.cs");
            StringAssert.Contains("public const int FestiveBackgroundMaxSize = 2048;", importer);
            StringAssert.Contains("assetPath == FestiveBackgroundPath ? FestiveBackgroundMaxSize", importer);
            StringAssert.Contains("importer.mipmapEnabled = false;", importer);
            StringAssert.Contains("TextureImporterCompression.CompressedHQ", importer);
            var meta = Source("UI/Resources/Art/client/bg_festive.png.meta");
            StringAssert.Contains("enableMipMap: 0", meta);
            StringAssert.Contains("textureShape: 1", meta, "a 2D texture, never a Cubemap");
            Assert.IsFalse(Regex.IsMatch(meta, @"maxTextureSize: (?!2048)\d+"), "2048 on every platform");
        }

        [Test]
        public void Theme_ScreenSeeThrough_CardsTranslucent_PanelReadable()
        {
            var theme = Source("UI/Styles/Theme.uss");
            StringAssert.Contains("background-color: var(--color-transparent)", Rule(theme, ".screen.screen--festive"));
            StringAssert.Contains("-unity-background-image-tint-color: var(--color-setup-header-tint)", Rule(theme, ".screen--festive .brand-header.brand-fill-navy"));
            StringAssert.Contains("background-color: var(--color-setup-panel)", Rule(theme, ".screen--festive .setup-panel"));
            StringAssert.Contains("background-color: var(--color-festive-card)", Rule(theme, ".screen--festive.screen--navy .card"), "navy cards on festive screens: translucent navy");
        }

        static string Rule(string uss, string selector) =>
            Regex.Match(uss, @"(^|\n)" + Regex.Escape(selector) + @"(,[^{]*)?\s*\{([^}]*)\}").Groups[3].Value;
    }
}
