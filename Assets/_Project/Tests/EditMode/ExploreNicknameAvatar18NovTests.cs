using System.IO;
using System.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Client point 11 (18 Nov 2026): Explore setup asks the nickname and the avatar on ONE step: the field at the top
    /// (the chosen avatar large above it), the unchanged avatar grid below; Next needs a valid nickname and an avatar.
    /// Steps: nickname + avatar → path → Explore info (3); Back keeps every answer.
    /// </summary>
    public class ExploreNicknameAvatar18NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        [Test]
        public void OneStep_FieldFirst_GridBelow_NoSeparateAvatarStep()
        {
            var root = Resources.Load<VisualTreeAsset>("Screens/ExploreSetup").Instantiate();
            var step = root.Q("step-nickname");
            var order = step.Query<VisualElement>().ToList();
            int preview = order.IndexOf(step.Q("preview")), field = order.IndexOf(step.Q<TextField>("nickname"));
            int grid = order.IndexOf(step.Q("avatar-grid")), next = order.IndexOf(step.Q<Button>("next-button"));
            Assert.IsTrue(preview >= 0 && field > preview && grid > field && next > grid, "preview, field, grid, Next");
            Assert.IsNull(root.Q("step-avatar"), "no separate avatar step");
            Assert.IsNull(root.Q<Button>("avatar-next"));
            Assert.IsNull(root.Q<Button>("change-nickname"));
            Assert.IsNotNull(root.Q("step-path").Q<Label>("step-label-2"));
            Assert.IsNull(root.Q<Label>("step-label-3"));
            StringAssert.Contains("class=\"card profile-setup__avatars avatar-card\"", Source("UI/Resources/Screens/ExploreSetup.uxml"), "the grid exactly as before");
        }

        [Test]
        public void Next_NeedsNicknameAndAvatar()
        {
            Assert.IsTrue(ExploreSetupRules.ProfileDone(true, 3));
            Assert.IsFalse(ExploreSetupRules.ProfileDone(true, null), "an avatar is required");
            Assert.IsFalse(ExploreSetupRules.ProfileDone(false, 3));
            StringAssert.Contains("next.SetEnabled(ExploreSetupRules.ProfileDone(nickname.IsValid, avatars.Selected));",
                Source("Scripts/UI/Screens/ExploreSetupScreen.cs"));
        }

        [Test]
        public void ThreeSteps_BackKeepsAnswers_Keyboard()
        {
            Assert.AreEqual(3, SignupProgress.Count(SignupFlow.ExploreSetup));
            Assert.AreEqual(2, ExploreSetupScreen.Steps, "two steps on this screen; the info screen is the third");
            var code = Source("Scripts/UI/Screens/ExploreSetupScreen.cs");
            StringAssert.Contains("steps = new[] { Q<VisualElement>(\"step-nickname\"), Q<VisualElement>(\"step-path\") };", code);
            StringAssert.Contains("ShowStep(Step - 1);   // everything entered stays", code);
            StringAssert.Contains("nickname.Submit = AfterNickname;", code, "keyboard Next: on, or down to the avatars");
            StringAssert.Contains("scroll.ScrollTo(title)", code);
            StringAssert.Contains("KeyboardAvoider.Attach(scroll);", code, "the field stays visible above the keyboard");
            var uss = Source("UI/Resources/Screens/ProfileSetup.uss");
            StringAssert.Contains(".keyboard-open .explore-setup__preview", uss, "the large preview steps aside while typing");
            StringAssert.Contains("public override bool FestiveBackground => true;", code);
            var en = File.ReadAllText(Path.Combine(Project, "Localization/en.json"));
            StringAssert.DoesNotContain("explore.change_nickname", en, "the old step's link text is gone");
        }
    }
}
