using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Phone test 29 Oct 2026 (Samsung): tapping a language card re-localized the screen and Continue became disabled
    /// although a card was ticked. Continue now comes from the stored answers (<see cref="SetupAnswers"/>), recomputed
    /// on the language-changed event and once more on the next frame. Since 3 Nov 2026 the language on Sign Up step 3
    /// ("Your Preferences") is the Content Language: a tap stores the answer and never switches the app language, and
    /// Continue must still follow the stored answers when the app language changes for another reason. These tests
    /// drive the same pieces the screen uses: real cards (ChoiceGroup + Buttons), the real Continue / Finish buttons
    /// (<see cref="ProfileSetupScreen.ApplyButtons"/>), the real app-language switch (UserSettings → Loc), and a
    /// re-localization that disturbs the UI the way a rebuild can.
    /// </summary>
    public class LanguageStepTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");

        /// <summary>Step 3 as the screen wires it (path + content language + country), without a panel.</summary>
        sealed class Step : IDisposable
        {
            public readonly SetupAnswers Answers = new SetupAnswers();
            public readonly ChoiceGroup Cards = new ChoiceGroup();
            public readonly ChoiceGroup Path = new ChoiceGroup();
            public readonly Button En = new Button(), Gu = new Button(), Sanatan = new Button(), Satsang = new Button();
            public readonly Button Continue = new Button(), Finish = new Button();
            public readonly UserSettings Settings = new UserSettings(new MemoryStore(), new NoAccount());
            public readonly List<Action> NextFrame = new List<Action>();
            public int Changes;

            public Step()
            {
                // ProfileSetupScreen.OnCreate: the username from step 2, the device country, the avatar later.
                Answers.AcceptUsername("radha_7");
                Answers.SetCountry("IN");
                Cards.Add(Loc.English, En);
                Cards.Add(Loc.Gujarati, Gu);
                Path.Add(UserSettings.Sanatan, Sanatan);
                Path.Add(UserSettings.Satsang, Satsang);
                Answers.SetLanguage(Loc.Language);
                Cards.Select(Answers.Language, notify: false);
                Cards.Changed += lang =>
                {
                    if (Answers.SetLanguage(lang)) Changes++;   // the content language only: the menus stay
                    Update();
                };
                Path.Changed += mode =>
                {
                    Answers.SetMode(mode);
                    Update();
                };
                Loc.LanguageChanged += OnLanguageChanged;
                Update();
            }

            void OnLanguageChanged()
            {
                Cards.Select(Answers.Language, notify: false);
                if (Answers.Mode != null) Path.Select(Answers.Mode, notify: false);
                Update();
                NextFrame.Add(Update);   // Root.schedule.Execute(UpdateState)
            }

            public void Update() => ProfileSetupScreen.ApplyButtons(Continue, Finish, Answers, usernameLiveOk: false);

            public void Tap(string lang) => Cards.Select(lang);   // a card's clicked handler

            public void RunNextFrame()
            {
                var pending = NextFrame.ToArray();
                NextFrame.Clear();
                foreach (var a in pending) a();
            }

            public bool ContinueEnabled => Continue.enabledSelf;

            public bool Ticked(string lang) => (lang == Loc.English ? En : Gu).ClassListContains(ChoiceGroup.SelectedClass);

            public void Dispose() => Loc.LanguageChanged -= OnLanguageChanged;
        }

        sealed class NoAccount : SatsangSpark.Networking.IAccountApi
        {
            public SatsangSpark.Networking.AuthResponse Current => null;
            public System.Threading.Tasks.Task<SatsangSpark.Networking.ProfileView> UpdateProfile(long id, SatsangSpark.Networking.ProfilePatch patch) =>
                System.Threading.Tasks.Task.FromResult<SatsangSpark.Networking.ProfileView>(null);
            public System.Threading.Tasks.Task<SatsangSpark.Networking.AccountView> UpdateAccount(SatsangSpark.Networking.AccountPatch patch) =>
                System.Threading.Tasks.Task.FromResult<SatsangSpark.Networking.AccountView>(null);
        }

        [SetUp]
        public void SetUp()
        {
            Loc.Reset();
            Loc.Load(Loc.English, File.ReadAllText(Path.Combine(Project, "Localization/en.json")));
            Loc.Load(Loc.Gujarati, File.ReadAllText(Path.Combine(Project, "Localization/gu.json")));
            Loc.SetLanguage(Loc.English);
        }

        [TearDown]
        public void TearDown() => Loc.Reset();

        [Test]
        public void ContentLanguagePreSelected_ContinueWaitsOnlyForThePath()
        {
            using var step = new Step();
            Assert.IsTrue(step.Ticked(Loc.English), "the app language is pre-selected");
            Assert.IsFalse(step.ContinueEnabled, "no path yet");
            step.Path.Select(UserSettings.Satsang);
            Assert.IsTrue(step.ContinueEnabled, "path + content language + country");
        }

        [Test]
        public void SelectGujarati_ThenEnglish_TheMenusStay_ContinueStaysEnabled()
        {
            using var step = new Step();
            step.Path.Select(UserSettings.Sanatan);
            // A rebuild that loses the button state (as on the phone): it runs after the screen's own handler.
            Action rebuild = () => { step.Continue.SetEnabled(false); step.Finish.SetEnabled(false); };
            Loc.LanguageChanged += rebuild;

            step.Tap(Loc.Gujarati);
            Assert.AreEqual(Loc.English, Loc.Language, "content language: the app language does not switch");
            step.Settings.SetLanguage(Loc.Gujarati);   // the app language changes for another reason: a full re-localization
            Assert.IsTrue(step.Ticked(Loc.Gujarati));
            step.RunNextFrame();   // after the re-localization has finished
            Assert.IsTrue(step.ContinueEnabled, "ગુજરાતી ticked → Continue enabled");

            step.Tap(Loc.English);
            Assert.AreEqual(Loc.Gujarati, Loc.Language, "the tap changes the content language only");
            step.Settings.SetLanguage(Loc.English);
            Assert.IsTrue(step.Ticked(Loc.English));
            step.RunNextFrame();
            Assert.IsTrue(step.ContinueEnabled, "English ticked → Continue enabled");

            Loc.LanguageChanged -= rebuild;
        }

        [Test]
        public void TappingTheSelectedCard_ChangesNothing()
        {
            using var step = new Step();
            step.Tap(Loc.Gujarati);
            Assert.AreEqual(1, step.Changes);
            step.Tap(Loc.Gujarati);
            step.Tap(Loc.Gujarati);
            Assert.AreEqual(1, step.Changes, "no second change");
            Assert.AreEqual(Loc.English, Loc.Language, "the menus stay in the app language");
            Assert.IsTrue(step.Ticked(Loc.Gujarati));
        }

        [Test]
        public void Finish_NeedsTheAvatar_AndAUsername()
        {
            using var step = new Step();
            step.Path.Select(UserSettings.Satsang);
            Assert.IsFalse(step.Finish.enabledSelf, "no avatar yet");
            step.Answers.SetAvatar(7);
            step.Update();
            Assert.IsTrue(step.Finish.enabledSelf, "the username from step 2 counts");
            Assert.IsTrue(step.Answers.ReadyToCreate, "Finish can create the profile → Congratulations");
            step.Answers.RejectUsername();   // POST /me/profile: taken a moment ago → the Finish step asks again
            step.Update();
            Assert.IsFalse(step.Finish.enabledSelf);
            ProfileSetupScreen.ApplyButtons(step.Continue, step.Finish, step.Answers, usernameLiveOk: true);
            Assert.IsTrue(step.Finish.enabledSelf, "a new available name typed on the Finish step");
            Assert.IsTrue(step.ContinueEnabled, "step 3 does not depend on the username");
        }

        [Test]
        public void FromExplore_ThePathAndAvatarAreTheAnswers()
        {
            var answers = new SetupAnswers { FromExplore = true };
            answers.AcceptUsername("radha_7");
            answers.SetCountry("IN");
            answers.SetLanguage("gu");
            answers.SetAvatar(5);
            answers.SetMode(ProfileSetupScreen.ExploreSetupPath(new ExploreHandover { Mode = "sanatan" }));
            Assert.IsTrue(answers.CanContinue(SetupStep.Preferences));
            Assert.IsTrue(answers.CanContinue(SetupStep.Finish));
            Assert.AreEqual("sanatan", answers.Mode);
            Assert.AreEqual(UserSettings.Satsang, ProfileSetupScreen.ExploreSetupPath(new ExploreHandover()), "none recorded: Satsang");
        }

        [Test]
        public void Parent_StepsThreeAndFour_AlwaysOpen()
        {
            var answers = new SetupAnswers { Parent = true };
            Assert.IsTrue(answers.CanContinue(SetupStep.Preferences), "the app language is always set");
            Assert.IsTrue(answers.CanContinue(SetupStep.Finish), "the referral code is optional");
            Assert.IsFalse(answers.ReadyToCreate, "a parent has no profile of their own");
        }

        [Test]
        public void OtherLanguagePickers_StoreTheChoice_AndRecomputeOnTheNextFrame()
        {
            var language = File.ReadAllText(Path.Combine(Project, "Scripts/UI/Screens/LanguageScreen.cs"));
            StringAssert.Contains("chosen = lang;", language, "Settings language: stored on the tap");
            StringAssert.Contains("continueButton.SetEnabled(chosen != null)", language, "a ticked card always means Continue");
            StringAssert.Contains("Root.schedule.Execute(UpdateContinue)", language);
            var child = File.ReadAllText(Path.Combine(Project, "Scripts/UI/Screens/AddChildScreen.cs"));
            StringAssert.Contains("childLanguage = lang;", child, "Add child: stored on the tap");
            StringAssert.Contains("next2.SetEnabled(PreferencesDone)", child, "step 2 of 3 since 3 Nov 2026");
            StringAssert.Contains("childLanguage != null && path.Selected != null", child);
            StringAssert.Contains("Root.schedule.Execute(UpdateState)", child);
            StringAssert.Contains("Root.schedule.Execute(UpdateState)", File.ReadAllText(Path.Combine(Project, "Scripts/UI/Screens/ExploreSetupScreen.cs")));
            var setup = File.ReadAllText(Path.Combine(Project, "Scripts/UI/Screens/ProfileSetupScreen.cs"));
            StringAssert.Contains("Root.schedule.Execute(UpdateState)", setup);
            StringAssert.DoesNotContain("App.Settings.SetLanguage(lang)", setup.Substring(0, setup.IndexOf("appLanguage.Changed")),
                "the content language never switches the app; only a parent's app-language cards do");
            StringAssert.Contains("if (notify && changed) Changed?.Invoke(value)", File.ReadAllText(Path.Combine(Project, "Scripts/UI/ChoiceGroup.cs")));
        }
    }
}
