using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>Part 6: username rules + live check, profile creation, avatars, routing, age-group badge, no DOB.</summary>
    public class ProfileSetupTests
    {
        static T Wait<T>(Task<T> task) => task.GetAwaiter().GetResult();
        static void Wait(Task task) => task.GetAwaiter().GetResult();

        [TearDown]
        public void TearDown() => Loc.Reset();

        // ---- Username rules (mirror backend schemas.js + usernameFilter.js) ----

        [TestCase("", "username.error.required")]
        [TestCase("   ", "username.error.required")]
        [TestCase("ab", "username.error.too_short")]
        [TestCase("abc", null)]
        [TestCase("  asha  ", null)]                       // trimmed like the server
        [TestCase("lotus_star.1", null)]
        [TestCase("ગુજરાતી", null)]                         // letters + marks of any script
        [TestCase("abcdefghijklmnopqrst", null)]           // 20
        [TestCase("abcdefghijklmnopqrstu", "username.error.too_long")]
        [TestCase("a b c", "username.error.spaces")]
        [TestCase("asha!", "username.error.characters")]
        [TestCase("a-b-c", "username.error.characters")]
        [TestCase("a@b.c", "username.error.characters")]
        public void Username_Validation(string name, string expected) =>
            Assert.AreEqual(expected, UsernameRules.Validate(name));

        [Test]
        public void Username_IsCaseInsensitive_AndSentTrimmed()
        {
            Assert.AreEqual(UsernameRules.CompareKey("Asha"), UsernameRules.CompareKey("aSHA "));
            Assert.AreEqual("Asha", UsernameRules.Clean("  Asha "));
        }

        [TestCase("TAKEN", "username.taken", UsernameState.Taken)]
        [TestCase("BLOCKED_WORD", "username.not_allowed", UsernameState.NotAllowed)]
        [TestCase("RESERVED", "username.not_allowed", UsernameState.NotAllowed)]
        [TestCase("INVALID_FORMAT", "username.error.characters", UsernameState.Invalid)]
        public void Username_ServerReason_ToMessage(string reason, string key, UsernameState state)
        {
            Assert.AreEqual(key, UsernameRules.ReasonKey(reason));
            Assert.AreEqual(state, UsernameRules.ReasonState(reason));
        }

        // ---- Live check ----

        sealed class FakeCheck
        {
            public readonly List<string> Calls = new List<string>();
            public readonly Dictionary<string, string> Reasons = new Dictionary<string, string>();   // lower name → reason
            public ApiException FailWith;

            public Task<UsernameCheck> Check(string name)
            {
                Calls.Add(name);
                if (FailWith != null) return Task.FromException<UsernameCheck>(FailWith);
                return Task.FromResult(Reasons.TryGetValue(name.ToLowerInvariant(), out var r)
                    ? new UsernameCheck { available = false, reason = r }
                    : new UsernameCheck { available = true });
            }
        }

        static UsernameChecker Checker(FakeCheck api) => new UsernameChecker(api.Check, _ => Task.CompletedTask);

        [Test]
        public void Check_Available_CanContinue()
        {
            var api = new FakeCheck();
            var c = Checker(api);
            Wait(c.Update("lotus_star"));
            Assert.AreEqual(UsernameState.Available, c.State);
            Assert.AreEqual("username.available", c.MessageKey);
            Assert.IsTrue(c.CanContinue);
            CollectionAssert.AreEqual(new[] { "lotus_star" }, api.Calls);
        }

        [Test]
        public void Check_Taken_IsRemembered_CaseInsensitive()
        {
            var api = new FakeCheck();
            api.Reasons["asha"] = "TAKEN";
            var c = Checker(api);
            Wait(c.Update("Asha"));
            Assert.AreEqual(UsernameState.Taken, c.State);
            Assert.AreEqual("username.taken", c.MessageKey);
            Assert.IsFalse(c.CanContinue);
            Wait(c.Update("ASHA"));
            Assert.AreEqual(UsernameState.Taken, c.State);
            Assert.AreEqual(1, api.Calls.Count, "same name in other case: no second request");
        }

        [Test]
        public void Check_BlockedWord_NotAllowed()
        {
            var api = new FakeCheck();
            api.Reasons["badword1"] = "BLOCKED_WORD";
            var c = Checker(api);
            Wait(c.Update("badword1"));
            Assert.AreEqual(UsernameState.NotAllowed, c.State);
            Assert.AreEqual("username.not_allowed", c.MessageKey);
        }

        [Test]
        public void Check_FormatError_NeverAsksTheServer()
        {
            var api = new FakeCheck();
            var c = Checker(api);
            Wait(c.Update("a b"));
            Assert.AreEqual(UsernameState.Invalid, c.State);
            Assert.AreEqual("username.error.spaces", c.MessageKey);
            Wait(c.Update(""));
            Assert.AreEqual(UsernameState.Empty, c.State);
            Assert.IsNull(c.MessageKey);
            Assert.IsEmpty(api.Calls);
        }

        [Test]
        public void Check_Offline_OrRateLimited_StillAllowsContinue()
        {
            var api = new FakeCheck { FailWith = new ApiException(0, "NETWORK", "offline") };
            var c = Checker(api);
            Wait(c.Update("lotus_star"));
            Assert.AreEqual(UsernameState.Unchecked, c.State);
            Assert.AreEqual("username.check_offline", c.MessageKey);
            Assert.IsTrue(c.CanContinue, "the server checks again when the profile is created");

            api.FailWith = new ApiException(429, "RATE_LIMITED", "slow down");
            Wait(c.Update("lotus_star2"));
            Assert.AreEqual("username.check_later", c.MessageKey);
        }

        [Test]
        public void Check_IsDebounced_AndAnOlderAnswerIsIgnored()
        {
            var api = new FakeCheck();
            api.Reasons["first"] = "TAKEN";
            var gates = new List<TaskCompletionSource<bool>>();
            var c = new UsernameChecker(api.Check, _ =>
            {
                var t = new TaskCompletionSource<bool>();
                gates.Add(t);
                return t.Task;
            });
            var first = c.Update("first");
            Assert.AreEqual(UsernameState.Waiting, c.State, "nothing is checked while typing");
            Assert.IsFalse(c.CanContinue);
            var second = c.Update("second");
            gates[0].SetResult(true);   // the pause after "first" ends late
            Wait(first);
            Assert.IsEmpty(api.Calls, "superseded text is never sent");
            gates[1].SetResult(true);
            Wait(second);
            CollectionAssert.AreEqual(new[] { "second" }, api.Calls);
            Assert.AreEqual(UsernameState.Available, c.State);
        }

        [Test]
        public void Reject_FromProfileCreate_ShowsTheMessage_AndIsRemembered()
        {
            var api = new FakeCheck();
            var c = Checker(api);
            Wait(c.Update("lotus_star"));
            c.Reject("lotus_star", UsernameState.Taken, "username.taken");
            Assert.AreEqual(UsernameState.Taken, c.State);
            Wait(c.Update("Lotus_Star"));
            Assert.AreEqual(UsernameState.Taken, c.State);
            Assert.AreEqual(1, api.Calls.Count);
        }

        // ---- POST /me/profile ----

        [TestCase("USERNAME_TAKEN", 400, ProfileCreateOutcome.Username)]
        [TestCase("USERNAME_BLOCKED_WORD", 400, ProfileCreateOutcome.Username)]
        [TestCase("DUPLICATE", 409, ProfileCreateOutcome.Username)]
        [TestCase("PROFILE_EXISTS", 409, ProfileCreateOutcome.ProfileExists)]
        [TestCase("PARENT_ACCOUNT_REQUIRED", 400, ProfileCreateOutcome.ParentRequired)]
        [TestCase("NETWORK", 0, ProfileCreateOutcome.Network)]
        [TestCase("INTERNAL", 500, ProfileCreateOutcome.Other)]
        [TestCase("DOB_MISSING", 400, ProfileCreateOutcome.Other)]
        public void CreateErrors_Classified(string code, long status, ProfileCreateOutcome expected) =>
            Assert.AreEqual(expected, ProfileCreateErrors.Classify(new ApiException(status, code, "x")));

        [Test]
        public void CreateErrors_UsernameMessage()
        {
            Assert.AreEqual(UsernameState.Taken, ProfileCreateErrors.UsernameStateOf(new ApiException(400, "USERNAME_TAKEN", "x")));
            Assert.AreEqual("username.taken", ProfileCreateErrors.UsernameKey(new ApiException(409, "DUPLICATE", "x")));
            Assert.AreEqual("username.not_allowed", ProfileCreateErrors.UsernameKey(new ApiException(400, "USERNAME_RESERVED", "x")));
            var validation = new ApiException(400, "VALIDATION_ERROR", "x", new[] { new FieldError { field = "username", message = "m" } });
            Assert.AreEqual(ProfileCreateOutcome.Username, ProfileCreateErrors.Classify(validation));
            Assert.AreEqual(UsernameState.Invalid, ProfileCreateErrors.UsernameStateOf(validation));
        }

        [Test]
        public void CreateRequest_SendsUsernameAvatarAndMode_InOneBody()
        {
            var json = JsonConvert.SerializeObject(new CreateProfileRequest { username = "lotus_star", avatarId = 12, mode = "satsang" });
            Assert.AreEqual("{\"username\":\"lotus_star\",\"avatarId\":12,\"mode\":\"satsang\"}", json);
            StringAssert.DoesNotContain("mode", JsonConvert.SerializeObject(new CreateProfileRequest { username = "a", avatarId = 1 }));
        }

        [Test]
        public void CreatedProfile_BecomesActive_WithTheNewAccessToken_ThenHome()
        {
            var session = new AuthResponse
            {
                accessToken = "old", refreshToken = "r", account = new AccountView { accountType = "adult" },
                profiles = new List<ProfileView>(), activeProfileId = null,
            };
            var settings = new UserSettings(new MemoryStore(), new Session { Current = session });
            Assert.AreEqual(StartScreen.ProfileSetup, StartRoute.SignedIn(settings.NeedsProfileSetup, settings.NeedsMode, settings.IsInParentArea));

            AuthService.ApplyNewProfile(session, new CreateProfileResponse
            {
                accessToken = "new", activeProfileId = 42,
                profile = new ProfileView { id = 42, username = "lotus_star", avatarId = 3, ageGroup = "Yuvak/Yuvatis A", mode = "sanatan" },
            });
            Assert.AreEqual("new", session.accessToken);
            Assert.AreEqual("r", session.refreshToken, "the refresh token stays");
            Assert.AreEqual(42, session.activeProfileId);
            Assert.AreEqual("lotus_star", settings.ActiveProfile.username);
            Assert.AreEqual(StartScreen.Home, StartRoute.SignedIn(settings.NeedsProfileSetup, settings.NeedsMode, settings.IsInParentArea));
        }

        // ---- Routing ----

        class Session : IAccountApi
        {
            public AuthResponse Current { get; set; }
            public Task<ProfileView> UpdateProfile(long id, ProfilePatch patch) => Task.FromResult<ProfileView>(null);
            public Task<AccountView> UpdateAccount(AccountPatch patch) => Task.FromResult<AccountView>(null);
        }

        static UserSettings For(string type, List<ProfileView> profiles, long? active) =>
            new UserSettings(new MemoryStore(), new Session
            {
                Current = new AuthResponse { account = new AccountView { accountType = type }, profiles = profiles, activeProfileId = active },
            });

        static StartScreen Route(UserSettings s) => StartRoute.SignedIn(s.NeedsProfileSetup, s.NeedsMode, s.IsInParentArea);

        [Test]
        public void Routing_AfterLoginOrVerify()
        {
            Assert.AreEqual(StartScreen.ProfileSetup, Route(For("adult", new List<ProfileView>(), null)), "independent, no profile → setup");
            Assert.AreEqual(StartScreen.ParentHome, Route(For("parent", new List<ProfileView>(), null)), "parent → Who is playing? (empty state)");
            Assert.AreEqual(StartScreen.Mode, Route(For("adult", new List<ProfileView> { new ProfileView { id = 3 } }, 3)), "profile, no mode → Mode");
            Assert.AreEqual(StartScreen.Home, Route(For("adult", new List<ProfileView> { new ProfileView { id = 3, mode = "satsang" } }, 3)), "complete → Home");
            Assert.AreEqual(StartScreen.ProfileSetup,
                StartRoute.For(BootOutcome.LoggedIn, true, needsProfileSetup: true, needsMode: false, isParentArea: false), "resumed session too");
        }

        // ---- Avatars ----

        static List<AvatarView> SixteenAvatars() => Enumerable.Range(1, 16)
            .Select(i => new AvatarView { id = i, key = (i <= 10 ? "animal_" : "human_") + i.ToString("00"), kind = i <= 10 ? "animal" : "human" })
            .ToList();

        [Test]
        public void AvatarPicker_ShowsAll16_AndSelectsExactlyOne()
        {
            Loc.Load(Loc.English, File.ReadAllText(Path.Combine(LocDir, "en.json")));   // the name pills read "avatar.<id>"
            Loc.Load(Loc.Gujarati, File.ReadAllText(Path.Combine(LocDir, "gu.json")));
            var grid = new VisualElement();
            var picker = new AvatarPicker(grid);
            picker.SetAvatars(SixteenAvatars());
            Assert.AreEqual(16, picker.Count);
            Assert.AreEqual(16, grid.Query(className: AvatarPicker.TileClass).ToList().Count);
            Assert.IsNull(picker.Selected, "nothing chosen at first");

            int changed = 0;
            picker.Changed += _ => changed++;
            picker.Select(5);
            picker.Select(12);
            Assert.AreEqual(12, picker.Selected);
            Assert.IsTrue(picker.IsSelected(12));
            Assert.IsFalse(picker.IsSelected(5));
            Assert.AreEqual(1, grid.Query(className: AvatarPicker.SelectedClass).ToList().Count);
            Assert.AreEqual(2, changed);
            Assert.AreEqual("human", picker.KindOf(12));

            picker.Select(99);
            Assert.AreEqual(12, picker.Selected, "unknown ids are ignored");
        }

        [TestCase(364f, 4)]   // 412 px phone
        [TestCase(382f, 4)]   // widest phones
        [TestCase(472f, 6)]   // tablet / landscape column
        public void AvatarGrid_FourPerRowOnPhones_MoreOnTablets(float width, int columns)
        {
            Assert.AreEqual(columns, AvatarPicker.Columns(width));
            float tile = AvatarPicker.TileWidth(width, columns);
            Assert.LessOrEqual(tile * columns + AvatarPicker.Gap * (columns - 1), width + 0.01f);
        }

        [Test]
        public void AvatarArt_FileNames_And_PlaceholderFallback()
        {
            Assert.AreEqual("Art/avatars/7", AvatarImage.ResourcePath(7));
            Assert.AreEqual("animal", AvatarImage.KindOf(10));
            Assert.AreEqual("human", AvatarImage.KindOf(11));
            var image = new AvatarImage();
            image.Set(7, "animal");
            if (Resources.Load<Texture2D>(AvatarImage.ResourcePath(7)) == null)
                Assert.IsTrue(image.ClassListContains(AvatarImage.PlaceholderClass), "no PNG yet: vector placeholder");
            image.Set(0);
            Assert.IsTrue(image.ClassListContains(AvatarImage.EmptyClass));
        }

        // ---- Age group badge ----

        static readonly string LocDir = Path.Combine(Application.dataPath, "_Project/Localization");

        static void LoadRealStrings()
        {
            Loc.Reset();
            Loc.Load(Loc.English, File.ReadAllText(Path.Combine(LocDir, "en.json")));
            Loc.Load(Loc.Gujarati, File.ReadAllText(Path.Combine(LocDir, "gu.json")));
        }

        [Test]
        public void AgeGroups_AllEightContractNames_InEnglishAndGujarati()
        {
            LoadRealStrings();
            // 12 Dec 2026 (backend 507a0b8): Kishors A + B merged into "Kishors/Kishoris" (13–25).
            var english = new[]
            {
                "Shishu", "Bals/Balikas A", "Bals/Balikas B", "Bals/Balikas C", "Kishors/Kishoris",
                "Yuvak/Yuvatis A", "Yuvaks/Yuvatis B", "Vadil",
            };
            CollectionAssert.AreEqual(english, AgeGroups.ServerKeys, "same keys as backend src/utils/ageGroup.js");
            // What English shows (en.json) = the backend's labels (AGE_GROUPS[].label), not the keys.
            var englishLabels = new[]
            {
                "Shishu", "Bals/Balikas A", "Bals/Balikas B", "Bals/Balikas C", "Kishor/Kishori",
                "Yuvak/Yuvati A", "Yuvak/Yuvati B", "Vadil",
            };
            Loc.SetLanguage(Loc.Gujarati);
            Assert.AreEqual("કિશોર/કિશોરી", Loc.Get("age_group.kishor"));
            Assert.AreEqual("યુવક/યુવતી A", Loc.Get("age_group.yuvak_a"));
            Assert.AreEqual("યુવક/યુવતી B", Loc.Get("age_group.yuvak_b"));
            var gujarati = new HashSet<string>();
            for (int i = 0; i < AgeGroups.ServerKeys.Length; i++)
            {
                var group = AgeGroups.ServerKeys[i];
                var key = AgeGroups.LocKey(group);
                Assert.IsNotNull(key, group);
                Loc.SetLanguage(Loc.English);
                Assert.AreEqual(englishLabels[i], Loc.Get(key), "English shows the contract name");
                Loc.SetLanguage(Loc.Gujarati);
                var gu = Loc.Get(key);
                Assert.IsTrue(gu.Any(ch => ch >= '઀' && ch <= '૿'), $"{key} has Gujarati text");
                Assert.IsTrue(gujarati.Add(gu), $"{key}: Gujarati name used twice");
            }
            Assert.IsNull(AgeGroups.LocKey("Unknown"));
            Assert.IsNull(AgeGroups.LocKey(null));
        }

        [Test]
        public void AgeGroupBadge_ShowsTheServerGroup_HiddenWhenUnknown()
        {
            LoadRealStrings();
            Loc.SetLanguage(Loc.English);
            var badge = new AgeGroupBadge();
            badge.SetGroup("Kishors/Kishoris");
            Assert.AreEqual("Kishor/Kishori", badge.text);
            Assert.AreEqual(DisplayStyle.Flex, badge.style.display.value);
            badge.SetGroup(null);
            Assert.AreEqual(DisplayStyle.None, badge.style.display.value);
        }

        [TestCase("Kishors/Kishoris A")]
        [TestCase("Kishors/Kishoris B")]
        public void AgeGroupBadge_RetiredKishorKeys_ShowTheKishorLabel_NeverHidden(string retired)
        {
            LoadRealStrings();
            Assert.AreEqual(AgeGroups.Kishor, AgeGroups.Normalize(retired));
            Assert.AreEqual("age_group.kishor", AgeGroups.LocKey(retired));
            CollectionAssert.DoesNotContain(AgeGroups.ServerKeys, retired, "no longer a current key");
            var badge = new AgeGroupBadge();
            badge.SetGroup(retired);
            Loc.SetLanguage(Loc.English);
            Assert.AreEqual("Kishor/Kishori", badge.text);
            Assert.AreEqual(DisplayStyle.Flex, badge.style.display.value);
            Loc.SetLanguage(Loc.Gujarati);
            badge.SetGroup(retired);
            Assert.AreEqual("કિશોર/કિશોરી", badge.text);
            Loc.SetLanguage(Loc.English);
        }

        [Test]
        public void AgeGroups_RetiredLocKeysAreGone_FromBothLanguages()
        {
            foreach (var file in new[] { "en.json", "gu.json" })
            {
                var json = File.ReadAllText(Path.Combine(LocDir, file));
                StringAssert.DoesNotContain("age_group.kishors_a", json, file);
                StringAssert.DoesNotContain("age_group.kishors_b", json, file);
                StringAssert.Contains("\"age_group.kishor\"", json, file);
            }
        }

        // ---- Date of birth: never kept or logged ----

        [Test]
        public void ProfileFromServer_DropsTheDob()
        {
            Assert.IsNull(typeof(ProfileView).GetField("dob"), "the app has no place to keep a DOB");
            var p = JsonConvert.DeserializeObject<ProfileView>("{\"id\":1,\"username\":\"a\",\"ageGroup\":\"Vadil\",\"dob\":\"1950-01-01\"}");
            Assert.AreEqual("Vadil", p.ageGroup);
            StringAssert.DoesNotContain("1950", JsonConvert.SerializeObject(p));
        }

        [Test]
        public void NoLogLine_InProfileCode_MentionsDobOrUsernameValues()
        {
            var risky = new System.Text.RegularExpressions.Regex(@"(Debug\.Log\w*|BootLog\.\w+)\(.*(dob|birth|username|Checker\.Name|\.Value)",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            var scripts = Path.Combine(Application.dataPath, "_Project/Scripts");
            foreach (var file in Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories))
            foreach (var line in File.ReadAllLines(file))
                Assert.IsFalse(risky.IsMatch(line), $"{Path.GetFileName(file)} may log personal data: {line.Trim()}");
        }
    }
}
