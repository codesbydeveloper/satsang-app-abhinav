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
    /// Festive profile setup background, client change of 16 Nov 2026 (reference "REFERENCE FOR BG"): one reusable
    /// SetupBackground (night sky, golden glow and rays, twinkling Sparks, the Mandir at the bottom with its own sky faded
    /// away) on Sign Up steps after the email code, Path, Explore setup and Add child; never on Login or Home.
    /// </summary>
    public class SetupBackground16NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static readonly string[] Festive = { "ProfileSetup", "Mode", "ExploreSetup", "AddChild" };
        static readonly string[] NotFestive = { "Login", "Home", "ExploreHome", "ParentHome", "Register", "VerifyEmail" };

        [TestCaseSource(nameof(Festive))]
        public void SetupScreens_UseTheFestiveBackground(string screen) =>
            StringAssert.Contains("public override bool FestiveBackground => true;", Source($"Scripts/UI/Screens/{screen}Screen.cs"));

        [TestCaseSource(nameof(NotFestive))]
        public void LoginAndHome_Unchanged(string screen) =>
            StringAssert.DoesNotContain("FestiveBackground", Source($"Scripts/UI/Screens/{screen}Screen.cs"));

        [Test]
        public void AppScreen_AddsItOnce_BehindEverything_NavyBackdrop()
        {
            var code = Source("Scripts/UI/AppScreen.cs");
            StringAssert.Contains("public virtual bool FestiveBackground => false;", code);
            StringAssert.Contains("SetupBackground.AttachTo(Root, lightScreen: Look != ScreenLook.Navy)", code);
            StringAssert.Contains("FestiveBackground ? ScreenLook.Navy : Look", code, "navy behind the sky: no light strip at the edges");

            var root = new VisualElement();
            root.Add(new VisualElement { name = "content" });
            var bg = SetupBackground.AttachTo(root, lightScreen: false);
            Assert.AreSame(bg, root[0], "first child: behind the content");
            Assert.IsTrue(root.ClassListContains(SetupBackground.FestiveClass));
            Assert.AreEqual(PickingMode.Ignore, bg.pickingMode, "never takes a tap");
            Assert.GreaterOrEqual(bg.Query(className: "art--spark").ToList().Count, 8, "twinkling Sparks");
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
            Assert.AreSame(header, content[0], "the navy header stays on the sky");
            var panel = content[1];
            Assert.IsTrue(panel.ClassListContains(SetupBackground.PanelClass));
            Assert.AreSame(panel, card.parent);
            Assert.AreSame(panel, button.parent);
            Assert.AreEqual(2, content.childCount);

            SetupBackground.WrapInPanels(root);
            Assert.AreEqual(1, content.Query(className: SetupBackground.PanelClass).ToList().Count, "wrapped once");
        }

        [TestCase(412f, 915f)]    // phone
        [TestCase(360f, 640f)]    // small phone
        [TestCase(412f, 1300f)]   // tall phone
        [TestCase(900f, 600f)]    // tablet landscape
        public void Mandir_AnchoredToTheBottom_ScreenWidth_NeverStretched(float w, float h)
        {
            const float aspect = 5000f / 2813f;
            var r = SetupBackground.MandirRect(w, h, aspect);
            Assert.AreEqual(h, r.yMax, 0.01f, "on the bottom edge");
            Assert.AreEqual(aspect, r.width / r.height, 0.001f, "never stretched");
            Assert.LessOrEqual(r.height, h * SetupBackground.MandirMaxHeightShare + 0.01f);
            Assert.AreEqual(w / 2f, r.center.x, 0.01f, "centred");
            if (w / aspect <= h * SetupBackground.MandirMaxHeightShare) Assert.AreEqual(w, r.width, 0.01f, "as wide as the screen");
        }

        [Test]
        public void Mandir_OwnSkyFadesAway_TempleStays()
        {
            Assert.AreEqual(0f, SetupBackground.MandirAlpha(0.15f, 0.2f), 0.001f, "the picture's blue sky");
            Assert.AreEqual(0f, SetupBackground.MandirAlpha(0.1f, 0.55f), 0.001f, "the grey horizon band");
            Assert.AreEqual(0f, SetupBackground.MandirAlpha(0.5f, 0.02f), 0.001f, "above the flag");
            Assert.Greater(SetupBackground.MandirAlpha(0.5f, 0.6f), 0.95f, "the temple itself");
            Assert.Greater(SetupBackground.MandirAlpha(0.5f, 0.9f), 0.95f, "the front stairs");
            float spireTop = SetupBackground.MandirAlpha(0.5f, 0.12f);
            Assert.Greater(spireTop, 0f);
            Assert.Less(spireTop, SetupBackground.MandirAlpha(0.5f, 0.3f), "the top edge fades softly into the sky");
            Assert.Less(SetupBackground.MandirAlpha(0.15f, 0.95f), 0.35f, "the lawn is only a faint ground");
            Assert.AreEqual(0f, SetupBackground.MandirAlpha(0f, 0.72f), 0.001f, "no hard edge at the picture's sides");
        }

        [Test]
        public void Motion_SlowAndLight_ReducedMotionStill_NoTextureButTheMandir()
        {
            var code = Source("Scripts/UI/Art/SetupBackground.cs");
            StringAssert.Contains("AnimationConfig.ReduceMotion", code);
            StringAssert.Contains("if (!IsDisplayed()) return;", code, "paused off screen");
            Assert.AreEqual(1, Regex.Matches(code, @"Resources\.Load<").Count, "one texture: the Mandir");
            Assert.GreaterOrEqual(AnimationConfig.SetupTwinkleMin, 2000, "slow twinkle");
            Assert.GreaterOrEqual(AnimationConfig.SetupGlowPulse, 4000, "slow glow pulse");
            var tick = Regex.Match(code, @"void Tick\(TimerState state\)\s*\{([\s\S]*?)\n        \}").Groups[1].Value;
            StringAssert.DoesNotContain("new ", tick, "no allocation per tick");
        }

        [Test]
        public void MandirImport_2048_Compressed_NoMipmaps()
        {
            var importer = Source("Editor/ArtImportSettings.cs");
            StringAssert.Contains("public const int MandirMaxSize = 2048;", importer);
            StringAssert.Contains("assetPath == MandirPath ? MandirMaxSize", importer);
            StringAssert.Contains("importer.mipmapEnabled = false;", importer);
            StringAssert.Contains("TextureImporterCompression.CompressedHQ", importer);
            var meta = Source("UI/Resources/Art/client/Mandir.jpeg.meta");
            StringAssert.Contains("enableMipMap: 0", meta);
            Assert.IsFalse(Regex.IsMatch(meta, @"maxTextureSize: (?!2048)\d+"), "2048 on every platform");
        }

        [Test]
        public void Theme_ScreenSeeThrough_HeaderTranslucent_PanelReadable()
        {
            var theme = Source("UI/Styles/Theme.uss");
            StringAssert.Contains("background-color: var(--color-transparent)", Rule(theme, ".screen.screen--festive"));
            StringAssert.Contains("-unity-background-image-tint-color: var(--color-setup-header-tint)", Rule(theme, ".screen--festive .brand-header.brand-fill-navy"));
            StringAssert.Contains("background-color: var(--color-setup-panel)", Rule(theme, ".screen--festive .setup-panel"));
        }

        static string Rule(string uss, string selector) =>
            Regex.Match(uss, @"(^|\n)" + Regex.Escape(selector) + @"(,[^{]*)?\s*\{([^}]*)\}").Groups[3].Value;
    }
}
