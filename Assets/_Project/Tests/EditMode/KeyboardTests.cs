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
