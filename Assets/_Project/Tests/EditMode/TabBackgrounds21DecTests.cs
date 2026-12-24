using System;
using System.Collections;
using System.IO;
using System.Linq;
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
    /// The client's tab backgrounds (21 Dec 2026): Learn, Play, Puzzles and Quizzes each show their own picture behind the
    /// page (cover); the result pages and My Missed Questions, which shared the lists' old background, too. Every other screen
    /// keeps its own. The pictures are light, so the header texts are dark. Real screens, in English and Gujarati.
    /// </summary>
    public class TabBackgrounds21DecTests
    {
        const string Uss = ".uss";
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));
        static string Code(string screen) => Source("Scripts/UI/Screens/" + screen + "Screen" + ".cs");
        static string AssetPath(string page) => "Assets/_Project/UI/Resources/" + TabBackground.Picture(page) + ".png";

        /// <summary>The screens with a tab picture (class name without "Screen") and their page.</summary>
        static readonly string[] Mapped =
        {
            "Learn learn", "SabhaDetail learn", "Play play", "Puzzles puzzles", "PuzzleResult puzzles", "Quizzes quizzes", "QuizResult quizzes",
            "MissedQuestions quizzes",
        };

        EditorWindow window;

        [SetUp]
        public void LoadTexts()
        {
            Loc.Reset();
            foreach (var language in new[] { Loc.English, Loc.Gujarati })
                Loc.Load(language, Source("Localization/" + language + ".json"));
            Loc.SetLanguage(Loc.English);
        }

        [TearDown]
        public void CleanUp()
        {
            if (window != null) window.Close();
            window = null;
            Loc.Reset();
        }

        static AppScreen ScreenOf(string page) =>
            page == TabBackground.Learn ? new LearnScreen()
            : page == TabBackground.Play ? new PlayScreen()
            : page == TabBackground.Puzzles ? new PuzzlesScreen()
            : (AppScreen)new QuizzesScreen();

        // ---- Which screen has which picture ----

        [TestCaseSource(typeof(TabBackground), nameof(TabBackground.Pages))]
        public void TabScreen_HasItsPicture_NotTheFestiveOne(string page)
        {
            var screen = ScreenOf(page);
            Assert.AreEqual(page, screen.TabPage);
            Assert.IsFalse(screen.FestiveBackground, "the old background is replaced");
        }

        [Test]
        public void OnlyTheseScreens_HaveATabPicture()
        {
            var found = Directory.GetFiles(Path.Combine(Project, "Scripts", "UI", "Screens"), "*.cs")
                .Where(f => File.ReadAllText(f).Contains("string TabPage"))
                .Select(f => Path.GetFileNameWithoutExtension(f).Replace("Screen", "")).OrderBy(n => n, StringComparer.Ordinal).ToArray();
            CollectionAssert.AreEqual(Mapped.Select(m => m.Split(' ')[0]).OrderBy(n => n, StringComparer.Ordinal).ToArray(), found);
            foreach (var m in Mapped)
            {
                var parts = m.Split(' ');
                string constant = char.ToUpperInvariant(parts[1][0]) + parts[1].Substring(1);
                StringAssert.Contains("public override string TabPage => TabBackground." + constant + ";", Code(parts[0]), m);
                StringAssert.DoesNotContain("FestiveBackground", Code(parts[0]), m);
            }
        }

        [Test]
        public void OtherScreens_KeepTheirBackground()
        {
            foreach (var screen in new AppScreen[] { new HomeScreen(), new ExploreHomeScreen(), new DressUpScreen() })
            {
                Assert.IsNull(screen.TabPage, screen.GetType().Name);
                Assert.IsFalse(screen.FestiveBackground, screen.GetType().Name);
            }
            Assert.IsTrue(new NewsScreen().FestiveBackground);
            Assert.IsTrue(new DailySpinScreen(1).FestiveBackground);
            // Playing has its own navy page, as before.
            foreach (var game in new[] { "QuizPlay", "WordSearch", "GuessDifference", "Jigsaw" })
            {
                StringAssert.DoesNotContain("FestiveBackground", Code(game), game);
                StringAssert.Contains("ScreenLook Look => ScreenLook.Navy;", Code(game), game);
            }
        }

        [Test]
        public void Home_LearnAndPlayTabs_OpenTheirPages()
        {
            var code = Code("Home");
            StringAssert.Contains("if (icon.Name == TabLearn || icon.Name == TabPlay)", code);
            StringAssert.Contains("icon.Name == TabLearn ? new LearnScreen() : (AppScreen)new PlayScreen()", code);
        }

        // ---- The pictures ----

        [TestCaseSource(typeof(TabBackground), nameof(TabBackground.Pages))]
        public void Picture_ImportsAsASprite_2048_NoMipmaps(string page)
        {
            var texture = Resources.Load<Texture2D>(TabBackground.Picture(page));
            Assert.IsNotNull(texture, page);
            Assert.AreEqual(9f / 16f, texture.width / (float)texture.height, 0.01f, "2160 × 3840, never squeezed");
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetPath(page));
            Assert.AreEqual(TextureImporterType.Sprite, importer.textureType);
            Assert.AreEqual(TextureImporterShape.Texture2D, importer.textureShape);
            Assert.AreEqual(ArtImportSettings.TabBackgroundMaxSize, importer.maxTextureSize);
            Assert.AreEqual(2048, importer.maxTextureSize);
            Assert.AreEqual(TextureImporterCompression.CompressedHQ, importer.textureCompression);
            Assert.IsFalse(importer.mipmapEnabled);
            Assert.IsFalse(importer.isReadable);
        }

        [Test]
        public void Background_CoversTheScreen()
        {
            var theme = Source("UI/Styles/Theme" + Uss);
            int at = theme.IndexOf("\n.tab-background {", StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0);
            StringAssert.Contains("-unity-background-scale-mode: scale-and-crop;", theme.Substring(at, theme.IndexOf('}', at) - at), "cover, never stretched");
        }

        // ---- The real screens ----

        [UnityTest]
        public IEnumerator RealScreen_ShowsThePicture_AndADarkTitle(
            [ValueSource(typeof(TabBackground), nameof(TabBackground.Pages))] string page,
            [Values(Loc.English, Loc.Gujarati)] string language)
        {
            Loc.SetLanguage(language);
            var client = new ApiClient(new MemoryTokenStore());
            var auth = new AuthService(client);
            var app = new AppServices(client, auth, null, new UserSettings(new MemoryStore(), auth), null, null);
            window = ScriptableObject.CreateInstance<EditorWindow>();
            window.Show();
            var host = new VisualElement();
            host.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/_Project/UI/Styles/Theme" + Uss));
            host.style.position = Position.Absolute;
            host.style.width = 360;
            host.style.height = 800;
            window.rootVisualElement.Add(host);
            var screen = ScreenOf(page);
            new ScreenManager(host, app).Push(screen);

            var background = screen.Root.Q<TabBackground>();
            Assert.IsNotNull(background);
            for (int i = 0; i < 60 && !(background.layout.height > 0f); i++) { window.Repaint(); yield return null; }
            for (int i = 0; i < 4; i++) { window.Repaint(); yield return null; }

            Assert.AreEqual(0, screen.Root.IndexOf(background), "behind everything");
            Assert.AreEqual(1, screen.Root.Query<TabBackground>().ToList().Count);
            Assert.IsNull(screen.Root.Q<SetupBackground>(), "no festive picture");
            Assert.IsNull(screen.Root.Q(className: BrandArt.BackgroundClass), "no navy gradient over the picture");
            Assert.AreSame(Resources.Load<Texture2D>(TabBackground.Picture(page)), background.style.backgroundImage.value.texture);
            Assert.AreEqual(360f, background.layout.width, 1f, "the whole screen");
            Assert.AreEqual(800f, background.layout.height, 1f, "the whole screen");

            var title = screen.Root.Q(className: "brand-header").Q<Label>(className: "title");
            Assert.IsNotEmpty(title.text);
            StringAssert.DoesNotStartWith("#", title.text, "translated");
            AssertSameColour(TabBackground.EdgeOf(page), title.resolvedStyle.color, page + " title");
            Assert.Less(Luminance(title.resolvedStyle.color), 0.1f, "dark, never white");
            Assert.LessOrEqual(title.layout.width, title.parent.layout.width + 0.5f, "inside the header");
        }

        // ---- Readable ----

        /// <summary>The brightest and the darkest plain area of each picture (sampled), and the light header card.</summary>
        [TestCase(TabBackground.Learn, "#E2CDF8", "#D0B7EB")]
        [TestCase(TabBackground.Puzzles, "#FEEBD7", "#F0D9C1")]
        [TestCase(TabBackground.Quizzes, "#C4F9D9", "#8FE2B6")]
        [TestCase(TabBackground.Play, "#FFFFFF", "#F79C3A")]
        public void DarkText_IsReadable_OnThePicture(string page, string light, string dark)
        {
            foreach (var hex in new[] { light, dark, "#FFFFFF" })
            {
                Assert.IsTrue(ColorUtility.TryParseHtmlString(hex, out var background));
                Assert.GreaterOrEqual(Contrast(TabBackground.EdgeOf(page), background), 4.5f, page + " on " + hex);
            }
        }

        [TestCase("Quizzes", ".unity-button.quiz-row:hover:focus")]
        [TestCase("Puzzles", ".unity-button.puzzle-row:hover:focus")]
        public void Rows_AreSolidCards(string sheet, string selector)
        {
            var css = Source("UI/Resources/Screens/" + sheet + Uss);
            int at = css.IndexOf(selector + " {", StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0);
            StringAssert.Contains("background-color: var(--color-navy-card);", css.Substring(at, css.IndexOf('}', at) - at),
                "white text on solid navy: the light picture never shines through");
        }

        [Test]
        public void Headers_AreLightCards_NeverTheNavyFill()
        {
            foreach (var m in Mapped)
            {
                var header = Resources.Load<VisualTreeAsset>("Screens/" + m.Split(' ')[0]).Instantiate().Q(className: "brand-header");
                Assert.IsNotNull(header, m);
                Assert.IsFalse(header.ClassListContains(BrandArt.NavyFillClass), m + ": dark text needs the light card");
            }
        }

        static void AssertSameColour(Color expected, Color actual, string label) =>
            Assert.AreEqual(ColorUtility.ToHtmlStringRGB(expected), ColorUtility.ToHtmlStringRGB(actual), label);

        static float Luminance(Color c)
        {
            var l = c.linear;
            return 0.2126f * l.r + 0.7152f * l.g + 0.0722f * l.b;
        }

        static float Contrast(Color a, Color b)
        {
            float x = Luminance(a), y = Luminance(b);
            return (Mathf.Max(x, y) + 0.05f) / (Mathf.Min(x, y) + 0.05f);
        }
    }
}
