using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Networking;
using SatsangSpark.UI;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>Part 7: Parent PIN flow, switching rules, parent routing, parent-area lock, daily-time queue, no PIN/DOB logs.</summary>
    public class ParentTests
    {
        static void Wait(Task task) => task.GetAwaiter().GetResult();

        // ---- PIN entry ----

        [Test]
        public void PinDraft_TakesFourDigits_Backspace_IgnoresOthers()
        {
            var d = new PinDraft();
            Assert.IsFalse(d.Add('1'));
            Assert.IsFalse(d.Add('x'));
            Assert.IsFalse(d.Add('2'));
            d.Backspace();
            Assert.AreEqual("1", d.Value);
            Assert.IsFalse(d.Add('2'));
            Assert.IsFalse(d.Add('3'));
            Assert.IsTrue(d.Add('4'), "the 4th digit completes the PIN");
            Assert.IsFalse(d.Add('5'));
            Assert.AreEqual("1234", d.Value);
            d.Clear();
            Assert.AreEqual(0, d.Count);
            Assert.IsTrue(PinDraft.IsValid("0007"));
            Assert.IsFalse(PinDraft.IsValid("123"));
            Assert.IsFalse(PinDraft.IsValid("12a4"));
        }

        [Test]
        public void SetPin_EnterThenConfirm_MismatchStartsAgain()
        {
            var flow = PinFlow.Create();
            Assert.AreEqual(PinStage.New, flow.Stage);
            Assert.AreEqual(PinStep.Next, flow.Submit("2468"));
            Assert.AreEqual(PinStage.Confirm, flow.Stage);
            Assert.AreEqual(PinStep.Mismatch, flow.Submit("2469"));
            Assert.AreEqual(PinStage.New, flow.Stage, "a different confirm goes back to choosing");
            Assert.IsNull(flow.NewPin);
            flow.Submit("1357");
            Assert.AreEqual(PinStep.Done, flow.Submit("1357"));
            Assert.AreEqual("1357", flow.NewPin);
            Assert.AreEqual("pin.title_new", PinFlow.Create().TitleKey("pin.title_ask"));
        }

        [Test]
        public void ChangePin_CurrentThenNewThenConfirm_WrongCurrentAsksAgain()
        {
            var flow = PinFlow.Change();
            Assert.AreEqual(PinStage.Current, flow.Stage);
            Assert.AreEqual("pin.title_current", flow.TitleKey("pin.title_ask"));
            flow.Submit("1111");
            Assert.AreEqual(PinStage.New, flow.Stage);
            flow.Submit("2222");
            Assert.AreEqual(PinStep.Done, flow.Submit("2222"));
            Assert.AreEqual("1111", flow.CurrentPin);
            Assert.AreEqual("2222", flow.NewPin);
            flow.RestartAtCurrent();   // the server said the current PIN was wrong
            Assert.AreEqual(PinStage.Current, flow.Stage);
        }

        [Test]
        public void AskPin_IsOneStep()
        {
            var flow = PinFlow.Ask();
            Assert.AreEqual(PinStep.Done, flow.Submit("4321"));
            Assert.AreEqual("4321", flow.CurrentPin);
            Assert.AreEqual(PinStep.Done, flow.Submit("1234"), "another try after a wrong PIN");
            Assert.AreEqual("pin.title_switch", flow.TitleKey("pin.title_switch"));
        }

        [TestCase(3, "pin.wrong_left", 3)]
        [TestCase(1, "pin.wrong_one_left", 1)]
        public void WrongPin_ShowsTriesLeft(int left, string key, int number)
        {
            var e = new ApiException(401, "PIN_INCORRECT", "Incorrect PIN", attemptsLeft: left);
            var f = PinFeedback.From(e);
            Assert.AreEqual(PinProblem.Incorrect, f.Problem);
            Assert.AreEqual(key, f.MessageKey);
            Assert.AreEqual(number, f.Number);
        }

        [TestCase(241, 5)]
        [TestCase(300, 5)]
        [TestCase(60, 1)]
        [TestCase(61, 2)]
        public void LockedPin_SaysHowManyMinutes(int seconds, int minutes)
        {
            var f = PinFeedback.From(new ApiException(429, "PIN_LOCKED", "locked", retryAfterSeconds: seconds));
            Assert.AreEqual(PinProblem.Locked, f.Problem);
            Assert.AreEqual(minutes == 1 ? "pin.locked_one" : "pin.locked", f.MessageKey);
            Assert.AreEqual(minutes, f.Number);
            Assert.AreEqual(5, PinFeedback.LockMinutes(null), "5 minutes when the server did not say");
            Assert.AreEqual(300, PinFeedback.LockSeconds(null));
            Assert.AreEqual(seconds, PinFeedback.LockSeconds(seconds));
        }

        [TestCase(300, "5:00")]
        [TestCase(299, "4:59")]
        [TestCase(65, "1:05")]
        [TestCase(9, "0:09")]
        [TestCase(0, "0:00")]
        [TestCase(-3, "0:00")]
        public void LockedPin_Countdown(int seconds, string text) =>
            Assert.AreEqual(text, PinFeedback.Countdown(seconds));

        [Test]
        public void LockedPin_MessageFollowsTheCountdown()
        {
            Assert.AreEqual("pin.locked", PinFeedback.Locked(300).MessageKey);
            Assert.AreEqual(5, PinFeedback.Locked(300).Number);
            Assert.AreEqual(2, PinFeedback.Locked(61).Number);
            Assert.AreEqual("pin.locked_one", PinFeedback.Locked(60).MessageKey);
            Assert.AreEqual("pin.locked_one", PinFeedback.Locked(1).MessageKey);
        }

        [Test]
        public void ForgotPin_OnlyWhileAskingForTheExistingPin()
        {
            var change = PinFlow.Change();
            Assert.IsTrue(change.ShowsForgotPin, "Enter your current PIN");
            Assert.IsTrue(change.ChecksCurrentFirst);
            change.Submit("1234");
            Assert.IsFalse(change.ShowsForgotPin, "Choose a Parent PIN");
            change.Submit("5678");
            Assert.IsFalse(change.ShowsForgotPin, "Enter the PIN again");
            change.Submit("0000");   // mismatch: back to New, still no Forgot PIN
            Assert.AreEqual(PinStage.New, change.Stage);
            Assert.IsFalse(change.ShowsForgotPin);
            change.RestartAtCurrent();
            Assert.IsTrue(change.ShowsForgotPin, "the current PIN was refused: asked again");

            Assert.IsTrue(PinFlow.Ask().ShowsForgotPin);
            Assert.IsFalse(PinFlow.Ask().ChecksCurrentFirst);
            var create = PinFlow.Create();
            Assert.IsFalse(create.ShowsForgotPin);
            create.Submit("1234");
            Assert.IsFalse(create.ShowsForgotPin);
        }

        [Test]
        public void PinErrors_OtherCases()
        {
            Assert.AreEqual(PinProblem.NotSet, PinFeedback.From(new ApiException(409, "PIN_NOT_SET", "x")).Problem);
            Assert.AreEqual(PinProblem.Network, PinFeedback.From(new ApiException(0, "NETWORK", "x")).Problem);
            Assert.AreEqual("pin.wrong", PinFeedback.From(new ApiException(401, "PIN_REQUIRED", "x")).MessageKey);
        }

        [Test]
        public void ServerErrorDetails_ObjectOrList()
        {
            var wrong = ApiClient.ParseError(401, "{\"error\":{\"code\":\"PIN_INCORRECT\",\"message\":\"Incorrect PIN\",\"details\":{\"attemptsLeft\":2}}}");
            Assert.AreEqual(2, wrong.AttemptsLeft);
            Assert.IsEmpty(wrong.Details);
            var locked = ApiClient.ParseError(429, "{\"error\":{\"code\":\"PIN_LOCKED\",\"message\":\"x\",\"details\":{\"retryAfterSeconds\":290}}}");
            Assert.AreEqual(290, locked.RetryAfterSeconds);
            var validation = ApiClient.ParseError(400, "{\"error\":{\"code\":\"VALIDATION_ERROR\",\"message\":\"x\",\"details\":[{\"field\":\"pin\",\"message\":\"m\"}]}}");
            Assert.AreEqual("pin", validation.Details.Single().field);
            Assert.IsNull(validation.AttemptsLeft);
        }

        [Test]
        public void OnlyTokenProblems_AreRetriedAfterARefresh()
        {
            // A wrong PIN must never be sent twice: that would use up two of the five tries.
            Assert.IsFalse(new ApiException(401, "PIN_INCORRECT", "x").IsTokenProblem);
            Assert.IsFalse(new ApiException(401, "PIN_REQUIRED", "x").IsTokenProblem);
            Assert.IsFalse(new ApiException(401, "INVALID_CREDENTIALS", "x").IsTokenProblem);
            Assert.IsTrue(new ApiException(401, "TOKEN_INVALID", "x").IsTokenProblem);
            Assert.IsTrue(new ApiException(401, "SESSION_ENDED", "x").IsTokenProblem);
        }

        // ---- Switching ----

        [Test]
        public void Switch_FirstPickNeedsNoPin_ChildToChildOrParentAreaNeedsIt()
        {
            // From the parent area (where a password login starts) picking a child: no PIN.
            Assert.IsFalse(SwitchRules.ServerNeedsPin(isParent: true, current: null, target: 7));
            Assert.IsFalse(SwitchRules.AppNeedsPin(true, null, 7, parentAreaUnlocked: true));
            // Child → another child, child → parent area: PIN.
            Assert.IsTrue(SwitchRules.ServerNeedsPin(true, 7, 8));
            Assert.IsTrue(SwitchRules.ServerNeedsPin(true, 7, null));
            Assert.IsTrue(SwitchRules.AppNeedsPin(true, 7, null, parentAreaUnlocked: true));
            // Same child: nothing to switch.
            Assert.IsFalse(SwitchRules.ServerNeedsPin(true, 7, 7));
            // Opening the parent area while it is locked (after idle / background / leaving): PIN, even from parent mode.
            Assert.IsTrue(SwitchRules.AppNeedsPin(true, null, null, parentAreaUnlocked: false));
            Assert.IsFalse(SwitchRules.AppNeedsPin(true, null, null, parentAreaUnlocked: true), "right after the password login");
            // Independent accounts never need a PIN.
            Assert.IsFalse(SwitchRules.AppNeedsPin(false, 3, 3, false));
        }

        [Test]
        public void SwitchResponse_UpdatesTheSession()
        {
            var session = new AuthResponse
            {
                accessToken = "old", account = new AccountView { accountType = "parent", parentPinSet = true },
                profiles = new List<ProfileView> { new ProfileView { id = 8, isChild = true, username = "b" }, new ProfileView { id = 7, isChild = true, username = "a" } },
                activeProfileId = null,
            };
            ParentService.ApplySwitch(session, new ActiveProfileResponse { accessToken = "kid", activeProfileId = 7, profile = new ProfileView { id = 7, isChild = true, username = "a", mode = "satsang" } });
            Assert.AreEqual(7, session.activeProfileId);
            Assert.AreEqual("kid", session.accessToken);
            Assert.AreEqual("satsang", session.profiles.First(p => p.id == 7).mode);
            CollectionAssert.AreEqual(new long[] { 7, 8 }, ParentService.Children(session).Select(p => p.id), "children in creation order");
            ParentService.ApplySwitch(session, new ActiveProfileResponse { accessToken = "parent", activeProfileId = null });
            Assert.IsNull(session.activeProfileId);
        }

        [Test]
        public void SwitchRequest_SendsNullForTheParentArea_AndThePinOnlyWhenGiven()
        {
            var settings = new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore };
            Assert.AreEqual("{\"profileId\":null,\"pin\":\"1234\"}", JsonConvert.SerializeObject(new ActiveProfileRequest { profileId = null, pin = "1234" }, settings));
            Assert.AreEqual("{\"profileId\":7}", JsonConvert.SerializeObject(new ActiveProfileRequest { profileId = 7 }, settings));
            var child = JsonConvert.SerializeObject(new AddChildRequest { username = "lotus", avatarId = 2, dob = "2018-05-05", mode = "sanatan", parentalConsent = true }, settings);
            StringAssert.Contains("\"parentalConsent\":true", child);
            StringAssert.DoesNotContain("pin", child, "the parent area adds children without a PIN");
        }

        // ---- Parent routing ----

        class Session : IAccountApi
        {
            public AuthResponse Current { get; set; }
            public Task<ProfileView> UpdateProfile(long id, ProfilePatch patch) => Task.FromResult<ProfileView>(null);
            public Task<AccountView> UpdateAccount(AccountPatch patch) => Task.FromResult<AccountView>(null);
        }

        static UserSettings Parent(List<ProfileView> children, long? active) => new UserSettings(new MemoryStore(), new Session
        {
            Current = new AuthResponse { account = new AccountView { accountType = "parent" }, profiles = children, activeProfileId = active },
        });

        static StartScreen Route(UserSettings s) => StartRoute.SignedIn(s.NeedsProfileSetup, s.NeedsMode, s.IsInParentArea);

        [Test]
        public void ParentRouting_ZeroChildren_Children_PlayingChild()
        {
            Assert.AreEqual(StartScreen.ParentHome, Route(Parent(new List<ProfileView>(), null)), "no children: Add your first child");
            var kids = new List<ProfileView> { new ProfileView { id = 5, isChild = true }, new ProfileView { id = 6, isChild = true, mode = "satsang" } };
            Assert.AreEqual(StartScreen.ParentHome, Route(Parent(kids, null)), "parent area: Who is playing?");
            Assert.AreEqual(StartScreen.Home, Route(Parent(kids, 5)), "a child without a path still goes Home: only the parent sets it");
            Assert.AreEqual(StartScreen.Home, Route(Parent(kids, 6)), "a child plays");
            Assert.AreEqual(6, Parent(kids, 6).ActiveChildId);
            Assert.IsNull(Parent(kids, null).ActiveChildId);

            Assert.AreEqual(ParentHomeState.NoChildren, ParentHome.For(0, pinSet: false));
            Assert.AreEqual(ParentHomeState.NeedsPin, ParentHome.For(1, pinSet: false), "first child added, PIN not chosen yet");
            Assert.AreEqual(ParentHomeState.ChooseProfile, ParentHome.For(2, pinSet: true));
        }

        // ---- Parent-area lock ----

        [Test]
        public void ParentArea_LocksAfterFiveIdleMinutes_TapsKeepItOpen()
        {
            var t0 = new DateTime(2026, 10, 24, 12, 0, 0, DateTimeKind.Utc);
            var lockState = new ParentAreaLock();
            int locks = 0;
            lockState.Locked += () => locks++;
            Assert.IsFalse(lockState.IsUnlocked);
            lockState.Unlock(t0);
            lockState.Check(t0.AddMinutes(4));
            Assert.IsTrue(lockState.IsUnlocked);
            lockState.Touch(t0.AddMinutes(4));
            lockState.Check(t0.AddMinutes(8.5));
            Assert.IsTrue(lockState.IsUnlocked, "a tap restarts the 5 minutes");
            lockState.Check(t0.AddMinutes(9));
            Assert.IsFalse(lockState.IsUnlocked);
            Assert.AreEqual(1, locks);
            lockState.Lock();
            Assert.AreEqual(1, locks, "locking twice raises the event once");
            lockState.Unlock(t0);
            lockState.Lock();   // app went to the background
            Assert.AreEqual(2, locks);
        }

        // ---- Daily time ----

        sealed class FakeBeats
        {
            public readonly List<List<HeartbeatBeat>> Sent = new List<List<HeartbeatBeat>>();
            public ApiException FailWith;

            public Task Send(List<HeartbeatBeat> beats)
            {
                if (FailWith != null) return Task.FromException(FailWith);
                Sent.Add(beats);
                return Task.CompletedTask;
            }
        }

        static readonly DateTime T0 = new DateTime(2026, 10, 24, 15, 0, 0, DateTimeKind.Utc);

        static void Use(ActivityTracker t, long? child, DateTime from, int seconds)
        {
            for (int s = 0; s <= seconds; s++) t.Tick(from.AddSeconds(s), child);
        }

        [Test]
        public void DailyTime_OneBeatPerFullMinute_OnlyForAChild_PausesDoNotCount()
        {
            var store = new MemoryStore();
            var t = new ActivityTracker(store, new FakeBeats().Send);
            Use(t, null, T0, 300);
            Assert.AreEqual(0, t.Pending, "parent area / adults: nothing is tracked");
            Use(t, 7, T0, 150);
            Assert.AreEqual(2, t.PendingFor(7));
            t.Pause();
            Use(t, 7, T0.AddMinutes(30), 20);   // back after a long pause: the gap is not counted
            Assert.AreEqual(2, t.PendingFor(7));
            Use(t, 7, T0.AddMinutes(30).AddSeconds(20), 15);
            Assert.AreEqual(3, t.PendingFor(7), "30 s before the pause + 30 s after make a minute");
        }

        [Test]
        public void DailyTime_OfflineBeatsWait_AndAreSentLater_OncePerProfile()
        {
            var store = new MemoryStore();
            var api = new FakeBeats { FailWith = new ApiException(0, "NETWORK", "offline") };
            var t = new ActivityTracker(store, api.Send);
            Use(t, 7, T0, 120);
            Wait(t.Flush(T0.AddMinutes(2), 7));
            Assert.AreEqual(2, t.Pending, "offline: kept");

            // The app is closed and opened again: the queue is still there.
            var restarted = new ActivityTracker(store, api.Send);
            Assert.AreEqual(2, restarted.Pending);
            api.FailWith = null;
            Use(restarted, 8, T0.AddMinutes(10), 60);   // another child plays meanwhile
            Wait(restarted.Flush(T0.AddMinutes(11), 8));
            Assert.AreEqual(1, api.Sent.Count);
            Assert.AreEqual(1, api.Sent[0].Count, "only the active child's beats are sent (the server credits the active profile)");
            Assert.AreEqual(2, restarted.PendingFor(7));
            Wait(restarted.Flush(T0.AddMinutes(12), 7));
            Assert.AreEqual(2, api.Sent[1].Count);
            Assert.AreEqual(60, api.Sent[1][0].seconds);
            StringAssert.EndsWith("Z", api.Sent[1][0].at);
            Assert.AreEqual(0, restarted.Pending);
            Assert.IsNull(store.Get(ActivityTracker.StoreKey), "an empty queue leaves nothing on the device");
        }

        [Test]
        public void DailyTime_OldBeatsAreDropped_RejectedBeatsAreNotRetried()
        {
            var store = new MemoryStore();
            var api = new FakeBeats();
            var t = new ActivityTracker(store, api.Send);
            Use(t, 7, T0, 60);
            Wait(t.Flush(T0.AddHours(25), 7));
            Assert.AreEqual(0, t.Pending, "more than a day old: the server would ignore it");
            Assert.IsEmpty(api.Sent);

            Use(t, 7, T0, 60);
            api.FailWith = new ApiException(403, "NO_ACTIVE_PROFILE", "x");
            Wait(t.Flush(T0.AddMinutes(2), 7));
            Assert.AreEqual(0, t.Pending, "a rejection is final");
            Use(t, 7, T0.AddMinutes(5), 60);
            api.FailWith = new ApiException(503, "INTERNAL", "x");
            Wait(t.Flush(T0.AddMinutes(7), 7));
            Assert.AreEqual(1, t.Pending, "server trouble: try again later");
        }

        // ---- Parent area pieces ----

        [Test]
        public void ActivityChart_ScaleAndWeekdays()
        {
            Assert.AreEqual(30, ActivityChart.ScaleMax(new[] { 0, 5, 12 }), "a few minutes never fill the chart");
            Assert.AreEqual(95, ActivityChart.ScaleMax(new[] { 25, 95 }));
            Assert.AreEqual(0.5f, ActivityChart.BarShare(15, 30), 0.001f);
            Assert.AreEqual(1f, ActivityChart.BarShare(200, 95));
            Assert.AreEqual("weekday.sat", ActivityChart.WeekdayKey("2026-10-24"));
            Assert.AreEqual("weekday.sun", ActivityChart.WeekdayKey("2026-10-25"));
            Assert.IsNull(ActivityChart.WeekdayKey("someday"));
        }

        [Test]
        public void EditChild_TheCurrentNameCountsAsAvailable_WithoutARequest()
        {
            int calls = 0;
            var checker = new UsernameChecker(_ => { calls++; return Task.FromResult(new UsernameCheck { available = false, reason = "TAKEN" }); },
                _ => Task.CompletedTask) { OwnName = "Star_Child" };
            Wait(checker.Update("star_child"));
            Assert.AreEqual(UsernameState.Available, checker.State);
            Assert.AreEqual("username.current", checker.MessageKey);
            Assert.AreEqual(0, calls);
            Wait(checker.Update("other_name"));
            Assert.AreEqual(UsernameState.Taken, checker.State);
            Assert.AreEqual(1, calls);
        }

        // ---- Privacy ----

        [Test]
        public void NoLogLine_MentionsAPinPasswordOrDateOfBirth()
        {
            var risky = new System.Text.RegularExpressions.Regex(@"(Debug\.Log\w*|BootLog\.\w+)\(.*(pin|password|dob|birth|secret)",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            var scripts = Path.Combine(Application.dataPath, "_Project/Scripts");
            foreach (var file in Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories))
            foreach (var line in File.ReadAllLines(file))
                Assert.IsFalse(risky.IsMatch(line), $"{Path.GetFileName(file)} may log a PIN, password or DOB: {line.Trim()}");
        }

        // ---- Child safety (contract 3.3) ----

        [Test]
        public void ChildHome_SwitchPlayerAndSettingsBehindThePin_IndependentOpensSettings()
        {
            // Path, Language and Log out moved into Settings (Part 8); a child reaches Settings only with the PIN.
            var child = HomeButtons.For(isParent: true, hasProfile: true);
            Assert.IsTrue(child.Switch);
            Assert.IsTrue(child.Settings);
            Assert.AreEqual(SettingsEntry.ParentPin, SettingsAccess.For(isParent: true, activeProfileId: 5, parentAreaUnlocked: true));

            var independent = HomeButtons.For(isParent: false, hasProfile: true);
            Assert.IsTrue(independent.Settings);
            Assert.IsFalse(independent.Switch);
            Assert.AreEqual(SettingsEntry.Open, SettingsAccess.For(isParent: false, activeProfileId: 3, parentAreaUnlocked: false));
        }

        [Test]
        public void LogOut_NeedsThePin_OnlyWhileAChildIsActive()
        {
            Assert.IsTrue(LogOutRules.NeedsPin(isParent: true, activeProfileId: 5));
            Assert.IsFalse(LogOutRules.NeedsPin(isParent: true, activeProfileId: null), "parent area");
            Assert.IsFalse(LogOutRules.NeedsPin(isParent: false, activeProfileId: 5), "independent account");
        }

        [Test]
        public void EditChild_SendsOnlyWhatChanged_SaveEnabledOnlyThen()
        {
            var child = new ProfileView { id = 5, username = "Asha", avatarId = 3, mode = "satsang", language = "en", isChild = true };
            Assert.IsNull(ChildEdits.Diff(child, "Asha", 3, "satsang", "en"), "nothing changed");
            Assert.IsFalse(ChildEdits.CanSave(null, false, true), "Save changes disabled");

            var r = ChildEdits.Diff(child, "Asha", 7, "sanatan", "gu");
            Assert.IsNull(r.username);
            Assert.AreEqual(7, r.avatarId);
            Assert.AreEqual("sanatan", r.mode);
            Assert.AreEqual("gu", r.language);
            Assert.IsTrue(ChildEdits.CanSave(r, usernameChanged: false, usernameOk: false), "the name check is not needed for an unchanged name");
            var json = JsonConvert.SerializeObject(ChildEdits.Diff(child, "Asha", 3, "satsang", "gu"));
            Assert.AreEqual("{\"language\":\"gu\"}", json, "only the change is sent");

            var renamed = ChildEdits.Diff(child, "Asha2", 3, "satsang", "en");
            Assert.AreEqual("Asha2", renamed.username);
            Assert.IsFalse(ChildEdits.CanSave(renamed, usernameChanged: true, usernameOk: false), "wait for the name check");
            Assert.IsTrue(ChildEdits.CanSave(renamed, usernameChanged: true, usernameOk: true));
        }

        [Test]
        public void Switching_ShowsThatProfilesLanguage_OnTheDeviceOnly()
        {
            var store = new MemoryStore();
            var settings = new UserSettings(store, new Session());
            SatsangSpark.Localization.Loc.Reset();
            SatsangSpark.Localization.Loc.Load("en", "{}");
            SatsangSpark.Localization.Loc.Load("gu", "{}");
            try
            {
                settings.ApplyLanguageOf("gu");
                Assert.AreEqual("gu", SatsangSpark.Localization.Loc.Language);
                Assert.AreEqual("gu", store.Get(UserSettings.LanguageKey));
                Assert.IsNull(store.Get(UserSettings.PendingLanguageKey), "nothing is queued for the server");
                settings.ApplyLanguageOf("xx");
                Assert.AreEqual("gu", store.Get(UserSettings.LanguageKey), "unknown languages are ignored");
                settings.ApplyLanguageOf(null);
                Assert.AreEqual("gu", store.Get(UserSettings.LanguageKey));
            }
            finally { SatsangSpark.Localization.Loc.Reset(); }
        }

        [Test]
        public void ThePinIsNeverStoredOnTheDevice()
        {
            var scripts = Path.Combine(Application.dataPath, "_Project/Scripts");
            var store = new System.Text.RegularExpressions.Regex(@"(PlayerPrefs\.Set\w*|store\.Set)\(.*pin", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            foreach (var file in Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories))
            foreach (var line in File.ReadAllLines(file))
                Assert.IsFalse(store.IsMatch(line), $"{Path.GetFileName(file)} may store a PIN: {line.Trim()}");
        }
    }
}
