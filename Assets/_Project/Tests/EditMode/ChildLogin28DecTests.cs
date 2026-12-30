using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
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
    /// A child's own login (28 Dec 2026; backend docs/postman-child-login): the child's session opens Home, hides and never
    /// sends what only the parent may do, CHILD_SESSION_FORBIDDEN → friendly message + one screen back, ASK_PARENT in Forgot
    /// password, the parent's controls (on / off with consent, password, log out all devices) behind the Parent PIN, and
    /// the optional offer after Add child.
    /// </summary>
    public class ChildLogin28DecTests
    {
        const string Json = ".json", Cs = ".cs", Uxml = ".uxml";

        static string Source(string relative) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "_Project", relative)).Replace("\r\n", "\n");
        static string Screen(string name) => Source("Scripts/UI/Screens/" + name + Cs);
        static JObject Strings(string language) => JObject.Parse(Source("Localization/" + language + Json));

        sealed class FakeAccount : IAccountApi
        {
            public AuthResponse Current { get; set; }
            public int Calls;

            public Task<ProfileView> UpdateProfile(long profileId, ProfilePatch patch)
            {
                Calls++;
                return Task.FromResult<ProfileView>(null);
            }

            public Task<AccountView> UpdateAccount(AccountPatch patch)
            {
                Calls++;
                return Task.FromResult(Current.account);
            }
        }

        sealed class PlainScreen : AppScreen
        {
            protected override string UxmlPath => null;
            protected override VisualElement CreateRoot() => new VisualElement();
            public override bool AutoBackArrow => false;
        }

        [SetUp]
        public void SetUp()
        {
            Loc.Reset();
            foreach (var language in new[] { Loc.English, Loc.Gujarati }) Loc.Load(language, Source("Localization/" + language + Json));
        }

        [TearDown]
        public void TearDown() => Loc.Reset();

        /// <summary>POST /auth/login as a child, as the server sends it (no id, no email, no date of birth).</summary>
        static AuthResponse ChildAnswer(string mode = "satsang") => ApiClient.Deserialize<AuthResponse>(new JObject
        {
            ["accessToken"] = "a",
            ["refreshToken"] = "r",
            ["account"] = new JObject { ["accountType"] = "child", ["language"] = "en" },
            ["profiles"] = new JArray(new JObject
            {
                ["id"] = 12, ["username"] = "little_ram", ["avatarId"] = 3, ["isChild"] = true, ["language"] = "gu", ["mode"] = mode,
            }),
            ["activeProfileId"] = 12,
        }.ToString());

        static AuthResponse ParentAnswer(long? active) => new AuthResponse
        {
            account = new AccountView { id = 1, accountType = "parent", parentPinSet = true },
            profiles = new List<ProfileView> { new ProfileView { id = 12, username = "little_ram", isChild = true, mode = "satsang" } },
            activeProfileId = active,
        };

        static StartScreen Route(UserSettings s) => StartRoute.SignedIn(s.NeedsProfileSetup, s.NeedsMode, s.IsInParentArea);

        static AppServices App(UserSettings settings)
        {
            var client = new ApiClient(new MemoryTokenStore());
            return new AppServices(client, new AuthService(client), null, settings, null, null);
        }

        // ---- 1. Login → Home ----

        [TestCase("satsang")]
        [TestCase(null)]   // no path yet: only the parent can set it, so never the Path screen
        public void ChildLogin_GoesStraightToHome(string mode)
        {
            var settings = new UserSettings(new MemoryStore(), new FakeAccount { Current = ChildAnswer(mode) });
            Assert.IsTrue(settings.IsChildSession);
            Assert.IsFalse(settings.IsParent);
            Assert.IsFalse(settings.IsInParentArea);
            Assert.AreEqual(12, settings.ActiveProfile.id, "the child's own profile");
            Assert.AreEqual(12, settings.ActiveChildId, "daily time counts as before");
            Assert.AreEqual(StartScreen.Home, Route(settings), "after the login");
            Assert.AreEqual(StartScreen.Home, StartRoute.For(BootOutcome.LoggedIn, true, settings.NeedsProfileSetup, settings.NeedsMode,
                settings.IsInParentArea), "at the next start");
        }

        [Test]
        public void ParentSessions_AreNotChildSessions()
        {
            var playing = new UserSettings(new MemoryStore(), new FakeAccount { Current = ParentAnswer(12) });
            Assert.IsFalse(playing.IsChildSession, "a child playing on the parent's device is a parent session");
            Assert.AreEqual(StartScreen.Home, Route(playing));
            var area = new UserSettings(new MemoryStore(), new FakeAccount { Current = ParentAnswer(null) });
            Assert.AreEqual(StartScreen.ParentHome, Route(area));
            Assert.IsFalse(ChildSession.Is(null));
        }

        [Test]
        public void ChildLogin_ShowsTheChildsAppLanguage_AndKeepsTheParentAreaLocked()
        {
            var settings = new UserSettings(new MemoryStore(), new FakeAccount { Current = ChildAnswer() });
            settings.ApplyActiveLanguage();
            Assert.AreEqual(Loc.Gujarati, Loc.Language);
            StringAssert.IsMatch(@"if \(Settings\.IsChildSession\)\s*\{\s*ParentLock\.Lock\(\);[^\n]*\n\s*Settings\.ApplyActiveLanguage\(\);",
                Source("Scripts/Core/AppServices" + Cs));
        }

        [Test]
        public void NothingReadsADateOfBirth_FromAProfile()
        {
            Assert.IsNull(typeof(ProfileView).GetField("dob"));
            Assert.IsNull(typeof(ProfileView).GetProperty("dob"));
        }

        // ---- 2. The child's session: hidden, never sent, forbidden ----

        [Test]
        public void ChildSession_SendsNoSettings()
        {
            var api = new FakeAccount { Current = ChildAnswer() };
            var store = new MemoryStore();
            store.Set(UserSettings.PendingLanguageKey, "en");
            store.Set(UserSettings.PendingProfileLanguagePrefix + 12, "en");
            store.Set(UserSettings.PendingModePrefix + 12, "sanatan");
            store.Set(UserSettings.PendingContentLanguagePrefix + 12, "gu");
            var settings = new UserSettings(store, api);
            settings.SyncPending().GetAwaiter().GetResult();
            Assert.AreEqual(0, api.Calls, "the server would refuse every one of them");
            Assert.AreEqual("sanatan", store.Get(UserSettings.PendingModePrefix + 12), "a parent's waiting choice is not lost");
        }

        [Test]
        public void Settings_InAChildSession_OnlySoundAboutAndLogOut()
        {
            var settings = new UserSettings(new MemoryStore(), new FakeAccount { Current = ChildAnswer() });
            Assert.AreEqual(SettingsEntry.Open, SettingsAccess.For(settings.IsParent, 12, parentAreaUnlocked: false), "no PIN exists here");
            var screen = new SettingsScreen();
            new ScreenManager(new VisualElement(), App(settings)).Push(screen);

            foreach (var name in ChildSession.HiddenSettings)
                Assert.AreEqual(DisplayStyle.None, screen.Root.Q<VisualElement>(name).style.display.value, name);
            foreach (var row in new[] { "language-row", "content-language-row", "path-row", "country-row", "student-row", "password-row",
                         "my-referral-row", "enter-referral-row", "delete-account" })
                Assert.IsFalse(Shown(screen.Root.Q<Button>(row)), row);
            foreach (var row in new[] { "music-row", "privacy-row", "terms-row", "licenses-row", "logout" })
                Assert.IsTrue(Shown(screen.Root.Q<Button>(row)), row);
            Assert.AreEqual(DisplayStyle.Flex, screen.Root.Q<Label>("child-session-note").style.display.value);
            StringAssert.Contains("if (!childSession) RefreshReferral();", Screen("SettingsScreen"));
        }

        static bool Shown(VisualElement element)
        {
            Assert.IsNotNull(element);
            for (var e = element; e != null; e = e.parent)
                if (e.style.display.keyword == StyleKeyword.Undefined && e.style.display.value == DisplayStyle.None) return false;
            return true;
        }

        [Test]
        public void Home_InAChildSession_NoSwitchNoInviteNoDonate()
        {
            var settings = new UserSettings(new MemoryStore(), new FakeAccount { Current = ChildAnswer() });
            var home = new HomeScreen();
            new ScreenManager(new VisualElement(), App(settings)).Push(home);
            Assert.IsFalse(Shown(home.Root.Q<Button>("switch-button")), "Switch player");
            Assert.IsFalse(Shown(home.Root.Q<Button>(HomeIcons.InviteName)), "the referral code");
            Assert.IsFalse(Shown(home.Root.Q<Button>(HomeIcons.DonateName)), "Donate");
            Assert.IsTrue(Shown(home.Root.Q<Button>(HomeIcons.QuizzesName)));
            Assert.IsTrue(Shown(home.Root.Q<Button>(HomeIcons.SpinName)));

            foreach (var icon in HomeIcons.Ring)
            {
                bool parentOnly = icon.Name == HomeIcons.InviteName || icon.Name == HomeIcons.DonateName;
                Assert.AreEqual(!parentOnly, ChildSession.ShowsHomeIcon(icon.Name, childSession: true), icon.Name);
                Assert.IsTrue(ChildSession.ShowsHomeIcon(icon.Name, childSession: false), icon.Name);
            }
        }

        [TestCase(true)]    // a child's own login
        [TestCase(false)]   // a child playing in the parent's session
        public void BottomBar_SoonOnlyOnPlay(bool ownLogin)
        {
            var settings = new UserSettings(new MemoryStore(), new FakeAccount { Current = ownLogin ? ChildAnswer() : ParentAnswer(12) });
            var home = new HomeScreen();
            new ScreenManager(new VisualElement(), App(settings)).Push(home);
            foreach (var icon in HomeIcons.Nav)
                Assert.AreEqual(icon.Name == "nav-play", home.Root.Q<Button>(icon.Name).Q<Label>(className: "home-nav__soon") != null, icon.Name);
        }

        [TestCase(5)]
        [TestCase(6)]
        [TestCase(8)]
        public void HomeRing_EvenAngles_AreTheSameStepApart(int count)
        {
            float step = 360f / count;
            for (int i = 1; i < count; i++)
                Assert.AreEqual(step, HomeRing.EvenAngle(i, count) - HomeRing.EvenAngle(i - 1, count), 0.001f, $"{count} icons: step {i}");
            Assert.AreEqual(step, HomeRing.EvenAngle(0, count) + 360f - HomeRing.EvenAngle(count - 1, count), 0.001f, $"{count} icons: no gap between the last and the first");
            Assert.AreEqual(-180f, HomeRing.EvenAngle(0, count) + HomeRing.EvenAngle(1, count), 0.001f, "the first two are level at the top");

            // On the ring itself: same centre and radii as the fixed places.
            var image = HomeRing.Fit(412f, 915f);
            for (int i = 0; i < count; i++)
            {
                HomeRing.PointOf(image, HomeRing.EvenAngle(i, count), out float x, out float y);
                double dx = (x - image.X - HomeRing.RingCenterX * image.Width) / (HomeRing.RingRadiusX * image.Width);
                double dy = (y - image.Y - HomeRing.RingCenterY * image.Height) / (HomeRing.RingRadiusY * image.Height);
                Assert.AreEqual(1.0, Math.Sqrt(dx * dx + dy * dy), 0.001, $"{count} icons: icon {i} on the ring");
            }
        }

        /// <summary>Home's measures for a child's own session: Free Spin Ready and Soon pills, a one-line greeting.</summary>
        static HomeRing.Input Ring(float w, float h, bool even, params HomeRing.Spot[] hidden)
        {
            bool compact = HomeRing.CompactTopBar(w, h);
            float name = (compact ? HomeLayout.NameFontCompact : HomeLayout.NameFont) * HomeLayout.LineHeight;
            var input = new HomeRing.Input
            {
                Width = w, Height = h, BarClear = HomeScreen.BarHeightFor(Math.Min(w, 520f) - 16f),
                TopBottom = HomeLayout.TopBarHeight(compact, name) + HomeRing.LineBlock(w),
                GreetingHeight = 22f * HomeLayout.LineHeight, StatusHeight = 22f, EvenlySpaced = even,
            };
            input.StatusWidth[(int)HomeRing.Spot.TopLeft] = 112f;
            input.StatusWidth[(int)HomeRing.Spot.TopRight] = 44f;
            foreach (var spot in hidden) input.Shown[(int)spot] = false;
            return input;
        }

        [Test]
        public void HomeRing_ChildSession_FiveIconsEvenly_NoGaps_OnPhones()
        {
            var order = new[] { HomeRing.Spot.TopLeft, HomeRing.Spot.TopRight, HomeRing.Spot.Right, HomeRing.Spot.LowerRight, HomeRing.Spot.Left };
            // 16:9, 18:9, 20:9
            foreach (var (w, h) in new[] { (360f, 640f), (412f, 732f), (360f, 720f), (412f, 824f), (360f, 800f), (412f, 915f) })
            {
                string what = $"{w} x {h}";
                var input = Ring(w, h, true, HomeRing.Spot.LowerLeft, HomeRing.Spot.Bottom);
                var scene = HomeRing.For(input);
                Assert.IsTrue(scene.Fits, what);
                Assert.AreEqual(h, scene.ContentHeight, 0.5f, what + ": one screen, no scrolling");
                Assert.IsEmpty(HomeRing.Overlaps(scene, input.TopBottom), what);
                Assert.IsEmpty(HomeRing.OutsideScreen(scene, w), what);
                Assert.IsFalse(HomeRing.CoversFlag(scene), what + ": the Mandir's flag stays visible");
                Assert.AreEqual(HomeRing.For(Ring(w, h, false)).IconSize, scene.IconSize, w < HomeRing.NarrowWidth ? 9f : 0.01f, what + ": the same icon size (narrow: about the same)");
                Assert.IsTrue(scene.Icons[(int)HomeRing.Spot.LowerLeft].IsEmpty && scene.Icons[(int)HomeRing.Spot.Bottom].IsEmpty, what);

                float shortest = float.MaxValue, longest = 0f;
                for (int i = 0; i < order.Length; i++)
                {
                    Assert.AreEqual(HomeRing.EvenAngle(i, 5), scene.Angles[(int)order[i]], 0.001f, $"{what}: {order[i]} keeps its place in the order");
                    var a = scene.Icons[(int)order[i]];
                    var b = scene.Icons[(int)order[(i + 1) % order.Length]];
                    float d = (float)Math.Sqrt(Math.Pow(a.CenterX - b.CenterX, 2) + Math.Pow(a.CenterY - b.CenterY, 2));
                    shortest = Math.Min(shortest, d);
                    longest = Math.Max(longest, d);
                }
                Assert.LessOrEqual(longest, shortest * 1.15f, what + ": no gap (the ring is slightly wider than high, the bottom icon ends above the flag)");
            }
        }

        [Test]
        public void HomeRing_OtherSessions_KeepTheFixedPlaces()
        {
            foreach (var input in new[] { Ring(412f, 824f, false), Ring(412f, 824f, false, HomeRing.Spot.Bottom) })   // with and without Donate
            {
                var scene = HomeRing.For(input);
                foreach (var spot in HomeRing.Spots) Assert.AreEqual(HomeRing.AngleOf(spot), scene.Angles[(int)spot], spot.ToString());
            }
            Assert.IsFalse(new HomeRing.Input().EvenlySpaced);
            StringAssert.Contains("EvenlySpaced = App.Settings.IsChildSession,", Screen("HomeScreen"));
        }

        [Test]
        public void Forbidden_IsRecognised_WithItsOwnMessage()
        {
            var body = new JObject { ["error"] = new JObject { ["code"] = "CHILD_SESSION_FORBIDDEN", ["message"] = "x" } }.ToString();
            var e = ApiClient.ParseError(403, body);
            Assert.IsTrue(e.IsChildForbidden);
            Assert.IsFalse(e.IsTokenProblem, "never a refresh or a log out");
            Assert.IsFalse(new ApiException(403, "PIN_REQUIRED", "x").IsChildForbidden);
            Assert.AreEqual("child_session.forbidden", AuthErrors.MessageKey(e));
            Assert.AreEqual("This is not available here. Please ask your parent.", (string)Strings("en")["child_session.forbidden"]);

            StringAssert.Contains("when (auth && e.IsChildForbidden)", Source("Scripts/Networking/ApiClient" + Cs));
            var boot = Source("Scripts/Core/AppBootstrap" + Cs);
            StringAssert.Contains("api.ChildSessionForbidden += OnChildSessionForbidden;", boot);
            StringAssert.Contains("Context?.LeaveForbidden(screen)", boot);
        }

        [Test]
        public void Forbidden_GoesOneScreenBack_HomeStays()
        {
            var app = App(new UserSettings(new MemoryStore(), new FakeAccount { Current = ChildAnswer() }));
            var screens = new ScreenManager(new VisualElement(), app);
            typeof(AppServices).GetProperty(nameof(AppServices.Screens)).GetSetMethod(true).Invoke(app, new object[] { screens });
            var root = new PlainScreen();
            var blocked = new PlainScreen();
            screens.Push(root);
            screens.Push(blocked);
            Assert.DoesNotThrow(() => LeaveQuietly(app, blocked));
            Assert.AreSame(root, screens.Current, "back to where the child was");
            LeaveQuietly(app, blocked);   // a second answer for the same screen
            LeaveQuietly(app, root);
            Assert.AreSame(root, screens.Current, "the root is never left");
            Assert.AreEqual(1, screens.Count);
        }

        static void LeaveQuietly(AppServices app, AppScreen screen) => app.LeaveForbidden(screen);   // no shell in EditMode: no toast

        // ---- 3. Forgot password: ASK_PARENT ----

        [Test]
        public void AskParent_ShowsTheAgreedText()
        {
            Assert.AreEqual("forgot.ask_parent", AuthErrors.MessageKey(new ApiException(400, "ASK_PARENT", "x")));
            Assert.AreEqual("Ask your parent to reset your password. Adults: please use your email to reset.",
                (string)Strings("en")["forgot.ask_parent"]);
            StringAssert.Contains("ShowError(step1Error, AuthErrors.MessageKey(e))", Screen("ForgotPasswordScreen"));
        }

        [TestCase("little_ram", null)]                  // a username reaches the server: ASK_PARENT
        [TestCase("  little_ram ", null)]
        [TestCase("asha@example.com", null)]
        [TestCase("", "validation.email")]
        [TestCase("ab", "validation.email")]            // too short for a username
        [TestCase("little ram", "validation.email")]
        [TestCase("asha@", "validation.email")]
        public void ForgotPassword_AcceptsAnEmailOrAUsername(string typed, string expected) =>
            Assert.AreEqual(expected, AuthValidation.ForgotEmail(typed));

        // ---- 4. The parent's controls ----

        [Test]
        public void Password_AtLeastSixCharacters_TypedTwice_NoOtherRule()
        {
            Assert.AreEqual(6, ChildLoginRules.MinLength(null));
            Assert.AreEqual(6, ChildLoginRules.MinLength(new AppConfig()), "an older server");
            Assert.AreEqual(8, ChildLoginRules.MinLength(new AppConfig { childPasswordMinLength = 8 }), "the server's setting");
            Assert.AreEqual("child_login.password_short", ChildLoginRules.Password("ram12", 6));
            Assert.AreEqual("child_login.password_short", ChildLoginRules.Password(null, 6));
            Assert.IsNull(ChildLoginRules.Password("ramram", 6), "letters only are fine");
            Assert.IsNull(ChildLoginRules.Password("123456", 6), "digits only are fine");
            Assert.IsNull(ChildLoginRules.Password(new string('a', 72), 6));
            Assert.AreEqual("child_login.password_long", ChildLoginRules.Password(new string('a', 73), 6));
            Assert.IsTrue(ChildLoginRules.PasswordFormValid("ram123", "ram123", 6));
            Assert.IsFalse(ChildLoginRules.PasswordFormValid("ram123", "ram124", 6));
        }

        [Test]
        public void TurningOn_NeedsAPassword_AndTheConsent_OffDoesNot()
        {
            var none = new ChildLoginStatus();
            var off = new ChildLoginStatus { passwordSet = true };
            var on = new ChildLoginStatus { passwordSet = true, loginEnabled = true };
            Assert.IsTrue(ChildLoginRules.AsksConsent(off, switchOn: true));
            Assert.IsFalse(ChildLoginRules.AsksConsent(off, switchOn: false));
            Assert.IsFalse(ChildLoginRules.AsksConsent(on, switchOn: true), "already on");
            Assert.IsFalse(ChildLoginRules.CanTurnOn(none, consent: true), "a password first");
            Assert.IsFalse(ChildLoginRules.CanTurnOn(off, consent: false), "the consent first");
            Assert.IsTrue(ChildLoginRules.CanTurnOn(off, consent: true));

            var turnOn = JObject.Parse(ApiClient.Serialize(ParentService.LoginBody(true, true)));
            Assert.IsTrue((bool)turnOn["enabled"]);
            Assert.IsTrue((bool)turnOn["parentalConsent"], "recorded by the server");
            var turnOff = JObject.Parse(ApiClient.Serialize(ParentService.LoginBody(false, true)));
            Assert.IsFalse((bool)turnOff["enabled"]);
            Assert.IsNull(turnOff["parentalConsent"]);
        }

        [Test]
        public void States_AndTheCachedChild_FollowTheServer()
        {
            Assert.AreEqual(ChildLoginState.NoPassword, ChildLoginRules.StateOf((ChildLoginInfo)null));
            Assert.AreEqual(ChildLoginState.Off, ChildLoginRules.StateOf(new ChildLoginInfo { passwordSet = true }));
            Assert.AreEqual(ChildLoginState.On, ChildLoginRules.StateOf(new ChildLoginInfo { passwordSet = true, enabled = true }));

            var session = ParentAnswer(null);
            string before = ProfileListSignature.Of(session.profiles);
            ParentService.ApplyChildLogin(session, new ChildLoginStatus { profileId = 12, passwordSet = true, loginEnabled = true });
            Assert.AreEqual(ChildLoginState.On, ChildLoginRules.StateOf(session.profiles[0].childLogin));
            Assert.AreNotEqual(before, ProfileListSignature.Of(session.profiles), "the parent area's cards are rebuilt");
            Assert.DoesNotThrow(() => ParentService.ApplyChildLogin(session, new ChildLoginStatus { profileId = 99 }));
            Assert.DoesNotThrow(() => ParentService.ApplyChildLogin(null, null));
        }

        [TestCase("CHILD_PASSWORD_NOT_SET", 409, "child_login.password_first")]
        [TestCase("PARENT_MODE_REQUIRED", 403, "child_login.parent_area_needed")]
        [TestCase("PROFILE_NOT_FOUND", 404, "delete.already_deleted")]
        [TestCase("NETWORK", 0, "auth.error.network")]
        public void Errors_HaveTheirMessages(string code, int status, string key)
        {
            Assert.AreEqual(key, ChildLoginRules.ErrorKey(new ApiException(status, code, "x")));
            Assert.IsNotNull(Strings("en")[key]);
            Assert.IsNotNull(Strings("gu")[key]);
        }

        [Test]
        public void ParentCalls_UseTheServersRoutes()
        {
            var service = Source("Scripts/Networking/ParentService" + Cs);
            StringAssert.Contains("api.Get<ChildLoginStatus>($\"/profiles/{profileId}/login\")", service);
            StringAssert.Contains("api.Put<ChildLoginStatus>($\"/profiles/{profileId}/login\"", service);
            StringAssert.Contains("api.Put<ChildLoginStatus>($\"/profiles/{profileId}/login/password\"", service);
            StringAssert.Contains("api.Post<ChildLoginStatus>($\"/profiles/{profileId}/login/logout-all\")", service);
            Assert.AreEqual("ChildPasswordRequest", new ChildPasswordRequest { password = "ram123" }.ToString(), "never the password");
        }

        [Test]
        public void Controls_OnOff_Password_LogOutAll_AreOnTheScreen()
        {
            var root = Load("Screens/ChildLogin");
            foreach (var name in new[] { "login-switch", "consent", "turn-on", "save-password", "logout-all", "retry", "privacy-link" })
                Assert.IsNotNull(root.Q<Button>(name), name);
            foreach (var name in new[] { "password", "confirm" }) Assert.IsNotNull(root.Q<TextField>(name), name);
            StringAssert.IsMatch("name=\"consent-block\"[^>]*display: none", Source("UI/Resources/Screens/ChildLogin" + Uxml), "only while turning it on");

            var code = Screen("ChildLoginScreen");
            Assert.AreEqual(2, Regex.Matches(code, "FieldKind\\.Password").Count, "the eye and no Copy, as in every password field");
            StringAssert.Contains("App.Parent.SetChildLogin(child.id, true, consent.Value)", code);
            StringAssert.Contains("App.Parent.SetChildLogin(child.id, false)", code);
            StringAssert.Contains("App.Parent.SetChildPassword(child.id, secret)", code);
            StringAssert.Contains("App.Parent.LogoutChildDevices(child.id)", code);
            StringAssert.Contains("child_login.logout_all_message", code, "asked before");
        }

        [Test]
        public void Controls_OpenOnlyAfterTheParentPin()
        {
            var code = Screen("ChildLoginScreen");
            StringAssert.Contains("ParentPinScreen.Ask(\"pin.title_child_login\", pin => app.Parent.VerifyPin(pin), Open, child.username)", code);
            StringAssert.Contains("ChildLoginScreen(ProfileView child) { this.child = child; }", code);
            Assert.IsEmpty(typeof(ChildLoginScreen).GetConstructors(), "no way around Start");
            StringAssert.Contains("public bool ClosesWhenLocked => true;", code);
            var area = Screen("ParentAreaScreen");
            StringAssert.Contains("ChildLoginScreen.Start(App, child)", area);
            StringAssert.Contains("card.Add(OwnLogin(child));", area, "for each child");
        }

        // ---- 5. Add child: the optional offer ----

        [Test]
        public void Offer_ComesAfterTheChildIsCreated_ThenCongratulations_AsBefore()
        {
            var code = Screen("AddChildScreen");
            int created = code.IndexOf("created = await App.Parent.AddChild(request);", StringComparison.Ordinal);
            int offer = code.IndexOf("new ChildLoginOfferScreen(created, () => AfterOwnLogin(request))", StringComparison.Ordinal);
            int congrats = code.IndexOf("App.Congratulations.TryClaim(created.id)", StringComparison.Ordinal);
            Assert.Greater(created, 0);
            Assert.Greater(offer, created);
            Assert.Greater(congrats, offer);
            StringAssert.Contains("request.dob = null;", code, "the birthday does not wait in memory");
            Assert.AreEqual(4, AddChildScreen.Steps, "optional: not one of the numbered steps");
        }

        [Test]
        public void Offer_CanBeSkipped_Once()
        {
            int next = 0;
            var offer = new ChildLoginOfferScreen(new ProfileView { id = 12, username = "little_ram", isChild = true }, () => next++);
            var settings = new UserSettings(new MemoryStore(), new FakeAccount { Current = ParentAnswer(null) });
            var screens = new ScreenManager(new VisualElement(), App(settings));
            screens.Push(new PlainScreen());
            screens.Push(offer);
            Assert.IsNotNull(offer.Root.Q<Button>("skip"));
            Assert.IsFalse(offer.Root.Q<Button>("turn-on").enabledSelf, "nothing typed, no consent");
            Assert.IsFalse(offer.HasBackArrow, "the child exists already");
            StringAssert.Contains("little_ram", offer.Root.Q<Label>("offer-text").text);
            Assert.IsTrue(offer.OnBack(), "Android Back = Skip for now");
            offer.OnBack();
            Assert.AreEqual(1, next, "Add child goes on once");
        }

        [Test]
        public void Offer_NeedsPasswordTwice_AndConsent()
        {
            Assert.IsTrue(ChildLoginRules.OfferValid("ram123", "ram123", consent: true, 6));
            Assert.IsFalse(ChildLoginRules.OfferValid("ram123", "ram123", consent: false, 6));
            Assert.IsFalse(ChildLoginRules.OfferValid("ram123", "ram12", consent: true, 6));
            Assert.IsFalse(ChildLoginRules.OfferValid("ram", "ram", consent: true, 6));
            var code = Screen("ChildLoginOfferScreen");
            Assert.Less(code.IndexOf("App.Parent.SetChildPassword(", StringComparison.Ordinal),
                code.IndexOf("App.Parent.SetChildLogin(child.id, true, agreed)", StringComparison.Ordinal), "the password first (409 otherwise)");
        }

        // ---- 6. Log out ----

        [Test]
        public void LogOut_EndsOnlyThisDevice()
        {
            var auth = Source("Scripts/Networking/AuthService" + Cs);
            var logout = auth.Substring(auth.IndexOf("public async Task Logout()", StringComparison.Ordinal));
            logout = logout.Substring(0, logout.IndexOf("ForgetSession();", StringComparison.Ordinal));
            StringAssert.Contains("\"/auth/logout\"", logout, "this session only");
            StringAssert.DoesNotContain("logout-all", auth);
            StringAssert.DoesNotContain("LogoutChildDevices", Screen("SettingsScreen"));
        }

        // ---- 7. Texts and logging ----

        /// <summary>Written by us in Gujarati: for the client's review (MILESTONES).</summary>
        public static IEnumerable<string> GujaratiNeedsClientReview =>
            Strings("gu").Properties().Select(p => p.Name).Where(k => k.StartsWith("child_login.") || k.StartsWith("child_session.")
                || k == "forgot.ask_parent" || k == "pin.title_child_login");

        [Test]
        public void Texts_InBothLanguages()
        {
            var en = Strings("en");
            var gu = Strings("gu");
            foreach (var key in GujaratiNeedsClientReview)
            {
                Assert.IsNotNull(en[key], key);
                StringAssert.IsMatch(@"[\u0A80-\u0AFF]", (string)gu[key], key);
            }
            foreach (var name in new[] { "ChildLogin", "ChildLoginOffer" })
                foreach (Match m in Regex.Matches(Source("UI/Resources/Screens/" + name + Uxml), "(?:text|label)=\"#([^\"]+)\""))
                    Assert.IsNotNull(gu[m.Groups[1].Value], name + ": " + m.Groups[1].Value);
        }

        [Test]
        public void NothingPrivateIsLogged()
        {
            var risky = new Regex(@"(Debug\.Log\w*|BootLog\.\w+)\(.*(pin|password|secret|token|username|child\.)", RegexOptions.IgnoreCase);
            foreach (var file in new[]
                     {
                         "Scripts/UI/Screens/ChildLoginScreen", "Scripts/UI/Screens/ChildLoginOfferScreen",
                         "Scripts/Core/ChildLogin", "Scripts/Networking/ParentService",
                     })
                foreach (var line in Source(file + Cs).Split('\n'))
                    Assert.IsFalse(risky.IsMatch(line), file + ": " + line.Trim());
        }

        static VisualElement Load(string path)
        {
            var tree = Resources.Load<VisualTreeAsset>(path);
            Assert.IsNotNull(tree, path);
            return tree.Instantiate();
        }
    }
}
