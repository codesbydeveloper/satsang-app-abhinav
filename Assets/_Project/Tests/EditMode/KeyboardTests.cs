using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>CLAUDE.md "Keyboard": Back closes an open keyboard first, no mobile input box, focus only on screen.</summary>
    public class KeyboardTests
    {
        class TestScreen : AppScreen
        {
            protected override string UxmlPath => "none";
            protected override VisualElement CreateRoot() => new VisualElement();
        }

        [Test]
        public void BackButton_WithKeyboardOpen_OnlyClosesIt_ThenNavigates()
        {
            var screens = new ScreenManager(new VisualElement(), null);
            bool keyboardOpen = true;
            screens.CloseKeyboard = () =>
            {
                bool was = keyboardOpen;
                keyboardOpen = false;
                return was;
            };
            var first = new TestScreen();
            screens.Push(first);
            screens.Push(new TestScreen());

            screens.HandleBackButton();
            Assert.AreEqual(2, screens.Count, "the first Back only closes the keyboard");
            Assert.IsFalse(keyboardOpen);

            screens.HandleBackButton();
            Assert.AreEqual(1, screens.Count, "with the keyboard closed, Back goes back");
            Assert.AreSame(first, screens.Current);
        }

        [Test]
        public void BackButton_WithoutPanel_IsNotSwallowed()
        {
            var screens = new ScreenManager(new VisualElement(), null);   // default CloseKeyboard: nothing focused
            screens.Push(new TestScreen());
            screens.Push(new TestScreen());
            screens.HandleBackButton();
            Assert.AreEqual(1, screens.Count);
        }

        [Test]
        public void TextInput_IsTheFieldOrAnythingInsideIt()
        {
            var field = new TextField();
            var inner = field.Q(className: "unity-base-text-field__input") ?? field.Children().First();
            Assert.IsTrue(SoftKeyboard.IsTextInput(field));
            Assert.IsTrue(SoftKeyboard.IsTextInput(inner), "the password eye and the text input are inside the field");
            Assert.IsFalse(SoftKeyboard.IsTextInput(new Button()));
            Assert.IsFalse(SoftKeyboard.IsTextInput(null));
        }

        [Test]
        public void Decorations_HideUnitysMobileInputBox_OnEveryTextField()
        {
            var root = new VisualElement();
            var a = new TextField();
            var b = new TextField();
            var box = new VisualElement();
            box.Add(b);
            root.Add(a);
            root.Add(box);
            Decorations.Apply(root);
            Assert.IsTrue(a.textEdition.hideMobileInput);
            Assert.IsTrue(b.textEdition.hideMobileInput);
        }

        [Test]
        public void TextFields_AreCreatedOnlyThroughSoftKeyboard()
        {
            // Every TextField must go through SoftKeyboard.Configure (no Unity mobile input box, keyboard closes when the
            // field leaves). Fields made in code: SoftKeyboard.CreateField; UXML fields: Decorations (test below).
            var created = new Regex(@"new\s+(UnityEngine\.UIElements\.)?TextField\s*[({]|TextField\s+\w+\s*=\s*new\s*\(");
            var scripts = Path.Combine(Application.dataPath, "_Project/Scripts");
            foreach (var file in Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories))
            {
                var name = Path.GetFileName(file);
                if (name == "SoftKeyboard.cs") continue;
                foreach (var line in File.ReadAllLines(file))
                    Assert.IsFalse(created.IsMatch(line), $"{name}: create text fields with SoftKeyboard.CreateField: {line.Trim()}");
            }
        }

        [Test]
        public void EveryUxmlTextField_IsConfiguredWhenTheScreenIsBuilt()
        {
            // AppScreen.Create and AppShell run Decorations.Apply on every UXML they load.
            var trees = Resources.LoadAll<VisualTreeAsset>("");
            Assert.IsNotEmpty(trees);
            int fields = 0;
            foreach (var tree in trees)
            {
                var root = tree.Instantiate();
                Decorations.Apply(root);
                root.Query<TextField>().ForEach(f =>
                {
                    fields++;
                    Assert.IsTrue(f.ClassListContains(SoftKeyboard.ConfiguredClass), $"{tree.name}: TextField '{f.name}' not configured");
                    Assert.IsTrue(f.textEdition.hideMobileInput, $"{tree.name}: TextField '{f.name}' shows Unity's mobile input box");
                });
            }
            Assert.Greater(fields, 5, "the auth and profile screens have text fields");
        }

        [Test]
        public void SharedHelper_ConfiguresOnce_AndCatchesLateFields()
        {
            var made = SoftKeyboard.CreateField();
            Assert.IsTrue(made.textEdition.hideMobileInput);
            Assert.IsTrue(made.ClassListContains(SoftKeyboard.ConfiguredClass));
            SoftKeyboard.Configure(made);   // twice is harmless
            Assert.IsTrue(made.textEdition.hideMobileInput);

            // A field that reached the panel some other way: the shell guard configures it on its first tap / focus.
            var late = new TextField();   // (tests may; the app code may not)
            var inner = late.Q(className: "unity-base-text-field__input") ?? late.Children().First();
            SoftKeyboard.ConfigureOwnerOf(inner);
            Assert.IsTrue(late.textEdition.hideMobileInput);
            Assert.IsTrue(late.ClassListContains(SoftKeyboard.ConfiguredClass));

            var form = FormFieldHost(out var field);
            new FormField(form, "f", FieldKind.Password);
            Assert.IsTrue(field.ClassListContains(SoftKeyboard.ConfiguredClass), "FormField goes through the helper");
        }

        [Test]
        public void Close_IsSafeWithoutAKeyboard()
        {
            var root = new VisualElement();
            root.Add(SoftKeyboard.CreateField());
            Assert.DoesNotThrow(() => SoftKeyboard.CloseIn(root));
            Assert.DoesNotThrow(() => SoftKeyboard.Close(null));
            Assert.DoesNotThrow(() => SoftKeyboard.CloseIn(null));
        }

        static VisualElement FormFieldHost(out TextField field)
        {
            var root = new VisualElement();
            field = new TextField { name = "f" };   // raw: FormField itself must configure it
            root.Add(field);
            return root;
        }

        [Test]
        public void Focus_OnlyWhenTheFieldIsOnScreen()
        {
            var field = new TextField();
            Assert.IsFalse(SoftKeyboard.IsShown(field), "not on a panel");
            var hiddenStep = new VisualElement();
            hiddenStep.style.display = DisplayStyle.None;
            hiddenStep.Add(new TextField());
            Assert.IsFalse(SoftKeyboard.IsShown(hiddenStep[0]));
        }

        [Test]
        public void TextFields_AreFocusedOnlyThroughSoftKeyboard()
        {
            // A direct Focus() on a field can open the keyboard on a screen or step that is no longer shown.
            var direct = new Regex(@"\b(field|Field|\w+\.Field)\.Focus\(\)");
            var scripts = Path.Combine(Application.dataPath, "_Project/Scripts");
            foreach (var file in Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories))
            {
                var name = Path.GetFileName(file);
                if (name == "SoftKeyboard.cs" || file.Contains("DevTools")) continue;
                foreach (var line in File.ReadAllLines(file))
                    Assert.IsFalse(direct.IsMatch(line), $"{name}: use SoftKeyboard.FocusIfShown: {line.Trim()}");
            }
        }
    }
}
