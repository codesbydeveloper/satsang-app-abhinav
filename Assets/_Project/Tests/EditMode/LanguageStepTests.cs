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
    /// Phone test 29 Oct 2026 (Samsung): on Profile setup's "Language preference" step, tapping a card switched the
    /// app language and Continue became disabled although a card was ticked. Continue now comes from the stored
    /// answers (<see cref="SetupAnswers"/>), recomputed on the language-changed event and once more on the next
    /// frame. These tests drive the same pieces the screen uses: real cards (ChoiceGroup + Buttons), real Continue
    /// Buttons (<see cref="ProfileSetupScreen.ApplyContinue"/>), the real language switch (UserSettings → Loc), and a
    /// re-localization that disturbs the UI the way a rebuild can.
    /// Since 3 Nov 2026 the step is the Content Language: a tap stores the answer and never switches the app language;
    /// Continue must still follow the stored answer when the app language changes for another reason.
    /// </summary>
    public class LanguageStepTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");

        /// <summary>The Language step as the screen wires it, without a panel.</summary>
        sealed class Step : IDisposable
        {
            public readonly SetupAnswers Answers = new SetupAnswers();
            public readonly ChoiceGroup Cards = new ChoiceGroup();
            public readonly Button En = new Button(), Gu = new Button();
            public readonly Dictionary<SetupStep, Button> Continue = new Dictionary<SetupStep, Button>();
            public readonly UserSettings Settings = new UserSettings(new MemoryStore(), new NoAccount());
            public readonly List<Action> NextFrame = new List<Action>();
            public bool UsernameLiveOk = true;   // the hidden step-1 field: irrelevant for steps 2–4
            public int Switches;

            public Step()
            {
                foreach (var s in ProfileSetupFlow.Order) Continue[s] = new Button();
                // Steps 1–3 answered and left (as Next() stores them).
                Answers.AcceptUsername("radha_7");
                Answers.SetCountry("IN");
                Answers.SetAvatar(7);
                // ProfileSetupScreen.OnCreate
                Cards.Add(Loc.English, En);
                Cards.Add(Loc.Gujarati, Gu);
                Answers.SetLanguage(Loc.Language);
                Cards.Select(Answers.Language, notify: false);
                Cards.Changed += lang =>
                {
                    if (Answers.SetLanguage(lang)) Switches++;   // the content language only: the menus stay
                    Update();
                };
                Loc.LanguageChanged += OnLanguageChanged;
                Update();
            }

            void OnLanguageChanged()
            {
                Cards.Select(Answers.Language, notify: false);
                Update();
                NextFrame.Add(Update);   // Root.schedule.Execute(UpdateState)
            }

            public void Update() => ProfileSetupScreen.ApplyContinue(Continue, Answers, UsernameLiveOk);

            public void Tap(string lang) => Cards.Select(lang);   // a card's clicked handler

            public void RunNextFrame()
            {
                var pending = NextFrame.ToArray();
                NextFrame.Clear();
                foreach (var a in pending) a();
            }

            public bool LanguageContinue => Continue[SetupStep.Language].enabledSelf;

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
        public void PreSelected_ContinueEnabledAtOnce()
        {
            using var step = new Step();
            Assert.IsTrue(step.Ticked(Loc.English));
            Assert.IsTrue(step.LanguageContinue, "English pre-selected: Continue enabled before any tap");
        }

        [Test]
        public void SelectGujarati_Switch_ThenEnglish_Switch_ContinueStaysEnabled()
        {
            using var step = new Step();
            // A rebuild that loses the button state (as on the phone): it runs after the screen's own handler.
            Action rebuild = () => { foreach (var b in step.Continue.Values) b.SetEnabled(false); };
            Loc.LanguageChanged += rebuild;

            step.Tap(Loc.Gujarati);
            Assert.AreEqual(Loc.English, Loc.Language, "content language: the app language does not switch");
            step.Settings.SetLanguage(Loc.Gujarati);   // the app language changes for another reason: a full re-localization
            Assert.IsTrue(step.Ticked(Loc.Gujarati));
            step.RunNextFrame();   // after the re-localization has finished
            Assert.IsTrue(step.LanguageContinue, "ગુજરાતી ticked → Continue enabled");

            step.Tap(Loc.English);
            Assert.AreEqual(Loc.Gujarati, Loc.Language, "the tap changes the content language only");
            step.Settings.SetLanguage(Loc.English);
            Assert.IsTrue(step.Ticked(Loc.English));
            step.RunNextFrame();
            Assert.IsTrue(step.LanguageContinue, "English ticked → Continue enabled");

            Loc.LanguageChanged -= rebuild;
        }

        [Test]
        public void ContinueDoesNotDependOnTheHiddenUsernameField()
        {
            using var step = new Step();
            step.UsernameLiveOk = false;   // the hidden field re-checking itself during the switch
            step.Tap(Loc.Gujarati);
            step.RunNextFrame();
            Assert.IsTrue(step.LanguageContinue, "steps 2–4 use the name accepted on step 1");
            Assert.IsTrue(step.Continue[SetupStep.Country].enabledSelf);
            Assert.IsTrue(step.Continue[SetupStep.Avatar].enabledSelf);
            Assert.IsFalse(step.Continue[SetupStep.Username].enabledSelf, "step 1 itself still follows the live check");
        }

        [Test]
        public void TappingTheSelectedCard_ChangesNothing()
        {
            using var step = new Step();
            step.Tap(Loc.Gujarati);
            Assert.AreEqual(1, step.Switches);
            step.Tap(Loc.Gujarati);
            step.Tap(Loc.Gujarati);
            Assert.AreEqual(1, step.Switches, "no second change");
            Assert.AreEqual(Loc.English, Loc.Language, "the menus stay in the app language");
            Assert.IsTrue(step.Ticked(Loc.Gujarati));
            Assert.IsTrue(step.LanguageContinue);
        }

        [Test]
        public void BackAndForward_AfterASwitch_ContinueStaysEnabled()
        {
            using var step = new Step();
            step.Tap(Loc.Gujarati);
            step.RunNextFrame();
            // Back 4 → 3 → 2 and forward again: each step is recomputed when shown (ShowStep / fade-in / OnShow).
            foreach (var shown in new[] { SetupStep.Avatar, SetupStep.Country, SetupStep.Avatar, SetupStep.Language })
            {
                step.Update();
                Assert.IsTrue(step.Continue[shown].enabledSelf, $"{shown} after Back/forward");
            }
            Assert.IsTrue(step.Ticked(Loc.Gujarati), "the stored answer is shown again");
            Assert.AreEqual(Loc.Gujarati, step.Answers.Language);
            Assert.IsTrue(step.Answers.ReadyToCreate, "the Path screen can create the profile → Congratulations");
        }

        [Test]
        public void RefusedUsername_DisablesLaterSteps_UntilStepOneIsLeftAgain()
        {
            using var step = new Step();
            step.Answers.RejectUsername();   // POST /me/profile: taken a moment ago → back to step 1
            step.Update();
            Assert.IsFalse(step.LanguageContinue);
            step.Answers.AcceptUsername("radha_8");
            step.Update();
            Assert.IsTrue(step.LanguageContinue);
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
            StringAssert.Contains("next5.SetEnabled(childLanguage != null)", child);
            StringAssert.Contains("Root.schedule.Execute(UpdateState)", child);
            StringAssert.Contains("Root.schedule.Execute(UpdateState)", File.ReadAllText(Path.Combine(Project, "Scripts/UI/Screens/ExploreSetupScreen.cs")));
            var setup = File.ReadAllText(Path.Combine(Project, "Scripts/UI/Screens/ProfileSetupScreen.cs"));
            StringAssert.Contains("Root.schedule.Execute(UpdateState)", setup);
            StringAssert.Contains("if (notify && changed) Changed?.Invoke(value)", File.ReadAllText(Path.Combine(Project, "Scripts/UI/ChoiceGroup.cs")));
        }
    }
}
