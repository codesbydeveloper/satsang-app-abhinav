using System.IO;
using System.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Editor;
using SatsangSpark.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// The client's final Daily Spin art (7 Dec 2026): one wheel picture with the eight fixed values inside the light-up
    /// ring, a centre hub that never turns, the title picture; the wheel is turned by the server's reward value.
    /// </summary>
    public class SpinFinalArt7DecTests
    {
        static string Source(string relative) => File.ReadAllText(Path.Combine(Application.dataPath, "_Project", relative));

        // ---- Value → angle ----

        // Clockwise from the top: the middle of each 45 degree segment in the picture.
        [TestCase(5, 22.5f)]
        [TestCase(10, 67.5f)]
        [TestCase(15, 112.5f)]
        [TestCase(20, 157.5f)]
        [TestCase(25, 202.5f)]
        [TestCase(50, 247.5f)]
        [TestCase(75, 292.5f)]
        [TestCase(100, 337.5f)]
        public void EachValue_StopsWithTheMiddleOfItsSegmentUnderThePointer(int reward, float centre)
        {
            foreach (var current in new[] { 0f, 22.5f, 337.5f, 1234.5f, -45f })
            {
                float target = SpinRules.WheelTarget(reward, current, AnimationConfig.SpinWheelTurns);
                // A point at angle a in the picture stands at a + rotation on screen: 0 = the pointer at the top.
                Assert.AreEqual(0f, Mathf.DeltaAngle(0f, centre + target), 0.01f, $"{reward} from {current}");
                Assert.AreEqual(reward, SpinRules.WheelValues[SpinRules.SegmentAt(target, SpinRules.WheelValues.Length)]);
                Assert.GreaterOrEqual(target - current, AnimationConfig.SpinWheelTurns * 360f, "always clockwise, full turns");
                Assert.Less(target - current, (AnimationConfig.SpinWheelTurns + 1) * 360f);
            }
        }

        [Test]
        public void WheelValues_EightInPictureOrder()
        {
            Assert.AreEqual(new[] { 5, 10, 15, 20, 25, 50, 75, 100 }, SpinRules.WheelValues);
            Assert.AreEqual(45f, SpinRules.SegmentAngle(SpinRules.WheelValues.Length));
        }

        [TestCase(0)]
        [TestCase(30)]
        [TestCase(500)]
        public void AValueNotOnThePicture_StopsOnALine_NeverOnAWrongNumber(int reward)
        {
            Assert.AreEqual(-1, SpinRules.WheelIndex(reward));
            float target = SpinRules.WheelTarget(reward, 100f, 5);
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, target), 0.01f, "the line between the last and the first segment");
        }

        [Test]
        public void ServerWheel_ComparedWithThePicture_ByValue()
        {
            var server = SpinRules.WheelValues.Select((v, i) => new SpinSegment { index = i, sparks = v }).ToList();
            Assert.IsTrue(SpinRules.MatchesWheel(server));
            server.Reverse();
            Assert.IsTrue(SpinRules.MatchesWheel(server), "another order: the wheel is turned by value");
            server[0].sparks = 500;
            Assert.IsFalse(SpinRules.MatchesWheel(server));
            Assert.IsFalse(SpinRules.MatchesWheel(server.Take(7).ToList()));
            Assert.IsFalse(SpinRules.MatchesWheel(null));
        }

        [Test]
        public void Wheel_IsTurnedByTheServersReward()
        {
            StringAssert.Contains("int reward = r?.reward ?? 0;", Source("Scripts/UI/Screens/DailySpinScreen.cs"));
            StringAssert.Contains("SpinRules.WheelTarget(reward, Rotation, AnimationConfig.SpinWheelTurns)", Source("Scripts/UI/Home/SpinWheel.cs"));
        }

        // ---- The pictures ----

        [Test]
        public void Pictures_Load_AsSprites_HighQuality_NotReadable()
        {
            foreach (var name in SpinArt.Final)
            {
                Assert.IsNotNull(SpinArt.Image(name), name);
                var importer = AssetImporter.GetAtPath(ArtImportSettings.SpinFolder + name + ".png") as TextureImporter;
                Assert.IsNotNull(importer, name);
                Assert.AreEqual(TextureImporterType.Sprite, importer.textureType, name);
                Assert.IsTrue(importer.alphaIsTransparency, name);
                Assert.IsFalse(importer.isReadable, name);
                Assert.AreEqual(TextureImporterCompression.CompressedHQ, importer.textureCompression, name);
                Assert.AreEqual(name.StartsWith(SpinArt.Title) ? 2048 : 1024, importer.maxTextureSize, name);
            }
            var wheel = SpinArt.Image(SpinArt.Wheel);
            Assert.AreEqual(wheel.width, wheel.height, "square: it turns around its exact centre");
            foreach (var language in new[] { "en", "gu" })
            {
                var title = SpinArt.Image(SpinArt.NameIn(SpinArt.Title, language));
                Assert.AreEqual(SpinLayout.TitleAspect, title.width / (float)title.height, 0.01f, "never stretched");
            }
        }

        [Test]
        public void Wheel_OnePictureUnderTheLights_NoNumbers()
        {
            var wheel = new SpinWheel();
            var picture = wheel.Q(className: SpinWheel.PictureClass);
            Assert.IsNotNull(picture);
            Assert.AreEqual(0, wheel.IndexOf(picture), "under the lights");
            Assert.IsNotNull(wheel.Q(className: "spin-wheel__lights"), "the light-up ring stays");
            Assert.IsEmpty(wheel.Query<Label>().ToList(), "the numbers are in the picture");
        }

        [Test]
        public void Screen_HubAndPointerOverTheWheel_TitlePictureInTheHeader()
        {
            var root = Resources.Load<VisualTreeAsset>("Screens/DailySpin").Instantiate();
            var stage = root.Q("stage");
            int At(string name) => stage.IndexOf(stage.Q(name));
            Assert.Less(At("wheel-slot"), At("hub-slot"), "the hub is a sibling on top: it never turns");
            Assert.Less(At("hub-slot"), At("pointer-slot"));
            Assert.AreSame(root.Q("title-row"), root.Q("title-logo").parent);
            Assert.That(SpinLayout.HubShare * 0.89f, Is.InRange(0.23f, 0.27f), "the visible ring is about a quarter of the wheel");
            foreach (var (w, h) in new[] { (360f, 640f), (360f, 720f), (412f, 915f) })
            {
                float title = SpinLayout.TitleWidth(w, h, w - 32f);
                Assert.AreEqual(h * 0.09f, title / SpinLayout.TitleAspect, 0.01f, $"{w}×{h}: 9 % of the height");
                Assert.LessOrEqual(title, w * 0.8f);
            }
            Assert.AreEqual(300f - 104f, SpinLayout.TitleWidth(412f, 915f, 300f), "never touches the arrow");
        }
    }
}
