using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Congratulations page, festive redesign (client reference "CONGRATS REFERENCE PAGE", 18 Nov 2026): built in UI
    /// Toolkit on the festive background (never the reference image): cream bubble with a gold border, lotus on top,
    /// the name in big orange between little lines; the mascot bigger on a glowing platform with a halo ring and
    /// twinkling sparkles (no orbit swoosh since 19 Nov 2026); gold "+100 Sparks"; white subtitle; gold lotus divider; full-width glowing
    /// "Let's start →". Light motion only, still with reduce motion; existing texts only.
    /// </summary>
    public class CongratsRedesign18NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static string Rule(string uss, string selector) =>
            Regex.Match(uss, @"(^|\n)" + Regex.Escape(selector) + @"(,[^{]*)?\s*\{([^}]*)\}").Groups[3].Value;

        static VisualElement Load() => Resources.Load<VisualTreeAsset>("Screens/Congratulations").Instantiate();

        [Test]
        public void Layout_TopToBottom_LikeTheReference()
        {
            var uxml = Source("UI/Resources/Screens/Congratulations.uxml");
            var order = new[]
            {
                "congrats__bubble", "congrats__bubble-art", "congrats__lotus", "#congrats.greeting", "congrats__rays--left", "name=\"congrats-name\"",
                "congrats__rays--right", "congrats__stage-art", "congrats__ring", "art--mascot",
                "congrats__sparkle--1", "name=\"congrats-sparks\"", "#congrats.subtitle", "congrats__divider", "congrats__start",
            }.Select(s => uxml.IndexOf(s)).ToArray();
            Assert.IsTrue(order.All(i => i >= 0), string.Join(",", order));
            CollectionAssert.IsOrdered(order);

            var root = Load();
            Assert.GreaterOrEqual(root.Query(className: CongratsArt.SparkleClass).ToList().Count, 4, "a few sparkles");
            Assert.IsFalse(root.Q("congrats-bubble").ClassListContains("brand-glow-card"), "the oval draws its own soft glow (a card glow would be a rectangle; 19 Nov 2026)");
            Assert.IsNotNull(root.Q("congrats-bubble").Q(className: CongratsArt.BubbleClass), "the drawn oval with its tail");
            var start = root.Q<Button>("start-button");
            Assert.IsTrue(start.ClassListContains("btn--arrow") && start.ClassListContains("brand-glow-card"), "orange, arrow, soft glow");
            Assert.IsFalse(root.Q<Label>(className: "congrats__subtitle").ClassListContains("text-secondary"), "the subtitle is white");
            Assert.IsTrue(root.Q<Label>("congrats-name").ClassListContains(TextFit.OptOutClass), "the name fits itself");
        }

        [Test]
        public void BuiltInUiToolkit_NeverTheReferenceImage()
        {
            foreach (var file in new[] { "UI/Resources/Screens/Congratulations.uxml", "UI/Resources/Screens/Congratulations.uss",
                         "Scripts/UI/Screens/CongratulationsScreen.cs", "Scripts/UI/Art/CongratsArt.cs" })
            {
                var text = Source(file);
                StringAssert.DoesNotContain(".png", text, file + ": no reference image");
                StringAssert.DoesNotContain("docs/", text, file);
                StringAssert.DoesNotContain("Resources.Load", text, file + ": drawn, no extra image");
            }
            Assert.IsFalse(Directory.GetFiles(Path.Combine(Project, "UI/Resources"), "*CONGRATS*", SearchOption.AllDirectories).Any());
            StringAssert.Contains("CongratsArt.Apply(Root);", Source("Scripts/UI/Screens/CongratulationsScreen.cs"));
            StringAssert.Contains("public override bool FestiveBackground => true;", Source("Scripts/UI/Screens/CongratulationsScreen.cs"));
        }

        [Test]
        public void Styles_GoldBubble_GoldChip_WhiteText_FullWidthButton()
        {
            var uss = Source("UI/Resources/Screens/Congratulations.uss");
            var bubble = Rule(uss, ".congrats__bubble");
            StringAssert.DoesNotContain("border-width", bubble, "no box: the oval is drawn (19 Nov 2026)");
            StringAssert.DoesNotContain("background-color", bubble);
            var cream = Regex.Match(Source("UI/Styles/Theme.uss"), @"--color-cream:\s*#([0-9A-Fa-f]{6})").Groups[1].Value.ToUpperInvariant();
            Assert.AreEqual(ColorUtility.ToHtmlStringRGB(AnimationConfig.CongratsBubble), cream, "the drawn bubble is the Theme cream");
            StringAssert.Contains("p.strokeColor = AnimationConfig.CongratsGold;", Source("Scripts/UI/Art/CongratsArt.cs"), "gold border");
            StringAssert.Contains("color: var(--color-brand-orange)", Rule(uss, ".congrats__name"));
            var chip = Rule(uss, ".screen--navy .chip.chip--sparks.congrats__sparks");
            StringAssert.Contains("border-color: var(--color-festive-gold)", chip);
            StringAssert.Contains("background-color: var(--color-navy-card)", chip, "never a translucent fill on navy");
            StringAssert.Contains("color: var(--color-festive-gold)", Rule(uss, ".screen--navy .congrats__sparks .chip__text"));
            StringAssert.Contains("color: var(--color-on-navy)", Rule(uss, ".screen--navy .body.congrats__subtitle"));
            StringAssert.Contains("width: 66%", Rule(uss, ".congrats__start-row > .unity-button.btn.congrats__start"), "a centred pill (18 Nov 2026)");
            StringAssert.Contains("background-color: var(--color-festive-platform)", Rule(uss, ".congrats__ring"));

            var theme = Source("UI/Styles/Theme.uss");
            var gold = Regex.Match(theme, @"--color-festive-gold:\s*#([0-9A-Fa-f]{6})").Groups[1].Value.ToUpperInvariant();
            Assert.AreEqual(ColorUtility.ToHtmlStringRGB(AnimationConfig.CongratsGold), gold, "Theme and AnimationConfig agree");
        }

        [Test]
        public void Content_StaysAboveTheMandir()
        {
            var uss = Source("UI/Resources/Screens/Congratulations.uss");
            StringAssert.Contains("justify-content: flex-start", Rule(uss, ".congrats__content"), "high on the screen");
            StringAssert.Contains("FitAboveMandir", Source("Scripts/UI/Screens/CongratulationsScreen.cs"), "and it shrinks the stage when needed");
            var stage = float.Parse(Regex.Match(Rule(uss, ".congrats__stage"), @"height:\s*(\d+)px").Groups[1].Value);
            Assert.LessOrEqual(stage, 250f, "the stage leaves room above the Mandir on a ~830 dp tall phone");
            // The festive clearance at the end of the content keeps the Mandir free (SetupBackground16NovTests).
            StringAssert.Contains("padding-bottom: var(--festive-mandir-clearance)", Rule(Source("UI/Styles/Theme.uss"), ".screen--festive .screen__content"));
        }

        [TestCase(40f, 200f, 260f, 40f)]     // short name: unchanged
        [TestCase(40f, 300f, 260f, 33.5f)]   // a bit long: slightly smaller
        public void Name_ShrinksSlightly_ToFit(float baseSize, float longest, float available, float expected) =>
            Assert.AreEqual(expected, CongratulationsScreen.NameSize(baseSize, longest, available), 0.01f);

        [Test]
        public void Name_NeverBelowTheMinimum()
        {
            float size = CongratulationsScreen.NameSize(40f, 2000f, 260f);
            Assert.AreEqual(40f * CongratulationsScreen.NameMinScale, size, 0.5f);
        }

        [Test]
        public void Motion_Light_ReduceMotionStill_PausedWhenHidden()
        {
            var art = Source("Scripts/UI/Art/CongratsArt.cs");
            StringAssert.Contains("if (AnimationConfig.ReduceMotion)", art);
            var tick = Regex.Match(art, @"void Tick\(TimerState state\)\s*\{([\s\S]*?)\n        \}").Groups[1].Value;
            StringAssert.DoesNotContain("new ", tick, "no allocation per tick");
            StringAssert.DoesNotContain("translate", tick, "opacity only");
            var code = Source("Scripts/UI/Screens/CongratulationsScreen.cs");
            StringAssert.Contains("motion?.Start();", code);
            StringAssert.Contains("motion?.Stop();", code, "paused when the screen is hidden");
            StringAssert.Contains("Motion.Bounce(Q<VisualElement>(\"congrats-mascot\"))", code, "the existing mascot animation");
            Assert.GreaterOrEqual(AnimationConfig.CongratsGlowPulse, 3000, "slow glow pulse");
            Assert.GreaterOrEqual(AnimationConfig.CongratsTwinkleMin, 1500, "calm twinkle");
        }

        [Test]
        public void ExistingTextsOnly()
        {
            var uxml = Source("UI/Resources/Screens/Congratulations.uxml");
            var keys = Regex.Matches(uxml, "text=\"#([^\"]+)\"").Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
            CollectionAssert.AreEquivalent(new[] { "congrats.greeting", "congrats.subtitle", "congrats.start" }, keys);
        }
    }
}
