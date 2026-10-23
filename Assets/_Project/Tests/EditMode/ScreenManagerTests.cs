using System.Threading.Tasks;
using NUnit.Framework;
using SatsangSpark.Localization;
using SatsangSpark.UI;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    public class ScreenManagerTests
    {
        class TestScreen : AppScreen
        {
            public int Creates, Shows, Hides, Destroys;
            public bool HandlesBack;

            protected override string UxmlPath => "none";
            protected override VisualElement CreateRoot() => new VisualElement();
            protected override void OnCreate() => Creates++;
            protected override void OnShow() => Shows++;
            protected override void OnHide() => Hides++;
            protected override void OnDestroy() => Destroys++;
            public override bool OnBack() => HandlesBack;
        }

        VisualElement layer;
        ScreenManager screens;

        // Without a panel, fades are immediate, so the tree can be checked right away.
        [SetUp]
        public void SetUp()
        {
            layer = new VisualElement();
            screens = new ScreenManager(layer, null);
        }

        [TearDown]
        public void TearDown() => Loc.Reset();

        [Test]
        public void Push_ShowsOneScreenAtATime_AndBackReturns()
        {
            var a = new TestScreen();
            var b = new TestScreen();
            screens.Push(a);
            screens.Push(b);

            Assert.AreSame(b, screens.Current);
            Assert.AreEqual(1, layer.childCount);
            Assert.AreSame(b.Root, layer[0]);
            Assert.AreEqual(1, a.Hides);
            Assert.AreEqual(0, a.Destroys, "screens under the top keep their state");

            Assert.IsTrue(screens.Back());
            Assert.AreSame(a, screens.Current);
            Assert.AreSame(a.Root, layer[0]);
            Assert.AreEqual(1, a.Creates, "a screen is built once");
            Assert.AreEqual(2, a.Shows);
            Assert.AreEqual(1, b.Destroys);
        }

        [Test]
        public void Back_OnRootScreen_ReturnsFalse()
        {
            screens.Push(new TestScreen());
            Assert.IsFalse(screens.Back());
            Assert.AreEqual(1, screens.Count);
        }

        [Test]
        public void Back_HandledByScreen_KeepsStack()
        {
            screens.Push(new TestScreen());
            var top = new TestScreen { HandlesBack = true };
            screens.Push(top);
            Assert.IsTrue(screens.Back());
            Assert.AreSame(top, screens.Current);
            Assert.AreEqual(2, screens.Count);
        }

        [Test]
        public void Replace_SwapsTop_WithoutKeepingIt()
        {
            var a = new TestScreen();
            var b = new TestScreen();
            var c = new TestScreen();
            screens.Push(a);
            screens.Push(b);
            screens.Replace(c);
            Assert.AreEqual(2, screens.Count);
            Assert.AreEqual(1, b.Destroys);
            Assert.IsTrue(screens.Back());
            Assert.AreSame(a, screens.Current);
        }

        [Test]
        public void ResetTo_ClearsStack_AndDestroysEveryOldScreen()
        {
            var a = new TestScreen();
            var b = new TestScreen();
            var root = new TestScreen();
            screens.Push(a);
            screens.Push(b);
            screens.ResetTo(root);

            Assert.AreEqual(1, screens.Count);
            Assert.AreSame(root, screens.Current);
            Assert.AreEqual(1, a.Destroys);
            Assert.AreEqual(1, b.Destroys);
            Assert.AreEqual(1, layer.childCount);
            Assert.IsFalse(screens.Back());
        }

        [Test]
        public void BackButton_OnRootScreen_NeverEmptiesStack_AndAsksToExit()
        {
            int prompts = 0, exits = 0;
            bool answer = false;
            screens.ConfirmExit = () => { prompts++; return Task.FromResult(answer); };
            screens.ExitApp = () => exits++;

            var root = new TestScreen();
            screens.Push(root);
            screens.Push(new TestScreen());
            screens.Push(new TestScreen());

            for (int i = 0; i < 6; i++)
            {
                screens.HandleBackButton();
                Assert.GreaterOrEqual(screens.Count, 1, "the back stack must never be empty");
            }

            Assert.AreEqual(1, screens.Count);
            Assert.AreSame(root, screens.Current);
            Assert.AreEqual(0, root.Destroys, "the root screen is never popped");
            Assert.AreSame(root.Root, layer[0]);
            Assert.AreEqual(4, prompts, "two presses went back, the other four asked to exit");
            Assert.AreEqual(0, exits, "Cancel keeps the app open");

            answer = true;
            screens.HandleBackButton();
            Assert.AreEqual(1, exits, "Exit leaves the app");
            Assert.AreEqual(1, screens.Count);
        }

        [Test]
        public void BackButton_WhileExitPromptOpen_DoesNotPromptAgain()
        {
            var pending = new TaskCompletionSource<bool>();
            int prompts = 0;
            screens.ConfirmExit = () => { prompts++; return pending.Task; };
            screens.Push(new TestScreen());

            screens.HandleBackButton();
            Assert.IsTrue(screens.IsExitPromptOpen);
            screens.HandleBackButton();
            Assert.AreEqual(1, prompts);

            pending.SetResult(false);
            Assert.IsFalse(screens.IsExitPromptOpen);
            Assert.AreEqual(1, screens.Count);
        }

        [Test]
        public void ScreenChanged_FiresForEveryNavigation()
        {
            int changes = 0;
            screens.ScreenChanged += _ => changes++;
            screens.Push(new TestScreen());
            screens.Push(new TestScreen());
            screens.Back();
            screens.ResetTo(new TestScreen());
            Assert.AreEqual(4, changes);
        }
    }
}
