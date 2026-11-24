using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Client, 21 Nov 2026 (backend Part 3A: PUT /profiles/{id}/student-status, migration 016): "Are you currently
    /// enrolled in Loyadham Online Classes?" in Sign Up (Just me, step 4 of 5) and Add child (step 3 of 4, child
    /// wording); answered later / changed in Settings (independent) and Edit child; a status chip there and on the
    /// parent-area child cards; verified / interest confirmed = read-only.
    /// </summary>
    public class StudentStatus21NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(Source($"Localization/{lang}.json")).Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        static void SetText(TextElement e, string key, params object[] args) => e.text = key;   // the key itself: what was set

        System.Action<string> realOpenUrl;

        [SetUp]
        public void SetUp() => realOpenUrl = StudentQuestionView.OpenUrl;

        [TearDown]
        public void TearDown()
        {
            StudentQuestionView.OpenUrl = realOpenUrl;
            Loc.Reset();
        }

        // ---- Step counts ----

        [Test]
        public void JustMe_FiveSteps_OnlineClassesIsStep4()
        {
            foreach (var flow in new[] { SignupFlow.JustMe, SignupFlow.JustMeFromExplore })
            {
                Assert.AreEqual(5, SignupProgress.Count(flow), flow.ToString());
                Assert.AreEqual(4, SignupProgress.Number(flow, SignupStep.Student));
                Assert.AreEqual(5, SignupProgress.Number(flow, SignupStep.Finish));
            }
            Assert.AreEqual(4, SignupProgress.Count(SignupFlow.Parent), "a parent has no profile of their own: no question");
            Assert.AreEqual(0, SignupProgress.Number(SignupFlow.Parent, SignupStep.Student));
            Assert.AreEqual(SetupStep.Student, ProfileSetupFlow.Next(SetupStep.Preferences));
            Assert.AreEqual(SetupStep.Finish, ProfileSetupFlow.Next(SetupStep.Preferences, parent: true));
        }

        [Test]
        public void AddChild_FourSteps_OnlineClassesIsStep3()
        {
            Assert.AreEqual(4, SignupProgress.Count(SignupFlow.AddChild));
            Assert.AreEqual(3, SignupProgress.Number(SignupFlow.AddChild, SignupStep.Student));
            Assert.AreEqual(4, AddChildScreen.Steps);
        }

        [Test]
        public void AboutYou_TotalFollowsTheAccountType()
        {
            var code = Source("Scripts/UI/Screens/AboutYouScreen.cs");
            StringAssert.Contains("type.Changed += t => ShowProgress(progress, 1, SignupProgress.Count(SignupFlowFor(t)));", code,
                "Step 1 of 5 (Just me) / of 4 (Parent)");
        }

        // ---- The answer ----

        [Test]
        public void Answer_Yes_IsComplete_PendingVerification()
        {
            var a = new StudentAnswer();
            Assert.IsFalse(a.IsComplete, "nothing chosen: Next disabled");
            a.SetEnrolled(true);
            Assert.IsTrue(a.IsComplete);
            Assert.IsTrue(a.ShowsVerifyNote);
            Assert.IsFalse(a.ShowsFollowUp, "the follow-up only after No");
            Assert.AreEqual(StudentStatus.PendingVerification, a.ResultStatus);
            var json = JObject.Parse(JsonConvert.SerializeObject(a.ToRequest(), new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore }));
            Assert.AreEqual(true, (bool)json["enrolled"]);
            Assert.IsNull(json["interested"], "not sent after Yes");
            Assert.IsNull(json["pin"]);
        }

        [TestCase(true, StudentStatus.Interested)]
        [TestCase(false, StudentStatus.NotEnrolled)]
        public void Answer_No_NeedsTheFollowUp(bool interested, string expected)
        {
            var a = new StudentAnswer();
            a.SetEnrolled(false);
            Assert.IsTrue(a.ShowsFollowUp);
            Assert.IsFalse(a.ShowsVerifyNote);
            Assert.IsFalse(a.IsComplete, "No alone is not a complete answer");
            Assert.IsNull(a.ToRequest());
            a.SetInterested(interested);
            Assert.IsTrue(a.IsComplete);
            Assert.AreEqual(expected, a.ResultStatus);
            var r = a.ToRequest();
            Assert.IsFalse(r.enrolled);
            Assert.AreEqual(interested, r.interested);
        }

        [Test]
        public void Answer_BackToYes_KeepsTheFollowUpForALaterNo()
        {
            var a = new StudentAnswer();
            a.SetEnrolled(false);
            a.SetInterested(true);
            a.SetEnrolled(true);
            Assert.AreEqual(StudentStatus.PendingVerification, a.ResultStatus);
            a.SetEnrolled(false);
            Assert.AreEqual(StudentStatus.Interested, a.ResultStatus, "never lost");
        }

        [TestCase(StudentStatus.NotAsked, null, null)]
        [TestCase(StudentStatus.PendingVerification, true, null)]
        [TestCase(StudentStatus.Verified, true, null)]
        [TestCase(StudentStatus.Interested, false, true)]
        [TestCase(StudentStatus.InterestConfirmed, false, true)]
        [TestCase(StudentStatus.NotEnrolled, false, false)]
        public void Answer_FromSavedStatus(string status, bool? enrolled, bool? interested)
        {
            var a = StudentAnswer.FromStatus(status);
            Assert.AreEqual(enrolled, a.Enrolled);
            Assert.AreEqual(interested, a.Interested);
            if (a.IsComplete && !StudentStatus.IsLocked(status)) Assert.IsTrue(a.Matches(status), "the same answer: nothing to save");
        }

        [Test]
        public void SetupAnswers_NextOnTheStudentStep_OnlyWithACompleteAnswer()
        {
            var answers = new SetupAnswers();
            answers.SetMode(UserSettings.Satsang);
            answers.SetLanguage(Loc.English);
            answers.SetCountry("IN");
            Assert.IsTrue(answers.CanContinue(SetupStep.Preferences));
            Assert.IsFalse(answers.CanContinue(SetupStep.Student));
            answers.Student.SetEnrolled(false);
            Assert.IsFalse(answers.CanContinue(SetupStep.Student), "No needs the follow-up");
            answers.Student.SetInterested(false);
            Assert.IsTrue(answers.CanContinue(SetupStep.Student));
            Assert.IsTrue(new SetupAnswers { Parent = true }.CanContinue(SetupStep.Student), "a parent never sees it");
        }

        // ---- The view: follow-up only after No, the form button, read-only ----

        static VisualElement Step(string screen, string step) =>
            Resources.Load<VisualTreeAsset>("Screens/" + screen).Instantiate().Q(step);

        static bool Shown(VisualElement e) => e.style.display != DisplayStyle.None;

        [TestCase("ProfileSetup", "step-student", StudentAudience.Self)]
        [TestCase("AddChild", "step-3", StudentAudience.Child)]
        [TestCase("StudentStatus", null, StudentAudience.Child)]
        public void View_FollowUpOnlyAfterNo_NoteOnlyAfterYes(string screen, string step, StudentAudience audience)
        {
            var scope = step == null ? Resources.Load<VisualTreeAsset>("Screens/" + screen).Instantiate() : Step(screen, step);
            Assert.IsNotNull(scope, screen);
            var view = new StudentQuestionView(scope, audience, new StudentRewards(10, 5), () => "https://example.org/form", SetText);
            var followUp = scope.Q("student-follow-up");
            var note = scope.Q("student-verify-note");
            Assert.IsFalse(Shown(followUp), "hidden at first");
            Assert.IsFalse(Shown(note));

            view.Answer.SetEnrolled(true);
            Assert.IsTrue(Shown(note), "Yes: the admin note with +10 Sparks");
            Assert.IsFalse(Shown(followUp));
            view.Answer.SetEnrolled(false);
            Assert.IsTrue(Shown(followUp), "No: the follow-up");
            Assert.IsFalse(Shown(note));
            Assert.IsTrue(scope.Q<Button>("student-no").ClassListContains(ChoiceGroup.SelectedClass), "the tapped card is ticked");
        }

        [Test]
        public void View_Wording_SelfAndChild()
        {
            var self = Step("ProfileSetup", "step-student");
            new StudentQuestionView(self, StudentAudience.Self, new StudentRewards(10, 5), null, SetText);
            Assert.AreEqual("student.self.title", self.Q<Label>("student-title").text);
            Assert.AreEqual("student.self.yes", self.Q<Label>("student-yes-text").text);
            Assert.AreEqual("student.self.follow_up", self.Q<Label>("student-follow-up-text").text);

            var child = Step("AddChild", "step-3");
            new StudentQuestionView(child, StudentAudience.Child, new StudentRewards(10, 5), null, SetText);
            Assert.AreEqual("student.child.title", child.Q<Label>("student-title").text);
            Assert.AreEqual("student.child.yes", child.Q<Label>("student-yes-text").text);
            Assert.AreEqual("student.child.follow_up", child.Q<Label>("student-follow-up-text").text);

            var en = LocFile("en");
            Assert.AreEqual("Are you currently enrolled in Loyadham Online Satsang Classes?", en["student.self.title"]);
            Assert.AreEqual("Is your child currently enrolled in Loyadham Online Satsang Classes?", en["student.child.title"]);
            Assert.AreEqual("Bals-Balikas or Kishor-Kishori Classes", en["student.subtitle"]);
            Assert.AreEqual("Yes, I'm a current student", en["student.self.yes"]);
            Assert.AreEqual("Yes, my child is a current student", en["student.child.yes"]);
            Assert.AreEqual("No", en["student.no"]);
            Assert.AreEqual("+{0} Sparks once verified.", en["student.self.verify_note"]);   // client, 24 Nov 2026
            Assert.AreEqual("Interested in joining our online Satsang classes?", en["student.self.follow_up"]);
            Assert.AreEqual("Would you be interested in enrolling your child in our online Satsang classes?", en["student.child.follow_up"]);
            Assert.AreEqual("Yes, I'm interested", en["student.interested"]);
            Assert.AreEqual("Not right now", en["student.not_now"]);
        }

        /// <summary>Client, 23 Nov 2026: "Loyadham Online Satsang Classes" everywhere (en). Gujarati (client review, 24 Nov 2026):
        /// "લોયાધામ ઓનલાઇન સત્સંગ સભા" (always "લોયાધામ"); no "ઓનલાઇન ક્લાસ" / "ઓનલાઇન સત્સંગ વર્ગો" is left.</summary>
        [Test]
        public void Name_IsLoyadhamOnlineSatsangClasses_EnAndGu()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            Assert.AreEqual("Loyadham Online Satsang Classes", en["student.row_title"]);
            Assert.AreEqual("લોયાધામ ઓનલાઇન સત્સંગ સભા", gu["student.row_title"]);
            foreach (var key in new[] { "student.self.title", "student.child.title", "student.celebrate_interest" })
            {
                StringAssert.Contains("Loyadham Online Satsang Classes", en[key], key);
                StringAssert.Contains("લોયાધામ ઓનલાઇન સત્સંગ સભા", gu[key], "gu: " + key);
            }
            foreach (var key in new[] { "student.self.follow_up", "student.child.follow_up" })
            {
                StringAssert.Contains("online Satsang classes", en[key], key);
                StringAssert.Contains("ઓનલાઇન સત્સંગ સભા", gu[key], "gu: " + key);
            }
            foreach (var pair in en)
                StringAssert.DoesNotContain("Online Classes", pair.Value, pair.Key);
            foreach (var pair in gu)
            {
                StringAssert.DoesNotContain("ઓનલાઇન ક્લાસ", pair.Value, pair.Key);
                StringAssert.DoesNotContain("સત્સંગ વર્ગો", pair.Value, pair.Key);
                StringAssert.DoesNotContain("લોયધામ", pair.Value, pair.Key);
            }
        }

        [Test]
        public void FormButton_OnlyAfterInterested_AndOnlyWithAUrl()
        {
            string url = null;
            var scope = Step("ProfileSetup", "step-student");
            var view = new StudentQuestionView(scope, StudentAudience.Self, new StudentRewards(10, 5), () => url, SetText);
            var form = scope.Q<Button>("student-form");
            view.Answer.SetEnrolled(false);
            view.Answer.SetInterested(true);
            Assert.IsFalse(Shown(form), "no form address (empty in /meta/config): no button");
            Assert.IsTrue(view.Answer.IsComplete, "the answer still counts without the form");

            url = "https://example.org/form";
            view.Refresh();
            Assert.IsTrue(Shown(form));
            view.Answer.SetInterested(false);
            Assert.IsFalse(Shown(form), "Not right now: no form");

            Assert.IsNull(StudentStatus.FormUrl(new AppConfig { studentInterestFormUrl = "" }));
            Assert.IsNull(StudentStatus.FormUrl(new AppConfig { studentInterestFormUrl = "   " }));
            Assert.IsNull(StudentStatus.FormUrl(new AppConfig { studentInterestFormUrl = "javascript:alert(1)" }), "web addresses only");
            Assert.IsNull(StudentStatus.FormUrl(null));
            Assert.AreEqual("https://forms.example.org/join", StudentStatus.FormUrl(new AppConfig { studentInterestFormUrl = " https://forms.example.org/join " }));
            StringAssert.Contains("public static Action<string> OpenUrl = Application.OpenURL;", Source("Scripts/UI/Profile/StudentQuestionView.cs"));
        }

        [Test]
        public void Locked_ReadOnly()
        {
            Assert.IsTrue(StudentStatus.IsLocked(StudentStatus.Verified));
            Assert.IsTrue(StudentStatus.IsLocked(StudentStatus.InterestConfirmed));
            foreach (var s in new[] { StudentStatus.NotAsked, StudentStatus.PendingVerification, StudentStatus.Interested, StudentStatus.NotEnrolled, null })
                Assert.IsFalse(StudentStatus.IsLocked(s), s ?? "null");

            var answer = StudentAnswer.FromStatus(StudentStatus.Verified);
            Assert.IsFalse(StudentStatusScreen.CanSave(answer, StudentStatus.Verified), "verified: no Save");
            answer.SetEnrolled(false);
            answer.SetInterested(true);
            Assert.IsFalse(StudentStatusScreen.CanSave(answer, StudentStatus.Verified), "not even a changed answer");
            Assert.IsTrue(StudentStatusScreen.CanSave(answer, StudentStatus.PendingVerification), "a change while pending");
            Assert.IsFalse(StudentStatusScreen.CanSave(StudentAnswer.FromStatus(StudentStatus.NotEnrolled), StudentStatus.NotEnrolled), "nothing changed");

            var scope = Resources.Load<VisualTreeAsset>("Screens/StudentStatus").Instantiate();
            var view = new StudentQuestionView(scope, StudentAudience.Self, new StudentRewards(10, 5), null, SetText, StudentAnswer.FromStatus(StudentStatus.Verified));
            view.SetReadOnly(true);
            foreach (var name in new[] { "student-yes", "student-no", "student-interested", "student-not-now" })
                Assert.IsFalse(scope.Q<Button>(name).enabledSelf, name + " cannot be changed");

            foreach (var file in new[] { "Scripts/UI/Screens/SettingsScreen.cs", "Scripts/UI/Screens/EditChildScreen.cs" })
            {
                var code = Source(file);
                StringAssert.Contains("StudentStatus.IsLocked(", code, file + ": a locked status opens nothing");
                StringAssert.Contains("new StudentStatusScreen(", code, file);
            }
        }

        // ---- Chips ----

        [TestCase(StudentStatus.NotAsked, "Not answered", "student-chip--neutral")]
        [TestCase(StudentStatus.PendingVerification, "Pending verification", "student-chip--waiting")]
        [TestCase(StudentStatus.Verified, "Verified student", "student-chip--done")]
        [TestCase(StudentStatus.Interested, "Interested", "student-chip--waiting")]
        [TestCase(StudentStatus.InterestConfirmed, "Interested – confirmed", "student-chip--done")]
        [TestCase(StudentStatus.NotEnrolled, "Not enrolled", "student-chip--neutral")]
        public void Chip_PerStatus(string status, string english, string modifier)
        {
            Assert.AreEqual(english, LocFile("en")[StudentStatus.ChipKey(status)]);
            Assert.IsFalse(string.IsNullOrWhiteSpace(LocFile("gu")[StudentStatus.ChipKey(status)]));
            var chip = StudentChip.Create(SetText, status);
            Assert.AreEqual(StudentStatus.ChipKey(status), chip.text);
            Assert.IsTrue(chip.ClassListContains(StudentChip.ClassName));
            Assert.IsTrue(chip.ClassListContains(modifier));
            StudentChip.Apply(chip, SetText, StudentStatus.NotAsked);
            if (modifier != "student-chip--neutral") Assert.IsFalse(chip.ClassListContains(modifier), "the old look is removed");
        }

        [Test]
        public void Chip_UnknownOrMissingStatus_IsNotAnswered()
        {
            Assert.AreEqual("student.status.not_asked", StudentStatus.ChipKey(null));
            Assert.AreEqual("student.status.not_asked", StudentStatus.ChipKey("something_new"));
        }

        [Test]
        public void Chips_InSettings_EditChild_AndTheParentArea()
        {
            StringAssert.Contains("StudentChip.Create(SetText, child.studentStatus)", Source("Scripts/UI/Screens/ParentAreaScreen.cs"));
            StringAssert.Contains("StudentChip.Apply(studentChip, SetText, status)", Source("Scripts/UI/Screens/SettingsScreen.cs"));
            StringAssert.Contains("StudentChip.Apply(studentChip, SetText, status)", Source("Scripts/UI/Screens/EditChildScreen.cs"));
            StringAssert.Contains("name=\"student-row\"", Source("UI/Resources/Screens/Settings.uxml"));
            StringAssert.Contains("name=\"student-row\"", Source("UI/Resources/Screens/EditChild.uxml"));
            Assert.IsTrue(SettingsAccess.ShowsStudentStatus(isParent: false), "independent: own profile in Settings");
            Assert.IsFalse(SettingsAccess.ShowsStudentStatus(isParent: true), "a parent: per child in Edit child");
        }

        // ---- Saving: after the profile exists, retry on errors, 409 refreshes ----

        [Test]
        public void Saving_AfterTheProfileIsCreated_ForThatProfileOnly()
        {
            StringAssert.Contains("await StudentStatusSaver.Save(App, profile.id, Answers.Student);", Source("Scripts/UI/Screens/ProfileSetupScreen.cs"));
            StringAssert.Contains("await StudentStatusSaver.Save(App, created.id, student.Answer);", Source("Scripts/UI/Screens/AddChildScreen.cs"));
            var auth = Source("Scripts/Networking/AuthService.cs");
            StringAssert.Contains("api.Put<ProfileResponse>($\"/profiles/{profileId}/student-status\", request)", auth);
            StringAssert.Contains("public Task<T> Put<T>(", Source("Scripts/Networking/ApiClient.cs"));
        }

        [Test]
        public void Saving_RetryOnlyForPassingProblems_LockedRefreshes()
        {
            Assert.IsTrue(StudentStatusSaver.IsRetryable(new ApiException(0, "NETWORK", "offline")));
            Assert.IsTrue(StudentStatusSaver.IsRetryable(new ApiException(500, "ERROR", "server")));
            Assert.IsTrue(StudentStatusSaver.IsRetryable(new ApiException(429, "RATE_LIMITED", "slow down")));
            Assert.IsFalse(StudentStatusSaver.IsRetryable(new ApiException(400, "VALIDATION_ERROR", "bad")));
            Assert.IsFalse(StudentStatusSaver.IsRetryable(new ApiException(409, StudentStatus.LockedCode, "locked")));
            var saver = Source("Scripts/UI/Profile/StudentStatusSaver.cs");
            StringAssert.Contains("catch (ApiException e) when (e.Code == StudentStatus.LockedCode)", saver);
            StringAssert.Contains("await app.Auth.RefreshProfiles();", saver, "409: the server's status is shown");
            StringAssert.Contains("Loc.Get(\"common.try_again\"), Loc.Get(\"student.later\")", saver);
        }

        [Test]
        public void StatusOf_ReadsTheCachedProfile()
        {
            var session = new AuthResponse { profiles = new List<ProfileView> { new ProfileView { id = 7, studentStatus = StudentStatus.Verified }, new ProfileView { id = 8 } } };
            Assert.AreEqual(StudentStatus.Verified, StudentStatusSaver.StatusOf(session, 7));
            Assert.AreEqual(StudentStatus.NotAsked, StudentStatusSaver.StatusOf(session, 8), "older server: null");
            Assert.AreEqual(StudentStatus.NotAsked, StudentStatusSaver.StatusOf(session, 99));
            Assert.AreEqual(StudentStatus.NotAsked, StudentStatusSaver.StatusOf(null, 7));
        }

        [Test]
        public void Config_SparksBadges_DefaultsUntilKnown()
        {
            var d = StudentRewards.From(null);
            Assert.AreEqual(10, d.Verified);
            Assert.AreEqual(5, d.InterestConfirmed);
            var c = StudentRewards.From(new AppConfig { studentSparks = new StudentSparks { verified = 12, interestConfirmed = 6 } });
            Assert.AreEqual(12, c.Verified);
            Assert.AreEqual(6, c.InterestConfirmed);
            var parsed = ApiClient.Deserialize<AppConfig>("{\"studentInterestFormUrl\":\"\",\"studentSparks\":{\"verified\":10,\"interestConfirmed\":5}}");
            Assert.AreEqual("", parsed.studentInterestFormUrl);
            Assert.AreEqual(5, parsed.studentSparks.interestConfirmed);
            Assert.AreEqual(StudentStatus.Interested, ApiClient.Deserialize<ProfileView>("{\"id\":1,\"studentStatus\":\"interested\"}").studentStatus);
        }

        // ---- Texts and style ----

        [Test]
        public void Texts_InBothLanguages_SamePlaceholders()
        {
            var en = LocFile("en");
            var gu = LocFile("gu");
            var keys = en.Keys.Where(k => k.StartsWith("student.")).ToList();
            Assert.GreaterOrEqual(keys.Count, 30);
            foreach (var k in keys)
            {
                Assert.IsTrue(gu.ContainsKey(k), "gu: " + k);
                Assert.IsFalse(string.IsNullOrWhiteSpace(gu[k]), "gu: " + k);
                Assert.AreEqual(en[k].Contains("{0}"), gu[k].Contains("{0}"), "placeholder: " + k);
            }
        }

        [Test]
        public void OptionCards_SelectedLikeThePathCards()
        {
            foreach (var screen in new[] { "ProfileSetup", "AddChild", "StudentStatus" })
            {
                var uxml = Source($"UI/Resources/Screens/{screen}.uxml");
                foreach (var name in new[] { "student-yes", "student-no", "student-interested", "student-not-now" })
                    StringAssert.Contains($"name=\"{name}\" class=\"choice-card choice-card--orange\"", uxml, $"{screen}: {name}");
                StringAssert.Contains("art art--spark chip__icon", uxml, screen + ": the Spark on the +Sparks badges");
            }
            var theme = Source("UI/Styles/Theme.uss");
            StringAssert.Contains(".unity-button.choice-card.choice-card--orange.choice-card--selected", theme);
            StringAssert.Contains(".choice-card--orange.choice-card--selected .choice-card__radio", theme);
            StringAssert.Contains("bool orange = navy || e.ClassListContains(OrangeChoiceClass);", Source("Scripts/UI/Art/Decorations.cs"), "orange glow");
            Assert.IsTrue(new ProfileSetupScreen().FestiveBackground, "the setup steps keep the festive background");
            Assert.IsTrue(new AddChildScreen().FestiveBackground);
        }
    }
}
