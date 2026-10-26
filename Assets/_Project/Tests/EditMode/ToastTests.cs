using System.IO;
using NUnit.Framework;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// The toast sizes to its text (phone test: it was squashed to one letter per line, "P / I"). Cause: the shadow was
    /// added as a child of the toast Label, and a Label with a child element no longer measures its text, so its width
    /// collapsed to the padding. The on-device layout check is UI preview → "Check toast size".
    /// </summary>
    public class ToastTests
    {
        static VisualElement Shell()
        {
            var tree = Resources.Load<VisualTreeAsset>("Shell/AppShell");
            Assert.IsNotNull(tree);
            var root = tree.Instantiate();
            Decorations.Apply(root);
            return root;
        }

        [Test]
        public void Toast_IsABoxAroundAPlainLabel_ShadowOnTheBox()
        {
            var root = Shell();
            var toast = root.Q("toast");
            Assert.IsNotNull(toast);
            Assert.IsNotInstanceOf<TextElement>(toast, "the box gets the shadow, not the text");
            Assert.IsTrue(toast.ClassListContains("toast"));
            Assert.IsNotNull(toast.Q<ShadowLayer>(), "the toast keeps its soft shadow");

            var text = toast.Q<Label>("toast-text");
            Assert.IsNotNull(text);
            Assert.AreEqual(0, text.childCount, "a Label with a child no longer sizes to its text");
        }

        [Test]
        public void NoLabelGetsAChildElement_OnAnyScreen()
        {
            // Buttons hold children by design (choice cards, shadows; their width comes from the layout). A plain
            // Label must not: it would stop measuring its text and could shrink to nothing.
            foreach (var tree in Resources.LoadAll<VisualTreeAsset>(""))
            {
                var root = tree.Instantiate();
                Decorations.Apply(root);
                root.Query<Label>().ForEach(l =>
                    Assert.AreEqual(0, l.childCount, $"{tree.name}: Label '{l.name}' has a child element"));
            }
        }

        [Test]
        public void ToastUss_WidthComesFromTheText_WithinTheScreen()
        {
            string uss = File.ReadAllText(Path.Combine(Application.dataPath, "_Project/UI/Resources/Shell/AppShell.uss"));
            string theme = File.ReadAllText(Path.Combine(Application.dataPath, "_Project/UI/Styles/Theme.uss"));
            StringAssert.Contains("--toast-min-width: 200px", theme);
            string toast = Block(uss, ".toast {");
            StringAssert.Contains("min-width: var(--toast-min-width)", toast);
            StringAssert.Contains("max-width: 100%", toast);
            Assert.IsFalse(toast.Contains(" width:"), "no fixed width: the text sets it");
            StringAssert.Contains("padding: 0 var(--space-m)", Block(uss, ".toast-layer {"), "16 dp each side: max = screen − 32");
            string text = Block(uss, ".toast__text {");
            StringAssert.Contains("white-space: normal", text, "wraps at spaces only, never per letter");
        }

        [TestCase(200f, 1, true)]
        [TestCase(380f, 2, true)]
        [TestCase(40f, 2, false)]    // squashed: "P / I"
        [TestCase(200f, 3, false)]
        [TestCase(420f, 1, false)]   // wider than the screen − 32
        [TestCase(200f, 0, false)]
        public void ToastSizeRule(float width, int lines, bool ok) =>
            Assert.AreEqual(ok, AppShell.ToastLooksRight(width, lines, minWidth: 200f, maxWidth: 380f));

        static string Block(string uss, string selector)
        {
            int start = uss.IndexOf(selector, System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, selector);
            int end = uss.IndexOf('}', start);
            return uss.Substring(start, end - start);
        }
    }
}
