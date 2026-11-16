using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SatsangSpark.UI;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// 16 Nov 2026: the client's new avatar images, whole faces visible (fox, polar bear and panda were cut): scale to
    /// fit, centred, a small inset; the picker like the client's reference; avatars imported at 512, no mipmaps.
    /// </summary>
    public class AvatarFaces16NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static string Rule(string uss, string selector) =>
            Regex.Match(uss, @"(^|\n)" + Regex.Escape(selector) + @"(,[^{]*)?\s*\{([^}]*)\}").Groups[3].Value;

        [TestCase(120f, 120f, 108f)]   // preview at the top
        [TestCase(72f, 72f, 64.8f)]    // Home profile card
        [TestCase(100f, 60f, 54f)]     // wider than tall: fits the height, never crops
        [TestCase(60f, 100f, 54f)]     // taller than wide: fits the width
        public void ArtSize_ContainWithInset(float width, float height, float expected)
        {
            Assert.AreEqual(expected, AvatarImage.ArtSize(width, height), 0.01f);
            Assert.LessOrEqual(AvatarImage.ArtSize(width, height), Mathf.Min(width, height), "never larger than the circle");
        }

        [Test]
        public void ArtSize_NoLayoutYet_Zero()
        {
            Assert.AreEqual(0f, AvatarImage.ArtSize(float.NaN, 64f));
            Assert.AreEqual(0f, AvatarImage.ArtSize(0f, 0f));
        }

        [Test]
        public void Uss_Avatar_WholePicture_NeverCropped()
        {
            var avatar = Rule(Source("UI/Styles/Theme.uss"), ".avatar");
            StringAssert.Contains("background-size: 90% 90%", avatar, "fit inside with a 5% inset");
            StringAssert.Contains("background-position: center", avatar);
            StringAssert.Contains("background-repeat: no-repeat", avatar);
            StringAssert.DoesNotContain("cover", avatar);
            StringAssert.DoesNotContain("scale-and-crop", avatar);
            StringAssert.DoesNotContain("overflow", avatar);
            StringAssert.DoesNotContain("border-radius", avatar);
        }

        [Test]
        public void Uss_NoAvatarContainerClipsTheArt()
        {
            var theme = Source("UI/Styles/Theme.uss");
            foreach (var selector in new[] { ".avatar-tile__ring", ".avatar-tile__image", ".profile-card__avatar" })
                StringAssert.DoesNotContain("overflow", Rule(theme, selector), selector);
            StringAssert.DoesNotContain("overflow", Rule(Source("UI/Resources/Screens/Home.uss"), ".home__avatar"));
            StringAssert.DoesNotContain("overflow", Rule(Source("UI/Resources/Screens/ParentArea.uss"), ".child-card__avatar"));
            StringAssert.DoesNotContain("overflow", Rule(Source("UI/Resources/Screens/ProfileSetup.uss"), ".profile-setup__preview-avatar"));
        }

        [Test]
        public void Picker_LikeTheReference_CreamPanel_NamePillWithGoldEdge()
        {
            var theme = Source("UI/Styles/Theme.uss");
            StringAssert.Contains("background-color: var(--color-cream)", Rule(theme, ".card.avatar-card"));
            var pill = Rule(theme, ".avatar-tile__name");
            StringAssert.Contains("border-width: 1px", pill);
            StringAssert.Contains("border-color: var(--color-avatar-gold)", pill);
            StringAssert.Contains("margin: -10px 0 0 0", pill, "tucked over the bottom of the circle");
            Assert.AreEqual(4, AvatarPicker.Columns(360f), "4 columns on phones");
        }

        [Test]
        public void Import_Avatars_512_NoMipmaps_AlphaKept()
        {
            for (int id = 1; id <= AvatarImage.Count; id++)
            {
                var meta = Source($"UI/Resources/Art/avatars/{id}.png.meta");
                StringAssert.Contains("enableMipMap: 0", meta, id + ": no mipmaps");
                StringAssert.Contains("alphaIsTransparency: 1", meta, id + ": alpha kept");
                StringAssert.DoesNotMatch(@"maxTextureSize: (?!512\b)\d+", meta, id + ": max 512 on every platform");
            }
            var importer = Source("Editor/ArtImportSettings.cs");
            StringAssert.Contains("AvatarMaxSize = 512", importer, "a re-import keeps 512");
        }
    }
}
