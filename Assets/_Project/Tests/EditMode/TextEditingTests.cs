using NUnit.Framework;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// CLAUDE.md "Text fields" (Part 8 phone-test fixes): placeholder hides on focus, never select-all on tap,
    /// a selection is replaced by Backspace or a typed letter even when the keyboard edits at its own cursor,
    /// paste rules, the keyboard never hides the focused field or the title, and the navigation bar is safe area.
    /// </summary>
    public class TextEditingTests
    {
        // ---- Every field gets the phone rules (through the one shared set-up) ----

        [Test]
        public void EveryField_HidesThePlaceholderOnFocus_AndNeverSelectsAllOnTap()
        {
            var made = SoftKeyboard.CreateField();
            var fromUxml = new TextField();
            var root = new VisualElement();
            root.Add(fromUxml);
            Decorations.Apply(root);
            foreach (var field in new[] { made, fromUxml })
            {
                Assert.IsTrue(field.textEdition.hidePlaceholderOnFocus, "no \"|you@example.com\": the placeholder goes on focus");
                Assert.IsFalse(field.textSelection.selectAllOnFocus);
                Assert.IsFalse(field.textSelection.selectAllOnMouseUp, "a tap places the cursor; it never turns the text blue");
                Assert.IsTrue(field.textSelection.doubleClickSelectsWord);
            }
        }

        // (Cursor placement on a real field needs a laid-out panel, which EditMode tests do not have: Unity keeps the
        // cursor at 0 off-panel. The rules behind it are tested below; the field itself is checked on the phone.)

        [Test]
        public void Paste_ReplacesTheSelection_WithinMaxLength()
        {
            Assert.AreEqual("ab1234ef", TextEditRules.Replace("abcdef", 2, 4, "123456", 8, out int caret), "cut to the field's max length");
            Assert.AreEqual(6, caret, "cursor after the pasted text");
        }

        // ---- The selection the user sees wins over the keyboard's own cursor ----

        [Test]
        public void SelectAll_ThenBackspace_ClearsTheField()
        {
            // The keyboard had its cursor at the end and removed one letter (the phone-test bug).
            Assert.AreEqual("", TextEditRules.ApplyToSelection("secret12", 0, 8, "secret1", 72, out int caret));
            Assert.AreEqual(0, caret);
        }

        [Test]
        public void SelectAll_ThenTyping_ReplacesEverything()
        {
            Assert.AreEqual("x", TextEditRules.ApplyToSelection("you@example.com", 0, 15, "you@example.comx", 254, out int caret));
            Assert.AreEqual(1, caret);
        }

        [Test]
        public void PartSelection_ThenBackspace_RemovesOnlyTheSelection()
        {
            Assert.AreEqual(" world", TextEditRules.ApplyToSelection("hello world", 0, 5, "hello worl", 0, out int caret));
            Assert.AreEqual(0, caret);
            Assert.AreEqual("hello Ram", TextEditRules.ApplyToSelection("hello world", 6, 11, "hello worldRam", 0, out caret),
                "a word or paste typed at the end replaces the selection");
            Assert.AreEqual(9, caret);
        }

        [Test]
        public void KeyboardThatAlreadyReplacedTheSelection_IsLeftAlone()
        {
            Assert.AreEqual("hello x", TextEditRules.ApplyToSelection("hello world", 6, 11, "hello x", 0, out _));
            Assert.AreEqual("", TextEditRules.ApplyToSelection("abc", 0, 3, "", 0, out _));
        }

        [Test]
        public void NoSelection_NothingToFix()
        {
            Assert.IsNull(TextEditRules.ApplyToSelection("abc", 3, 3, "ab", 0, out _));
            Assert.IsNull(TextEditRules.ApplyToSelection("abc", 0, 3, "abc", 0, out _));
            Assert.IsNull(TextEditRules.ApplyToSelection(null, 0, 0, "a", 0, out _));
        }

        [Test]
        public void Replace_OrdersAndClampsTheRange()
        {
            Assert.AreEqual("aXd", TextEditRules.Replace("abcd", 3, 1, "X", 0, out int caret));
            Assert.AreEqual(2, caret);
            Assert.AreEqual("abX", TextEditRules.Replace("ab", 5, 9, "X", 0, out caret));
            Assert.AreEqual("ab", TextEditRules.Replace("ab", 2, 2, "XYZ", 2, out caret), "full: nothing fits");
        }

        [Test]
        public void LongPress_SelectsTheWordUnderTheFinger()
        {
            TextEditRules.WordAt("Jay Swaminarayan", 6, out int start, out int end);
            Assert.AreEqual((4, 16), (start, end));
            TextEditRules.WordAt("Jay Swaminarayan", 0, out start, out end);
            Assert.AreEqual((0, 3), (start, end));
            TextEditRules.WordAt("", 0, out start, out end);
            Assert.AreEqual((0, 0), (start, end));
        }

        [Test]
        public void Paste_DropsLineBreaksAndTabs()
        {
            Assert.AreEqual("you@example.com", TextEditRules.CleanPaste("you@example.com\r\n"));
            Assert.AreEqual("ab", TextEditRules.CleanPaste("a\tb"));
            Assert.AreEqual("", TextEditRules.CleanPaste(null));
        }

        [Test]
        public void TextMenu_OwnsNothingBeforeItIsBuilt()
        {
            Assert.IsFalse(TextEditMenu.Owns(null));
            Assert.IsFalse(TextEditMenu.Owns(new Button()));
        }

        // ---- Keyboard: scroll as little as possible, so the title stays in view ----

        [Test]
        public void FieldAlreadyAboveTheKeyboard_DoesNotScroll()
        {
            Assert.AreEqual(0f, KeyboardAvoider.ScrollTarget(0f, top: 260f, bottom: 312f, visible: 450f, margin: 16f),
                "Change password's first field fits: the title stays where it is");
        }

        [Test]
        public void FieldUnderTheKeyboard_ScrollsJustEnough()
        {
            Assert.AreEqual(78f, KeyboardAvoider.ScrollTarget(0f, top: 460f, bottom: 512f, visible: 450f, margin: 16f));
        }

        [Test]
        public void FieldAboveTheView_ScrollsBackToIt()
        {
            Assert.AreEqual(84f, KeyboardAvoider.ScrollTarget(300f, top: 100f, bottom: 152f, visible: 450f, margin: 16f));
        }

        [Test]
        public void FieldTallerThanTheView_ShowsItsTop()
        {
            Assert.AreEqual(84f, KeyboardAvoider.ScrollTarget(0f, top: 100f, bottom: 700f, visible: 300f, margin: 16f));
        }

        [Test]
        public void KeyboardOpen_HidesDecorativeHeroArtOnly()
        {
            var uss = System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "_Project/UI/Styles/Theme.uss"));
            StringAssert.Contains("." + KeyboardAvoider.OpenClass + " .art--hero-small", uss);
        }

        // ---- Safe area: Android's navigation bar counts (Settings "Delete account" was behind it) ----

        [Test]
        public void SafeArea_NavigationBarMissingFromScreenSafeArea_IsAdded()
        {
            var screen = new Vector2(1080, 2400);
            var merged = SafeArea.Merge(new Rect(0, 0, 1080, 2310), screen, new SafeAreaInsets(0, 90, 0, 126));
            var insets = SafeArea.ComputeInsets(merged, screen, new Vector2(412, 915.5f));
            Assert.AreEqual(126f * 412f / 1080f, insets.Bottom, 0.01f, "the 3-button bar becomes bottom padding");
            Assert.AreEqual(90f * 412f / 1080f, insets.Top, 0.01f);
        }

        [Test]
        public void SafeArea_LargerInsetWins_EachEdge()
        {
            var screen = new Vector2(2400, 1080);
            var merged = SafeArea.Merge(new Rect(120, 0, 2280, 1080), screen, new SafeAreaInsets(0, 0, 130, 60));
            Assert.AreEqual(120f, merged.xMin, "the cutout from Screen.safeArea stays");
            Assert.AreEqual(2270f, merged.xMax, "the navigation bar on the right (landscape)");
            Assert.AreEqual(60f, merged.yMin);
        }

        [Test]
        public void SafeArea_NoBars_IsScreenSafeArea()
        {
            var safe = new Rect(0, 63, 1080, 2247);
            Assert.AreEqual(safe, SafeArea.Merge(safe, new Vector2(1080, 2400), default));
        }
    }
}
