using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// The client's Daily Spin art v2 (9 Dec 2026): the title and the Spin button are pictures in the app language, the
    /// button greys out when disabled and shrinks a little when pressed; the wheel's values stay where they were.
    /// </summary>
    public class SpinArtV2_9DecTests
    {
        static string Source(string relative) => File.ReadAllText(Path.Combine(Application.dataPath, "_Project", relative));

        static string Rule(string uss, string selector)
        {
            var m = Regex.Match(uss, @"(?m)^" + Regex.Escape(selector) + @"\s*(,[^{]*)?\{([^}]*)\}");
            Assert.IsTrue(m.Success, selector);
            return m.Groups[2].Value;
        }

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
        public void TitleAndButton_FollowTheAppLanguage()
        {
            var title = new VisualElement();
            var picture = new VisualElement();
            var button = new Button();
            foreach (var language in new[] { Loc.English, Loc.Gujarati, Loc.English })   // and back again
            {
                string suffix = language == Loc.Gujarati ? "_gu" : "";
                DailySpinScreen.ShowLanguageArt(title, picture, button, language);
                Assert.AreEqual(SpinArt.Title + suffix, title.style.backgroundImage.value.texture.name);
                Assert.AreEqual(SpinArt.Button + suffix, picture.style.backgroundImage.value.texture.name);
                Assert.AreEqual(language == Loc.Gujarati ? "ફેરવો" : "Spin", button.tooltip);
            }
        }

        [Test]
        public void LanguageChange_SwitchesThePicturesLive()
        {
            var screen = Source("Scripts/UI/Screens/DailySpinScreen.cs");
            StringAssert.Contains("ShowLanguageArt(title, buttonPicture, spinButton, Loc.Language)", screen);
            StringAssert.Contains("protected override void RefreshLanguage()", screen, "the central AppScreen hook");
            StringAssert.Contains("ApplyLanguageArt();\n            Render();", screen.Replace("\r\n", "\n"));
        }

        [Test]
        public void Button_IsThePicture_NoText_SameTapArea()
        {
            var root = Resources.Load<VisualTreeAsset>("Screens/DailySpin").Instantiate();
            var button = root.Q<Button>("spin-button");
            Assert.IsTrue(string.IsNullOrEmpty(button.text), "the text is inside the picture");
            Assert.IsFalse(button.ClassListContains("btn"), "no orange fill or shadow behind the picture");
            Assert.AreEqual(PickingMode.Ignore, button.Q("button-picture").pickingMode, "the button takes the taps");
            Assert.AreEqual(new[] { "spin-button" }, root.Q("button-row").Children().Select(c => c.name).ToArray(), "the spark lines are in the picture");

            var rule = Rule(Source("UI/Resources/Screens/DailySpin.uss"), ".unity-button.spin__button");
            StringAssert.Contains("width: 80%", rule);
            StringAssert.Contains("max-width: 320px", rule);
            StringAssert.Contains("height: var(--button-height)", rule, "the row keeps its height, so the wheel keeps its size");
        }

        [Test]
        public void Button_SixtyPercentOfTheWidth_AspectKept()
        {
            foreach (var width in new[] { 360f, 393f, 412f })
            {
                Assert.AreEqual(width * 0.6f, SpinLayout.ButtonWidth(width), 0.01f);
                // The visible pill is about three quarters of the picture's height: it stays inside the row's gaps.
                float pill = SpinLayout.ButtonWidth(width) / SpinLayout.ButtonAspect * 0.77f;
                Assert.LessOrEqual((pill - 56f) / 2f, 8f);
            }
            Assert.AreEqual(SpinLayout.ButtonMaxWidth, SpinLayout.ButtonWidth(800f), "tablets: capped");
            foreach (var language in new[] { Loc.English, Loc.Gujarati })
            {
                var image = SpinArt.Image(SpinArt.NameIn(SpinArt.Button, language));
                Assert.AreEqual(SpinLayout.ButtonAspect, image.width / (float)image.height, 0.02f, language);
            }
        }

        [Test]
        public void Button_Disabled_SamePictureGreyed_Pressed_Shrinks()
        {
            var uss = Source("UI/Resources/Screens/DailySpin.uss");
            var disabled = Rule(uss, ".spin__button:disabled > .spin__button-picture");
            StringAssert.Contains("opacity: 0.6", disabled);
            StringAssert.Contains("-unity-background-image-tint-color: var(--color-spin-disabled-tint)", disabled);
            StringAssert.Contains("--color-spin-disabled-tint:", Source("UI/Styles/Theme.uss"));
            StringAssert.IsMatch(@"spin__button:hover:active\s*\{\s*scale: var\(--motion-press-scale\)", uss);
            var screen = Source("Scripts/UI/Screens/DailySpinScreen.cs");
            StringAssert.Contains("spinButton.SetEnabled(SpinRules.CanSpin(s, Offline, spinning));", screen);
            StringAssert.Contains("SetText(status, \"spin.next\", SpinRules.Countdown(left));", screen, "the countdown stays");
            var segments = SpinRules.WheelValues.Select((v, i) => new SpinSegment { index = i, sparks = v }).ToList();
            Assert.IsTrue(SpinRules.CanSpin(new SpinStatus { available = true, segments = segments }, false, false));
            Assert.IsFalse(SpinRules.CanSpin(new SpinStatus { available = false, segments = segments }, false, false), "already spun");
        }

        [Test]
        public void Wheel_ValuesUnchanged()
        {
            Assert.AreEqual(new[] { 5, 10, 15, 20, 25, 50, 75, 100 }, SpinRules.WheelValues);
            for (int i = 0; i < SpinRules.WheelValues.Length; i++)
            {
                float target = SpinRules.WheelTarget(SpinRules.WheelValues[i], 0f, 5);
                Assert.AreEqual(0f, Mathf.DeltaAngle(0f, 22.5f + i * 45f + target), 0.01f, "the middle of its segment under the pointer");
            }
        }
    }
}
