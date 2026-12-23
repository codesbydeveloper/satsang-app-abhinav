using System.Collections;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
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

        /// <summary>
        /// Stage boxes (dp) for 18:9 (412 × 824) and two 16:9 phones (412 × 732, 360 × 640). Thakorji's page: the column
        /// starts at width − 94 (90 wide + 4; small screens 82 + 4 → − 86). The local Shangar has no Save card on the
        /// stage (its Save Shangar is the heart icon below Full view), so the area has no Save button.
        /// </summary>
        static readonly FigureArea[] Stages =
        {
            new FigureArea { Width = 396, Height = 470, RailLeft = 302 },
            new FigureArea { Width = 396, Height = 380, RailLeft = 302 },
            new FigureArea { Width = 344, Height = 320, RailLeft = 258 },
        };

        /// <summary>The same phones with the old Save card (right edge 100, top at height − 71), as before 22 Dec 2026.</summary>
        static FigureArea WithSaveCard(FigureArea a) =>
            new FigureArea { Width = a.Width, Height = a.Height, RailLeft = a.RailLeft, SaveRight = 100f, SaveTop = a.Height - 71f };

        /// <summary>Many more stage sizes (phones and tablets, portrait and landscape), the same page rules.</summary>
        static System.Collections.Generic.IEnumerable<FigureArea> Sweep()
        {
            foreach (var w in new[] { 300f, 320f, 344f, 360f, 396f, 412f, 480f, 560f })
            foreach (var h in new[] { 260f, 300f, 320f, 380f, 470f, 560f, 700f })
            {
                float column = w < 380f ? 86f : 94f;
                yield return new FigureArea { Width = w, Height = h, RailLeft = w - column, SaveRight = 100f, SaveTop = h - 71f };
            }
        }

        static ShangarOutfit Look(ShangarPreset preset, int gadi, int kalgi)
        {
            var o = With(preset.Outfit, -1, gadi);
            o.Kalgi = kalgi;
            return o;
        }

        static float Overlap(Rect a, Rect b) =>
            Mathf.Max(0f, Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin)) * Mathf.Max(0f, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin));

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
        public void ThakorjiSize_AsFigureFit_SmallerOnlyWhenNeeded()
        {
            // The size rule (layout fix 22 Dec 2026): Thakorji is as big as FigureFit makes him. He is smaller only when
            // (a) the whole picture would not fit between the stage's left edge and the column (minus 8 dp): then it is
            // exactly that wide; or (b) the Save button would still cover his feet / the Gadi, or the Full view button
            // would still have no room beside or above the picture, with the picture moved as far right as the column
            // allows: then just enough smaller, the picture at the free area's right edge.
            const float w = ThakorjiShangarCatalog.StageWidth;
            int smaller = 0, cases = 0;
            foreach (var preset in ThakorjiShangarCatalog.Presets)
            foreach (var area in Stages.Concat(Sweep()))
            foreach (var gadi in new[] { 0, 1 })
            foreach (var kalgi in new[] { 0, 1 })
            {
                var look = Look(preset, gadi, kalgi);
                var p = ThakorjiShangarStage.Place(look, area);
                var fitted = FigureFit.Place(ThakorjiShangarCatalog.StageWidth, ThakorjiShangarCatalog.StageHeight,
                    ThakorjiShangarStage.FigureBoundsFor(look), area);
                var where = $"{preset.NameEn}, gadi {gadi}, kalgi {kalgi}, stage {area.Width} × {area.Height}";
                float freeRight = ThakorjiShangarStage.FreeRight(area);
                cases++;
                Assert.Greater(p.Scale, 0f, where);
                Assert.LessOrEqual(p.Scale, fitted.Scale + 1e-5f, where + ": never larger than FigureFit makes him");
                if (p.Scale >= fitted.Scale - 1e-5f) continue;
                smaller++;
                bool forColumn = Mathf.Abs(p.CanvasWidth - freeRight) < 0.01f;
                Assert.AreEqual(freeRight, p.CanvasLeft + p.CanvasWidth, 0.01f, where + ": smaller only with the picture at the free area's edge");
                if (forColumn) continue;
                var ground = ThakorjiShangarStage.ToScreen(p, ThakorjiShangarStage.GroundArea(look));
                bool forSave = Mathf.Abs(ground.xMin - (area.SaveRight + FigureFit.Gap)) < 0.01f;
                bool forButton = Mathf.Abs(p.CanvasLeft - ThakorjiShangarStage.FullViewRoom) < 0.01f;
                Assert.IsTrue(forSave || forButton, where + $": smaller ({p.Scale:0.0000} < {fitted.Scale:0.0000}) only for the column, the Save button or the Full view button");
                // At the size before this step, the picture moved fully right was still not enough.
                float s1 = Mathf.Min(fitted.Scale, freeRight / w);
                float left1 = freeRight - w * s1;
                bool saveFails = left1 + ThakorjiShangarStage.GroundArea(look).xMin * s1 < area.SaveRight + FigureFit.Gap;
                bool buttonFails = left1 < ThakorjiShangarStage.FullViewRoom;
                Assert.IsTrue(saveFails || buttonFails, where + ": smaller only when moving right is not enough");
            }
            Assert.Greater(cases, 1000);
            TestContext.WriteLine($"{smaller} of {cases} layouts are smaller than FigureFit");
            // On the three phones Thakorji keeps his size: without the Save card he is at least as big as he was with it
            // (1 % for the room the two icons now need beside him on 18:9).
            foreach (var preset in ThakorjiShangarCatalog.Presets)
            foreach (var area in Stages)
            foreach (var gadi in new[] { 0, 1 })
            {
                var look = Look(preset, gadi, 0);
                var before = ThakorjiShangarStage.Place(look, WithSaveCard(area));
                Assert.GreaterOrEqual(ThakorjiShangarStage.Place(look, area).Scale, before.Scale * 0.99f,
                    $"{preset.NameEn}, gadi {gadi}, stage {area.Width} × {area.Height}: the same size as with the Save card");
            }
        }

        [Test]
        public void ThakorjiPosition_SameWithAndWithoutBackground()
        {
            foreach (var preset in ThakorjiShangarCatalog.Presets)
            foreach (var area in Stages)
            {
                var plain = ThakorjiShangarStage.Place(With(preset.Outfit, -1), area);
                foreach (var scene in Scenes)
                {
                    var withScene = ThakorjiShangarStage.Place(With(preset.Outfit, scene), area);
                    var where = Where(preset, area, scene);
                    Assert.AreEqual(plain.Scale, withScene.Scale, 0.0001f, where);
                    Assert.AreEqual(plain.CanvasLeft, withScene.CanvasLeft, 0.001f, where);
                    Assert.AreEqual(plain.CanvasTop, withScene.CanvasTop, 0.001f, where);
                    Assert.AreEqual(plain.FigureLeft, withScene.FigureLeft, 0.001f, where);
                    Assert.AreEqual(plain.FigureTop, withScene.FigureTop, 0.001f, where);
                    Assert.AreEqual(plain.FigureHeight, withScene.FigureHeight, 0.001f, where);
                }
            }
        }

        [Test]
        public void SceneWindowAndThakorji_FullyLeftOfTheColumn_Centred_SaveNeverOverFeetOrGadi()
        {
            foreach (var preset in ThakorjiShangarCatalog.Presets)
            foreach (var area in Stages.Concat(Sweep()))
            foreach (var gadi in new[] { 0, 1 })
            {
                var look = Look(preset, gadi, 0);
                var p = ThakorjiShangarStage.Place(look, area);
                var where = $"{preset.NameEn}, gadi {gadi}, stage {area.Width} × {area.Height}";
                float freeRight = area.RailLeft - ThakorjiShangarStage.ColumnGap;
                Assert.AreEqual(freeRight, ThakorjiShangarStage.FreeRight(area), 0.001f);
                // The exact scene window = Thakorji's canvas (SceneRect): both fully left of the column, 8 dp before it.
                var window = ThakorjiShangarStage.SceneRect(p);
                Assert.LessOrEqual(window.xMax, freeRight + 0.01f, where + ": the scene window ends 8 dp before the column");
                Assert.LessOrEqual(p.FigureLeft + p.FigureWidth, freeRight + 0.01f, where + ": Thakorji left of the column");
                Assert.GreaterOrEqual(window.xMin, -0.01f, where + ": the window starts on the stage");
                // Centred in the free area, unless it moved right for the Save button or to leave the Full view button room.
                var ground = ThakorjiShangarStage.ToScreen(p, ThakorjiShangarStage.GroundArea(look));
                bool centred = Mathf.Abs(window.xMin - (freeRight - window.xMax)) < 0.01f;
                bool movedForSave = Mathf.Abs(ground.xMin - (area.SaveRight + FigureFit.Gap)) < 0.01f;
                bool movedForButton = Mathf.Abs(window.xMin - ThakorjiShangarStage.FullViewRoom) < 0.01f;
                bool atEdge = Mathf.Abs(window.xMax - freeRight) < 0.01f;
                Assert.IsTrue(centred || movedForSave || movedForButton || atEdge, where + $": centred in 0..{freeRight} (was {window.xMin:0.0}..{window.xMax:0.0})");
                Assert.IsTrue(ThakorjiShangarStage.FullViewFits(p), where + ": room for the Full view button beside or above the picture");
                // The Save button never covers the feet or the Gadi.
                Assert.IsFalse(ThakorjiShangarStage.SaveCovers(p, ThakorjiShangarStage.GroundArea(look), area), where + ": Save over the feet / Gadi");
                var save = Rect.MinMaxRect(8f, area.SaveTop, area.SaveRight, area.Height - 8f);
                Assert.AreEqual(0f, Overlap(save, ground), 0.01f, where);
                // Head and feet on the stage.
                Assert.GreaterOrEqual(p.FigureTop, -0.01f, where);
                Assert.LessOrEqual(p.FigureTop + p.FigureHeight, area.Height + 0.01f, where);
            }
            // The ground areas: feet always, the Gadi added when one is chosen.
            var feetOnly = ThakorjiShangarStage.GroundArea(With(ThakorjiShangarCatalog.Presets[0].Outfit, -1, 0));
            var withGadi = ThakorjiShangarStage.GroundArea(With(ThakorjiShangarCatalog.Presets[0].Outfit, -1, 1));
            Assert.AreEqual(ThakorjiShangarStage.FeetArea, feetOnly);
            Assert.LessOrEqual(withGadi.xMin, ThakorjiShangarStage.GadiArea.xMin);
            Assert.GreaterOrEqual(withGadi.yMax, ThakorjiShangarStage.GadiArea.yMax);
            Assert.LessOrEqual(withGadi.yMin, ThakorjiShangarStage.FeetArea.yMin);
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
        public void FullViewButton_OnTheStage_StartsHidden_OnlyForTheLocalShangar_NotesBelowIt()
        {
            var page = Load("Screens/Dressing");
            var button = page.Q<Button>(ShangarFullView.ButtonName);
            Assert.IsNotNull(button);
            Assert.AreEqual("stage", button.parent.name, "placed on the stage by code (top left, clear of the picture)");
            Assert.IsNotNull(button.Q("full-view-circle"), "the visible 32 dp circle inside the 44 dp tap area");
            Assert.AreEqual(DisplayStyle.None, button.style.display.value);
            var code = Source("Scripts/UI/Screens/DressingScreen.cs");
            StringAssert.Contains("fullViewButton.style.display = localShangar ? DisplayStyle.Flex : DisplayStyle.None;", code);
            StringAssert.Contains("stageBox.EnableInClassList(FullViewStageClass, localShangar);", code);
            StringAssert.Contains("fullViewButton.tooltip = Loc.Get(\"dressup.full_view\");", code);
            StringAssert.Contains("fullViewButton.Q(\"full-view-circle\").Add(DressUpScreen.Glyph(DressUpGlyph.Kind.Expand));", code);
            StringAssert.Contains("var spot = ThakorjiShangarStage.FullViewSpot(p);", code);
            StringAssert.Contains("fullViewButton.style.left = spot.x - FullViewTapPadding;", code);
            var uss = Source("UI/Resources/Screens/DressUp.uss");
            StringAssert.IsMatch(@"\.unity-button\.dressing__full-view-button:active \{[^}]*\}", uss);
            StringAssert.IsMatch(@"\.dressing__full-view-button,[^{]*\{[^}]*position: absolute;[^}]*width: 44px;[^}]*height: 44px;[^}]*padding: 6px;", uss,
                "44 dp tap area, 6 dp around the 32 dp circle (DressingScreen.FullViewTapPadding)");
            Assert.AreEqual((44f - ThakorjiShangarStage.FullViewSize) / 2f, DressingScreen.FullViewTapPadding);
            StringAssert.IsMatch(@"\.dressing__stage\.dressing__stage--full-view > \.dressing__notes \{[^}]*top: 88px;", uss, "the notes below both icons");
            Assert.AreEqual("dressing__stage--full-view", DressingScreen.FullViewStageClass);
        }

        [Test]
        public void FullViewButton_NeverCoversThakorjiOrTheSceneArch()
        {
            foreach (var preset in ThakorjiShangarCatalog.Presets)
            foreach (var area in Stages.Concat(Sweep()))
            foreach (var gadi in new[] { 0, 1 })
            {
                var p = ThakorjiShangarStage.Place(Look(preset, gadi, 0), area);
                var spot = ThakorjiShangarStage.FullViewSpot(p);
                var circle = new Rect(spot.x, spot.y, ThakorjiShangarStage.FullViewSize, ThakorjiShangarStage.FullViewSize);
                var where = $"{preset.NameEn}, gadi {gadi}, stage {area.Width} × {area.Height}: button at {spot}";
                Assert.GreaterOrEqual(circle.xMin, 0f, where);
                Assert.GreaterOrEqual(circle.yMin, 0f, where);
                var figure = new Rect(p.FigureLeft, p.FigureTop, p.FigureWidth, p.FigureHeight);
                Assert.AreEqual(0f, Overlap(circle, figure), 0.01f, where + ": over Thakorji");
                // The arch fills the top of the scene (Mandir: pillars and garlands to the corners): never under the button.
                Assert.AreEqual(0f, Overlap(circle, ThakorjiShangarStage.SceneRect(p)), 0.01f, where + ": over the scene");
                Assert.Less(circle.xMax, area.RailLeft, where + ": left of the column");
            }
            // The rule: the corner when clear, else left of the picture, else above it, else the very corner.
            var clear = new FigurePlacement { CanvasLeft = 60f, CanvasTop = 0f, CanvasWidth = 200f, CanvasHeight = 400f };
            Assert.AreEqual(new Vector2(4f, 4f), ThakorjiShangarStage.FullViewSpot(clear));
            var narrowLeft = new FigurePlacement { CanvasLeft = 37f, CanvasTop = 0f, CanvasWidth = 200f, CanvasHeight = 400f };
            Assert.AreEqual(new Vector2(3f, 4f), ThakorjiShangarStage.FullViewSpot(narrowLeft), "just left of the picture");
            var roomAbove = new FigurePlacement { CanvasLeft = 10f, CanvasTop = 90f, CanvasWidth = 200f, CanvasHeight = 400f };
            Assert.AreEqual(new Vector2(4f, 4f), ThakorjiShangarStage.FullViewSpot(roomAbove), "both icons above the picture");
            var justAbove = new FigurePlacement { CanvasLeft = 10f, CanvasTop = 77f, CanvasWidth = 200f, CanvasHeight = 400f };
            Assert.AreEqual(new Vector2(4f, 3f), ThakorjiShangarStage.FullViewSpot(justAbove), "just above the picture");
            var oneIconAbove = new FigurePlacement { CanvasLeft = 10f, CanvasTop = 40f, CanvasWidth = 200f, CanvasHeight = 400f };
            Assert.AreEqual(new Vector2(2f, 2f), ThakorjiShangarStage.FullViewSpot(oneIconAbove), "room for one icon only is not enough");
            var tight = new FigurePlacement { CanvasLeft = 20f, CanvasTop = 0f, CanvasWidth = 200f, CanvasHeight = 400f };
            Assert.AreEqual(new Vector2(2f, 2f), ThakorjiShangarStage.FullViewSpot(tight), "no room: the very corner");
        }

        // ---- Save Shangar for the local Shangar: a heart icon below Full view (22 Dec 2026) ----

        [Test]
        public void SaveIcon_BelowFullView_NeverOverThakorjiTheSceneOrTheColumn()
        {
            foreach (var preset in ThakorjiShangarCatalog.Presets)
            foreach (var area in Stages.Concat(Sweep()))
            foreach (var gadi in new[] { 0, 1 })
            foreach (var scene in new[] { -1 }.Concat(Scenes.Take(2)))
            {
                var look = Look(preset, gadi, 0);
                look.Scene = scene;
                var p = ThakorjiShangarStage.Place(look, area);
                var full = ThakorjiShangarStage.FullViewSpot(p);
                var save = ThakorjiShangarStage.SaveSpot(p);
                var where = $"{preset.NameEn}, gadi {gadi}, scene {scene}, stage {area.Width} × {area.Height}: save at {save}";
                // Directly below Full view, the same size, a small gap.
                Assert.AreEqual(full.x, save.x, 0.001f, where);
                Assert.AreEqual(full.y + ThakorjiShangarStage.FullViewSize + ThakorjiShangarStage.IconGap, save.y, 0.001f, where);
                Assert.AreEqual(8f, ThakorjiShangarStage.IconGap);
                var size = ThakorjiShangarStage.FullViewSize;
                var circle = new Rect(save.x, save.y, size, size);
                var tap = new Rect(save.x - DressingScreen.FullViewTapPadding, save.y - DressingScreen.FullViewTapPadding,
                    size + 2f * DressingScreen.FullViewTapPadding, size + 2f * DressingScreen.FullViewTapPadding);
                Assert.AreEqual(0f, Overlap(circle, new Rect(full.x, full.y, size, size)), 0.01f, where + ": the two circles never touch");
                var figure = new Rect(p.FigureLeft, p.FigureTop, p.FigureWidth, p.FigureHeight);
                Assert.AreEqual(0f, Overlap(circle, figure), 0.01f, where + ": over Thakorji");
                Assert.AreEqual(0f, Overlap(circle, ThakorjiShangarStage.SceneRect(p)), 0.01f, where + ": over the scene (arch)");
                Assert.Less(tap.xMax, area.RailLeft, where + ": left of the column");
                Assert.LessOrEqual(circle.yMax, area.Height, where + ": on the stage");
            }
        }

        [Test]
        public void SaveIcon_Markup_SameStyleAsFullView_LocalOnly_NeverDisabled()
        {
            var page = Load("Screens/Dressing");
            var button = page.Q<Button>(DressingScreen.LocalSaveButtonName);
            Assert.IsNotNull(button);
            Assert.AreEqual("stage", button.parent.name);
            Assert.IsTrue(button.ClassListContains("dressing__full-view-button"), "the same size and style as Full view");
            var circle = button.Q("local-save-circle");
            Assert.IsNotNull(circle);
            Assert.IsTrue(circle.ClassListContains("dressing__full-view-circle"));
            Assert.AreEqual(DisplayStyle.None, button.style.display.value, "hidden until the local Shangar shows");
            var code = Source("Scripts/UI/Screens/DressingScreen.cs");
            StringAssert.Contains("localSaveButton = OnClick(LocalSaveButtonName, ShowLocalSaveSoon);", code);
            StringAssert.Contains("localSaveButton.Q(\"local-save-circle\").Add(DressUpScreen.Glyph(DressUpGlyph.Kind.Heart));", code);
            StringAssert.Contains("localSaveButton.style.display = localShangar ? DisplayStyle.Flex : DisplayStyle.None;", code);
            StringAssert.Contains("saveButton.style.display = localShangar ? DisplayStyle.None : DisplayStyle.Flex;", code);
            StringAssert.Contains("localSaveButton.tooltip = Loc.Get(\"dressup.save\");", code, "the accessible label");
            StringAssert.Contains("var saveSpot = ThakorjiShangarStage.SaveSpot(p);", code);
            StringAssert.Contains("void ShowLocalSaveSoon() => App.Shell.Toast(LocalSaveMessage());", code);
            StringAssert.DoesNotContain("localSaveButton.SetEnabled", code, "never shown faded");
            StringAssert.Contains("bool saveShown = !localShangar && saveButton != null", code, "the stage area has no Save card then");
            var uss = Source("UI/Resources/Screens/DressUp.uss");
            StringAssert.IsMatch(@"\.dressing__full-view-circle\.dressing__local-save-circle \{[^}]*color: var\(--color-dressup-red\);", uss, "a red heart");
        }

        [Test]
        public void SaveIcon_Toast_InEnglishAndGujarati()
        {
            var en = JObject.Parse(Source("Localization/en.json"));
            var gu = JObject.Parse(Source("Localization/gu.json"));
            Assert.AreEqual("Saving the new Shangar is coming soon.", (string)en[DressingScreen.LocalSaveSoonKey]);
            Assert.AreEqual("નવો શણગાર સાચવવાની સુવિધા ટૂંક સમયમાં આવશે.", (string)gu[DressingScreen.LocalSaveSoonKey]);
            Assert.AreEqual("Save Shangar", (string)en["dressup.save"]);
            Assert.AreEqual("શણગાર સાચવો", (string)gu["dressup.save"]);
            var language = Loc.Language;
            try
            {
                Loc.Load(Loc.English, Source("Localization/en.json"));
                Loc.Load(Loc.Gujarati, Source("Localization/gu.json"));
                Loc.SetLanguage(Loc.English);
                Assert.AreEqual("Saving the new Shangar is coming soon.", DressingScreen.LocalSaveMessage());
                Loc.SetLanguage(Loc.Gujarati);
                Assert.AreEqual("નવો શણગાર સાચવવાની સુવિધા ટૂંક સમયમાં આવશે.", DressingScreen.LocalSaveMessage());
            }
            finally { Loc.SetLanguage(language); }
        }

        [Test]
        public void KrishnaSave_Unchanged_TheBigSaveCardAndTheServerSave()
        {
            Assert.IsFalse(DressingScreen.UseLocalShangar(new DressUpIdol { key = "krishna" }), "Krishna is never the local Shangar");
            var code = Source("Scripts/UI/Screens/DressingScreen.cs");
            StringAssert.Contains("saveButton = OnClick(\"save-button\", Save);", code);
            StringAssert.Contains("saveButton.SetEnabled(DressUpRules.CanSave(idol, look, Offline, busy));", code);
            StringAssert.Contains("await App.DressUp.Save(profileId, idol.key, DressUpRules.SaveItems(idol, look), name);", code);
            var page = Load("Screens/Dressing");
            var card = page.Q<Button>("save-button");
            Assert.IsNotNull(card);
            Assert.IsTrue(card.ClassListContains("dressing__save"));
            Assert.AreEqual("#dressup.save", card.Q<Label>(className: "dressing__save-text").text);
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
            StringAssert.Contains("RenderFullAsync(localOutfit, includeScene: ShangarBackgrounds.IncludesScene(localOutfit, backgroundsOpen), fullTexture)", code, "the same scene choice as Download Image");
            StringAssert.Contains("png = await localAtlas.RenderExportPngAsync(localOutfit, includeScene: ShangarBackgrounds.IncludesScene(localOutfit, backgroundsOpen));", code,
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
