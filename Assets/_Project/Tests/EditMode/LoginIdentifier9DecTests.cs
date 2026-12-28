using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Login with "Email or username" (9 Dec 2026; backend POST /auth/login { identifier, password }): any format, trimmed,
    /// the normal keyboard; 401 → "Username/email or password is incorrect", 429 → "wait a few minutes"; Forgot password
    /// still asks for the email.
    /// </summary>
    public class LoginIdentifier9DecTests
    {
        static string Source(string relative) => File.ReadAllText(Path.Combine(Application.dataPath, "_Project", relative));

        static JObject Table(string language) => JObject.Parse(Source("Localization/" + language + ".json"));

        // ---- The request ----

        [Test]
        public void Payload_IsIdentifierAndPassword_Trimmed()
        {
            var json = JObject.Parse(JsonConvert.SerializeObject(AuthService.LoginBody("  Radha_7 \n", " pass word1 ")));
            CollectionAssert.AreEquivalent(new[] { "identifier", "password" }, json.Properties().Select(p => p.Name));
            Assert.AreEqual("Radha_7", (string)json["identifier"], "trimmed");
            Assert.AreEqual(" pass word1 ", (string)json["password"], "the password is sent exactly as typed");
            Assert.IsNull(json["email"], "the old field is no longer sent");

            var email = AuthService.LoginBody("asha@example.com", "secret123");
            Assert.AreEqual("asha@example.com", email.identifier, "an email goes in the same field");
            StringAssert.Contains("LoginBody(identifier, password)", Source("Scripts/Networking/AuthService.cs"));
        }

        [TestCase("Radha_7", true)]
        [TestCase("asha@example.com", true)]
        [TestCase("not-an-email@", true)]   // never forced into email format: the server decides
        [TestCase("   ", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void Identifier_AnyFormat_NotEmpty(string value, bool ok)
        {
            Assert.AreEqual(ok, AuthValidation.Identifier(value) == null);
            Assert.AreEqual(ok ? null : "validation.identifier", AuthValidation.Identifier(value));
        }

        [Test]
        public void Identifier_TooLong_IsRefused()
        {
            Assert.IsNull(AuthValidation.Identifier(new string('a', AuthValidation.IdentifierMax)));
            Assert.AreEqual("validation.identifier", AuthValidation.Identifier(new string('a', AuthValidation.IdentifierMax + 1)));
        }

        // ---- The field ----

        [Test]
        public void Field_EmailOrUsername_NormalKeyboard()
        {
            var root = Resources.Load<VisualTreeAsset>("Screens/Login").Instantiate();
            var field = root.Q<TextField>("identifier");
            Assert.IsNotNull(field);
            Assert.IsNull(root.Q<TextField>("email"), "no email-only field");
            Assert.AreEqual("#login.identifier", field.label);
            Assert.AreEqual("#login.identifier_placeholder", field.textEdition.placeholder);

            var form = new VisualElement();
            var t = new TextField { name = "f" };
            form.Add(t);
            new FormField(form, "f", FieldKind.Identifier, AuthValidation.Identifier);
            Assert.AreEqual(TouchScreenKeyboardType.Default, t.textEdition.keyboardType, "no email keyboard");
            Assert.IsFalse(t.textEdition.autoCorrection, "names and emails are never autocorrected");

            var login = Source("Scripts/UI/Screens/LoginScreen.cs");
            StringAssert.Contains("new FormField(Root, \"identifier\", FieldKind.Identifier, AuthValidation.Identifier)", login);
            StringAssert.DoesNotContain("AuthValidation.Email", login, "never forced into email format");
            StringAssert.Contains("string address = identifier.Trimmed;", login);
        }

        [Test]
        public void Texts_EnglishAndGujarati()
        {
            var en = Table("en");
            var gu = Table("gu");
            Assert.AreEqual("Email or username", (string)en["login.identifier"]);
            Assert.AreEqual("ઈમેલ અથવા યુઝરનેમ", (string)gu["login.identifier"]);
            Assert.AreEqual("Username/email or password is incorrect.", (string)en["login.error.invalid"]);
            Assert.AreEqual("Too many attempts. Please wait a few minutes and try again.", (string)en["login.error.too_many"]);
            foreach (var key in new[] { "login.identifier", "login.identifier_placeholder", "validation.identifier", "login.error.invalid",
                         "login.error.too_many", "forgot.email_label" })
            {
                Assert.IsNotEmpty((string)en[key], "en " + key);
                Assert.IsNotEmpty((string)gu[key], "gu " + key);
                Assert.AreNotEqual((string)en[key], (string)gu[key], "translated: " + key);
            }
        }

        // ---- Errors ----

        [TestCase(401, "INVALID_CREDENTIALS", "login.error.invalid")]
        [TestCase(401, "SOMETHING_ELSE", "login.error.invalid")]
        [TestCase(429, "RATE_LIMITED", "login.error.too_many")]
        [TestCase(429, "SOMETHING_NEW", "login.error.too_many")]
        [TestCase(0, "NETWORK", "auth.error.network")]
        [TestCase(503, "ERROR", "auth.error.server")]
        [TestCase(403, "EMAIL_NOT_VERIFIED", "auth.error.not_verified")]
        public void LoginErrors(long status, string code, string expected) =>
            Assert.AreEqual(expected, AuthErrors.LoginMessageKey(new ApiException(status, code, "server text")));

        [Test]
        public void LoginErrors_NeverSayWhichPartWasWrong_OtherScreensKeepTheirTexts()
        {
            Loc.Reset();
            try
            {
                Loc.Load(Loc.English, Source("Localization/en.json"));
                var text = Loc.Get(AuthErrors.LoginMessageKey(new ApiException(401, "INVALID_CREDENTIALS", "x")));
                StringAssert.Contains("Username/email or password", text);
            }
            finally { Loc.Reset(); }
            Assert.AreEqual("auth.error.invalid_credentials", AuthErrors.MessageKey(new ApiException(401, "INVALID_CREDENTIALS", "x")),
                "e.g. Change password's wrong current password keeps its own text");
            StringAssert.Contains("ShowFormError(AuthErrors.LoginMessageKey(e));", Source("Scripts/UI/Screens/LoginScreen.cs"));
        }

        // ---- Forgot password ----

        [Test]
        public void ForgotPassword_StillAsksForTheEmail()
        {
            var root = Resources.Load<VisualTreeAsset>("Screens/ForgotPassword").Instantiate();
            Assert.AreEqual("#forgot.email_label", root.Q<TextField>("email").label);
            Assert.AreEqual("Your account email", (string)Table("en")["forgot.email_label"]);
            StringAssert.Contains("new FormField(Root, \"email\", FieldKind.Email, AuthValidation.ForgotEmail)",
                Source("Scripts/UI/Screens/ForgotPasswordScreen.cs"), "an email (a username is sent too: the server answers ASK_PARENT, ChildLogin28DecTests)");
            Assert.IsTrue(AuthValidation.LooksLikeEmail("asha@example.com"));
            Assert.IsFalse(AuthValidation.LooksLikeEmail("Radha_7"), "a username is never pre-filled as the email");
            StringAssert.Contains("AuthValidation.LooksLikeEmail(identifier.Trimmed) ? identifier.Trimmed : null",
                Source("Scripts/UI/Screens/LoginScreen.cs"));
        }
    }
}
