using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Client, 20 Nov 2026: "Is it possible to use the image I provided for the path cards?" Every path card shows the
    /// client's picture as the whole card (aspect ratio kept, rounded), the drawn content hidden (kept as the fallback),
    /// the selection unchanged on top, the texts kept as the tooltip, optional Gujarati pictures.
    /// </summary>
    public class PathCardImages20NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static string Rule(string uss, string selector) =>
            Regex.Match(uss, @"(^|\n)" + Regex.Escape(selector) + @"(,[^{]*)?\s*\{([^}]*)\}").Groups[3].Value;

        static readonly string[] Paths = { UserSettings.Sanatan, UserSettings.Satsang };

        // Mode = the Path screen (onboarding, Explore and Settings → Path).
        static readonly string[] ScreensWithPathCards = { "Mode", "ProfileSetup", "ExploreSetup", "AddChild", "EditChild" };

        Func<string, Texture2D> realLoad;
        readonly List<Texture2D> made = new List<Texture2D>();

        [SetUp]
        public void SetUp()
        {
            realLoad = PathCardImage.Load;
            Loc.Reset();
            Loc.Load(Loc.English, Source("Localization/en.json"));
            Loc.Load(Loc.Gujarati, Source("Localization/gu.json"));
        }

        [TearDown]
        public void TearDown()
        {
            PathCardImage.Load = realLoad;
            foreach (var t in made) UnityEngine.Object.DestroyImmediate(t);
            made.Clear();
            Loc.Reset();
        }

        Texture2D Fake(string name)
        {
            var t = new Texture2D(1774 / 10, 887 / 10) { name = name };
            made.Add(t);
            return t;
        }

        /// <summary>A loader that knows only the given resources (each gets its own texture).</summary>
        Dictionary<string, Texture2D> Provide(params string[] resources)
        {
            var map = resources.ToDictionary(r => r, Fake);
            PathCardImage.Load = r => map.TryGetValue(r, out var t) ? t : null;
            return map;
        }

        [Test]
        public void ClientPictures_AreInResources_AsPlainTextures_UnderLfs()
        {
            foreach (var path in Paths)
            {
                // 21 Nov 2026: the Gujarati pictures too, with the same import settings and the same size as the English one
                // (the card never changes height when the language switches).
                Texture2D english = null;
                foreach (var language in new[] { Loc.English, Loc.Gujarati })
                {
                    var resource = PathCardImage.Resource(path, language);
                    var file = "path_" + path + (language == Loc.Gujarati ? PathCardImage.GujaratiSuffix : "");
                    Assert.AreEqual("Art/client/" + file, resource);
                    var tex = Resources.Load<Texture2D>(resource);
                    Assert.IsNotNull(tex, resource + ": loads as a Texture2D (not a Cubemap / sprite)");
                    Assert.AreEqual(2f, (float)tex.width / tex.height, 0.02f, "the client's 1774 × 887 card");
                    Assert.LessOrEqual(Mathf.Max(tex.width, tex.height), 1024, "import max 1024");
                    Assert.AreEqual(1, tex.mipmapCount, "no mipmaps");
                    if (english == null) english = tex;
                    else
                    {
                        Assert.AreEqual(english.width, tex.width, file + ": same size as the English picture");
                        Assert.AreEqual(english.height, tex.height, file + ": same size as the English picture");
                    }

                    var meta = Source("UI/Resources/Art/client/" + file + ".png.meta");
                    StringAssert.Contains("textureShape: 1", meta);
                    StringAssert.Contains("enableMipMap: 0", meta);
                    StringAssert.Contains("alphaIsTransparency: 1", meta);
                    StringAssert.Contains("maxTextureSize: 1024", meta);
                }
            }
            StringAssert.Contains("*.png filter=lfs", File.ReadAllText(Path.Combine(Application.dataPath, "..", ".gitattributes")));
            var import = Source("Editor/ArtImportSettings.cs");
            StringAssert.Contains("PathCardPrefix = ArtFolder + \"client/path_\"", import);
            StringAssert.Contains("PathCardMaxSize = 1024", import);
        }

        [TestCaseSource(nameof(ScreensWithPathCards))]
        public void EveryScreen_ShowsThePicture_DrawnContentHidden_TooltipKept(string screen)
        {
            var pictures = Provide(PathCardImage.Resource(UserSettings.Sanatan, Loc.English), PathCardImage.Resource(UserSettings.Satsang, Loc.English));
            var root = Resources.Load<VisualTreeAsset>("Screens/" + screen).Instantiate();
            PathArt.Apply(root);
            foreach (var path in Paths)
            {
                var card = root.Q<Button>("choice-" + path);
                var picture = pictures[PathCardImage.Resource(path, Loc.English)];
                Assert.IsTrue(card.ClassListContains(PathCardImage.ImageClass), $"{screen}: {path} shows the picture");
                Assert.AreSame(picture, PathCardImage.ShownOn(card));
                Assert.AreSame(picture, card.style.backgroundImage.value.texture, "the picture is the card's background");
                var size = card.style.backgroundSize.value;   // 21 Nov 2026: the frame fills the card, the transparent margin outside
                Assert.AreEqual(BackgroundSizeType.Length, size.sizeType);
                Assert.AreEqual(PathCardImage.SizePercentX, size.x.value, 0.001f);
                Assert.AreEqual(PathCardImage.SizePercentY, size.y.value, 0.001f);

                // Still in the tree (fallback, screen readers), hidden by USS; the tick is still the last child.
                Assert.IsNotNull(card.Q(className: "path-card__text"));
                Assert.IsNotNull(card.Q(className: PathArt.IconModifier(path)));
                Assert.IsTrue(card.Children().Last().ClassListContains("choice-card__radio"), "the tick stays on top");

                Assert.AreEqual(Loc.Get(PathTexts.TitleKey(path)) + ", " + Loc.Get(PathTexts.Line2Key(path)) + ", " + Loc.Get(PathTexts.Line3Key(path)),
                    card.tooltip, "the card's texts as its label");
            }
            StringAssert.StartsWith("Sanatan, Hinduism, Games", root.Q<Button>("choice-sanatan").tooltip);
            StringAssert.StartsWith("Satsang, Swaminarayan", root.Q<Button>("choice-satsang").tooltip);
        }

        [Test]
        public void MissingPicture_DrawnCardIsTheFallback()
        {
            Provide(PathCardImage.Resource(UserSettings.Satsang, Loc.English));   // only Satsang has a picture
            var root = Resources.Load<VisualTreeAsset>("Screens/Mode").Instantiate();
            PathArt.Apply(root);
            var sanatan = root.Q<Button>("choice-sanatan");
            Assert.IsFalse(sanatan.ClassListContains(PathCardImage.ImageClass));
            Assert.IsNull(PathCardImage.ShownOn(sanatan));
            Assert.AreSame(PathArt.SanatanFill, sanatan.style.backgroundImage.value.texture, "the drawn gradient");
            Assert.IsNotNull(sanatan.Q<OmIcon>(), "the drawn icon");
            Assert.IsNotNull(sanatan.Q<PathCardWaves>());
            StringAssert.StartsWith("Sanatan", sanatan.tooltip, "the label is there either way");
            Assert.IsTrue(root.Q<Button>("choice-satsang").ClassListContains(PathCardImage.ImageClass));
        }

        [Test]
        public void Gujarati_UsesGujaratiPictures_WhenTheyExist_ElseEnglish()
        {
            var en = PathCardImage.Resource(UserSettings.Sanatan, Loc.English);
            var gu = PathCardImage.Resource(UserSettings.Sanatan, Loc.Gujarati);
            Assert.AreEqual("Art/client/path_sanatan_gu", gu);

            var pictures = Provide(en, gu, PathCardImage.Resource(UserSettings.Satsang, Loc.English));   // no Satsang _gu
            Assert.AreSame(pictures[en], PathCardImage.For(UserSettings.Sanatan, Loc.English));
            Assert.AreSame(pictures[gu], PathCardImage.For(UserSettings.Sanatan, Loc.Gujarati));
            Assert.AreSame(pictures[PathCardImage.Resource(UserSettings.Satsang, Loc.English)],
                PathCardImage.For(UserSettings.Satsang, Loc.Gujarati), "no Gujarati picture: the English one");

            PathCardImage.Load = _ => null;
            Assert.IsNull(PathCardImage.For(UserSettings.Sanatan, Loc.Gujarati), "none at all: the drawn card");
        }

        [Test]
        public void LanguageSwitch_SwapsThePicture_AndTheLabel()
        {
            var en = PathCardImage.Resource(UserSettings.Sanatan, Loc.English);
            var gu = PathCardImage.Resource(UserSettings.Sanatan, Loc.Gujarati);
            var pictures = Provide(en, gu);
            var root = Resources.Load<VisualTreeAsset>("Screens/Mode").Instantiate();
            PathArt.Apply(root);
            var card = root.Q<Button>("choice-sanatan");
            Assert.AreSame(pictures[en], PathCardImage.ShownOn(card));

            Loc.SetLanguage(Loc.Gujarati);
            PathArt.Apply(root);   // the screen re-applies; on a live panel Loc.LanguageChanged does the same
            Assert.AreSame(pictures[gu], PathCardImage.ShownOn(card));
            StringAssert.StartsWith(Loc.GetIn(Loc.Gujarati, PathTexts.TitleKey(UserSettings.Sanatan)), card.tooltip);
            Assert.AreSame(pictures[gu], card.style.backgroundImage.value.texture);
        }

        // 21 Nov 2026: the frame inside the transparent margin, 1774 × 0.974 / (887 × 0.8805) ≈ 2.212 : 1.
        [TestCase(412f, 3f, 1774, 887, 190f)]   // phone: (412 − 6) / 2.212 + 6
        [TestCase(520f, 3f, 1774, 887, 238f)]   // content max width
        [TestCase(300f, 0f, 1000, 500, 136f)]
        public void Height_KeepsTheAspectRatio(float width, float border, int w, int h, float expected)
        {
            Assert.AreEqual(expected, PathCardImage.Height(width, border, w, h), 0.51f);
        }

        [Test]
        public void Height_NothingForBadInput()
        {
            Assert.AreEqual(0f, PathCardImage.Height(400f, 3f, 0, 887));
            Assert.AreEqual(0f, PathCardImage.Height(4f, 3f, 1774, 887));
        }

        [Test]
        public void Uss_RoundedFullCard_SelectionOnTop_DrawnContentHidden()
        {
            var theme = Source("UI/Styles/Theme.uss");
            var card = Rule(theme, ".path-list > .unity-button.choice-card.path-card.path-card--image");
            StringAssert.Contains("border-radius: var(--radius-card)", card, "rounded corners like before");
            StringAssert.Contains("padding: 0", card, "the picture is the whole card");
            StringAssert.Contains("min-height: 0", card, "height from the picture, not the drawn card's minimum");
            StringAssert.Contains("border-width: 3px", card, "one border width: the picture never moves when picked");
            StringAssert.Contains("border-color: rgba(0, 0, 0, 0)", card, "unselected: no orange edge");

            var selected = Rule(theme, ".path-list > .unity-button.choice-card.path-card.path-card--image.choice-card--selected");
            StringAssert.Contains("border-color: var(--color-brand-orange)", selected, "selected: orange border");
            StringAssert.Contains("border-width: 3px", selected);
            Assert.Greater(theme.IndexOf(".path-card.path-card--image.choice-card--selected", StringComparison.Ordinal),
                theme.IndexOf(".path-card.path-card--image,", StringComparison.Ordinal), "selected rule comes later (wins)");
            StringAssert.Contains("background-color: var(--color-brand-orange)",
                Rule(theme, ".path-list .path-card.choice-card--selected .path-card__tick"), "orange tick unchanged");

            var hidden = Rule(theme, ".path-list .path-card--image > .path-card__waves");
            StringAssert.Contains("display: none", hidden);
            foreach (var part in new[] { "path-card__icon", "path-card__divider", "path-card__text" })
                StringAssert.Contains(".path-list .path-card--image > ." + part, theme, part + " hidden too");
            StringAssert.DoesNotContain(".path-card--image > .path-card__tick", theme, "the tick is never hidden");
        }
    }
}
