using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Text-field phone test, 30 Oct 2026 (Samsung Keyboard): every field edits exactly like the Explore nickname
    /// (which works): same set-up, same selection rules, password fields included; the eye; centred text.
    /// </summary>
    public class TextFieldPathTests
    {
        static string Theme => File.ReadAllText(Path.Combine(Application.dataPath, "_Project/UI/Styles/Theme.uss"));

        static TextField Make(FieldKind kind)
        {
            var root = new VisualElement();
            root.Add(new TextField { name = "f" });
            return new FormField(root, "f", kind).Field;
        }

        /// <summary>The editing set-up a field ends up with (the nickname is FieldKind.Text).</summary>
        static string PathOf(TextField f) =>
            $"{f.ClassListContains(TextEditing.AttachedClass)}|{f.ClassListContains(SoftKeyboard.ConfiguredClass)}|" +
            $"{f.textEdition.hideMobileInput}|{f.textEdition.hidePlaceholderOnFocus}|" +
            $"{f.textSelection.selectAllOnFocus}|{f.textSelection.selectAllOnMouseUp}|{f.textSelection.doubleClickSelectsWord}";

        [Test]
        public void EveryFieldKind_UsesTheNicknameEditingPath()
        {
            var nickname = PathOf(Make(FieldKind.Text));
            Assert.AreEqual("True|True|True|True|False|False|True", nickname);
            foreach (FieldKind kind in Enum.GetValues(typeof(FieldKind)))
                Assert.AreEqual(nickname, PathOf(Make(kind)), $"{kind}: email, password, number and phone fields edit like the nickname");
            Assert.AreEqual(nickname, PathOf(SoftKeyboard.CreateField()), "fields made in code (code boxes, PIN)");
        }

        [Test]
        public void EveryUxmlField_UsesTheNicknameEditingPath()
        {
            var nickname = PathOf(Make(FieldKind.Text));
            int fields = 0;
            foreach (var tree in Resources.LoadAll<VisualTreeAsset>(""))
            {
                var root = tree.Instantiate();
                Decorations.Apply(root);   // as AppScreen / AppShell do
                root.Query<TextField>().ForEach(f =>
                {
                    fields++;
                    Assert.AreEqual(nickname, PathOf(f), $"{tree.name}: '{f.name}'");
                });
            }
            Assert.Greater(fields, 20, "Login, Register, Change password, Delete account, Forgot password / PIN, gate, username, Add child …");
        }

        [Test]
        public void PasswordField_KeepsTheSamePath_WithTheEye()
        {
            var password = Make(FieldKind.Password);
            Assert.AreEqual(PathOf(Make(FieldKind.Text)), PathOf(password), "the eye wrapper changes nothing about editing");
            var eye = password.Q(className: PasswordEye.ClassName);
            Assert.IsNotNull(eye, "every password field has the eye");
            Assert.IsNotNull(eye.Q(className: "art--eye"));
            Assert.IsNotNull(eye.Q(className: "art--eye-off"));
        }

        // ---- Backspace on a selection: the cases Samsung Keyboard produces ----

        [Test]
        public void WholeTextSelected_BackspaceAtTheKeyboardsCursor_ClearsTheSelection()
        {
            // Email / password: "Radha" selected, the keyboard deletes the last letter. Without the key this is
            // indistinguishable from "replaced by Radh"; with the Backspace key it is a deletion.
            Assert.AreEqual("", TextEditRules.FixKeyboardEdit("Radha", 0, 5, "Radh", true, true, 0, out int caret));
            Assert.AreEqual(0, caret);
            Assert.AreEqual("ab@x.org", TextEditRules.FixKeyboardEdit("ab@x.org-old", 8, 12, "ab@x.org-ol", true, true, 0, out _));
        }

        [Test]
        public void TypingOverASelection_IsNeverTakenForADeletion()
        {
            // Select all + type "R" (a new password starting with the same letter): stays "R".
            Assert.IsNull(TextEditRules.FixKeyboardEdit("Radha", 0, 5, "R", true, false, 0, out _));
            Assert.AreEqual("y", TextEditRules.FixKeyboardEdit("Radha", 0, 5, "Radhay", false, true, 0, out _),
                "a longer text is never a deletion, even right after a delete key");
        }

        [Test]
        public void DeleteKeyThatAlreadyDeletedTheSelection_IsLeftAlone()
        {
            Assert.IsNull(TextEditRules.FixKeyboardEdit("abcdef", 2, 5, "abf", true, true, 0, out _));
        }

        [Test]
        public void DeleteKeys_AreRecognised_FromKeysAndText()
        {
            Assert.IsTrue(DeleteKeys.IsDelete(KeyCode.Backspace, '\0'));
            Assert.IsTrue(DeleteKeys.IsDelete(KeyCode.Delete, '\0'));
            Assert.IsTrue(DeleteKeys.IsDelete(KeyCode.None, '\b'));
            Assert.IsFalse(DeleteKeys.IsDelete(KeyCode.A, 'a'));
        }

        [Test]
        public void EachDeleteKey_ActsOncePerField()
        {
            DeleteKeys.Mark();
            int fieldA = -1, fieldB = -1;
            Assert.IsTrue(DeleteKeys.Take(ref fieldA));
            Assert.IsFalse(DeleteKeys.Take(ref fieldA), "the same press never deletes twice");
            Assert.IsTrue(DeleteKeys.Take(ref fieldB), "another field has its own record");
        }

        // ---- 2. Password fields: eye always visible, never Copy (also when shown) ----

        [Test]
        public void ShownPassword_IsStillAPasswordField_NoCopy()
        {
            var password = Make(FieldKind.Password);
            password.textEdition.isPassword = false;   // what the eye does
            Assert.IsTrue(TextEditing.IsPassword(password));
            Assert.IsFalse(TextEditing.IsPassword(Make(FieldKind.Email)));
            var menu = File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Scripts/UI/TextEditing.cs"));
            StringAssert.DoesNotContain("!owner.textEdition.isPassword", menu, "the Copy check must use TextEditing.IsPassword");
        }

        [Test]
        public void EyeIcon_IsNeverFaded()
        {
            var rule = Regex.Match(Theme, @"\.input__eye-icon \{([^}]*)\}").Groups[1].Value;
            StringAssert.DoesNotContain("opacity", rule);
            StringAssert.Contains("width: 24px;", rule);
            var area = Regex.Match(Theme, @"\n\.input__eye \{([^}]*)\}").Groups[1].Value;
            StringAssert.Contains("width: 44px;", area, "44 dp tap area");
        }

        [Test]
        public void Eye_IsOutsideUnitysInputElement()
        {
            // Phone test 28 Oct 2026: inside the input it was tappable but never drawn (clipped to the content box),
            // and Unity clears that element's children when it rebuilds the single-line text.
            var password = Make(FieldKind.Password);
            var eye = password.Q(className: PasswordEye.ClassName);
            Assert.AreSame(password, eye.parent);
            Assert.IsNull(password.Q(className: "unity-base-text-field__input").Q(className: PasswordEye.ClassName));
            Assert.IsTrue(SoftKeyboard.IsTextInput(eye), "a tap on the eye is not a tap outside the field");
        }

        [Test]
        public void EyeToggle_SwitchesIconsAndText_StaysAPasswordField()
        {
            var password = Make(FieldKind.Password);
            password.value = "Radha108";
            var eye = password.Q(className: PasswordEye.ClassName);
            var show = eye.Q(className: "art--eye");
            var hide = eye.Q(className: "art--eye-off");
            Assert.IsFalse(IsHidden(show), "hidden: the eye");
            Assert.IsTrue(IsHidden(hide));
            AssertDisplayNeverSet(show, hide);

            PasswordEye.Toggle(password);
            Assert.IsFalse(password.textEdition.isPassword, "shown as plain text");
            Assert.IsTrue(IsHidden(show));
            Assert.IsFalse(IsHidden(hide), "shown: the eye with a slash");
            AssertDisplayNeverSet(show, hide);
            Assert.IsTrue(TextEditing.IsPassword(password), "still no Copy");
            Assert.AreEqual((8, 8), TextEditing.Selection(password), "cursor at the end");

            PasswordEye.Toggle(password);
            Assert.IsTrue(password.textEdition.isPassword);
            Assert.IsFalse(IsHidden(show));
            AssertDisplayNeverSet(show, hide);
        }

        /// <summary>
        /// A toggle never changes display (that re-lays out the icon: a blink). Inline style keyword Null = nothing set;
        /// Undefined would mean an explicit value (e.g. display = Flex) was set, which is what this guards against.
        /// </summary>
        static void AssertDisplayNeverSet(params VisualElement[] icons)
        {
            foreach (var icon in icons)
                Assert.AreEqual(StyleKeyword.Null, icon.style.display.keyword, $"{string.Join(" ", icon.GetClasses())}: a toggle never sets display (no re-layout: no blink)");
        }

        static bool IsHidden(VisualElement e) => e.style.visibility.keyword != StyleKeyword.Null && e.style.visibility.value == Visibility.Hidden;

        [Test]
        public void EyeTap_TogglesOncePerTap()
        {
            long last = long.MinValue;
            Assert.IsTrue(PasswordEye.AcceptTap(ref last, 1000), "first tap");
            Assert.IsFalse(PasswordEye.AcceptTap(ref last, 1000), "the same tap from a second pointer stream");
            Assert.IsFalse(PasswordEye.AcceptTap(ref last, 1000 + PasswordEye.RepeatGuardMs - 1));
            Assert.IsTrue(PasswordEye.AcceptTap(ref last, 1000 + PasswordEye.RepeatGuardMs), "the next real tap");
            Assert.IsTrue(PasswordEye.AcceptTap(ref last, 1000 + 3 * PasswordEye.RepeatGuardMs));
        }

        [Test]
        public void EyeColour_FollowsTheField()
        {
            Assert.AreEqual(AnimationConfig.TextSecondary, PlaceholderArt.EyeColor(false), "navy-grey on light fields");
            Assert.AreEqual(AnimationConfig.OnNavySecondary, PlaceholderArt.EyeColor(true), "light on navy fields");
            Assert.GreaterOrEqual(PasswordEye.RepeatGuardMs, 200, "one tap never toggles twice");
        }

        // ---- 3. Text and cursor centred; Paste only on a long press ----

        [Test]
        public void SingleLineFields_CentreTextAndCursorVertically()
        {
            var theme = Theme;
            var box = Regex.Match(theme, @"\.input\.unity-base-text-field \.unity-base-text-field__input \{\s*flex-direction: row;\s*align-items: center;");
            Assert.IsTrue(box.Success, "the input box centres its text element");
            var text = Regex.Match(theme, @"\.input\.unity-base-text-field \.unity-text-element--inner-input-field-component \{([^}]*)\}").Groups[1].Value;
            StringAssert.Contains("align-self: center;", text, "one line high, centred (an empty field's cursor is not at the top)");
            StringAssert.Contains("-unity-text-align: middle-left;", text);
        }

        [Test]
        public void LongPressBubble_NeedsTheFingerStillDown()
        {
            var code = File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Scripts/UI/TextEditing.cs"));
            StringAssert.Contains("RegisterCallback<PointerCancelEvent>", code, "a lost release ends the press");
            StringAssert.Contains("!PointerStillPressed()", code, "a simple tap never opens the Paste bubble");
        }
    }
}
