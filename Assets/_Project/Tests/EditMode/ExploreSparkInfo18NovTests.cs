using System.IO;
using System.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Client points 9 and 10 (18 Nov 2026). 9: the client's white Spark, made transparent (spark_white_clear.png, 256,
    /// no mipmaps, alpha) on the Explore info list, inside the orange "Sign Up &amp; Get 100 Sparks" button (no dark
    /// circle), on the orange Explore Home banner and the Explore Sparks tile. 10: the Explore mode info is the LAST step
    /// of Explore setup (the last step): "Continue Exploring" → Explore Home, "Sign Up &amp; Get 100 Sparks" → Sign Up.
    /// </summary>
    public class ExploreSparkInfo18NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));
        static VisualElement Load(string path) => Resources.Load<VisualTreeAsset>(path).Instantiate();

        // ---- 9) White Spark ----

        [Test]
        public void WhiteSpark_Transparent_256_NoMipmaps()
        {
            var texture = Resources.Load<Texture2D>("Art/" + ArtLibrary.SparkWhiteResource);
            Assert.IsNotNull(texture, "Art/client/spark_white_clear.png (run `git lfs pull` if this fails)");
            Assert.LessOrEqual(texture.width, 256);
            Assert.AreEqual(1, texture.mipmapCount, "no mipmaps");
            var meta = Source("UI/Resources/Art/client/spark_white_clear.png.meta");
            StringAssert.Contains("textureShape: 1", meta);
            StringAssert.Contains("alphaIsTransparency: 1", meta);
            StringAssert.Contains("enableMipMap: 0", meta);
            var importer = Source("Editor/ArtImportSettings.cs");
            StringAssert.Contains("public const int SparkWhiteMaxSize = 256;", importer);
            StringAssert.Contains("assetPath == SparkWhitePath ? SparkWhiteMaxSize", importer);
            CollectionAssert.Contains(ArtLibrary.Keys, ArtLibrary.SparkWhiteKey);
        }

        [Test]
        public void WhiteSpark_PngHasAlpha_BlackGone()
        {
            // The PNG itself (not the compressed import): corners fully transparent, the centre opaque white.
            var bytes = File.ReadAllBytes(Path.Combine(Project, "UI/Resources/Art/client/spark_white_clear.png"));
            var png = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.IsTrue(png.LoadImage(bytes));
            Assert.AreEqual(0f, png.GetPixel(4, 4).a, 0.01f, "the black background is gone");
            var centre = png.GetPixel(png.width / 2, png.height / 2);
            Assert.Greater(centre.a, 0.95f);
            Assert.Greater(centre.r, 0.95f, "white");
            bool soft = Enumerable.Range(0, png.width).Select(x => png.GetPixel(x, png.height / 2).a).Any(a => a > 0.05f && a < 0.95f);
            Assert.IsTrue(soft, "anti-aliased edges kept");
            Object.DestroyImmediate(png);
        }

        [Test]
        public void ExploreInfo_ListIcon_And_SignUpButton_UseTheWhiteSpark_NoCircle()
        {
            var root = Load("Screens/ExploreInfo");
            var benefits = root.Query(className: "explore-benefit").ToList();
            Assert.IsNotNull(benefits[1].Q(className: "art--spark-white"), "Keep your Sparks and purchases safe");
            var signUp = root.Q<Button>("signup-button");
            Assert.IsNotNull(signUp.Q(className: "art--spark-white"));
            Assert.IsNull(signUp.Q(className: "spark-badge"), "no dark circle on the orange button");
            var home = Load("Screens/Home");   // Explore Home = the game-style Home since 3 Dec 2026
            Assert.IsNotNull(home.Q<Button>("signup-banner").Q(className: "art--spark-white"));
            Assert.IsNull(home.Q<Button>("signup-banner").Q(className: "spark-badge"));
            Assert.IsNull(home.Q("sparks-tile"), "the old Sparks / Leaderboard tiles are gone (the Sparks pill instead)");
        }

        // ---- 10) Info screen last ----

        [Test]
        public void ExploreSetup_InfoIsTheLastStep()
        {
            CollectionAssert.AreEqual(new[] { SignupStep.Username, SignupStep.Path, SignupStep.ExploreInfo },
                SignupProgress.Steps(SignupFlow.ExploreSetup), "nickname + avatar in one step since Part 8");
            Assert.AreEqual(3, SignupProgress.Number(SignupFlow.ExploreSetup, SignupStep.ExploreInfo));
            Assert.IsInstanceOf<ExploreSetupScreen>(WelcomeScreen.ScreenFor(WelcomeChoice.Explore), "Welcome → Explore: setup first");
            Assert.AreEqual("#setup.next", Load("Screens/ExploreSetup").Q<Button>("start-button").text, "the path step goes on to step 4");
        }

        [Test]
        public void PathNext_SavesTheProfile_OpensTheInfo_LeavingSetupDeletesIt()
        {
            var code = Source("Scripts/UI/Screens/ExploreSetupScreen.cs");
            StringAssert.Contains("start = OnClick(\"start-button\", GoToInfo);", code);
            StringAssert.Contains("App.Explore.Create(Nickname, avatars.Selected.Value, Loc.Language, DateTime.UtcNow, paths.Selected);", code);
            StringAssert.Contains("App.Screens.Push(new ExploreInfoScreen());", code, "pushed: Back returns to the path step");
            StringAssert.Contains("if (savedProfile) App.Explore.Clear();", code, "Leave setup: nothing stays on the device");
            StringAssert.DoesNotContain("new ExploreHomeScreen()", code, "Explore Home only from the info screen");
        }

        [Test]
        public void Info_StepFourOfFour_ContinueToHome_SignUpAsBefore()
        {
            var code = Source("Scripts/UI/Screens/ExploreInfoScreen.cs");
            StringAssert.Contains("AddProgress(SignupFlow.ExploreSetup, SignupStep.ExploreInfo);", code);
            StringAssert.Contains("OnClick(\"continue-button\", () => App.Screens.ResetTo(new ExploreHomeScreen()));", code, "Explore Home as the new root");
            StringAssert.Contains("OnClick(\"signup-button\", () => App.Screens.Push(new AboutYouScreen()));", code, "Sign Up as before");
            StringAssert.Contains("public override bool FestiveBackground => true;", code);
            StringAssert.DoesNotContain("AutoBackArrow => false", code, "the automatic back arrow: back to the path step");
        }
    }
}
