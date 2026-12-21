using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.UI;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Client feedback 29 Oct 2026: (a) the official Spark artwork, (b) the Congratulations screen once per new
    /// profile, (c) the friendly username / nickname hint.
    /// </summary>
    public class ClientFeedbackTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));
        static string ArtFile(string name) => Path.Combine(Project, "UI/Resources/Art", name);

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(Source($"Localization/{lang}.json")).Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        [TearDown]
        public void TearDown() => Loc.Reset();

        // ---- (a) Official Spark ----

        [TestCase("logo.png", 1024)]
        [TestCase("logo-256.png", 256)]
        [TestCase("logo-128.png", 128)]
        [TestCase("logo-64.png", 64)]
        [TestCase("logo-48.png", 48)]
        public void Spark_ArtIsThere_SquareTransparentAndOpaqueInTheMiddle(string file, int size)
        {
            var path = ArtFile(file);
            Assert.IsTrue(File.Exists(path), file);
            Assert.IsTrue(File.Exists(path + ".meta"), file + ".meta (stable GUID)");
            var texture = new Texture2D(2, 2);
            try
            {
                Assert.IsTrue(texture.LoadImage(File.ReadAllBytes(path)), $"{file} is a real PNG (run `git lfs pull` if this fails)");
                Assert.AreEqual(size, texture.width);
                Assert.AreEqual(size, texture.height);
                foreach (var (x, y) in new[] { (0, 0), (size - 1, 0), (0, size - 1), (size - 1, size - 1) })
                    Assert.AreEqual(0f, texture.GetPixel(x, y).a, 0.01f, $"{file}: transparent corner (no white background)");
                var centre = texture.GetPixel(size / 2, size / 2);
                Assert.Greater(centre.a, 0.98f, $"{file}: the bright centre stays opaque");
                Assert.Greater(centre.r, centre.b, $"{file}: warm (orange to yellow), not white");
            }
            finally { Object.DestroyImmediate(texture); }
        }

        [Test]
        public void Logo_IsTheOnlyMark_TheOldSimpleSparkIsGone()
        {
            Assert.IsNotNull(Resources.Load<Texture2D>("Art/logo"));
            foreach (var old in new[] { "spark.png", "spark-small.png", "spark-tiny.png", "logo-small.png" })
                Assert.IsFalse(File.Exists(ArtFile(old)), old + " removed (client, 31 Oct 2026)");
            Assert.IsNull(Resources.Load<Texture2D>("Art/spark"));
            var library = Source("Scripts/UI/Art/ArtLibrary.cs");
            StringAssert.DoesNotContain("FallbackOf", library);
            StringAssert.DoesNotContain("\"logo\" ? \"spark\"", library);
        }

        [Test]
        public void Art_EveryPng_IsAPlain2DTexture_ThatLoadsAsTexture2D()
        {
            var pngs = Directory.GetFiles(Path.Combine(Project, "UI/Resources/Art"), "*.png", SearchOption.AllDirectories);
            Assert.IsNotEmpty(pngs);
            foreach (var file in pngs)
            {
                var name = Path.GetFileName(file);
                var meta = File.ReadAllText(file + ".meta");
                StringAssert.Contains("textureShape: 1", meta, $"{name}: 2D, not a Cubemap (Resources.Load<Texture2D> would return null)");
                var assetPath = "Assets" + file.Substring(Application.dataPath.Length).Replace('\\', '/');
                var importer = UnityEditor.AssetImporter.GetAtPath(assetPath) as UnityEditor.TextureImporter;
                Assert.IsNotNull(importer, name);
                Assert.AreEqual(UnityEditor.TextureImporterShape.Texture2D, importer.textureShape, name);
                // Only the Daily Spin art (7 Dec 2026), the Shringar title picture (18 Dec 2026) and the tab backgrounds (21 Dec 2026) are imported as sprites.
                bool sprite = assetPath.StartsWith(SatsangSpark.Editor.ArtImportSettings.SpinFolder)
                    || assetPath.StartsWith(SatsangSpark.Editor.ArtImportSettings.ShringarTitlePrefix)
                    || assetPath.StartsWith(SatsangSpark.Editor.ArtImportSettings.TabsFolder);
                var type = sprite ? UnityEditor.TextureImporterType.Sprite : UnityEditor.TextureImporterType.Default;
                Assert.AreEqual(type, importer.textureType, name);
                var key = assetPath.Substring(assetPath.IndexOf("/Resources/") + "/Resources/".Length);
                key = key.Substring(0, key.Length - ".png".Length);
                Assert.IsNotNull(Resources.Load<Texture2D>(key), $"{key}: what ArtLibrary loads");
            }
            StringAssert.Contains("TextureImporterShape.Texture2D", Source("Editor/ArtImportSettings.cs"), "future art is always 2D");
        }

        [TestCase(16f, "-tiny")]
        [TestCase(20f, "-tiny")]
        [TestCase(24f, "-small")]
        [TestCase(28f, "-small")]
        [TestCase(40f, "-small")]
        [TestCase(64f, "")]
        [TestCase(128f, "")]
        public void Spark_SmallSlots_UseTheSmallerCopy(float dp, string expected) =>
            Assert.AreEqual(expected, ArtLibrary.VariantFor(dp, dp));

        [Test]
        public void Logo_OnLargeSlots_SparkOnSmallIcons()
        {
            // The "You've earned 100 Sparks" screen left the Sign Up flow on 3 Nov 2026 (the +100 is on Congratulations).
            foreach (var screen in new[] { "Splash", "Welcome", "Language", "Home", "ParentHome", "AgeGate" })   // Explore Home = Home.uxml since 3 Dec 2026
                StringAssert.Contains("art--logo", Source($"UI/Resources/Screens/{screen}.uxml"), screen + " large mark");
            // Congratulations shows the mascot since 3 Nov 2026 (client mockup), with the Spark in its "+100 Sparks" chip.
            StringAssert.Contains("art--mascot", Source("UI/Resources/Screens/Congratulations.uxml"));
            StringAssert.Contains("art--spark chip__icon", Source("UI/Resources/Screens/Congratulations.uxml"));

            var home = Source("UI/Resources/Screens/Home.uxml");
            StringAssert.Contains("art--spark chip__icon", home, "the reserved-Sparks chip");
            StringAssert.Contains("chip--sparks", home);
            var info = Source("UI/Resources/Screens/ExploreInfo.uxml");
            StringAssert.Contains("art--spark-white explore-benefit__glyph", info, "Explore info list icon: the client's white Spark (18 Nov 2026)");
            StringAssert.Contains("explore-info__signup-spark", info, "the Sign Up button's Spark");
            StringAssert.Contains("art--spark-white explore-banner__icon", Source("UI/Resources/Screens/Home.uxml"), "the Explore banner icon: white Spark on the orange, no circle");
            StringAssert.Contains("new ArtElement(\"spark\", 0)", Source("Scripts/UI/Art/AmbientBackground.cs"), "loading");
            StringAssert.Contains("new ArtElement(\"spark\", 0)", Source("Scripts/UI/Forms.cs"), "busy buttons");
            StringAssert.Contains("SmallSuffix", Source("Scripts/UI/Art/ArtLibrary.cs"));
        }

        [Test]
        public void Loading_IsTheBreathingSpark_NeverADiya()
        {
            var loader = Source("Scripts/UI/Art/AmbientBackground.cs");
            StringAssert.Contains("new ArtElement(\"spark\", 0)", loader, "the loader shows the official Spark");
            StringAssert.Contains("Motion.Breathe(", loader, "same gentle breathing and halo");
            var busy = Source("Scripts/UI/Forms.cs");
            StringAssert.Contains("new ArtElement(\"spark\", 0)", busy, "busy buttons show the Spark");
            StringAssert.Contains("\"spark-badge\"", busy, "in a navy badge: an orange Spark on an orange button would disappear");

            var noDiya = new Regex(@"ArtElement\(""diya""|art--diya|diya-loader");
            foreach (var file in Directory.GetFiles(Project, "*.*", SearchOption.AllDirectories)
                         .Where(f => f.EndsWith(".cs") || f.EndsWith(".uxml") || f.EndsWith(".uss"))
                         .Where(f => !f.EndsWith("ClientFeedbackTests.cs")))
                Assert.IsFalse(noDiya.IsMatch(File.ReadAllText(file)), Path.GetFileName(file) + " still shows the diya");
            foreach (var uxml in new[] { "Shell/AppShell", "Screens/ProfileSetup", "Screens/AddChild", "Screens/EditChild" })
                StringAssert.Contains("spark-loader", Source($"UI/Resources/{uxml}.uxml"), uxml);
        }

        // ---- (b) Congratulations ----

        [Test]
        public void Congratulations_OncePerNewProfile()
        {
            var c = new Congratulations();
            Assert.IsTrue(c.TryClaim(42), "the new profile");
            Assert.IsFalse(c.TryClaim(42), "never twice for the same profile");
            Assert.IsTrue(c.TryClaim(43), "another new profile (a parent's first child)");
            Assert.IsFalse(c.TryClaim(0), "no profile id: no screen");
        }

        [TestCase("Meera", "lotus_star", "Meera")]
        [TestCase("  Meera ", "lotus_star", "Meera")]
        [TestCase(null, "lotus_star", "lotus_star")]
        [TestCase("   ", "lotus_star", "lotus_star")]
        public void Congratulations_FirstName_ElseUsername(string firstName, string username, string expected) =>
            Assert.AreEqual(expected, Congratulations.NameFor(firstName, username));

        [Test]
        public void Congratulations_OnlyAfterTheAppCreatedTheProfile_NeverAtLogin()
        {
            var mode = Source("Scripts/UI/Screens/NewProfile.cs");   // the Path screen and Profile setup (from Explore) use it
            StringAssert.Contains("app.Congratulations.TryClaim(profile.id)", mode);
            StringAssert.Contains("new CongratulationsScreen(", mode);
            var failed = mode.Substring(mode.IndexOf("void Failed("));
            StringAssert.DoesNotContain("Congratulations", failed, "409 PROFILE_EXISTS: the profile already existed");

            var child = Source("Scripts/UI/Screens/AddChildScreen.cs");
            StringAssert.Contains("ShowCongratulations(created.username ?? request.username, created.ageGroup)", child, "every new child (18 Nov 2026)");
            StringAssert.Contains("App.Congratulations.TryClaim(created.id)", child);
            StringAssert.Contains("created.username", child, "the child's username");

            foreach (var screen in new[] { "LoginScreen", "VerifyEmailScreen", "HomeScreen", "SplashScreen" })
                StringAssert.DoesNotContain("CongratulationsScreen", Source($"Scripts/UI/Screens/{screen}.cs"), screen);
            StringAssert.DoesNotContain("CongratulationsScreen", Source("Scripts/Core/AppServices.cs"), "not part of the start route");
        }

        [Test]
        public void Congratulations_Screen_MascotGlowBurst_RespectsReduceMotion()
        {
            var uxml = Source("UI/Resources/Screens/Congratulations.uxml");
            StringAssert.Contains("brand-glow", uxml);
            StringAssert.Contains("#congrats.subtitle", uxml);
            StringAssert.Contains("#congrats.start", uxml);
            var code = Source("Scripts/UI/Screens/CongratulationsScreen.cs");
            StringAssert.Contains("Motion.Bounce(", code, "3 Nov 2026: the mascot hops and waves (Motion.Bounce: still with reduce motion)");
            StringAssert.Contains("Motion.Celebrate(", code);
            StringAssert.Contains("if (!AnimationConfig.ReduceMotion)", code, "reduce motion: one glow, no second burst");
            StringAssert.Contains("ScreenLook.Navy", code);
            Assert.IsFalse(Regex.IsMatch(code, @"Debug\.Log"), "the name is never logged");
        }

        // ---- New texts (b) + (c) ----

        [Test]
        public void NewTexts_InEnglishAndGujarati()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            foreach (var key in new[] { "congrats.title", "congrats.subtitle", "congrats.start", "username.hint" })
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(en[key]), "en " + key);
                Assert.IsFalse(string.IsNullOrWhiteSpace(gu[key]), "gu " + key);
                Assert.AreNotEqual(en[key], gu[key], "translated: " + key);
            }
            Assert.AreEqual("Congratulations, {0}!", en["congrats.title"]);
            StringAssert.Contains("{0}", gu["congrats.title"]);
            Assert.AreEqual("Your profile is ready. Let's begin your journey.", en["congrats.subtitle"]);
            Assert.AreEqual("Let's start", en["congrats.start"]);
            Assert.AreEqual("Use 3 to 20 letters or numbers. You can also use \"_\" or \".\" — no spaces.", en["username.hint"]);   // client, 24 Nov 2026
            StringAssert.Contains("3", gu["username.hint"]);
            StringAssert.Contains("20", gu["username.hint"]);

            Loc.Load(Loc.English, Source("Localization/en.json"));
            Assert.AreEqual("Congratulations, Meera!", Loc.Get("congrats.title", "Meera"));
        }

        [Test]
        public void UsernameHint_FriendlyLine_ReplacesTheRuleLines()
        {
            foreach (var screen in new[] { "ProfileSetup", "ExploreSetup", "AddChild", "EditChild" })
            {
                var uxml = Source($"UI/Resources/Screens/{screen}.uxml");
                StringAssert.Contains("#username.hint", uxml, screen);
                StringAssert.DoesNotContain("#profile_setup.rule_", uxml, screen);
            }
            var en = LocFile("en");
            Assert.IsFalse(en.Keys.Any(k => k.StartsWith("profile_setup.rule_")), "the old rule texts are gone");
            foreach (var key in en.Keys.Where(k => k.StartsWith("username.error.")))
                Assert.LessOrEqual(en[key].Length, 45, $"{key}: short and friendly");

            // The rules themselves are unchanged (they mirror the backend).
            Assert.AreEqual(3, UsernameRules.Min);
            Assert.AreEqual(20, UsernameRules.Max);
            Assert.IsNull(UsernameRules.Validate("lotus_star.1"));
            Assert.AreEqual("username.error.spaces", UsernameRules.Validate("a b c"));
        }
    }
}
