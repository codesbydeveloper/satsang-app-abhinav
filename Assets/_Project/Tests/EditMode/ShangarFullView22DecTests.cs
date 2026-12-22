using System.Collections;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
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
    /// Thakorji Shangar background view (22 Dec 2026): the stage shows a window of the Download picture (the exact scene
    /// with the same scale and offset as Thakorji; an enlarged, dimmed copy fills the rest of the stage), and "Full view"
    /// shows the whole 990 × 1760 picture, the same as Download Image.
    /// </summary>
    public class ShangarFullView22DecTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative)).Replace("\r\n", "\n");
        static VisualElement Load(string path) => Resources.Load<VisualTreeAsset>(path).Instantiate();

        /// <summary>Gujarati texts written by us: the client should review them.</summary>
        static readonly string[] GujaratiNeedsClientReview = { "dressup.full_view" };

        /// <summary>Stage boxes (dp) for 18:9 (412 × 824) and two 16:9 phones (412 × 732, 360 × 640); Save button per DressUp.uss.</summary>
        static readonly FigureArea[] Stages =
        {
            new FigureArea { Width = 396, Height = 470, RailLeft = 300, SaveRight = 100, SaveTop = 420 },
            new FigureArea { Width = 396, Height = 380, RailLeft = 300, SaveRight = 100, SaveTop = 330 },
            new FigureArea { Width = 344, Height = 320, RailLeft = 262, SaveRight = 100, SaveTop = 272 },
        };

        static int[] Scenes => ThakorjiShangarCatalog.Groups["scene"].Parts.Where(p => !p.IsNone).Select(p => p.Index).ToArray();

        static ShangarOutfit With(ShangarOutfit outfit, int scene, int gadi = -1)
        {
            var copy = outfit.Clone();
            copy.Scene = scene;
            if (gadi >= 0) copy.Gadi = gadi;
            return copy;
        }

        static string Where(ShangarPreset preset, FigureArea a, int scene) => $"{preset.NameEn}, scene {scene}, stage {a.Width} × {a.Height}";

        // ---- The window: scene and Thakorji with the same scale and offset as the Download picture ----

        [Test]
        public void SceneAndThakorji_SameScaleAndOffset_AsTheDownloadPicture()
        {
            foreach (var preset in ThakorjiShangarCatalog.Presets)
            foreach (var area in Stages)
            foreach (var scene in Scenes)
            {
                var p = ThakorjiShangarStage.Place(With(preset.Outfit, scene), area);
                var where = Where(preset, area, scene);
                // Thakorji's canvas is the whole 990 × 1760 picture at one uniform scale.
                Assert.AreEqual(p.Scale * ThakorjiShangarCatalog.StageWidth, p.CanvasWidth, 0.01f, where);
                Assert.AreEqual(p.Scale * ThakorjiShangarCatalog.StageHeight, p.CanvasHeight, 0.01f, where);
                // The exact scene layer has the very same box, so every picture point lands on the same screen point.
                var sceneBox = ThakorjiShangarStage.SceneRect(p);
                Assert.AreEqual(p.CanvasLeft, sceneBox.x, 0.001f, where);
                Assert.AreEqual(p.CanvasTop, sceneBox.y, 0.001f, where);
                Assert.AreEqual(p.CanvasWidth, sceneBox.width, 0.001f, where);
                Assert.AreEqual(p.CanvasHeight, sceneBox.height, 0.001f, where);
                foreach (var (x, y) in new[] { (0f, 0f), (495f, 1565f), (990f, 1760f), (114f, 35f) })
                {
                    var onThakorji = ThakorjiShangarStage.ToScreen(p, x, y);
                    var onScene = new Vector2(sceneBox.x + x / ThakorjiShangarCatalog.StageWidth * sceneBox.width,
                        sceneBox.y + y / ThakorjiShangarCatalog.StageHeight * sceneBox.height);
                    Assert.AreEqual(onThakorji.x, onScene.x, 0.01f, where + $": picture point ({x}, {y})");
                    Assert.AreEqual(onThakorji.y, onScene.y, 0.01f, where + $": picture point ({x}, {y})");
                }
            }
        }

        [Test]
        public void ExactSceneLayer_IsStretchedOverItsBox_LikeTheCompositor_TapsPassThrough()
        {
            // The compositor draws the scene crop over the whole 990 × 1760 stage; the layer does the same over its box.
            var layer = DressingScreen.SceneLayer();
            Assert.AreEqual(DressingScreen.SceneLayerName, layer.name);
            Assert.AreEqual(Position.Absolute, layer.style.position.value);
            var size = layer.style.backgroundSize.value;
            Assert.AreEqual(Length.Percent(100), size.x);
            Assert.AreEqual(Length.Percent(100), size.y);
            Assert.AreEqual(PickingMode.Ignore, layer.pickingMode);
            Assert.AreEqual(DisplayStyle.None, layer.style.display.value, "hidden until a Background is chosen");
            var code = Source("Scripts/UI/Screens/DressingScreen.cs");
            StringAssert.Contains("var scene = ThakorjiShangarStage.SceneRect(p);", code, "placed with Thakorji's placement");
            StringAssert.Contains("localScene.style.left = scene.x;", code);
            StringAssert.Contains("localScene.style.height = scene.height;", code);
        }

        [Test]
        public void ThakorjiSize_UnchangedWithOrWithoutBackground_AndAsFigureFitMakesIt()
        {
            foreach (var preset in ThakorjiShangarCatalog.Presets)
            foreach (var area in Stages)
            {
                var plain = ThakorjiShangarStage.Place(With(preset.Outfit, -1), area);
                var fitted = FigureFit.Place(ThakorjiShangarCatalog.StageWidth, ThakorjiShangarCatalog.StageHeight,
                    ThakorjiShangarStage.FigureBoundsFor(preset.Outfit), area);
                Assert.AreEqual(fitted.FigureHeight, plain.FigureHeight, 0.001f, "the window shift never resizes him");
                Assert.AreEqual(fitted.FigureWidth, plain.FigureWidth, 0.001f);
                foreach (var scene in Scenes)
                {
                    var withScene = ThakorjiShangarStage.Place(With(preset.Outfit, scene), area);
                    var where = Where(preset, area, scene);
                    Assert.AreEqual(plain.Scale, withScene.Scale, 0.0001f, where);
                    Assert.AreEqual(plain.FigureLeft, withScene.FigureLeft, 0.001f, where);
                    Assert.AreEqual(plain.FigureTop, withScene.FigureTop, 0.001f, where);
                    Assert.AreEqual(plain.FigureHeight, withScene.FigureHeight, 0.001f, where);
                }
            }
        }

        [Test]
        public void Window_StaysInsideThePicture_WhereThePictureIsLargeEnough()
        {
            foreach (var preset in ThakorjiShangarCatalog.Presets)
            foreach (var area in Stages)
            foreach (var gadi in new[] { 0, 1 })
            {
                var p = ThakorjiShangarStage.Place(With(preset.Outfit, 0, gadi), area);
                var where = Where(preset, area, 0) + ", gadi " + gadi;
                if (p.CanvasHeight >= area.Height)
                {
                    Assert.LessOrEqual(p.CanvasTop, 0.001f, where + ": no gap above the scene (the arch is not pushed down)");
                    Assert.GreaterOrEqual(p.CanvasTop + p.CanvasHeight, area.Height - 0.001f, where + ": no gap below");
                }
                Assert.GreaterOrEqual(p.FigureTop, -0.001f, where + ": Thakorji's head on the stage");
                Assert.LessOrEqual(p.FigureTop + p.FigureHeight, area.Height + 0.001f, where + ": his feet on the stage");
            }
            Assert.AreEqual(-8f, ThakorjiShangarStage.Shift(8f, 500f, 470f), "a gap at the start: move back");
            Assert.AreEqual(10f, ThakorjiShangarStage.Shift(-40f, 500f, 470f), "a gap at the end: move forward");
            Assert.AreEqual(0f, ThakorjiShangarStage.Shift(-10f, 500f, 470f), "already covers: stays");
            Assert.AreEqual(0f, ThakorjiShangarStage.Shift(40f, 250f, 396f), "smaller than the stage: the soft fill shows beside it");
        }

        [Test]
        public void Scene_FillsTheStage_NoEmptyEdges_OnEveryPhone()
        {
            // The enlarged copy covers the whole slot (cover scaling), so wherever the exact picture does not reach
            // (it is narrower than a phone stage), the stage still shows the scene, dimmed.
            var fill = DressingScreen.SceneFillLayer();
            Assert.AreEqual(BackgroundSizeType.Cover, fill.style.backgroundSize.value.sizeType);
            Assert.AreEqual(0f, fill.style.left.value.value);
            Assert.AreEqual(0f, fill.style.right.value.value);
            Assert.AreEqual(0f, fill.style.top.value.value);
            Assert.AreEqual(0f, fill.style.bottom.value.value);
            foreach (var scene in Scenes)
            {
                var crop = ThakorjiShangarCatalog.GetPart("scene", scene).Crop;
                foreach (var area in Stages)
                {
                    var r = ThakorjiShangarStage.Cover(area.Width, area.Height, crop.W, crop.H);
                    Assert.IsTrue(r.xMin <= 0.001f && r.yMin <= 0.001f && r.xMax >= area.Width - 0.001f && r.yMax >= area.Height - 0.001f,
                        $"scene {scene}, stage {area.Width} × {area.Height}: covered");
                }
            }
            var code = Source("Scripts/UI/Screens/DressingScreen.cs");
            StringAssert.Contains("foreach (var layer in new[] { localSceneFill, localScene })", code, "both layers show the same scene");
            var uss = Source("UI/Resources/Screens/DressUp.uss");
            StringAssert.IsMatch(@"\.dressing__scene-dim \{[^}]*background-color: var\(--color-shangar-scene-dim\);", uss);
            StringAssert.Contains("--color-shangar-scene-dim:", Source("UI/Styles/Theme.uss"));
        }

        // ---- Full view ----

        [Test]
        public void FullViewButton_InTheNotesColumn_TopLeft_StartsHidden_OnlyForTheLocalShangar()
        {
            var page = Load("Screens/Dressing");
            var button = page.Q<Button>(ShangarFullView.ButtonName);
            Assert.IsNotNull(button);
            Assert.IsTrue(button.parent.ClassListContains("dressing__notes"), "stage top-left, above the notes, clear of Thakorji and the column");
            Assert.AreEqual(DisplayStyle.None, button.style.display.value);
            var code = Source("Scripts/UI/Screens/DressingScreen.cs");
            StringAssert.Contains("fullViewButton.style.display = localShangar ? DisplayStyle.Flex : DisplayStyle.None;", code);
            StringAssert.Contains("fullViewButton.tooltip = Loc.Get(\"dressup.full_view\");", code);
            StringAssert.Contains("fullViewButton.Add(DressUpScreen.Glyph(DressUpGlyph.Kind.Expand));", code);
        }

        [Test]
        public void FullView_OpensClosesAndShowsThePicture_TapOutsideCloses()
        {
            var page = Load("Screens/Dressing");
            var view = new ShangarFullView(page);
            var scrim = page.Q(ShangarFullView.ScrimName);
            Assert.IsFalse(view.IsOpen, "starts closed");
            Assert.AreEqual(DisplayStyle.None, scrim.style.display.value);

            var picture = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            try
            {
                int ticket = view.Open();
                Assert.IsTrue(view.IsOpen);
                Assert.IsTrue(view.Loading, "the Spark breathes while the picture is made");
                Assert.IsTrue(view.Show(ticket, picture));
                Assert.AreSame(picture, view.Shown);
                Assert.AreSame(picture, view.Picture.style.backgroundImage.value.texture);
                Assert.IsFalse(view.Loading);

                Assert.IsTrue(view.TapCloses(scrim), "a tap outside the card closes");
                Assert.IsFalse(view.TapCloses(page.Q(ShangarFullView.CardName)));
                Assert.IsFalse(view.TapCloses(view.Picture), "a tap on the picture does not");
                view.Close();
                Assert.IsFalse(view.IsOpen);
                Assert.IsNull(view.Shown);
                Assert.IsFalse(view.Show(ticket, picture), "a picture made for a closed overlay is not shown");

                int first = view.Open();
                view.Close();
                int second = view.Open();
                Assert.IsFalse(view.Show(first, picture), "an older request never replaces the newer one");
                Assert.IsTrue(view.Show(second, picture));
                view.Close();
            }
            finally
            {
                UnityObjects.Release(picture);
            }

            var uss = Source("UI/Resources/Screens/DressUp.uss");
            StringAssert.IsMatch(@"\.dressing__full-picture \{[^}]*-unity-background-scale-mode: scale-to-fit;", uss, "fitted: the whole picture");
            StringAssert.IsMatch(@"\.dressing__full-scrim \{[^}]*background-color: var\(--color-scrim\);", uss);
            Assert.IsNotNull(page.Q<Button>(ShangarFullView.CloseName), "a Close button");
            var code = Source("Scripts/UI/Screens/DressingScreen.cs");
            StringAssert.Contains("if (fullView.IsOpen)", code, "Android Back closes it");
            StringAssert.Contains("fullView.Close();", code);
            StringAssert.Contains("RenderFullAsync(localOutfit, includeScene: localOutfit.Scene >= 0, fullTexture)", code, "the same scene choice as Download Image");
            StringAssert.Contains("png = await localAtlas.RenderExportPngAsync(localOutfit, includeScene: localOutfit != null && localOutfit.Scene >= 0);", code,
                "Download Image unchanged");
        }

        const double TimeoutSeconds = 60;   // each picture is composed off the main thread (seconds in the editor's Mono)

        /// <summary>Waits by real time, one editor frame at a time (task.Wait() would deadlock: the result comes back on the main thread).</summary>
        static IEnumerator WaitFor(System.Threading.Tasks.Task task)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (!task.IsCompleted && clock.Elapsed.TotalSeconds < TimeoutSeconds) yield return null;
        }

        [UnityTest]
        public IEnumerator FullView_Picture_IsTheDownloadPicture_WithAndWithoutBackground()
        {
            var atlas = new ThakorjiShangarAtlas();
            var full = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var png = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                foreach (var scene in new[] { 0, -1 })
                {
                    var look = With(ThakorjiShangarCatalog.Presets[0].Outfit, scene);
                    var fullTask = atlas.RenderFullAsync(look, includeScene: scene >= 0, full);
                    yield return WaitFor(fullTask);
                    Assert.IsTrue(fullTask.IsCompleted, $"scene {scene}: full view finished within {TimeoutSeconds} s ({fullTask.Status})");
                    Assert.IsNull(fullTask.Exception);
                    full = fullTask.Result;
                    var exportTask = atlas.RenderExportPngAsync(look, includeScene: scene >= 0);
                    yield return WaitFor(exportTask);
                    Assert.IsTrue(exportTask.IsCompleted, $"scene {scene}: export finished within {TimeoutSeconds} s ({exportTask.Status})");
                    Assert.IsNull(exportTask.Exception);
                    Assert.IsTrue(png.LoadImage(exportTask.Result));

                    Assert.AreEqual(ThakorjiShangarCatalog.StageWidth, full.width, "the whole 990 × 1760 picture");
                    Assert.AreEqual(ThakorjiShangarCatalog.StageHeight, full.height);
                    Assert.AreEqual(png.width, full.width);
                    Assert.AreEqual(png.height, full.height);
                    var a = full.GetPixels32();
                    var b = png.GetPixels32();
                    int different = 0;
                    for (int i = 0; i < a.Length; i++)
                        if (a[i].r != b[i].r || a[i].g != b[i].g || a[i].b != b[i].b || a[i].a != b[i].a) different++;
                    Assert.AreEqual(0, different, $"scene {scene}: Full view shows exactly the Download picture");
                    Assert.AreEqual(scene >= 0 ? 255 : 0, a[a.Length - 3].a, scene >= 0 ? "top corner: the Background" : "no Background: transparent");
                }
            }
            finally
            {
                atlas.Dispose();
                UnityObjects.Release(full);
                UnityObjects.Release(png);
            }
        }

        // ---- Texts ----

        [Test]
        public void Texts_FullView_InEnglishAndGujarati()
        {
            var en = JObject.Parse(Source("Localization/en.json"));
            var gu = JObject.Parse(Source("Localization/gu.json"));
            Assert.AreEqual("Full view", (string)en["dressup.full_view"]);
            Assert.AreEqual("પૂર્ણ દૃશ્ય", (string)gu["dressup.full_view"]);
            foreach (var key in GujaratiNeedsClientReview)
                Assert.AreNotEqual((string)en[key], (string)gu[key], key);
            Assert.IsNotNull(gu["dressup.close"], "the Close button's tooltip");
            var title = Load("Screens/Dressing").Q(ShangarFullView.ScrimName).Q<Label>(className: "dressing__full-title");
            Assert.AreEqual("#dressup.full_view", title.text, "the overlay title from the texts, never written in");
        }
    }
}
