using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Bug fix 22 Dec 2026: choosing a Background on the local Thakorji Shangar made him small and showed the scene as a
    /// small rectangle (the whole 990 × 1760 picture was fitted into the stage). Now the scene is its own layer filling the
    /// stage (cover), Thakorji keeps the no-background size and place, and Download Image still has the Background.
    /// </summary>
    public class ShangarBackground22DecTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative)).Replace("\r\n", "\n");

        /// <summary>
        /// Stage boxes as the Dressing screen gives them (dp): 18:9 (412 × 824) and two 16:9 phones (412 × 732, 360 × 640).
        /// The Save button is DressUp.uss `.dressing__save`: left 8 + width 92 → its right edge at 100, at the bottom.
        /// </summary>
        static readonly FigureArea[] Stages =
        {
            new FigureArea { Width = 396, Height = 470, RailLeft = 300, SaveRight = 100, SaveTop = 420 },
            new FigureArea { Width = 396, Height = 380, RailLeft = 300, SaveRight = 100, SaveTop = 330 },
            new FigureArea { Width = 344, Height = 320, RailLeft = 262, SaveRight = 100, SaveTop = 272 },
        };

        /// <summary>The width FigureFit lets the figure use: between the Save button and the category column (FigureFit.Place).</summary>
        static float FreeWidth(FigureArea a)
        {
            float margin = a.Height * FigureFit.MarginShare;
            float right = a.RailLeft > 0f ? Mathf.Min(a.Width, a.RailLeft - FigureFit.Gap) : a.Width;
            float left = a.SaveRight > 0f && a.SaveTop < a.Height - margin ? a.SaveRight + FigureFit.Gap : 0f;
            return right - left;
        }

        static IEnumerable<int> SceneIndexes => ThakorjiShangarCatalog.Groups["scene"].Parts.Where(p => !p.IsNone).Select(p => p.Index);

        static ShangarOutfit With(ShangarOutfit outfit, int scene)
        {
            var copy = outfit.Clone();
            copy.Scene = scene;
            return copy;
        }

        // ---- Thakorji keeps his size and place ----

        [Test]
        public void ThakorjiSizeAndPosition_SameWithAndWithoutBackground_On18x9And16x9()
        {
            foreach (var preset in ThakorjiShangarCatalog.Presets)
            foreach (var area in Stages)
            {
                // ThakorjiShangarStage.Place = FigureFit + the window shift (22 Dec 2026): what the screen uses.
                var plain = ThakorjiShangarStage.Place(With(preset.Outfit, -1), area);
                // As big as the stage allows. FigureFit (14 Dec 2026) fills the stage height minus 4 % margins, unless the
                // figure would then be wider than the space between the Save button and the category column: then that
                // width decides. Looks with a Gadi (1670 stage px tall, 724 wide) hit the width limit on some stages,
                // e.g. 396 × 470: free width 168 dp → 168 × 1670 / 724 = 387.5 dp tall (not 85 % of 470). That is the
                // intended layout (never over the Save button), so the check is "height OR width is used up".
                var where0 = preset.NameEn + ", stage " + area.Width + " × " + area.Height;
                float fullHeight = area.Height * (1f - 2f * FigureFit.MarginShare);
                bool fillsHeight = Mathf.Abs(plain.FigureHeight - fullHeight) < 0.5f;
                bool fillsWidth = Mathf.Abs(plain.FigureWidth - FreeWidth(area)) < 0.5f;
                Assert.IsTrue(fillsHeight || fillsWidth,
                    $"{where0}: Thakorji uses the full height ({fullHeight:0.0}) or the free width ({FreeWidth(area):0.0}); was {plain.FigureWidth:0.0} × {plain.FigureHeight:0.0}");
                Assert.LessOrEqual(plain.FigureHeight, fullHeight + 0.5f, where0 + ": never taller than the stage allows");
                Assert.LessOrEqual(plain.FigureWidth, FreeWidth(area) + 0.5f, where0 + ": never over the Save button or the column");
                // The bug: the whole 990 × 1760 picture was fitted, so Thakorji was much smaller.
                var old = FigureFit.Place(ThakorjiShangarCatalog.StageWidth, ThakorjiShangarCatalog.StageHeight, FigureBounds.Whole, area);
                float oldFigureHeight = old.CanvasHeight * ThakorjiShangarStage.FigureBoundsFor(preset.Outfit).H;
                Assert.Greater(plain.FigureHeight, oldFigureHeight + 1f, where0 + ": larger than before the fix");
                foreach (var scene in SceneIndexes)
                {
                    var withScene = ThakorjiShangarStage.Place(With(preset.Outfit, scene), area);
                    var where = preset.NameEn + ", scene " + scene + ", stage " + area.Width + " × " + area.Height;
                    Assert.AreEqual(plain.CanvasLeft, withScene.CanvasLeft, 0.001f, where);
                    Assert.AreEqual(plain.CanvasTop, withScene.CanvasTop, 0.001f, where);
                    Assert.AreEqual(plain.CanvasWidth, withScene.CanvasWidth, 0.001f, where);
                    Assert.AreEqual(plain.CanvasHeight, withScene.CanvasHeight, 0.001f, where);
                    Assert.AreEqual(plain.FigureHeight, withScene.FigureHeight, 0.001f, where);
                }
            }
        }

        [Test]
        public void Preview_ThakorjiPixelsIdentical_WithAndWithoutBackground_BackdropTransparent()
        {
            using var atlas = new ThakorjiShangarAtlas();
            var compositor = new ThakorjiShangarCompositor(atlas.GetSheet);
            var look = ThakorjiShangarCatalog.Presets[0].Outfit;
            var plain = compositor.ComposePixels(With(look, -1), 248, 440, includeScene: false);
            foreach (var scene in new[] { 0, 3, 7 })   // Mandir, Sharad Purnima, Magenta velvet
            {
                var withScene = compositor.ComposePixels(With(look, scene), 248, 440, includeScene: false);
                Assert.AreEqual(plain.Length, withScene.Length);
                int different = 0;
                for (int i = 0; i < plain.Length; i++)
                {
                    var a = plain[i];
                    var b = withScene[i];
                    if (a.r != b.r || a.g != b.g || a.b != b.b || a.a != b.a) different++;
                }
                Assert.AreEqual(0, different, "the preview never contains the scene: scene " + scene);
            }
            Assert.AreEqual(0, plain[(440 - 1) * 248].a, "transparent around Thakorji, so the Background layer shows");
        }

        [Test]
        public void Screen_PreviewWithoutScene_SameBounds_SceneLayerBehindThakorji()
        {
            var code = Source("Scripts/UI/Screens/DressingScreen.cs");
            StringAssert.Contains("localTexture = localAtlas.RenderPreview(localOutfit, localTexture, includeScene: false);", code);
            StringAssert.Contains("var p = ThakorjiShangarStage.Place(localOutfit, localArea);", code, "one placement, never the scene");
            StringAssert.DoesNotContain("FigureBounds.Whole", code, "never fit the whole stage picture again");
            StringAssert.Contains("localSceneTexture = localAtlas.RenderScene(localOutfit, localSceneTexture);", code);
            StringAssert.Contains("previewSlot.Insert(0, localSceneFill);", code, "first child of the slot: the enlarged, dimmed copy");
            StringAssert.Contains("previewSlot.Insert(1, localScene);", code, "then the exact scene, behind Thakorji");
            StringAssert.Contains("previewSlot.AddToClassList(FigureSlotClass);", code, "the slot covers the whole stage");
        }

        // ---- The Background fills the stage ----

        [Test]
        public void SceneFillLayer_FillsTheWholeSlot_Cover_Centred_NoBorder_TapsPassThrough()
        {
            // Since 22 Dec 2026 ("exact + soft fill") this is the enlarged, dimmed copy; the exact scene is SceneLayer().
            var layer = DressingScreen.SceneFillLayer();
            Assert.AreEqual(DressingScreen.SceneFillLayerName, layer.name);
            Assert.AreEqual(Position.Absolute, layer.style.position.value);
            Assert.AreEqual(0f, layer.style.left.value.value);
            Assert.AreEqual(0f, layer.style.top.value.value);
            Assert.AreEqual(0f, layer.style.right.value.value);
            Assert.AreEqual(0f, layer.style.bottom.value.value);
            Assert.AreEqual(BackgroundSizeType.Cover, layer.style.backgroundSize.value.sizeType, "cover: no empty space, no stretching");
            Assert.AreEqual(BackgroundPositionKeyword.Center, layer.style.backgroundPositionX.value.keyword);
            Assert.AreEqual(BackgroundPositionKeyword.Center, layer.style.backgroundPositionY.value.keyword);
            Assert.AreEqual(0f, layer.style.borderTopWidth.value);
            Assert.AreEqual(0f, layer.style.borderLeftWidth.value);
            Assert.AreEqual(PickingMode.Ignore, layer.pickingMode);
            Assert.AreEqual(DisplayStyle.None, layer.style.display.value, "hidden until a Background is chosen");
            Assert.AreEqual(1, layer.childCount);
            Assert.IsTrue(layer[0].ClassListContains(DressingScreen.SceneDimClass), "dimmed by a veil");
            Assert.AreEqual(PickingMode.Ignore, layer[0].pickingMode);
        }

        [Test]
        public void Cover_EveryScene_FillsEveryStage_AspectKept_NoLargerThanNeeded()
        {
            foreach (var scene in SceneIndexes)
            {
                var crop = ThakorjiShangarCatalog.GetPart("scene", scene).Crop;
                foreach (var area in Stages)
                {
                    var r = ThakorjiShangarStage.Cover(area.Width, area.Height, crop.W, crop.H);
                    var where = "scene " + scene + ", stage " + area.Width + " × " + area.Height;
                    Assert.LessOrEqual(r.xMin, 0.001f, where);
                    Assert.LessOrEqual(r.yMin, 0.001f, where);
                    Assert.GreaterOrEqual(r.xMax, area.Width - 0.001f, where);
                    Assert.GreaterOrEqual(r.yMax, area.Height - 0.001f, where);
                    Assert.AreEqual(crop.W / (float)crop.H, r.width / r.height, 0.001f, where + ": never stretched");
                    Assert.IsTrue(Mathf.Abs(r.width - area.Width) < 0.01f || Mathf.Abs(r.height - area.Height) < 0.01f, where + ": cover, not bigger");
                    Assert.AreEqual(area.Width / 2f, r.center.x, 0.01f, where + ": centred");
                    Assert.AreEqual(area.Height / 2f, r.center.y, 0.01f, where + ": centred");
                }
            }
        }

        [Test]
        public void CropPixels_CopiesTheRectFromTheTop_InUnityRowOrder()
        {
            // A 4 × 3 sheet whose pixel value is its top-left position (r = x, g = y from the top), in Unity's bottom-up order.
            const int w = 4, h = 3;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                pixels[(h - 1 - y) * w + x] = new Color32((byte)x, (byte)y, 0, 255);
            var crop = ThakorjiShangarStage.CropPixels(new ShangarSheetPixels(w, h, pixels), new AtlasRect(1, 0, 2, 2));
            Assert.AreEqual(4, crop.Length);
            Assert.AreEqual(new Color32(1, 1, 0, 255), crop[0], "bottom-left of the crop = (1, 1) from the top");
            Assert.AreEqual(new Color32(2, 1, 0, 255), crop[1]);
            Assert.AreEqual(new Color32(1, 0, 0, 255), crop[2], "top-left of the crop = (1, 0)");
            Assert.AreEqual(new Color32(2, 0, 0, 255), crop[3]);
        }

        [Test]
        public void RenderScene_IsTheWholeOpaqueScene_AtItsOwnSize_NullWithoutBackground()
        {
            using var atlas = new ThakorjiShangarAtlas();
            Assert.IsNull(atlas.RenderScene(With(ThakorjiShangarCatalog.Presets[0].Outfit, -1), null));
            Texture2D tex = null;
            try
            {
                foreach (var scene in SceneIndexes)
                {
                    var crop = ThakorjiShangarCatalog.GetPart("scene", scene).Crop;
                    tex = atlas.RenderScene(With(ThakorjiShangarCatalog.Presets[0].Outfit, scene), tex);
                    Assert.IsNotNull(tex, "scene " + scene);
                    Assert.AreEqual(crop.W, tex.width, "scene " + scene + ": not scaled");
                    Assert.AreEqual(crop.H, tex.height, "scene " + scene);
                    var px = tex.GetPixels32();
                    Assert.Greater(px.Count(p => p.a > 250), px.Length * 0.98f, "scene " + scene + ": opaque, no empty space");
                }
            }
            finally
            {
                if (tex != null) Object.DestroyImmediate(tex);
            }
        }

        // ---- Download Image keeps the Background ----

        [Test]
        public void Download_StillComposesTheFullPictureWithTheBackground()
        {
            StringAssert.Contains("png = await localAtlas.RenderExportPngAsync(localOutfit, includeScene: localOutfit != null && localOutfit.Scene >= 0);",
                Source("Scripts/UI/Screens/DressingScreen.cs"));
        }

        /// <summary>
        /// How long one export may take in the editor. It composes 990 × 1760 pixels in C# on a worker thread (seconds in
        /// the editor's unoptimised Mono), then continues on the main thread for EncodeToPNG.
        /// </summary>
        const double ExportTimeoutSeconds = 60;

        /// <summary>
        /// Waits for <paramref name="task"/> by real time, one editor frame at a time. Never task.Wait(): the export's
        /// continuation needs the main thread (Unity's synchronization context), so blocking it would deadlock. Never a
        /// frame count either: editor frames in the Test Runner can be a millisecond apart, so 3000 frames were only a few
        /// seconds (the first version of this test gave up before the export was done).
        /// </summary>
        static IEnumerator WaitFor(System.Threading.Tasks.Task task, double seconds)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (!task.IsCompleted && clock.Elapsed.TotalSeconds < seconds) yield return null;
        }

        static string Finished(System.Threading.Tasks.Task task, string what) => what + " finished within " + ExportTimeoutSeconds + " s (status " + task.Status + ")";

        [UnityTest]
        public IEnumerator Download_Png_Is990x1760_WithTheBackground_TransparentWithout()
        {
            var atlas = new ThakorjiShangarAtlas();
            System.Threading.Tasks.Task<byte[]> withScene, without;
            try
            {
                var look = ThakorjiShangarCatalog.Presets[0].Outfit;
                withScene = atlas.RenderExportPngAsync(With(look, 0), includeScene: true);
                yield return WaitFor(withScene, ExportTimeoutSeconds);
                Assert.IsTrue(withScene.IsCompleted, Finished(withScene, "the export with a Background"));
                Assert.IsNull(withScene.Exception, "the export with a Background");
                without = atlas.RenderExportPngAsync(With(look, -1), includeScene: false);
                yield return WaitFor(without, ExportTimeoutSeconds);
                Assert.IsTrue(without.IsCompleted, Finished(without, "the export without a Background"));
                Assert.IsNull(without.Exception, "the export without a Background");
            }
            finally
            {
                atlas.Dispose();
            }

            var png = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.IsTrue(png.LoadImage(withScene.Result));
                Assert.AreEqual(ThakorjiShangarCatalog.StageWidth, png.width);
                Assert.AreEqual(ThakorjiShangarCatalog.StageHeight, png.height);
                Assert.AreEqual(255, png.GetPixel(2, png.height - 3).a * 255f, 1f, "top-left corner: the Background");
                Assert.AreEqual(255, png.GetPixel(png.width - 3, 2).a * 255f, 1f, "bottom-right corner: the Background");

                Assert.IsTrue(png.LoadImage(without.Result));
                Assert.AreEqual(ThakorjiShangarCatalog.StageWidth, png.width);
                Assert.AreEqual(0f, png.GetPixel(2, png.height - 3).a, 0.01f, "no Background: transparent");
            }
            finally
            {
                Object.DestroyImmediate(png);
            }
        }
    }
}
