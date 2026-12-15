using System.IO;
using System.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.UI.Screens;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// The client's Home pictures in Gujarati (12 Dec 2026): every ring icon and every bottom-bar tab has a Gujarati copy
    /// (News since 14 Dec 2026, the white, unselected Home tab since 15 Dec 2026), shown while the APP language is Gujarati (live on a language change); a missing copy falls
    /// back to the English picture. News uses the client's new picture (English) and its Gujarati copy. The pictures carry
    /// their labels, so our own label stays hidden. The Explore Home is the same screen.
    /// </summary>
    public class HomeArtGujarati12DecTests
    {
        static string Source(string relative) => File.ReadAllText(Path.Combine(Application.dataPath, "_Project", relative));

        static string Name(VisualElement el) => el.style.backgroundImage.value.texture?.name;

        static string FileOf(string resource) => resource.Substring(resource.LastIndexOf('/') + 1);

        static HomeIcons.Icon Ring(string name) => HomeIcons.Ring.Single(i => i.Name == name);

        static HomeIcons.Icon Tab(string name) => HomeIcons.Nav.Single(i => i.Name == name);

        static readonly string[] RingWithGujarati =
            {
                HomeIcons.SpinName, "challenge-button", HomeIcons.QuizzesName, HomeIcons.NewsName, HomeIcons.InviteName, HomeIcons.PuzzlesName,
                HomeIcons.DonateName,
            };

        [SetUp]
        public void LoadTexts()
        {
            Loc.Reset();
            foreach (var language in new[] { Loc.English, Loc.Gujarati })
                Loc.Load(language, Source("Localization/" + language + ".json"));
        }

        [TearDown]
        public void ForgetTexts() => Loc.Reset();

        [Test]
        public void EveryGujaratiCopy_IsSet_AndExists()
        {
            foreach (var name in RingWithGujarati)
            {
                var icon = Ring(name);
                Assert.IsNotNull(icon.PictureGu, name);
                Assert.IsNotNull(Resources.Load<Texture2D>(icon.PictureGu), name + ": " + icon.PictureGu);
                Assert.AreNotEqual(icon.Picture, icon.PictureGu, name);
            }
            foreach (var icon in HomeIcons.Nav)
            {
                Assert.IsNotNull(icon.PictureGu, icon.Name);
                Assert.IsNotNull(Resources.Load<Texture2D>(icon.PictureGu), icon.Name + ": " + icon.PictureGu);
            }
            // Home has two: the white, unselected icon (15 Dec 2026) and the selected, orange button.
            var home = Tab("nav-home");
            Assert.IsNotNull(home.SelectedPictureGu);
            Assert.IsNotNull(Resources.Load<Texture2D>(home.SelectedPictureGu), home.SelectedPictureGu);
            Assert.AreNotEqual(home.PictureGu, home.SelectedPictureGu);
            Assert.AreEqual(7, HomeIcons.Ring.Count(i => i.PictureGu != null), "every ring icon, News too (14 Dec 2026)");
            Assert.AreEqual(5, HomeIcons.Nav.Count(i => i.PictureGu != null), "every tab");
        }

        [Test]
        public void GujaratiCopies_UseTheProjectNames_EnglishNamePlusSuffix()
        {
            foreach (var icon in HomeIcons.Ring.Concat(HomeIcons.Nav))
            {
                if (icon.PictureGu != null) Assert.AreEqual(icon.Picture + HomeIcons.GujaratiSuffix, icon.PictureGu, icon.Name);
                if (icon.SelectedPictureGu != null) Assert.AreEqual(icon.SelectedPicture + HomeIcons.GujaratiSuffix, icon.SelectedPictureGu, icon.Name);
            }
            // News follows the ring icons' naming (icon_ + what it is), like Spin, Quizzes, Puzzles …
            var news = FileOf(Ring(HomeIcons.NewsName).Picture);
            StringAssert.StartsWith("icon_", news);
            Assert.IsFalse(news.EndsWith(HomeIcons.GujaratiSuffix), "News is the English picture");
            Assert.AreEqual(HomeIcons.NewsPictureGu, Ring(HomeIcons.NewsName).PictureGu, "its Gujarati copy: the same name + the suffix");
            Assert.IsTrue(HomeIcons.Ring.Concat(HomeIcons.Nav).All(i => FileOf(i.Picture).StartsWith("icon_") || FileOf(i.Picture).StartsWith("nav_")),
                "ring = icon_*, bar = nav_*");
        }

        [Test]
        public void Gujarati_ShowsTheGujaratiCopy()
        {
            foreach (var name in RingWithGujarati)
                Assert.AreEqual(Ring(name).PictureGu, Ring(name).PictureIn(Loc.Gujarati, false, null), name);
            foreach (var name in new[] { "nav-learn", "nav-play", "nav-dressup", "nav-more" })
                Assert.AreEqual(Tab(name).PictureGu, Tab(name).PictureIn(Loc.Gujarati, false, null), name);
            var home = Tab("nav-home");
            Assert.AreEqual(home.SelectedPictureGu, home.PictureIn(Loc.Gujarati, true, null), "Home selected: the Gujarati orange button");
            Assert.AreEqual("Art/home/nav_home_white_gu", home.PictureIn(Loc.Gujarati, false, null), "Home not selected: the Gujarati white icon (15 Dec 2026)");

            // The element, with the real pictures: select another tab and come back.
            var el = new VisualElement();
            HomeScreen.ShowIconPicture(el, home, Loc.Gujarati, false);
            Assert.AreEqual("nav_home_white_gu", Name(el));
            HomeScreen.ShowIconPicture(el, home, Loc.Gujarati, true);
            Assert.AreEqual("nav_home_gu", Name(el));
            HomeScreen.ShowIconPicture(el, home, Loc.English, false);
            Assert.AreEqual("nav_home_white", Name(el), "English keeps the English white icon");
        }

        [Test]
        public void English_ShowsTheEnglishPicture()
        {
            foreach (var icon in HomeIcons.Ring.Concat(HomeIcons.Nav))
            {
                Assert.AreEqual(icon.Picture, icon.PictureIn(Loc.English, false, null), icon.Name);
                Assert.AreEqual(icon.SelectedPicture ?? icon.Picture, icon.PictureIn(Loc.English, true, null), icon.Name);
            }
        }

        [Test]
        public void MissingGujaratiCopy_FallsBackToEnglish()
        {
            foreach (var icon in HomeIcons.Ring.Concat(HomeIcons.Nav))
            {
                Assert.AreEqual(icon.Picture, icon.PictureIn(Loc.Gujarati, false, _ => false), icon.Name + ": copy missing");
                Assert.AreEqual(icon.SelectedPicture ?? icon.Picture, icon.PictureIn(Loc.Gujarati, true, _ => false), icon.Name);
            }
            // No copy at all: English in Gujarati too.
            var news = Ring(HomeIcons.NewsName);
            var noCopy = new HomeIcons.Icon("x", news.Picture, news.LabelKey, textInImage: true);
            Assert.AreEqual(news.Picture, noCopy.PictureIn(Loc.Gujarati, false, null));
            // A copy that is set but not in the project: the element still gets the English picture.
            var ghost = new HomeIcons.Icon("x", news.Picture, news.LabelKey, textInImage: true, pictureGu: news.Picture + "_missing" + HomeIcons.GujaratiSuffix);
            var el = new VisualElement();
            HomeScreen.ShowIconPicture(el, ghost, Loc.Gujarati, false);
            Assert.AreEqual(FileOf(news.Picture), Name(el));
        }

        [Test]
        public void LanguageChange_SwitchesThePicturesLive()
        {
            var el = new VisualElement();
            var spin = Ring(HomeIcons.SpinName);
            void Show() => HomeScreen.ShowIconPicture(el, spin, Loc.Language, false);
            Loc.LanguageChanged += Show;
            Show();
            Assert.AreEqual(FileOf(spin.Picture), Name(el));
            Loc.SetLanguage(Loc.Gujarati);
            Assert.AreEqual(FileOf(spin.PictureGu), Name(el));
            Loc.SetLanguage(Loc.English);
            Assert.AreEqual(FileOf(spin.Picture), Name(el), "and back again");

            // The screen: RefreshLanguage → Refresh → ShowLabels → ShowPictures (ring + tabs, the selected look kept).
            var code = Source("Scripts/UI/Screens/HomeScreen.cs").Replace("\r\n", "\n");
            StringAssert.Contains("protected override void RefreshLanguage() => Refresh();", code);
            StringAssert.Contains("void ShowLabels()\n        {\n            ShowPictures();", code);
            StringAssert.Contains("foreach (var item in ringItems) ShowRingPicture(item);", code);
            StringAssert.Contains("foreach (var item in navItems) ShowNavPicture(item);", code);
            StringAssert.Contains("ShowIconPicture(item.Picture, item.Icon, AppLanguage, item.Icon.Name == selectedTab)", code);
            StringAssert.Contains("static string AppLanguage => Loc.Language;", code, "the app language, not the content language");
            StringAssert.Contains("selectedTab = name;", code);
            StringAssert.Contains("ShowRingPicture(item);", code.Substring(code.IndexOf("RingItem BuildRingItem(", System.StringComparison.Ordinal)));
        }

        [Test]
        public void News_UsesTheClientPictures_LabelInThePicture_GujaratiCopy()
        {
            var news = Ring(HomeIcons.NewsName);
            Assert.AreEqual(HomeIcons.NewsPicture, news.Picture);
            Assert.IsNotNull(Resources.Load<Texture2D>(news.Picture), news.Picture);
            Assert.IsTrue(news.TextInImage);
            Assert.IsFalse(news.ShowsOwnLabel, "no second label under the picture");
            Assert.AreEqual(HomeRing.Spot.Right, news.Spot, "same place as before");
            var el = new VisualElement();
            HomeScreen.ShowIconPicture(el, news, Loc.English, false);
            Assert.AreEqual(FileOf(news.Picture), Name(el));
            Assert.IsNotNull(Resources.Load<Texture2D>(HomeIcons.NewsPictureGu), HomeIcons.NewsPictureGu);
            HomeScreen.ShowIconPicture(el, news, Loc.Gujarati, false);
            Assert.AreEqual(FileOf(HomeIcons.NewsPictureGu), Name(el), "Gujarati: the Gujarati picture (14 Dec 2026)");
            HomeScreen.ShowIconPicture(el, news, Loc.English, false);
            Assert.AreEqual(FileOf(news.Picture), Name(el), "English keeps the English picture");
        }

        [Test]
        public void PicturesWithText_NeverGetOurLabelToo()
        {
            foreach (var icon in HomeIcons.Ring.Concat(HomeIcons.Nav))
                Assert.IsFalse(icon.ShowsOwnLabel, icon.Name + ": the picture carries the label (en and gu)");
        }

        [Test]
        public void ExploreHome_IsTheSameScreen()
        {
            Assert.IsTrue(typeof(HomeScreen).IsAssignableFrom(typeof(ExploreHomeScreen)));
            StringAssert.DoesNotContain("PictureIn(", Source("Scripts/UI/Screens/ExploreHomeScreen.cs"), "no pictures of its own");
        }

        [Test]
        public void NewPictures_ImportLikeTheOtherHomeIcons()
        {
            var reference = (TextureImporter)AssetImporter.GetAtPath("Assets/_Project/UI/Resources/" + Ring(HomeIcons.SpinName).Picture + ".png");
            Assert.IsNotNull(reference);
            var pictures = HomeIcons.Ring.Select(i => i.PictureGu).Concat(HomeIcons.Nav.SelectMany(i => new[] { i.PictureGu, i.SelectedPictureGu }))
                .Append(HomeIcons.NewsPicture).Where(p => p != null).ToList();
            Assert.AreEqual(14, pictures.Count, "12 Dec 2026 + the Gujarati News (14 Dec 2026) + the Gujarati white Home tab (15 Dec 2026)");
            foreach (var p in pictures)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath("Assets/_Project/UI/Resources/" + p + ".png");
                Assert.IsNotNull(importer, p);
                Assert.AreEqual(reference.textureType, importer.textureType, p);
                Assert.AreEqual(TextureImporterShape.Texture2D, importer.textureShape, p);
                Assert.IsTrue(importer.alphaIsTransparency, p);
                Assert.IsFalse(importer.isReadable, p + ": no Read/Write");
                Assert.IsFalse(importer.mipmapEnabled, p);
                Assert.AreEqual(TextureImporterCompression.CompressedHQ, importer.textureCompression, p);
                Assert.AreEqual(reference.maxTextureSize, importer.maxTextureSize, p);
            }
        }
    }
}
