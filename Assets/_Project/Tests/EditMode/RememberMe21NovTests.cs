using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Networking;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// 21 Nov 2026: Login "Remember me" works across app restarts. On: the session resumes and the email is pre-filled.
    /// Off: the session ends with the app; the next start opens Login with an empty email. The switch is remembered
    /// (default on). Log out always clears the tokens; the password is never stored.
    /// A "restart" = a new <see cref="SecureTokenStore"/> + <see cref="LoginMemory"/> over the same device stores, as
    /// AppBootstrap.Start builds them (ApplyAtStart before Boot resumes anything).
    /// </summary>
    public class RememberMe21NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        const string Email = "radha@example.com";

        MemorySecureStore secure;
        MemoryStore plain;
        SecureTokenStore tokens;
        LoginMemory memory;

        [SetUp]
        public void SetUp()
        {
            secure = new MemorySecureStore();
            plain = new MemoryStore();
            Start();
        }

        /// <summary>App start (cold): the stores AppBootstrap creates, then "Remember me" applied before the resume.</summary>
        void Start()
        {
            tokens = new SecureTokenStore(secure, plain);
            memory = new LoginMemory(plain, new SecureKeyValueStore(secure));
            memory.ApplyAtStart(tokens);
        }

        /// <summary>A successful login, as AuthService.Store + the AppServices PasswordSignIn handler do it.</summary>
        void LogIn(bool remember, string refresh = "r1")
        {
            memory.SetRememberMe(remember);          // the switch as the user left it (LoginScreen saves on change)
            tokens.Persist = remember;               // AuthService.Store: before the token is set
            tokens.AccessToken = "a";
            tokens.RefreshToken = refresh;
            memory.SignedIn(Email, tokens.Persist);  // AppServices: auth.PasswordSignIn
        }

        /// <summary>Log out, as AuthService.ForgetSession + the SessionForgotten handler do it.</summary>
        void LogOut()
        {
            tokens.Clear();
            tokens.Persist = true;
            memory.SignedOut();
        }

        StartScreen Route(bool resumed) =>
            StartRoute.For(resumed ? BootOutcome.LoggedIn : BootOutcome.LoggedOut, true, false, false, false, false, memory.OpensLoginAtStart);

        bool Resumes => !string.IsNullOrEmpty(tokens.RefreshToken);

        [Test]
        public void Default_SwitchOn_NoEmail_Welcome()
        {
            Assert.IsTrue(memory.RememberMe, "on by default");
            Assert.IsNull(memory.Email);
            Assert.IsFalse(Resumes);
            Assert.AreEqual(StartScreen.Welcome, Route(false));
        }

        [Test]
        public void On_RestartStaysLoggedIn_EmailPrefilled_SwitchStaysOn()
        {
            LogIn(remember: true);
            Start();
            Assert.IsTrue(Resumes, "the refresh token survived the restart");
            Assert.AreEqual("r1", tokens.RefreshToken);
            Assert.AreEqual(StartScreen.Home, Route(true));
            Assert.AreEqual(Email, memory.Email, "email pre-filled next time");
            Assert.IsTrue(memory.RememberMe);

            tokens.RefreshToken = "r2";   // rotated by /auth/refresh
            Start();
            Assert.AreEqual("r2", tokens.RefreshToken, "rotated tokens are kept too");
        }

        [Test]
        public void Off_RestartOpensLogin_NoTokens_NoEmail_SwitchStaysOff()
        {
            LogIn(remember: false);
            Assert.AreEqual("r1", tokens.RefreshToken, "the session works while the app runs");
            Assert.IsNull(secure.Get(SecureTokenStore.RefreshKey), "never written to storage");

            Start();
            Assert.IsFalse(Resumes, "no session after the restart");
            Assert.AreEqual(StartScreen.Login, Route(false), "Login, not Welcome");
            Assert.IsNull(memory.Email, "email not pre-filled");
            Assert.IsFalse(memory.RememberMe, "the switch stays off");

            Start();
            Assert.AreEqual(StartScreen.Login, Route(false), "every later start too, until the next login");
        }

        [Test]
        public void Off_ATokenLeftInStorage_IsClearedAtStart()
        {
            LogIn(remember: false);
            secure.Set(SecureTokenStore.RefreshKey, "leftover");   // e.g. a crash in between
            Start();
            Assert.IsNull(tokens.RefreshToken);
            Assert.IsNull(secure.Get(SecureTokenStore.RefreshKey));
        }

        [Test]
        public void OffThenOn_RemembersAgain()
        {
            LogIn(remember: false);
            Start();
            LogIn(remember: true, refresh: "r9");
            Start();
            Assert.AreEqual("r9", tokens.RefreshToken);
            Assert.AreEqual(StartScreen.Home, Route(true));
            Assert.AreEqual(Email, memory.Email);
        }

        [Test]
        public void OnThenSwitchedOff_ForgetsTheEmailAtOnce()
        {
            LogIn(remember: true);
            memory.SetRememberMe(false);
            Assert.IsNull(secure.Get(LoginMemory.EmailKey));
            Assert.IsNull(memory.Email);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void LogOut_AlwaysClearsTheTokens_NextStartWelcome(bool remember)
        {
            LogIn(remember);
            LogOut();
            Assert.IsNull(secure.Get(SecureTokenStore.RefreshKey));
            Start();
            Assert.IsFalse(Resumes);
            Assert.AreEqual(StartScreen.Welcome, Route(false));
            Assert.AreEqual(remember, memory.RememberMe, "the switch stays as it was");
            Assert.AreEqual(remember ? Email : null, memory.Email, "on: the email stays for the next login");
        }

        [Test]
        public void SignUpVerification_AlwaysRemembers_EvenWithTheSwitchOff()
        {
            memory.SetRememberMe(false);
            tokens.Persist = true;   // VerifyEmail after sign-up: remember = true
            tokens.RefreshToken = "s1";
            memory.SignedIn(Email, tokens.Persist);
            Start();
            Assert.AreEqual("s1", tokens.RefreshToken, "a new account stays signed in");
            Assert.IsFalse(memory.OpensLoginAtStart);
        }

        [Test]
        public void AccountDeleted_ForgetsTheEmail()
        {
            LogIn(remember: true);
            memory.ForgetAccount();
            LogOut();
            Start();
            Assert.IsNull(memory.Email);
            Assert.AreEqual(StartScreen.Welcome, Route(false));
        }

        [Test]
        public void NewInstall_WipesTheRememberedEmail()
        {
            LogIn(remember: true);
            SecureStorage.ResetIfNewInstall(secure, new MemoryStore());   // no install marker: a fresh install (iOS keeps the Keychain)
            Assert.IsNull(secure.Get(LoginMemory.EmailKey));
        }

        [Test]
        public void StartRoute_FirstLaunchAndExploreStillWin()
        {
            LogIn(remember: false);
            Assert.AreEqual(StartScreen.Language, StartRoute.For(BootOutcome.LoggedOut, false, false, false, false, false, true));
            Assert.AreEqual(StartScreen.ExploreHome, StartRoute.For(BootOutcome.LoggedOut, true, false, false, false, true, true));
            Assert.AreEqual(StartScreen.Offline, StartRoute.For(BootOutcome.Offline, true, false, false, false, false, true));
        }

        [Test]
        public void Wiring_PasswordNeverStored_EmailOnlyInSecureStorage()
        {
            var services = Source("Scripts/Core/AppServices.cs");
            StringAssert.Contains("auth.PasswordSignIn += () => LoginMemory?.SignedIn(Auth.Current?.account?.email, Api.Tokens.Persist);", services);
            StringAssert.Contains("LoginMemory?.SignedOut();", services);
            StringAssert.Contains("LoginMemory?.ForgetAccount();", services);
            StringAssert.Contains("case StartScreen.Login:", services);

            var boot = Source("Scripts/Core/AppBootstrap.cs");
            int apply = boot.IndexOf("loginMemory.ApplyAtStart(api.Tokens);", System.StringComparison.Ordinal);
            Assert.Greater(apply, 0);
            Assert.Less(apply, boot.IndexOf("Boot();", System.StringComparison.Ordinal), "before the stored session is resumed");
            StringAssert.Contains("new LoginMemory(prefs, new SecureKeyValueStore(secure))", boot, "email in secure storage, switch in plain prefs");
            StringAssert.Contains("Context.LoginMemory.OpensLoginAtStart", boot);

            var login = Source("Scripts/UI/Screens/LoginScreen.cs");
            StringAssert.Contains("memory?.Email", login);
            StringAssert.Contains("App.LoginMemory?.SetRememberMe(on)", login);

            var code = Source("Scripts/Core/LoginMemory.cs");
            Assert.IsFalse(Regex.IsMatch(code, @"password", RegexOptions.IgnoreCase) && Regex.IsMatch(code, @"\.Set\([^)]*password", RegexOptions.IgnoreCase),
                "the password is never stored");
            StringAssert.Contains("secure.Set(EmailKey", code);
            StringAssert.DoesNotContain("plain.Set(EmailKey", code);
        }
    }
}
