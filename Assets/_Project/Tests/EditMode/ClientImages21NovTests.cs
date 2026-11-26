using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SatsangSpark.UI;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Client, 21 Nov 2026: new path card pictures (en + gu, about 2 : 1 — first 1774 × 887, re-exported 1600 × 800 —, each with its own rounded frame in a transparent
    /// margin) and a new mascot (1254 × 1254, more transparent padding than before). The cards show the frame (same size in
    /// both languages), the mascot's figure keeps its size and stands on the platform.
    /// </summary>
    public class ClientImages21NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Art(string file) => Path.Combine(Project, "UI/Resources/Art", file);

        /// <summary>Width, height and PNG colour type (6 = RGBA) read from the file's IHDR, as delivered (before import).</summary>
        static (int w, int h, int colourType) Png(string file)
        {
            var b = File.ReadAllBytes(file);
            Assert.Greater(b.Length, 26, file + ": a real PNG, not an LFS pointer (run git lfs pull)");
            Assert.AreEqual(0x89, b[0], file + ": PNG signature");
            int Be(int i) => (b[i] << 24) | (b[i + 1] << 16) | (b[i + 2] << 8) | b[i + 3];
            return (Be(16), Be(20), b[25]);
        }

        [TestCase("sanatan")]
        [TestCase("satsang")]
        public void PathPictures_EnglishAndGujarati_SameSize_TwoToOne_WithAlpha(string path)
        {
            // No exact pixel sizes (the client re-exports the cards, e.g. 1774 × 887 → 1600 × 800): every card has alpha,
            // en and gu of the same card share the aspect ratio (± 2 %), and the ratio is about 2 : 1 (1.9 – 2.3; the card
            // code trims the transparent margin around the frame).
            var en = Png(Art("client/path_" + path + ".png"));
            var gu = Png(Art("client/path_" + path + "_gu.png"));
            foreach (var (name, png) in new[] { ("en", en), ("gu", gu) })
            {
                Assert.IsTrue(png.colourType == 6 || png.colourType == 4, $"{path} {name}: has alpha (the margin around the frame is transparent)");
                float ratio = (float)png.w / png.h;
                Assert.That(ratio, Is.InRange(1.9f, 2.3f), $"{path} {name}: about 2 : 1 ({png.w} × {png.h})");
            }
            float enRatio = (float)en.w / en.h, guRatio = (float)gu.w / gu.h;
            Assert.That(Math.Abs(enRatio - guRatio) / enRatio, Is.LessThanOrEqualTo(0.02f),
                $"{path}: en {en.w} × {en.h} and gu {gu.w} × {gu.h} keep the same shape, so the card never jumps when the language switches");
            float enHeight = PathCardImage.Height(412f, 3f, en.w, en.h), guHeight = PathCardImage.Height(412f, 3f, gu.w, gu.h);
            Assert.That(Math.Abs(enHeight - guHeight), Is.LessThanOrEqualTo(enHeight * 0.02f), "the card height stays (± 2 %)");
        }

        [Test]
        public void GujaratiPictures_HaveOwnMetas_SameImport_UnderLfs()
        {
            var guids = new System.Collections.Generic.HashSet<string>();
            foreach (var file in new[] { "path_sanatan", "path_satsang", "path_sanatan_gu", "path_satsang_gu" })
            {
                var meta = File.ReadAllText(Art("client/" + file + ".png.meta"));
                var guid = Regex.Match(meta, @"guid: ([0-9a-f]{32})").Groups[1].Value;
                Assert.IsNotEmpty(guid, file);
                Assert.IsTrue(guids.Add(guid), file + ": its own GUID");
                StringAssert.Contains("textureShape: 1", meta, file + ": a 2D texture, never a Cubemap");
                StringAssert.Contains("enableMipMap: 0", meta);
                StringAssert.Contains("alphaIsTransparency: 1", meta);
                StringAssert.Contains("maxTextureSize: 1024", meta);
            }
            StringAssert.Contains("*.png filter=lfs", File.ReadAllText(Path.Combine(Application.dataPath, "..", ".gitattributes")));
        }

        [Test]
        public void PathCard_ShowsTheFrame_TransparentMarginOutside_NeverStretched()
        {
            // The smallest margins measured over the four pictures: no frame is cut.
            Assert.LessOrEqual(PathCardImage.MarginX, 0.0130f);
            Assert.LessOrEqual(PathCardImage.MarginTop, 0.0575f);
            Assert.LessOrEqual(PathCardImage.MarginBottom, 0.0620f);
            Assert.Greater(PathCardImage.SizePercentX, 100f);
            Assert.Greater(PathCardImage.SizePercentY, 100f);

            // One scale on both axes: the card's ratio is exactly the frame's (no stretch).
            const float width = 412f, border = 3f;
            float h = PathCardImage.Height(width, border, 1774, 887);
            float shownW = (width - 2f * border) * PathCardImage.SizePercentX / 100f;
            float shownH = (h - 2f * border) * PathCardImage.SizePercentY / 100f;
            Assert.AreEqual(1774f / 887f, shownW / shownH, 0.01f, "the picture keeps its 2 : 1");
            Assert.AreEqual(190f, h, 0.51f);
        }

        [Test]
        public void MascotPicture_SquareRgba()
        {
            var m = Png(Art("mascot.png"));
            Assert.AreEqual(m.w, m.h, "square");
            Assert.AreEqual(6, m.colourType, "RGBA: transparent background");
        }

        [TestCase(1f)]
        [TestCase(338f / 230f)]   // the largest stage (CongratulationsScreen.StageMax)
        [TestCase(110f / 230f)]   // the smallest
        public void Mascot_FigureKeepsItsSize_FeetOnThePlatform_NothingCut(float k)
        {
            float figure = CongratsArt.MascotRef * k, feet = CongratsArt.MascotBottomRef * k;
            float picture = CongratsArt.MascotPictureSize(figure);
            float bottom = CongratsArt.MascotPictureBottom(figure, feet);

            Assert.AreEqual(figure, picture * CongratsArt.MascotFigureShare, 0.01f, "the figure is the MascotRef box");
            Assert.AreEqual(feet, bottom + picture * CongratsArt.MascotFeetShare, 0.01f, "soles where they always were");
            Assert.GreaterOrEqual(bottom, 0f);

            float platformBottom = CongratsArt.PlatformBottomRef * k, platformTop = platformBottom + CongratsArt.PlatformHeightRef * k;
            Assert.That(feet, Is.InRange(platformBottom, platformTop), "feet on the platform");
            Assert.GreaterOrEqual(CongratsArt.StageRef * k - bottom - picture, 0f, "the picture's top stays inside the stage");
            Assert.LessOrEqual(picture, CongratsArt.StageWidthRef * k, "never wider than the stage");
        }

        [Test]
        public void Uss_MascotReferenceSize_MatchesTheCode()
        {
            var uss = File.ReadAllText(Path.Combine(Project, "UI/Resources/Screens/Congratulations.uss"));
            var rule = Regex.Match(uss, @"\.congrats__mascot\s*\{([^}]*)\}").Groups[1].Value;
            int size = Mathf.RoundToInt(CongratsArt.MascotPictureSize(CongratsArt.MascotRef));
            int bottom = Mathf.RoundToInt(CongratsArt.MascotPictureBottom(CongratsArt.MascotRef, CongratsArt.MascotBottomRef));
            StringAssert.Contains("width: " + size + "px", rule);
            StringAssert.Contains("height: " + size + "px", rule);
            StringAssert.Contains("margin-bottom: " + bottom + "px", rule);

            var code = File.ReadAllText(Path.Combine(Project, "Scripts/UI/Screens/CongratulationsScreen.cs"));
            StringAssert.Contains("CongratsArt.MascotPictureSize(CongratsArt.MascotRef * k)", code);
            StringAssert.Contains("CongratsArt.MascotPictureBottom(CongratsArt.MascotRef * k, CongratsArt.MascotBottomRef * k)", code);
        }
    }
}
