using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Networking;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Client, 21 Nov 2026: an admin's student result (verified +10 / interest confirmed +5, backend
    /// studentSparksReserved) must show in the app: fresh profile data when Home, Who is playing?, the parent area,
    /// Settings and Edit child open and on resume; the Sparks in "Sparks reserved"; the chips; a one-time card on Home;
    /// the "Loyadham Online Classes" row title never cut.
    /// </summary>
    public class StudentResult21NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static Dictionary<string, string> LocFile(string lang) =>
            JObject.Parse(Source($"Localization/{lang}.json")).Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        static void SetText(TextElement e, string key, params object[] args) => e.text = key;

        static ProfileView Profile(long id, string status, int sparks = 0, bool child = false) =>
            new ProfileView { id = id, username = "p" + id, studentStatus = status, studentSparksReserved = sparks, isChild = child };

        static readonly SignupBonusView Pending = new SignupBonusView { sparks = 100, status = "pending" };

        // ---- Refresh ----

        [Test]
        public void Refresh_WhenTheScreensOpen_AndOnResume()
        {
            foreach (var screen in new[] { "HomeScreen", "ParentHomeScreen", "ParentAreaScreen", "SettingsScreen", "EditChildScreen" })
            {
                var code = Source($"Scripts/UI/Screens/{screen}.cs");
                var onShow = code.Substring(code.IndexOf("protected override void OnShow()", System.StringComparison.Ordinal));
                onShow = onShow.Substring(0, onShow.IndexOf("\n        }", System.StringComparison.Ordinal));
                StringAssert.Contains("_ = App.RefreshProfiles();", onShow, screen + ": refreshes whenever it is shown");
                StringAssert.Contains("App.ProfilesRefreshed += OnProfilesRefreshed;", code, screen + ": updates after a refresh (also on resume)");
                StringAssert.Contains("App.ProfilesRefreshed -= OnProfilesRefreshed;", code, screen + ": unsubscribes");
            }
            var boot = Source("Scripts/Core/AppBootstrap.cs").Replace("\r\n", "\n");
            var pause = boot.Substring(boot.IndexOf("void OnApplicationPause(bool paused)", System.StringComparison.Ordinal));
            pause = pause.Substring(0, pause.IndexOf("\n        }\n", System.StringComparison.Ordinal));
            StringAssert.Contains("if (!paused)", pause);
            StringAssert.Contains("_ = Context.RefreshProfiles();", pause, "back in the foreground: fresh data");
        }

        [Test]
        public void Refresh_GetMe_ReplacesTheCachedProfiles_SharedAndSafe()
        {
            var services = Source("Scripts/Core/AppServices.cs");
            StringAssert.Contains("var me = await Auth.RefreshProfiles();", services);
            StringAssert.Contains("ProfilesRefreshed?.Invoke();", services);
            StringAssert.Contains("if (refreshing != null) return refreshing;", services, "calls while one runs share it");
            StringAssert.Contains("catch (ApiException) { return null; }", services, "offline: the cached values stay, nothing thrown");
            StringAssert.Contains("LastMe = null;", services, "log out forgets the old account's answer");
            var auth = Source("Scripts/Networking/AuthService.cs");
            StringAssert.Contains("if (me?.profiles != null) foreach (var p in me.profiles) Replace(p);", auth);
        }

        [Test]
        public void Refresh_ReadsStudentSparksReserved()
        {
            var p = ApiClient.Deserialize<ProfileView>("{\"id\":4,\"studentStatus\":\"verified\",\"studentSparksReserved\":10}");
            Assert.AreEqual(StudentStatus.Verified, p.studentStatus);
            Assert.AreEqual(10, p.studentSparksReserved);
            Assert.AreEqual(0, ApiClient.Deserialize<ProfileView>("{\"id\":4}").studentSparksReserved, "older server: 0");
        }

        // ---- Chips update ----

        [Test]
        public void ChildCards_RebuiltWhenTheStatusOrSparksChange_NotOtherwise()
        {
            var before = new List<ProfileView> { Profile(1, StudentStatus.PendingVerification, 0, true), Profile(2, StudentStatus.NotAsked, 0, true) };
            var same = new List<ProfileView> { Profile(1, StudentStatus.PendingVerification, 0, true), Profile(2, null, 0, true) };
            var verified = new List<ProfileView> { Profile(1, StudentStatus.Verified, 10, true), Profile(2, StudentStatus.NotAsked, 0, true) };
            Assert.AreEqual(ProfileListSignature.Of(before), ProfileListSignature.Of(same), "nothing new: no rebuild (null = not asked)");
            Assert.AreNotEqual(ProfileListSignature.Of(before), ProfileListSignature.Of(verified), "verified: the card is rebuilt");
            var sparksOnly = new List<ProfileView> { Profile(1, StudentStatus.PendingVerification, 5, true), Profile(2, StudentStatus.NotAsked, 0, true) };
            Assert.AreNotEqual(ProfileListSignature.Of(before), ProfileListSignature.Of(sparksOnly));

            foreach (var screen in new[] { "ParentAreaScreen", "ParentHomeScreen" })
                StringAssert.Contains("ProfileListSignature.Of(ParentService.Children(App.Auth.Current)) != shown", Source($"Scripts/UI/Screens/{screen}.cs"), screen);
        }

        [Test]
        public void Chip_FollowsTheRefreshedStatus()
        {
            var chip = StudentChip.Create(SetText, StudentStatus.PendingVerification);
            Assert.IsTrue(chip.ClassListContains("student-chip--waiting"));
            StudentChip.Apply(chip, SetText, StudentStatus.Verified);   // what Settings / Edit child do after a refresh
            Assert.AreEqual("student.status.verified", chip.text);
            Assert.IsTrue(chip.ClassListContains("student-chip--done"));
            Assert.IsFalse(chip.ClassListContains("student-chip--waiting"));
            StringAssert.Contains("if (!IsDestroyed && Root?.panel != null) Refresh();", Source("Scripts/UI/Screens/SettingsScreen.cs"));
            StringAssert.Contains("if (!IsDestroyed && Root?.panel != null) RefreshStudent();", Source("Scripts/UI/Screens/EditChildScreen.cs"));
        }

        // ---- Sparks total ----

        [Test]
        public void Home_SignupBonusPlusStudentSparks()
        {
            Assert.AreEqual(110, ReservedSparks.Home(Pending, Profile(1, StudentStatus.Verified, 10)), "100 sign-up + 10 student");
            Assert.AreEqual(105, ReservedSparks.Home(Pending, Profile(1, StudentStatus.InterestConfirmed, 5)));
            Assert.AreEqual(100, ReservedSparks.Home(Pending, Profile(1, StudentStatus.PendingVerification)), "not verified yet");
            Assert.AreEqual(10, ReservedSparks.Home(null, Profile(1, StudentStatus.Verified, 10)), "GET /me not loaded (offline): the profile's own");
            Assert.AreEqual(10, ReservedSparks.Home(new SignupBonusView { sparks = 100, status = "credited" }, Profile(1, StudentStatus.Verified, 10)),
                "a credited bonus is no longer reserved");
            Assert.AreEqual(5, ReservedSparks.Home(Pending, Profile(7, StudentStatus.InterestConfirmed, 5, child: true)),
                "a child playing: only the child's own (the sign-up bonus is the account owner's)");
            Assert.AreEqual(100, ReservedSparks.Home(Pending, null), "parent area: the account's bonus");
            Assert.AreEqual(0, ReservedSparks.Home(null, null));
            Assert.AreEqual(0, ReservedSparks.Student(Profile(1, StudentStatus.Verified, -3)), "never negative");

            var home = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("int reserved = ReservedSparks.Home(Bonus, profile);", home);
            StringAssert.Contains("SetText(sparksText, \"home.sparks_reserved\", reserved.ToString(", home);
            StringAssert.Contains("if (sparks > 0) badges.Add(SparksChip(sparks));", Source("Scripts/UI/Screens/ParentAreaScreen.cs"),
                "child card: \"+5 Sparks reserved\"");
        }

        // ---- One-time card ----

        [Test]
        public void Celebration_OncePerProfileAndResult()
        {
            var store = new MemoryStore();
            var c = new StudentCelebration(store);
            var p = Profile(3, StudentStatus.Verified, 10);
            Assert.IsTrue(c.ShouldShow(p), "just verified");
            Assert.IsTrue(c.ShouldShow(p), "still there until OK");
            c.Dismiss(p);
            Assert.IsFalse(c.ShouldShow(p), "OK: gone");
            Assert.IsFalse(new StudentCelebration(store).ShouldShow(p), "also after a restart");

            Assert.IsTrue(c.ShouldShow(Profile(4, StudentStatus.Verified, 10)), "remembered per profile");
            Assert.IsTrue(c.ShouldShow(Profile(3, StudentStatus.InterestConfirmed, 15)), "a different later result shows again");
            foreach (var s in new[] { StudentStatus.NotAsked, StudentStatus.PendingVerification, StudentStatus.Interested, StudentStatus.NotEnrolled, null })
                Assert.IsFalse(c.ShouldShow(Profile(9, s)), s ?? "null");
            Assert.IsFalse(c.ShouldShow(null), "parent area: no profile");
            CollectionAssert.AreEquivalent(new[] { StudentCelebration.Key(3) }, store.Values.Keys, "only a profile id + status, nothing personal");
            Assert.AreEqual(StudentStatus.Verified, store.Values[StudentCelebration.Key(3)]);
        }

        [Test]
        public void Celebration_TextsAndSparks()
        {
            Assert.AreEqual("student.celebrate_verified", StudentCelebration.TitleKey(StudentStatus.Verified));
            Assert.AreEqual("student.celebrate_interest", StudentCelebration.TitleKey(StudentStatus.InterestConfirmed));
            var rewards = new StudentRewards(10, 5);
            Assert.AreEqual(10, StudentCelebration.SparksFor(StudentStatus.Verified, rewards));
            Assert.AreEqual(5, StudentCelebration.SparksFor(StudentStatus.InterestConfirmed, rewards));

            var en = LocFile("en");
            var gu = LocFile("gu");
            Assert.AreEqual("You're a verified Loyadham student!", en["student.celebrate_verified"]);
            Assert.AreEqual("+{0} Sparks reserved", en["student.sparks_reserved_plus"]);
            foreach (var key in new[] { "student.celebrate_verified", "student.celebrate_interest", "student.sparks_reserved_plus" })
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(gu[key]), "gu: " + key);
                Assert.AreEqual(en[key].Contains("{0}"), gu[key].Contains("{0}"), key);
            }

            var uxml = Source("UI/Resources/Screens/Home.uxml");
            foreach (var part in new[] { "name=\"student-celebration\"", "name=\"student-celebration-title\"", "name=\"student-celebration-sparks\"", "name=\"student-celebration-ok\" text=\"#common.ok\"" })
                StringAssert.Contains(part, uxml);
            var home = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.Contains("App.StudentCelebration.ShouldShow(profile)", home);
            StringAssert.Contains("App.StudentCelebration?.Dismiss(App.Settings.ActiveProfile);", home, "OK remembers it");
            StringAssert.Contains("Context.StudentCelebration = new StudentCelebration(prefs);", Source("Scripts/Core/AppBootstrap.cs"));
        }

        // ---- The row title is never cut ----

        [TestCase("Settings")]
        [TestCase("EditChild")]
        public void StudentRow_TitleWraps_ChipOnItsOwnLine(string screen)
        {
            var root = Resources.Load<VisualTreeAsset>("Screens/" + screen).Instantiate();
            var row = root.Q<Button>("student-row");
            Assert.IsTrue(row.ClassListContains("student-row"));
            var text = row.Q(className: "settings-row__text");
            Assert.IsNotNull(text, "title and chip stacked in one column");
            var title = text.Q<Label>(className: "student-row__title");
            Assert.IsNotNull(title);
            Assert.AreSame(text, root.Q<Label>("student-chip").parent, "the chip below the title, not beside it");
            Assert.AreEqual("student-chevron", row.Children().Last().name, "the chevron stays at the right");

            var theme = Source("UI/Styles/Theme.uss").Replace("\r\n", "\n");
            var rule = Regex.Match(theme, @"\.settings-row__text > \.settings-row__title\.student-row__title \{([^}]*)\}").Groups[1].Value;
            StringAssert.Contains("white-space: normal;", rule, "wraps to 2 lines (English and Gujarati)");
            StringAssert.Contains("text-overflow: clip;", rule, "never \"Loyadham Online…\"");
            StringAssert.Contains("overflow: visible;", rule);
        }
    }
}
