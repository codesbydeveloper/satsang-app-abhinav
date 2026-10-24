using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;

namespace SatsangSpark.Tests
{
    public class AuthTests
    {
        // ---- Validation (mirrors the backend: src/utils/schemas.js) ----

        [TestCase("asha@example.com", true)]
        [TestCase("  asha@example.org  ", true)]
        [TestCase("asha@example", false)]
        [TestCase("asha example.com", false)]
        [TestCase("@example.com", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void Email(string email, bool valid) => Assert.AreEqual(valid, AuthValidation.Email(email) == null);

        [TestCase("abcdefg1", null)]                          // 8, letter + number
        [TestCase("abc1", "validation.password_length")]      // too short
        [TestCase("abcdefgh", "validation.password_number")]  // no number
        [TestCase("12345678", "validation.password_letter")]  // no letter
        [TestCase("ગુજરાતી12", null)]                          // Gujarati letters count as letters (same as the server)
        public void Password(string password, string expected) => Assert.AreEqual(expected, AuthValidation.Password(password));

        [Test]
        public void Password_LongerThan72_IsRejected()
        {
            Assert.AreEqual("validation.password_length", AuthValidation.Password(new string('a', 72) + "1"));
            Assert.IsNull(AuthValidation.Password(new string('a', 71) + "1"));
        }

        [Test]
        public void PasswordsMatch()
        {
            Assert.IsNull(AuthValidation.PasswordsMatch("abcdefg1", "abcdefg1"));
            Assert.AreEqual("validation.password_match", AuthValidation.PasswordsMatch("abcdefg1", "abcdefg2"));
        }

        [TestCase("", true)]                  // optional
        [TestCase("+1 (555) 123-4567", true)]
        [TestCase("98765 43210", true)]
        [TestCase("12345", false)]
        [TestCase("call me", false)]
        public void Phone(string phone, bool valid) => Assert.AreEqual(valid, AuthValidation.Phone(phone) == null);

        [TestCase("123456", true)]
        [TestCase("12345", false)]
        [TestCase("12345a", false)]
        public void Code(string code, bool valid) => Assert.AreEqual(valid, AuthValidation.Code(code) == null);

        [TestCase("123 456", "123456")]
        [TestCase("Your code: 654321.", "654321")]
        [TestCase("1234567890", "123456")]
        public void CleanCode_KeepsSixDigits_ForPaste(string pasted, string expected) =>
            Assert.AreEqual(expected, AuthValidation.CleanCode(pasted));

        [Test]
        public void RegisterForm_Parent_Needs18Plus_NoBirthday()
        {
            bool Valid(bool adult = true, bool policy = true, string phone = "", string confirm = "abcdefg1") =>
                AuthValidation.RegisterFormValid("p@example.com", "abcdefg1", confirm, phone, "parent", adult, policy, hasDob: false);

            Assert.IsTrue(Valid());
            Assert.IsFalse(Valid(adult: false), "parents confirm they are 18 or older");
            Assert.IsFalse(Valid(policy: false), "privacy policy required");
            Assert.IsFalse(Valid(confirm: "abcdefg2"), "passwords must match");
            Assert.IsFalse(Valid(phone: "12"), "a phone, if given, must be valid");
        }

        [Test]
        public void RegisterForm_Independent_NeedsBirthday_No18PlusSwitch()
        {
            Assert.IsTrue(AuthValidation.RegisterFormValid("i@example.com", "abcdefg1", "abcdefg1", "", "adult",
                confirmAdult: false, acceptPolicy: true, hasDob: true), "teens at/above the consent age: no 18+ switch");
            Assert.IsFalse(AuthValidation.RegisterFormValid("i@example.com", "abcdefg1", "abcdefg1", "", "adult",
                confirmAdult: true, acceptPolicy: true, hasDob: false), "the birthday step must come first");
            Assert.IsFalse(AuthValidation.RegisterFormValid("i@example.com", "abcdefg1", "abcdefg1", "", null, true, true, true));
        }

        // ---- Age gate (neutral; consent age from the server) ----

        static readonly System.DateTime Today = new System.DateTime(2026, 10, 23);

        [TestCase(2013, 10, 23, false)]   // 13 today: may hold an independent account
        [TestCase(2013, 10, 24, true)]    // 13 tomorrow: still 12
        [TestCase(2000, 1, 1, false)]
        [TestCase(2020, 5, 5, true)]
        public void AgeGate_ConsentAge13(int y, int m, int d, bool needsParent) =>
            Assert.AreEqual(needsParent, AgeGate.NeedsParentAccount(new System.DateTime(y, m, d), Today, 13));

        [Test]
        public void AgeGate_UsesTheServerConsentAge_AndFallsBackTo13()
        {
            var dob = new System.DateTime(2010, 1, 1);   // 16
            Assert.IsFalse(AgeGate.NeedsParentAccount(dob, Today, 16));
            Assert.IsTrue(AgeGate.NeedsParentAccount(dob, Today, 17), "a region with a higher consent age");
            Assert.IsFalse(AgeGate.NeedsParentAccount(new System.DateTime(2013, 1, 1), Today, 0), "unknown → 13");
        }

        [TestCase(null, 5, 2000, "birthday.incomplete")]
        [TestCase(31, 2, 2000, "birthday.invalid")]      // 31 February
        [TestCase(29, 2, 2001, "birthday.invalid")]      // not a leap year
        [TestCase(29, 2, 2000, null)]                    // leap year
        [TestCase(24, 10, 2026, "birthday.invalid")]     // tomorrow
        [TestCase(1, 1, 1899, "birthday.invalid")]       // before the server's lower bound
        [TestCase(23, 10, 2026, null)]                   // today (age 0) is a real date; the age gate decides
        public void Birthday_Validation(int? day, int? month, int? year, string expected) =>
            Assert.AreEqual(expected, AgeGate.Birthday(day, month, year, Today, out _));

        [Test]
        public void Birthday_IsSentAsIsoDate()
        {
            Assert.IsNull(AgeGate.Birthday(5, 3, 2001, Today, out var dob));
            Assert.AreEqual("2001-03-05", AgeGate.ToIso(dob));
        }

        [Test]
        public void RegisterRequest_Independent_SendsDob_Parent_DoesNot()
        {
            var settings = new Newtonsoft.Json.JsonSerializerSettings { NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore };
            var independent = Newtonsoft.Json.JsonConvert.SerializeObject(new RegisterRequest { accountType = "adult", dob = "2001-03-05" }, settings);
            StringAssert.Contains("\"dob\":\"2001-03-05\"", independent);
            StringAssert.DoesNotContain("confirmAdult", independent);
            var parent = Newtonsoft.Json.JsonConvert.SerializeObject(new RegisterRequest { accountType = "parent", confirmAdult = true }, settings);
            StringAssert.DoesNotContain("dob", parent);
        }

        [Test]
        public void ParentAccountRequired_HasTheFriendlyMessage()
        {
            Assert.AreEqual("age_gate.message", AuthErrors.MessageKey(new ApiException(400, "PARENT_ACCOUNT_REQUIRED", "x")));
        }

        // ---- Error code → message ----

        [TestCase(401, "INVALID_CREDENTIALS", "auth.error.invalid_credentials")]
        [TestCase(403, "EMAIL_NOT_VERIFIED", "auth.error.not_verified")]
        [TestCase(409, "EMAIL_TAKEN", "auth.error.email_taken")]
        [TestCase(400, "CODE_INVALID", "auth.error.code_invalid")]
        [TestCase(429, "CODE_LOCKED", "auth.error.code_locked")]
        [TestCase(429, "RATE_LIMITED", "auth.error.rate_limited")]
        [TestCase(429, "SOMETHING_NEW", "auth.error.rate_limited")]
        [TestCase(0, "NETWORK", "auth.error.network")]
        [TestCase(503, "ERROR", "auth.error.server")]
        [TestCase(400, "VALIDATION_ERROR", "auth.error.validation")]
        [TestCase(418, "UNKNOWN", "common.error")]
        public void ErrorMessage(long status, string code, string expected) =>
            Assert.AreEqual(expected, AuthErrors.MessageKey(new ApiException(status, code, "server text")));

        [Test]
        public void ErrorField_PointsAtTheRightInput()
        {
            Assert.AreEqual("email", AuthErrors.FieldOf(new ApiException(409, "EMAIL_TAKEN", "x")));
            Assert.AreEqual("code", AuthErrors.FieldOf(new ApiException(400, "CODE_INVALID", "x")));
            Assert.IsNull(AuthErrors.FieldOf(new ApiException(401, "INVALID_CREDENTIALS", "x")), "login errors never point at one field");

            var badPassword = new ApiException(400, "VALIDATION_ERROR", "x",
                new List<FieldError> { new FieldError { field = "newPassword", message = "Include at least one number" } });
            Assert.AreEqual("password", AuthErrors.FieldOf(badPassword));
            Assert.AreEqual("auth.password_hint", AuthErrors.MessageKey(badPassword));
        }

        [Test]
        public void ParseError_ReadsValidationDetails()
        {
            var e = ApiClient.ParseError(400,
                "{\"error\":{\"code\":\"VALIDATION_ERROR\",\"message\":\"Some fields are invalid\",\"details\":[{\"field\":\"phone\",\"message\":\"Enter a valid phone number\"}]}}");
            Assert.AreEqual(1, e.Details.Count);
            Assert.AreEqual("phone", e.Details[0].field);
            Assert.AreEqual("phone", AuthErrors.FieldOf(e));
        }

        [Test]
        public void ParseError_WithoutDetails_HasEmptyList()
        {
            Assert.IsEmpty(ApiClient.ParseError(401, "{\"error\":{\"code\":\"INVALID_CREDENTIALS\",\"message\":\"x\"}}").Details);
        }

        [Test]
        public void RegisterRequest_SendsPhoneOnlyWhenGiven()
        {
            var settings = new Newtonsoft.Json.JsonSerializerSettings { NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore };
            var without = Newtonsoft.Json.JsonConvert.SerializeObject(new RegisterRequest { email = "a@b.co", accountType = "parent" }, settings);
            StringAssert.DoesNotContain("phone", without);
            var with = Newtonsoft.Json.JsonConvert.SerializeObject(new RegisterRequest { email = "a@b.co", phone = "+1 555 1234567" }, settings);
            StringAssert.Contains("\"phone\":\"+1 555 1234567\"", with);
        }

        // ---- Where a signed-in user goes ----

        [TestCase(true, true, StartScreen.ProfileSetup)]   // no profile: profile first (the mode belongs to the profile)
        [TestCase(true, false, StartScreen.ProfileSetup)]
        [TestCase(false, true, StartScreen.Mode)]
        [TestCase(false, false, StartScreen.Home)]
        public void SignedIn_Route(bool needsProfile, bool needsMode, StartScreen expected) =>
            Assert.AreEqual(expected, StartRoute.SignedIn(needsProfile, needsMode));

        class Session : IAccountApi
        {
            public AuthResponse Current { get; set; }
            public Task<ProfileView> UpdateProfile(long id, ProfilePatch patch) => Task.FromResult<ProfileView>(null);
            public Task<AccountView> UpdateAccount(AccountPatch patch) => Task.FromResult<AccountView>(null);
        }

        static UserSettings SettingsFor(string accountType, List<ProfileView> profiles, long? active) =>
            new UserSettings(new MemoryStore(), new Session
            {
                Current = new AuthResponse { account = new AccountView { accountType = accountType }, profiles = profiles, activeProfileId = active },
            });

        [Test]
        public void LoginRouting_FromTheSession()
        {
            Loc.Reset();
            // Adult without a profile (backend change pending) → profile setup.
            var adultNoProfile = SettingsFor("adult", new List<ProfileView>(), null);
            Assert.AreEqual(StartScreen.ProfileSetup, StartRoute.SignedIn(adultNoProfile.NeedsProfileSetup, adultNoProfile.NeedsMode));

            // Parent without children → "Who is playing?" (empty state: Add your first child).
            var parentNoChildren = SettingsFor("parent", new List<ProfileView>(), null);
            Assert.AreEqual(StartScreen.ParentHome,
                StartRoute.SignedIn(parentNoChildren.NeedsProfileSetup, parentNoChildren.NeedsMode, parentNoChildren.IsInParentArea));

            // Adult with a profile but no mode → Mode.
            var adultNoMode = SettingsFor("adult", new List<ProfileView> { new ProfileView { id = 3 } }, 3);
            Assert.AreEqual(StartScreen.Mode, StartRoute.SignedIn(adultNoMode.NeedsProfileSetup, adultNoMode.NeedsMode));

            // Adult with profile and mode → Home.
            var ready = SettingsFor("adult", new List<ProfileView> { new ProfileView { id = 3, mode = "satsang" } }, 3);
            Assert.AreEqual(StartScreen.Home, StartRoute.SignedIn(ready.NeedsProfileSetup, ready.NeedsMode));

            // Parent in parent mode with children → "Who is playing?" (no active playable profile, so no mode question).
            var parent = SettingsFor("parent", new List<ProfileView> { new ProfileView { id = 9, isChild = true } }, null);
            Assert.AreEqual(StartScreen.ParentHome, StartRoute.SignedIn(parent.NeedsProfileSetup, parent.NeedsMode, parent.IsInParentArea));
        }

        [Test]
        public void NoLogLine_PrintsPasswordsCodesDobOrFieldValues()
        {
            var scripts = System.IO.Path.Combine(UnityEngine.Application.dataPath, "_Project/Scripts");
            var risky = new System.Text.RegularExpressions.Regex(@"(Debug\.Log\w*|BootLog\.\w+)\(.*(password|\.Value|code\.|request|newPassword|dob|birth)",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            foreach (var file in System.IO.Directory.GetFiles(scripts, "*.cs", System.IO.SearchOption.AllDirectories))
            foreach (var line in System.IO.File.ReadAllLines(file))
                Assert.IsFalse(risky.IsMatch(line), $"{System.IO.Path.GetFileName(file)} may log a secret: {line.Trim()}");
        }

        [Test]
        public void LoggedOut_NeedsNoProfileSetup()
        {
            Assert.IsFalse(new UserSettings(new MemoryStore(), new Session()).NeedsProfileSetup);
        }
    }
}
