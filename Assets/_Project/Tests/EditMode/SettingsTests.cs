using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Networking;
using SatsangSpark.UI.Screens;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>Part 8: Settings routing, parental gate, change password, delete child / account, open-source notices.</summary>
    public class SettingsTests
    {
        static readonly string ProjectDir = Path.Combine(Application.dataPath, "_Project");

        // ---- Routing to Settings (PIN for parents) ----

        [TestCase(false, null, false, SettingsEntry.Open)]          // independent, no profile yet
        [TestCase(false, 3L, false, SettingsEntry.Open)]            // independent: always direct
        [TestCase(true, null, true, SettingsEntry.Open)]            // parent area, open (password login or PIN)
        [TestCase(true, null, false, SettingsEntry.ParentPin)]      // parent area, locked
        [TestCase(true, 5L, true, SettingsEntry.ParentPin)]         // a child is playing
        [TestCase(true, 5L, false, SettingsEntry.ParentPin)]
        public void Settings_IndependentOpensDirectly_ParentsNeedThePinUnlessInTheOpenParentArea(bool isParent, long? active, bool unlocked, SettingsEntry expected) =>
            Assert.AreEqual(expected, SettingsAccess.For(isParent, active, unlocked));

        [Test]
        public void Settings_PathRowOnlyForIndependentAccounts()
        {
            Assert.IsTrue(SettingsAccess.ShowsPath(isParent: false));
            Assert.IsFalse(SettingsAccess.ShowsPath(isParent: true), "a parent sets each child's path in Edit child");
        }

        [Test]
        public void SettingsScreen_HasEverySection_DeleteAccountRedAndLast()
        {
            var root = Load("Screens/Settings");
            foreach (var name in new[] { "language-row", "path-row", "password-row", "privacy-row", "terms-row", "licenses-row", "logout", "delete-account" })
                Assert.IsNotNull(root.Q<Button>(name), name);
            var delete = root.Q<Button>("delete-account");
            Assert.IsTrue(delete.ClassListContains("btn--danger-text"), "red");
            Assert.AreEqual(delete, delete.parent.Children().Last(), "at the bottom");
        }

        // ---- Parental gate ----

        [Test]
        public void Gate_QuestionsUse6To9_AnswerHasTwoDigits()
        {
            var random = new System.Random(1234);
            for (int i = 0; i < 500; i++)
            {
                var q = GateQuestion.Next(random);
                Assert.That(q.A, Is.InRange(GateQuestion.Min, GateQuestion.Max));
                Assert.That(q.B, Is.InRange(GateQuestion.Min, GateQuestion.Max));
                Assert.That(q.Answer, Is.InRange(36, 81));
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => new GateQuestion(2, 3));
        }

        [Test]
        public void Gate_ChecksTheAnswer()
        {
            var q = new GateQuestion(7, 8);
            Assert.IsTrue(q.IsCorrect("56"));
            Assert.IsTrue(q.IsCorrect(" 56 "));
            Assert.IsFalse(q.IsCorrect("54"));
            Assert.IsFalse(q.IsCorrect(""));
            Assert.IsFalse(q.IsCorrect(null));
            Assert.IsFalse(q.IsCorrect("fifty-six"));
        }

        // ---- Change password ----

        [Test]
        public void ChangePassword_SameRulesAsRegister_AndMustDiffer()
        {
            Assert.AreEqual("validation.password_required", ChangePasswordRules.Current(""));
            Assert.AreEqual("validation.password_length", ChangePasswordRules.New("Secret123", "short1"));
            Assert.AreEqual("validation.password_number", ChangePasswordRules.New("Secret123", "NoNumbersHere"));
            Assert.AreEqual("change_password.same", ChangePasswordRules.New("Secret123", "Secret123"));
            Assert.IsNull(ChangePasswordRules.New("Secret123", "Changed4567"));
            Assert.IsFalse(ChangePasswordRules.FormValid("Secret123", "Changed4567", "Changed4568"), "confirm must match");
            Assert.IsTrue(ChangePasswordRules.FormValid("Secret123", "Changed4567", "Changed4567"));
            Assert.IsFalse(ChangePasswordRules.FormValid("", "Changed4567", "Changed4567"));
        }

        // ---- Delete flows ----

        [TestCase(0, null)]
        [TestCase(1, "delete_account.children_one")]
        [TestCase(3, "delete_account.children_many")]
        public void DeleteAccount_ParentsAreWarnedAboutTheirChildren(int children, string key) =>
            Assert.AreEqual(key, DeleteRules.ChildrenWarningKey(children));

        [Test]
        public void DeleteChild_TypingTheUsernameConfirms()
        {
            Assert.IsTrue(DeleteRules.UsernameMatches("Asha_K", "Asha_K"));
            Assert.IsTrue(DeleteRules.UsernameMatches("  asha_k ", "Asha_K"), "case and outer spaces do not matter");
            Assert.IsTrue(DeleteRules.UsernameMatches("આશા", "આશા"));
            Assert.IsFalse(DeleteRules.UsernameMatches("Asha", "Asha_K"));
            Assert.IsFalse(DeleteRules.UsernameMatches("", "Asha_K"));
            Assert.IsFalse(DeleteRules.UsernameMatches("", ""), "never confirms without a name");
        }

        [Test]
        public void DeleteErrors_WrongPasswordOfflineAlreadyDeleted()
        {
            Assert.AreEqual(DeleteProblem.Offline, DeleteErrors.Of(new ApiException(0, "NETWORK", "offline")));
            Assert.AreEqual(DeleteProblem.WrongPassword, DeleteErrors.Of(new ApiException(401, "INVALID_CREDENTIALS", "x")));
            Assert.AreEqual(DeleteProblem.AlreadyDeleted, DeleteErrors.Of(new ApiException(401, "ACCOUNT_DELETED", "x")));
            Assert.AreEqual(DeleteProblem.AlreadyDeleted, DeleteErrors.Of(new ApiException(404, "PROFILE_NOT_FOUND", "x")));
            Assert.AreEqual(DeleteProblem.Other, DeleteErrors.Of(new ApiException(401, "SESSION_ENDED", "x")), "logged out is not deleted");
            Assert.AreEqual(DeleteProblem.WrongPin, DeleteErrors.Of(new ApiException(401, "PIN_INCORRECT", "x")));
            Assert.AreEqual(DeleteProblem.PinLocked, DeleteErrors.Of(new ApiException(429, "PIN_LOCKED", "x")));

            var en = Strings();
            foreach (DeleteProblem p in Enum.GetValues(typeof(DeleteProblem)))
                Assert.IsTrue(en.ContainsKey(DeleteErrors.MessageKey(p)), p.ToString());
            StringAssert.Contains("Nothing was deleted", en[DeleteErrors.MessageKey(DeleteProblem.Offline)]);
        }

        [Test]
        public void AccountGone_IsNotRetriedWithARefresh()
        {
            var gone = new ApiException(401, "ACCOUNT_DELETED", "x");
            Assert.IsTrue(gone.IsAccountGone);
            Assert.IsFalse(gone.IsTokenProblem, "no refresh: the farewell screen shows instead of the login");
            Assert.IsFalse(new ApiException(401, "TOKEN_REVOKED", "x").IsAccountGone);
        }

        [Test]
        public void DeletedChild_LeavesTheSession()
        {
            var session = new AuthResponse
            {
                profiles = new List<ProfileView> { new ProfileView { id = 5, isChild = true }, new ProfileView { id = 6, isChild = true } },
                activeProfileId = 5,
            };
            ParentService.RemoveProfile(session, 5);
            CollectionAssert.AreEqual(new[] { 6L }, session.profiles.Select(p => p.id).ToArray());
            Assert.IsNull(session.activeProfileId);
            Assert.DoesNotThrow(() => ParentService.RemoveProfile(null, 5));
        }

        [Test]
        public void DeletedAccount_NothingStaysOnTheDevice()
        {
            var store = new MemoryStore();
            var session = new AuthResponse
            {
                account = new AccountView { accountType = "parent" },
                profiles = new List<ProfileView> { new ProfileView { id = 5, isChild = true } },
            };
            var settings = new UserSettings(store, new FakeAccount { Current = session });
            store.Set(UserSettings.LanguageKey, "gu");
            store.Set(UserSettings.PendingLanguageKey, "gu");
            store.Set(UserSettings.PendingModePrefix + 5, "satsang");
            settings.ForgetAccount();
            Assert.IsNull(store.Get(UserSettings.PendingLanguageKey));
            Assert.IsNull(store.Get(UserSettings.PendingModePrefix + 5));
            Assert.AreEqual("gu", store.Get(UserSettings.LanguageKey), "the device language stays for the farewell screen");

            var tracker = new ActivityTracker(store, _ => System.Threading.Tasks.Task.CompletedTask);
            var t = new DateTime(2026, 10, 26, 12, 0, 0, DateTimeKind.Utc);
            for (int s = 0; s <= 62; s++) tracker.Tick(t.AddSeconds(s), 5);
            Assert.AreEqual(1, tracker.Pending);
            tracker.Clear();
            Assert.AreEqual(0, tracker.Pending);
            Assert.IsNull(store.Get(ActivityTracker.StoreKey));

            var tokens = new MemoryTokenStore { AccessToken = "a", RefreshToken = "r" };
            new AuthService(new ApiClient(tokens)).ForgetSession();
            Assert.IsNull(tokens.AccessToken);
            Assert.IsNull(tokens.RefreshToken);
        }

        [Test]
        public void DeleteScreens_ConfirmWithARedButton_AndListWhatIsLost()
        {
            foreach (var path in new[] { "Screens/DeleteAccount", "Screens/DeleteChild" })
            {
                var root = Load(path);
                var button = root.Q<Button>("delete-button");
                Assert.IsNotNull(button, path);
                Assert.IsTrue(button.ClassListContains("btn--danger"), path + ": red");
                Assert.IsNotNull(root.Q(className: "danger-card"), path + ": what is lost");
            }
            Assert.IsNotNull(Load("Screens/DeleteAccount").Q<TextField>("password"));
            Assert.IsNotNull(Load("Screens/DeleteChild").Q<TextField>("confirm"));
            Assert.IsTrue(Load("Screens/EditChild").Q<Button>("delete-profile").ClassListContains("btn--danger-text"));
        }

        [Test]
        public void ContractWording_WhatIsLostCoversContract34()
        {
            // Public identity, progress, Sparks, Dress Up items, saved Shangars, referral association, leaderboard entries.
            var en = Strings();
            var lost = string.Join(" ", new[] { "delete.lost_identity", "delete.lost_progress", "delete.lost_sparks", "delete.lost_dress_up", "delete_account.lost_referral" }.Select(k => en[k]));
            foreach (var word in new[] { "Username", "progress", "Sparks", "Dress Up", "Shangars", "referral", "leaderboards" })
                StringAssert.Contains(word, lost);
            StringAssert.Contains("{0}", en["delete_account.children_many"]);
        }

        // ---- Open-source notices ----

        [Test]
        public void OpenSourceNotices_EveryBundledLicenceLoads()
        {
            Assert.IsNotEmpty(OpenSourceScreen.Notices);
            foreach (var n in OpenSourceScreen.Notices)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(n.Name));
                Assert.IsFalse(string.IsNullOrWhiteSpace(n.License));
                Assert.IsTrue(n.TextResource != null || n.Url != null, n.Name);
                if (n.TextResource == null) continue;
                var text = Resources.Load<TextAsset>(n.TextResource)?.text;
                Assert.IsFalse(string.IsNullOrWhiteSpace(text), n.Name);
            }
            StringAssert.Contains("SIL OPEN FONT LICENSE Version 1.1", Resources.Load<TextAsset>("Licenses/NotoSansGujarati-OFL").text);
            StringAssert.Contains("Permission is hereby granted", Resources.Load<TextAsset>("Licenses/Newtonsoft-MIT").text);
            var names = OpenSourceScreen.Notices.Select(n => n.Name).ToList();
            CollectionAssert.Contains(names, "Noto Sans");
            CollectionAssert.Contains(names, "Noto Sans Gujarati");
        }

        // ---- Nothing personal kept ----

        [Test]
        public void Part8Screens_NeverStoreOrLogPasswordsOrPins()
        {
            var risky = new System.Text.RegularExpressions.Regex(@"(Debug\.Log\w*|BootLog\.\w+|PlayerPrefs\.Set\w*|store\.Set)\(.*(pin|password|secret|confirm\.Value)",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            foreach (var name in new[] { "SettingsScreen", "ChangePasswordScreen", "DeleteAccountScreen", "DeleteChildScreen", "ParentalGateScreen", "FarewellScreen" })
            {
                var file = Path.Combine(ProjectDir, "Scripts/UI/Screens", name + ".cs");
                Assert.IsTrue(File.Exists(file), name);
                foreach (var line in File.ReadAllLines(file))
                    Assert.IsFalse(risky.IsMatch(line), $"{name} may keep or log a secret: {line.Trim()}");
            }
        }

        // ---- helpers ----

        static VisualElement Load(string path)
        {
            var tree = Resources.Load<VisualTreeAsset>(path);
            Assert.IsNotNull(tree, path);
            return tree.Instantiate();
        }

        static Dictionary<string, string> Strings() =>
            JObject.Parse(File.ReadAllText(Path.Combine(ProjectDir, "Localization/en.json"))).Properties().ToDictionary(p => p.Name, p => (string)p.Value);

        class FakeAccount : IAccountApi
        {
            public AuthResponse Current { get; set; }
            public System.Threading.Tasks.Task<ProfileView> UpdateProfile(long id, ProfilePatch patch) => System.Threading.Tasks.Task.FromResult<ProfileView>(null);
            public System.Threading.Tasks.Task<AccountView> UpdateAccount(AccountPatch patch) => System.Threading.Tasks.Task.FromResult<AccountView>(null);
        }
    }
}
