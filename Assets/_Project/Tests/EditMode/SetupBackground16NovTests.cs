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
    /// Path, Explore setup, Add child and Congratulations (the end of setup). Client decision (18 Nov 2026): never on
    /// Home, Who is playing? or Login (their plain navy look, cards and spacing are unchanged).
    /// </summary>
    public class SetupBackground16NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static readonly string[] Festive = { "ProfileSetup", "Mode", "ExploreSetup", "ExploreInfo", "AddChild", "Congratulations" };
        static readonly string[] NotFestive = { "Login", "Home", "ParentHome", "ExploreHome", "Register", "VerifyEmail" };

        const float Aspect = 941f / 1672f;   // the client's picture

        [TestCaseSource(nameof(Festive))]
        public void FestiveScreens_UseTheBackground(string screen) =>
            StringAssert.Contains("public override bool FestiveBackground => true;", Source($"Scripts/UI/Screens/{screen}Screen.cs"));

        [TestCaseSource(nameof(NotFestive))]
        public void LoginHomeAndWhoIsPlaying_Unchanged(string screen) =>
            StringAssert.DoesNotContain("FestiveBackground", Source($"Scripts/UI/Screens/{screen}Screen.cs"));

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
