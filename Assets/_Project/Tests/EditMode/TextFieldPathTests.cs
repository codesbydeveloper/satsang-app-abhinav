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
            var eye = password.Q<Button>(className: PasswordEye.ClassName);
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
            StringAssert.Contains("width: 26px;", rule);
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
