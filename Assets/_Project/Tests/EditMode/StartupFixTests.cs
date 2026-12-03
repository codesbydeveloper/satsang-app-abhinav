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
    /// <summary>Startup flow phone-test fixes (29 Oct 2026): selection + Backspace, popups, links, fields on navy.</summary>
    public class StartupFixTests
    {
        static string Theme => File.ReadAllText(Path.Combine(Application.dataPath, "_Project/UI/Styles/Theme.uss"));
        static string Scripts => Path.Combine(Application.dataPath, "_Project/Scripts");

        static VisualElement Load(string path)
        {
            var tree = Resources.Load<VisualTreeAsset>(path);
            Assert.IsNotNull(tree, path);
            return tree.Instantiate();
        }

        // ---- 1. Backspace / Delete clear the whole selection, whatever the keyboard does ----

        [Test]
        public void KeyboardThatDeletesBeforeTheSelection_IsCorrected_EvenIfItKnewTheSelection()
        {
            // Samsung Keyboard: Backspace deletes the letter before the selection ("b"), not "cde".
            var meant = TextEditRules.FixKeyboardEdit("abcdef", 2, 5, "acdef", keyboardKnewSelection: true, 0, out int caret);
            Assert.AreEqual("abf", meant);
            Assert.AreEqual(2, caret);
        }

        [Test]
        public void KeyboardThatDeletesAfterTheSelection_IsCorrected()
        {
            Assert.AreEqual("adef", TextEditRules.FixKeyboardEdit("abcdef", 1, 3, "abcef", true, 0, out _));
        }

        [Test]
        public void KeyboardThatDidNotKnowTheSelection_IsCorrected()
        {
            Assert.AreEqual("", TextEditRules.FixKeyboardEdit("Radha", 0, 5, "Radh", false, 0, out _), "Backspace at the end");
            Assert.AreEqual("x", TextEditRules.FixKeyboardEdit("Radha", 0, 5, "Radhax", false, 0, out _), "typing at the end");
        }

        [Test]
        public void KeyboardThatReplacedTheSelection_IsLeftAlone()
        {
            Assert.IsNull(TextEditRules.FixKeyboardEdit("abcdef", 2, 5, "abf", true, 0, out _), "Backspace deleted the selection");
            Assert.IsNull(TextEditRules.FixKeyboardEdit("abcd", 1, 3, "abd", true, 0, out _), "typed 'b' over 'bc'");
            Assert.IsNull(TextEditRules.FixKeyboardEdit("abcd", 2, 2, "abd", true, 0, out _), "no selection: nothing to fix");
        }

        [Test]
        public void HonoursSelection_ChecksBothSidesOfTheSelection()
        {
            Assert.IsTrue(TextEditRules.HonoursSelection("abcdef", 2, 5, "abXf"));
            Assert.IsFalse(TextEditRules.HonoursSelection("abcdef", 2, 5, "acdef"));
            Assert.IsFalse(TextEditRules.HonoursSelection("abc", 1, 2, "a"));
        }

        [Test]
        public void DeleteKeyOnASelection_RemovesIt_EvenAtTheStart()
        {
            // Select all + Backspace: a keyboard that deletes "before the selection" changes nothing, so the app does it.
            Assert.AreEqual("", TextEditRules.DeleteSelection("Radha_7", 0, 7, out int caret));
            Assert.AreEqual(0, caret);
            Assert.AreEqual("Ra7", TextEditRules.DeleteSelection("Radha_7", 2, 6, out caret));
            Assert.AreEqual(2, caret);
            Assert.IsNull(TextEditRules.DeleteSelection("Radha", 3, 3, out _), "no selection: normal Backspace");
        }

        [Test]
        public void EveryTextField_GetsTheSharedEditingRules()
        {
            int fields = 0;
            foreach (var tree in Resources.LoadAll<VisualTreeAsset>(""))
            {
                var root = tree.Instantiate();
                Decorations.Apply(root);   // as AppScreen / AppShell do for every screen
                root.Query<TextField>().ForEach(f =>
                {
                    fields++;
                    Assert.IsTrue(f.ClassListContains(TextEditing.AttachedClass), $"{tree.name}: '{f.name}' has no TextEditing");
                    Assert.IsTrue(f.textEdition.hidePlaceholderOnFocus, $"{tree.name}: '{f.name}'");
                    Assert.IsFalse(f.textSelection.selectAllOnFocus, $"{tree.name}: '{f.name}'");
                });
            }
            Assert.Greater(fields, 8, "nickname, username, email, password, code and answer fields");
            Assert.IsTrue(SoftKeyboard.CreateField().ClassListContains(TextEditing.AttachedClass), "fields made in code");
        }

        [Test]
        public void TextEditing_IsAttachedOnlyThroughTheSharedSetUp()
        {
            foreach (var file in Directory.GetFiles(Scripts, "*.cs", SearchOption.AllDirectories))
            {
                var name = Path.GetFileName(file);
                if (name == "SoftKeyboard.cs" || name == "TextEditing.cs") continue;
                var code = Regex.Replace(File.ReadAllText(file), @"//.*", "");
                StringAssert.DoesNotContain("TextEditing.Attach(", code, $"{name}: use SoftKeyboard.Configure / CreateField");
            }
        }

        // ---- 2. Confirm popups: buttons side by side only when both texts fit, otherwise stacked ----

        [Test]
        public void PopupButtons_StackWhenAText_DoesNotFitHalfTheRow()
        {
            // 360 dp phone: popup row ≈ 264 dp, so each half ≈ 124 dp.
            Assert.IsTrue(PopupLayout.ShouldStack(264f, 170f, 90f), "\"Leave and delete\" + padding");
            Assert.IsFalse(PopupLayout.ShouldStack(264f, 70f, 90f), "\"Exit\" / \"Cancel\"");
            Assert.IsTrue(PopupLayout.ShouldStack(264f, 70f, 140f), "a long Cancel text stacks too");
        }

        [Test]
        public void StackedPopup_IsFullWidth_MainButtonOnTop()
        {
            var uss = File.ReadAllText(Path.Combine(Application.dataPath, "_Project/UI/Resources/Shell/AppShell.uss"));
            StringAssert.Contains("." + PopupLayout.StackedClass + " {", uss);
            StringAssert.Contains("flex-direction: column-reverse;", uss, "OK is after Cancel in the UXML: reversed = OK on top");
        }

        // ---- 3. "Already have an account?" and "Log in" never break apart ----

        [TestCase("Screens/AboutYou", "login-link", "#welcome.log_in")]
        [TestCase("Screens/Register", "login-link", "#welcome.log_in")]
        [TestCase("Screens/Login", "register-link", "#welcome.create_account")]
        public void AccountSwitchLink_IsItsOwnButton(string screen, string button, string key)
        {
            var root = Load(screen);
            var link = root.Q<Button>(button);
            Assert.IsNotNull(link);
            Assert.IsTrue(link.parent.ClassListContains("auth__switch"), "a wrapping row: the link moves down as a whole");
            var uxml = File.ReadAllText(Path.Combine(Application.dataPath, "_Project/UI/Resources", screen + ".uxml"));
            StringAssert.Contains($"name=\"{button}\" text=\"{key}\"", uxml);
        }

        // ---- 4. Account type: short titles + hints ----

        [Test]
        public void AccountTypeTitles_AreShort_HintsSayTheRest()
        {
            var dir = Path.Combine(Application.dataPath, "_Project/Localization");
            foreach (var lang in new[] { "en", "gu" })
            {
                var t = JObject.Parse(File.ReadAllText(Path.Combine(dir, lang + ".json")));
                foreach (var key in new[] { "register.adult", "register.parent" })
                {
                    var title = (string)t[key];
                    Assert.LessOrEqual(title.Length, 10, $"{lang} {key}: one line on a phone");
                    Assert.IsFalse(title.Contains("("), $"{lang} {key}: details belong in the hint");
                    Assert.IsNotEmpty((string)t[key + "_hint"]);
                }
            }
        }

        // ---- 5–7. Fields and buttons on navy, placeholders ----

        [Test]
        public void PlaceholderClass_IsTheOneTheThemeStyles()
        {
            Assert.AreEqual("unity-base-text-field__input--placeholder", TextField.placeholderUssClassName,
                "Theme.uss styles placeholders with this Unity class");
            StringAssert.Contains(".unity-base-text-field__input--placeholder .unity-text-element", Theme);
            StringAssert.Contains("--color-placeholder: #9AA3B5;", Theme);
        }

        [Test]
        public void FieldsOnNavy_UseLightLabelsAndPlaceholders_InEveryState()
        {
            var theme = Theme;
            StringAssert.Contains(".screen--navy .input.unity-base-text-field:focus:enabled > .unity-base-field__label", theme,
                "a focused field's label stays light (Unity's focus rule is more specific than a plain one)");
            var placeholder = Regex.Match(theme, @"\.screen--navy \.input\.unity-base-text-field \.unity-base-text-field__input--placeholder \.unity-text-element \{\s*color: ([^;]+);");
            Assert.AreEqual("var(--color-on-navy-secondary)", placeholder.Groups[1].Value);
        }

        [Test]
        public void DisabledPrimaryOnNavy_IsFadedOrange_WithFadedWhiteText()
        {
            var theme = Theme;
            StringAssert.Contains("--color-disabled-on-navy: #E08F52;", theme, "opaque faded orange: 35 % alpha over navy is brown");
            StringAssert.Contains("--color-disabled-text-on-navy: rgba(255, 255, 255, 0.60);", theme);
            var rule = Regex.Match(theme, @"\.screen--navy \.unity-button\.btn:disabled,[^{]*\{([^}]*)\}");
            Assert.IsTrue(rule.Success);
            StringAssert.Contains("opacity: 1;", rule.Groups[1].Value, "no faded-out muddy brown");
            StringAssert.Contains("var(--color-disabled-on-navy)", rule.Groups[1].Value);
        }

        // ---- 8–9. Parental gate in the brand look; a visible Spark on orange ----

        [Test]
        public void ParentalGate_HasTheNavyHeader_AndTheLightLook()
        {
            var root = Load("Screens/ParentalGate");
            Assert.IsNotNull(root.Q(className: "brand-header"));
            StringAssert.Contains("ScreenLook.Light", File.ReadAllText(Path.Combine(Scripts, "UI/Screens/ParentalGateScreen.cs")));
        }

        [Test]
        public void SparkOnOrange_TheWhiteSpark_NoCircle_BusyBadge28dp()
        {
            // 18 Nov 2026 (client): the white Spark straight on the orange banner; busy buttons keep the navy badge.
            var banner = Load("Screens/Home").Q<Button>("signup-banner");   // Explore Home = Home.uxml since 3 Dec 2026
            Assert.IsNull(banner.Q(className: "spark-badge"));
            Assert.IsNotNull(banner.Q(className: "art--spark-white"));
            var rule = Regex.Match(Theme, @"\.spark-badge__art \{([^}]*)\}").Groups[1].Value;
            StringAssert.Contains("width: 28px;", rule);
        }
    }
}
