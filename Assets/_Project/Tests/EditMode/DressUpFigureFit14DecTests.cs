using System.IO;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Dressing screen: the idol fills the stage HEIGHT (client, 14 Dec 2026). The square canvas (2048 × 2048, a tall
    /// narrow figure in the middle) was fitted to the stage width, so the figure looked small. Now the base picture's
    /// visible bounds are fitted into the stage with 4 % above and below, feet near the bottom, centred left of the
    /// category column and clear of it and of the Save button; one transform for every layer; bounds measured once per
    /// base file. Pure maths in <see cref="FigureFit"/>.
    /// </summary>
    public class DressUpFigureFit14DecTests
    {
        static string Source(string relative) => File.ReadAllText(Path.Combine(Application.dataPath, "_Project", relative));

        const int Canvas = 2048;

        /// <summary>A tall, narrow figure in the middle of the canvas (like the client's base pictures).</summary>
        static readonly FigureBounds Tall = new FigureBounds(0.35f, 0.08f, 0.30f, 0.88f);

        /// <summary>
        /// The stage of a phone <paramref name="screenWidth"/> dp wide (8 dp margins), <paramref name="stageHeight"/> tall:
        /// the category column (76 dp, 4 dp from the right) and the Save button (92 dp at 8 dp from the left and the bottom,
        /// about 64 dp tall), as in DressUp.uss.
        /// </summary>
        static FigureArea Stage(float screenWidth, float stageHeight, float railWidth = 76f)
        {
            float w = screenWidth - 16f;
            return new FigureArea
            {
                Width = w,
                Height = stageHeight,
                RailLeft = w - 4f - railWidth,
                SaveRight = 8f + 92f,
                SaveTop = stageHeight - 8f - 64f,
            };
        }

        static void AssertClear(FigurePlacement p, FigureArea a, string label)
        {
            Assert.Greater(p.FigureHeight, 0f, label);
            Assert.LessOrEqual(p.FigureRight, a.RailLeft - FigureFit.Gap + 0.01f, label + ": never under the category column");
            Assert.GreaterOrEqual(p.FigureLeft, a.SaveRight + FigureFit.Gap - 0.01f, label + ": never under the Save button");
            Assert.GreaterOrEqual(p.FigureTop, a.Height * FigureFit.MarginShare - 0.01f, label + ": head inside the stage");
            Assert.AreEqual(a.Height * (1f - FigureFit.MarginShare), p.FigureBottom, 0.01f, label + ": feet near the bottom of the arch");
        }

        [Test]
        public void TallPhone_FigureFillsTheHeight_FourPercentMargins()
        {
            var a = Stage(412f, 520f);
            var p = FigureFit.Place(Canvas, Canvas, Tall, a);
            Assert.AreEqual(a.Height * (1f - 2f * FigureFit.MarginShare), p.FigureHeight, 0.01f, "the whole height minus 4 % + 4 %");
            Assert.AreEqual(a.Height * FigureFit.MarginShare, p.FigureTop, 0.01f);
            AssertClear(p, a, "412 × 520");
        }

        [Test]
        public void ShortPhone360x640_StillFillsTheHeight_AndClearsTheButtons()
        {
            // 360 × 640: top bar + bottom panel leave a stage of about 250 dp (compact column 68 dp).
            var a = Stage(360f, 250f, railWidth: 68f);
            var p = FigureFit.Place(Canvas, Canvas, Tall, a);
            Assert.AreEqual(a.Height * (1f - 2f * FigureFit.MarginShare), p.FigureHeight, 0.01f);
            AssertClear(p, a, "360 × 640");
        }

        [Test]
        public void MuchLargerThanTheOldWidthFit()
        {
            foreach (var (w, h) in new[] { (360f, 250f), (393f, 430f), (412f, 520f), (412f, 600f) })
            {
                var a = Stage(w, h);
                // Before: the square canvas as wide as the slot (stage minus 80 dp), at most the slot's height.
                float oldSide = Mathf.Min(a.Width - 80f, h - 6f - 0.04f * h);
                float oldFigure = oldSide * Tall.H;
                var p = FigureFit.Place(Canvas, Canvas, Tall, a);
                Assert.Greater(p.FigureHeight, oldFigure * 1.05f, $"{w} × {h}: the figure is bigger than before");
            }
        }

        [Test]
        public void OneTransform_ForEveryLayer_CanvasKeepsItsShape()
        {
            var a = Stage(412f, 520f);
            var p = FigureFit.Place(Canvas, Canvas, Tall, a);
            Assert.AreEqual(Canvas * p.Scale, p.CanvasWidth, 0.01f);
            Assert.AreEqual(p.CanvasWidth, p.CanvasHeight, 0.01f, "square canvas stays square: layers never stretch");
            Assert.AreEqual(p.FigureLeft, p.CanvasLeft + Tall.X * p.CanvasWidth, 0.01f, "the figure box is the bounds of the placed canvas");
            Assert.AreEqual(p.FigureTop, p.CanvasTop + Tall.Y * p.CanvasHeight, 0.01f);
            Assert.AreEqual(Tall.W * p.CanvasWidth, p.FigureWidth, 0.01f);
            Assert.Greater(p.CanvasWidth, a.Width - 80f, "bigger than the old slot: the canvas' empty sides may be cut by the stage");

            var wide = FigureFit.Place(1600, 2000, Tall, a);
            Assert.AreEqual(1600f / 2000f, wide.CanvasWidth / wide.CanvasHeight, 0.001f, "a non-square canvas keeps its shape too");
        }

        [Test]
        public void NarrowFreeWidth_FigureShrinks_FeetStayDown()
        {
            var wideFigure = new FigureBounds(0.1f, 0.1f, 0.8f, 0.8f);
            var a = Stage(360f, 600f);
            var p = FigureFit.Place(Canvas, Canvas, wideFigure, a);
            float free = (a.RailLeft - FigureFit.Gap) - (a.SaveRight + FigureFit.Gap);
            Assert.AreEqual(free, p.FigureWidth, 0.01f, "as wide as the free space allows");
            Assert.Less(p.FigureHeight, a.Height * (1f - 2f * FigureFit.MarginShare));
            AssertClear(p, a, "wide figure");
        }

        [Test]
        public void SizeGrid_AlwaysInsideAndClear()
        {
            for (float w = 320f; w <= 600f; w += 20f)
                for (float h = 180f; h <= 760f; h += 40f)
                    foreach (var b in new[] { Tall, FigureBounds.Whole, new FigureBounds(0.4f, 0.02f, 0.2f, 0.97f) })
                    {
                        var a = Stage(w, h);
                        var p = FigureFit.Place(Canvas, Canvas, b, a);
                        AssertClear(p, a, $"{w} × {h} {b}");
                        Assert.LessOrEqual(p.FigureHeight, a.Height * (1f - 2f * FigureFit.MarginShare) + 0.01f);
                    }
        }

        [Test]
        public void WithoutColumnOrButton_CentredInTheStage()
        {
            var a = new FigureArea { Width = 400f, Height = 500f };
            var p = FigureFit.Place(Canvas, Canvas, Tall, a);
            Assert.AreEqual(200f, p.FigureLeft + p.FigureWidth / 2f, 0.01f, "centred horizontally");
            Assert.AreEqual(500f * 0.92f, p.FigureHeight, 0.01f);
        }

        [Test]
        public void SaveButtonAboveTheFigure_DoesNotPush()
        {
            var a = Stage(412f, 520f);
            a.SaveTop = a.Height;   // not beside the figure
            var p = FigureFit.Place(Canvas, Canvas, Tall, a);
            Assert.AreEqual((a.RailLeft - FigureFit.Gap) / 2f, p.FigureLeft + p.FigureWidth / 2f, 0.01f, "centred left of the column");
        }

        [Test]
        public void NothingToPlace_NoChange()
        {
            Assert.AreEqual(0f, FigureFit.Place(Canvas, Canvas, Tall, default).CanvasWidth, "before the first layout");
            Assert.AreEqual(0f, FigureFit.Place(0, Canvas, Tall, Stage(412f, 500f)).CanvasWidth);
            var empty = FigureFit.Place(Canvas, Canvas, new FigureBounds(0f, 0f, 0f, 0f), Stage(412f, 500f));
            var whole = FigureFit.Place(Canvas, Canvas, FigureBounds.Whole, Stage(412f, 500f));
            Assert.AreEqual(whole.CanvasWidth, empty.CanvasWidth, 0.01f, "not measured: the whole canvas");
        }

        // ---- Visible bounds ----

        static byte[] Picture(int w, int h, params (int x, int y)[] opaqueTopDown)
        {
            var a = new byte[w * h];
            foreach (var (x, y) in opaqueTopDown) a[y * w + x] = 255;
            return a;
        }

        [Test]
        public void VisibleBounds_TopDown_And_UnityBottomUp()
        {
            // 10 × 8: opaque from (3, 1) to (5, 6), top-down.
            var top = Picture(10, 8, (3, 1), (5, 6), (4, 3));
            var b = FigureFit.VisibleBounds(10, 8, i => top[i], bottomUp: false);
            Assert.AreEqual(0.3f, b.X, 1e-4f);
            Assert.AreEqual(1f / 8f, b.Y, 1e-4f);
            Assert.AreEqual(0.3f, b.W, 1e-4f);
            Assert.AreEqual(6f / 8f, b.H, 1e-4f);

            // The same picture in Unity's row order (row 0 = bottom).
            var bottomUp = new byte[top.Length];
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 10; x++)
                    bottomUp[(7 - y) * 10 + x] = top[y * 10 + x];
            var u = FigureFit.VisibleBounds(10, 8, i => bottomUp[i], bottomUp: true);
            Assert.AreEqual(b.X, u.X, 1e-4f);
            Assert.AreEqual(b.Y, u.Y, 1e-4f);
            Assert.AreEqual(b.W, u.W, 1e-4f);
            Assert.AreEqual(b.H, u.H, 1e-4f);
        }

        [Test]
        public void VisibleBounds_IgnoresFaintSpecks_TransparentIsWhole()
        {
            var a = Picture(10, 10, (5, 5));
            a[0] = FigureFit.AlphaThreshold;   // a faint speck in the corner: not part of the figure
            var b = FigureFit.VisibleBounds(10, 10, i => a[i], bottomUp: false);
            Assert.AreEqual(0.5f, b.X, 1e-4f);
            Assert.AreEqual(0.1f, b.W, 1e-4f);
            var clear = new byte[100];
            var w = FigureFit.VisibleBounds(10, 10, i => clear[i], bottomUp: false);
            Assert.AreEqual(1f, w.W);
            Assert.AreEqual(1f, w.H);
        }

        [Test]
        public void SolidBounds_SameRuleForEveryPicture_NoHaloNoCaption()
        {
            // 40 × 40: a solid figure (10–19, 5–34), a soft glow over the whole canvas, one solid speck in a corner.
            var a = new byte[1600];
            for (int i = 0; i < a.Length; i++) a[i] = 120;
            for (int y = 5; y < 35; y++) for (int x = 10; x < 20; x++) a[y * 40 + x] = 255;
            a[0] = 255;
            var b = FigureFit.SolidBounds(40, 40, i => a[i], bottomUp: false);
            Assert.AreEqual(0.25f, b.X, 1e-4f);
            Assert.AreEqual(5f / 40f, b.Y, 1e-4f);
            Assert.AreEqual(0.25f, b.W, 1e-4f);
            Assert.AreEqual(0.75f, b.H, 1e-4f);
            for (int x = 25; x < 30; x++) for (int y = 5; y < 15; y++) a[y * 40 + x] = 255;   // a separate, larger piece: part of the figure
            var u = FigureFit.SolidBounds(40, 40, i => a[i], bottomUp: true);
            Assert.AreEqual(0.5f, u.W, 1e-4f);
            Assert.AreEqual(5f / 40f, u.Y, 1e-4f, "rows 5–34 of 40, also counted from the bottom");
            for (int i = 0; i < a.Length; i++) a[i] = (byte)(i == 820 ? 100 : 0);
            Assert.AreEqual(1f / 40f, FigureFit.SolidBounds(40, 40, i => a[i], bottomUp: false).W, 1e-4f, "nothing solid: the visible part");
        }

        // ---- Wiring: once per file, only the dressing screen ----

        [Test]
        public void Bounds_MeasuredOncePerBaseFile_Cached()
        {
            var images = Source("Scripts/UI/DressUp/DressUpImages.cs");
            StringAssert.Contains("if (bounds.TryGetValue(name, out var known)) return Task.FromResult<FigureBounds?>(known);", images);
            StringAssert.Contains("if (measuring.TryGetValue(name, out var running)) return running;", images, "one measurement at a time per file");
            StringAssert.Contains("ReadFile(files.PathFor(name), FigureFit.MeasurePixels, readable: true)", images, "a small readable copy");
            StringAssert.Contains("finally { UnityEngine.Object.Destroy(tex); }", images, "freed at once");
            var preview = Source("Scripts/UI/DressUp/ShangarPreview.cs");
            StringAssert.Contains("if (file == measuredFile) return;", preview, "never measured again for the same base");
            StringAssert.DoesNotContain("schedule.Execute", preview, "nothing per frame");
            Assert.LessOrEqual(FigureFit.MeasurePixels, 512);
        }

        [Test]
        public void OnlyTheDressingScreen_UsesTheFigureFit()
        {
            var dressing = Source("Scripts/UI/Screens/DressingScreen.cs");
            StringAssert.Contains("preview = ShangarPreview.ForFigure(App.DressUpImages);", dressing);
            StringAssert.Contains("preview.Area = new FigureArea", dressing);
            StringAssert.Contains("RailLeft = railBox.width > 0f ? railBox.xMin - box.xMin : 0f,", dressing);
            StringAssert.Contains("SaveRight = saveShown ? saveBox.xMax - box.xMin : 0f,", dressing);
            Assert.AreEqual("dressing__preview--figure", DressingScreen.FigureSlotClass);
            var uss = Source("UI/Resources/Screens/DressUp.uss");
            StringAssert.Contains(".dressing__stage > .dressing__preview.dressing__preview--figure {", uss, "the slot covers the whole stage, compact too");
            StringAssert.Contains(".shangar-preview.shangar-preview--figure {", uss);
            Assert.AreEqual("shangar-preview--figure", ShangarPreview.FigureClass);
            // Gallery rows and item thumbnails keep the whole canvas.
            StringAssert.Contains("new ShangarPreview(App.DressUpImages, thumbnails: true, maxHeight: 0)", dressing);
            StringAssert.Contains("overflow: hidden;", uss.Substring(uss.IndexOf(".dressing__stage {", System.StringComparison.Ordinal), 400),
                "the stage clips the canvas' empty sides");
        }
    }
}
