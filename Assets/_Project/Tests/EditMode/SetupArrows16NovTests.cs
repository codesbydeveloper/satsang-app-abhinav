using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Back and Next arrows in profile setup, client change of 16 Nov 2026 (reference "AVATARS REFERNCE"): every step of
    /// Sign Up after the email code, Explore setup and Add child has the round "←" (44 dp, same as Android Back, every
    /// answer kept) and a "Next →" main button, grey until the step is valid (the Path "Start" style); the first step
    /// asks "Leave setup?" (Cancel / Leave) and never goes back to the email code.
    /// </summary>
    public class SetupArrows16NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(Source($"Localization/{lang}.json")).Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        static readonly string[] SetupScreens = { "ProfileSetup", "ExploreSetup", "AddChild" };

        /// <summary>Every step's main button: (screen, button name, text key).</summary>
        static readonly object[] MainButtons =
        {
            new object[] { "ProfileSetup", "preferences-next", "#setup.next" },
            new object[] { "ProfileSetup", "student-next", "#setup.next" },   // Loyadham Online Classes (21 Nov 2026)
            new object[] { "ProfileSetup", "finish-button", "#setup.finish" },
            new object[] { "ExploreSetup", "next-button", "#setup.next" },
            new object[] { "ExploreSetup", "start-button", "#setup.next" },   // step 4 (Explore info) follows, 18 Nov 2026
            new object[] { "AddChild", "next-1", "#setup.next" },
            new object[] { "AddChild", "next-2", "#setup.next" },
            new object[] { "AddChild", "next-3", "#setup.next" },
            new object[] { "AddChild", "create-button", "#add_child.create" },
        };

        [TestCaseSource(nameof(MainButtons))]
        public void EveryStep_NextArrow_GreyUntilValid(string screen, string button, string textKey)
        {
            var root = Resources.Load<VisualTreeAsset>("Screens/" + screen).Instantiate();
            var b = root.Q<Button>(button);
            Assert.IsNotNull(b, $"{screen}/{button}");
            Assert.AreEqual(textKey, b.text, $"{screen}/{button}");
            Assert.IsTrue(b.ClassListContains("btn--arrow"), $"{screen}/{button}: drawn \"→\"");
            Assert.IsTrue(b.ClassListContains("btn--start"), $"{screen}/{button}: grey until valid, bright orange when valid");
        }

        [TestCaseSource(nameof(SetupScreens))]
        public void EverySetupScreen_BackArrow_FirstStepAsksToLeave(string screen)
        {
            var code = Source($"Scripts/UI/Screens/{screen}Screen.cs");
            StringAssert.Contains("public override bool ShowsBackArrow => true;", code);
            StringAssert.Contains("protected override string BackArrowLabelKey => \"setup.back\";", code);
            StringAssert.Contains("await ConfirmLeaveSetup()", code, "first step: Leave setup? (Cancel / Leave)");
            StringAssert.DoesNotContain("new VerifyEmailScreen", code, "never back to the email code");
        }

        [Test]
        public void LeaveDialog_UsesTheSetupKeys()
        {
            var app = Source("Scripts/UI/AppScreen.cs");
            foreach (var key in new[] { "setup.leave_title", "setup.leave_message", "setup.leave_confirm", "setup.leave_cancel" })
                StringAssert.Contains($"\"{key}\"", app);
        }

        [Test]
        public void Keys_InEnglishAndGujarati()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            Assert.AreEqual("Back", en["setup.back"]);
            Assert.AreEqual("Next", en["setup.next"]);
            Assert.AreEqual("Finish", en["setup.finish"]);
            Assert.AreEqual("Leave setup?", en["setup.leave_title"]);
            Assert.AreEqual("Your progress on this screen will be lost.", en["setup.leave_message"]);
            Assert.AreEqual("Cancel", en["setup.leave_cancel"]);
            Assert.AreEqual("Leave", en["setup.leave_confirm"]);
            Assert.AreEqual("પાછળ", gu["setup.back"]);
            Assert.AreEqual("આગળ", gu["setup.next"]);
            Assert.AreEqual("પૂર્ણ કરો", gu["setup.finish"]);
            Assert.AreEqual("સેટઅપ છોડવું છે? આ સ્ક્રીન પરની માહિતી ગુમ થશે.", gu["setup.leave_title"] + " " + gu["setup.leave_message"]);
            Assert.AreEqual("રદ કરો", gu["setup.leave_cancel"]);
            Assert.AreEqual("છોડો", gu["setup.leave_confirm"]);
        }

        [Test]
        public void BackArrow_RoundedTileOnNavy_44dp()
        {
            var header = new VisualElement();
            header.AddToClassList("brand-header");
            var root = new VisualElement();
            root.Add(header);
            BackArrow.AttachTo(root, () => { }, "setup.back");
            var arrow = header.Q<Button>(className: BackArrow.ArrowClass);
            Assert.IsNotNull(arrow);
            Assert.IsTrue(arrow.ClassListContains(BackArrow.LightClass));

            var theme = Source("UI/Styles/Theme.uss");
            var light = Regex.Match(theme, @"\.unity-button\.back-arrow\.back-arrow--light,[^{]*\{([^}]*)\}").Groups[1].Value;
            StringAssert.Contains("background-color: var(--color-back-tile-on-navy)", light, "soft lighter-navy tile");
            var rule = Regex.Match(theme, @"\.unity-button\.back-arrow,[^{]*\{([^}]*)\}").Groups[1].Value;
            StringAssert.Contains("width: 44px", rule);
            StringAssert.Contains("height: 44px", rule);
            StringAssert.Contains("border-radius: var(--radius-back-tile)", rule);
        }
    }
}
