using System.IO;
using NUnit.Framework;
using SatsangSpark.Localization;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Back arrow on every inner screen, client fix of 16 Nov 2026 ("My referral code" from Settings had none, so on a
    /// phone without a system Back the user was stuck): the ScreenManager gives every screen opened on top of another one
    /// the round "←" (own row, 44 dp, = Android Back); root and end screens opt out.
    /// </summary>
    public class BackArrowInnerScreens16NovTests
    {
        class TestScreen : AppScreen
        {
            readonly bool auto;
            public TestScreen(bool auto = true) { this.auto = auto; }
            protected override string UxmlPath => "none";
            protected override VisualElement CreateRoot() => new VisualElement();
            public override bool AutoBackArrow => auto;
        }

        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        ScreenManager screens;

        [SetUp]
        public void SetUp() => screens = new ScreenManager(new VisualElement(), null);

        [TearDown]
        public void TearDown() => Loc.Reset();

        static bool HasArrow(AppScreen s) => s.Root.Q<Button>(className: BackArrow.ArrowClass) != null;

        [Test]
        public void InnerScreens_GetTheArrow_RootsDoNot()
        {
            var root = new TestScreen();
            var inner = new TestScreen();
            screens.Push(root);
            screens.Push(inner);
            Assert.IsFalse(root.HasBackArrow, "the root screen: nothing to go back to");
            Assert.IsFalse(HasArrow(root));
            Assert.IsTrue(inner.HasBackArrow, "opened on top of another screen");
            Assert.IsTrue(HasArrow(inner));
            Assert.IsTrue(inner.Root.ClassListContains(BackArrow.ScreenClass), "its own row: the content starts below it");

            screens.Back();
            Assert.AreSame(root, screens.Current, "Back returns to the previous screen");
            Assert.IsFalse(HasArrow(root));

            var reset = new TestScreen();
            screens.ResetTo(reset);
            Assert.IsFalse(reset.HasBackArrow, "a new root after ResetTo");

            var replaced = new TestScreen();
            screens.Push(new TestScreen());
            screens.Replace(replaced);
            Assert.IsTrue(replaced.HasBackArrow, "replaced on top of the root: still an inner screen");
        }

        [Test]
        public void OptedOutScreens_NeverGetIt()
        {
            screens.Push(new TestScreen());
            var end = new TestScreen(auto: false);
            screens.Push(end);
            Assert.IsFalse(end.HasBackArrow);
            Assert.IsFalse(HasArrow(end));
        }

        [Test]
        public void ArrowOnce_EvenWhenShownAgain()
        {
            screens.Push(new TestScreen());
            var inner = new TestScreen();
            screens.Push(inner);
            screens.Push(new TestScreen());
            screens.Back();   // inner is shown again
            Assert.AreEqual(1, inner.Root.Query<Button>(className: BackArrow.ArrowClass).ToList().Count);
        }

        static readonly string[] RootsAndEndScreens =
        {
            "Home", "ParentHome", "Welcome", "Login", "ExploreHome", "Splash", "Farewell", "AgeGate", "Offline",
            "UpdateRequired", "Congratulations", "UiPreview",
        };

        [TestCaseSource(nameof(RootsAndEndScreens))]
        public void RootScreens_OptOut(string screen) =>
            StringAssert.Contains("public override bool AutoBackArrow => false;", Source($"Scripts/UI/Screens/{screen}Screen.cs"));

        static readonly string[] InnerScreens =
        {
            "MyReferral", "ContentLanguage", "Language", "CountryPicker", "ChangePassword", "Mode", "ParentalGate",
            "OpenSource", "LicenseText", "ParentPin", "ForgotPin", "EditChild", "DeleteChild", "DeleteAccount", "Settings",
            "ParentArea", "ChildProgress", "ExploreInfo", "ExploreSettings", "ComingSoon",
        };

        [TestCaseSource(nameof(InnerScreens))]
        public void InnerScreens_KeepTheAutomaticArrow(string screen) =>
            StringAssert.DoesNotContain("AutoBackArrow => false", Source($"Scripts/UI/Screens/{screen}Screen.cs"));

        [Test]
        public void ScreenManager_DecidesOnEveryShow_ArrowIsAndroidBack()
        {
            StringAssert.Contains("to.SetCanGoBack(stack.Count > 1 && Current == to);", Source("Scripts/UI/ScreenManager.cs"));
            var app = Source("Scripts/UI/AppScreen.cs");
            StringAssert.Contains("public virtual bool AutoBackArrow => true;", app);
            StringAssert.Contains("App.Screens.Back();", app, "the arrow does what Android Back does");
        }
    }
}
