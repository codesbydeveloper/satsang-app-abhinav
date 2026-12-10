using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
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
    /// The app language (bug 9 Dec 2026: Settings → App language as Child_Two left Home and the Daily Spin in English, and
    /// switching players brought English back). Rule: per playable profile, the device remembers the last one used;
    /// "Who is playing?" keeps that one. Every built screen redraws on Loc.LanguageChanged (AppScreen.RefreshLanguage).
    /// </summary>
    public class AppLanguage9DecTests
    {
        sealed class FakeAccount : IAccountApi
        {
            public AuthResponse Current { get; set; }
            public ApiException Fail;
            public readonly List<(long id, string language)> ProfileCalls = new List<(long, string)>();
            public readonly List<string> AccountCalls = new List<string>();

            public Task<ProfileView> UpdateProfile(long profileId, ProfilePatch patch)
            {
                if (Fail != null) return Task.FromException<ProfileView>(Fail);
                ProfileCalls.Add((profileId, patch.language));
                return Task.FromResult<ProfileView>(null);
            }

            public Task<AccountView> UpdateAccount(AccountPatch patch)
            {
                if (Fail != null) return Task.FromException<AccountView>(Fail);
                AccountCalls.Add(patch.language);
                Current.account.language = patch.language;
                return Task.FromResult(Current.account);
            }
        }

        static string Source(string relative) => File.ReadAllText(Path.Combine(Application.dataPath, "_Project", relative));

        static void Wait(Task task) => task.GetAwaiter().GetResult();

        MemoryStore store;
        FakeAccount api;

        [SetUp]
        public void SetUp()
        {
            Loc.Reset();
            foreach (var language in new[] { Loc.English, Loc.Gujarati })
                Loc.Load(language, Source("Localization/" + language + ".json"));
            store = new MemoryStore();
            api = new FakeAccount();
        }

        [TearDown]
        public void TearDown() => Loc.Reset();

        static AuthResponse ParentWithTwoChildren(long? active) => new AuthResponse
        {
            account = new AccountView { id = 1, accountType = "parent", language = "en", parentPinSet = true },
            profiles = new List<ProfileView>
            {
                new ProfileView { id = 5, username = "Child_Two", isChild = true, language = "en", mode = "satsang" },
                new ProfileView { id = 6, username = "Child_Three", isChild = true, language = "en", mode = "satsang" },
            },
            activeProfileId = active,
        };

        static AuthResponse Adult() => new AuthResponse
        {
            account = new AccountView { id = 2, accountType = "adult", language = "en" },
            profiles = new List<ProfileView> { new ProfileView { id = 7, username = "Asha", language = "en", mode = "satsang" } },
            activeProfileId = 7,
        };

        // ---- Every screen follows a change, also the ones waiting in the back stack ----

        [Test]
        public void LanguageChange_RefreshesHome_AndDailySpin_AtOnce()
        {
            api.Current = Adult();
            var settings = new UserSettings(store, api);
            settings.ApplyLanguageOf(Loc.English);
            var app = new AppServices(new ApiClient(new MemoryTokenStore()), new AuthService(new ApiClient(new MemoryTokenStore())),
                null, settings, null, null);
            var screens = new ScreenManager(new VisualElement(), app);
            var home = new HomeScreen();
            var spin = new DailySpinScreen(7);
            screens.Push(home);
            screens.Push(spin);   // Home waits below it, built once (cached)

            foreach (var language in new[] { Loc.Gujarati, Loc.English, Loc.Gujarati })
            {
                Wait(settings.SetLanguage(language));
                string suffix = language == Loc.Gujarati ? SpinArt.GujaratiSuffix : "";

                var greeting = home.Root.Q<Label>("greeting");
                Assert.AreEqual(Loc.GetIn(language, HomeGreeting.KeyFor(DateTime.Now), "Asha"), greeting.text, "Home's greeting");
                var spinIcon = home.Root.Q<Button>(HomeIcons.SpinName);
                Assert.AreEqual(Loc.GetIn(language, "home.section_spin"), spinIcon.tooltip, "Home's ring");

                Assert.AreEqual(SpinArt.Title + suffix, spin.Root.Q("title-logo").style.backgroundImage.value.texture.name, "Daily Spin title");
                Assert.AreEqual(SpinArt.Button + suffix, spin.Root.Q("button-picture").style.backgroundImage.value.texture.name, "Daily Spin button");
                Assert.AreEqual(Loc.GetIn(language, "spin.button"), spin.Root.Q<Button>("spin-button").tooltip);
            }
        }

        [Test]
        public void EveryScreen_ListensThroughOneCentralHook()
        {
            var screen = Source("Scripts/UI/AppScreen.cs");
            StringAssert.Contains("Loc.LanguageChanged += HandleLanguageChanged;", screen, "every built screen");
            StringAssert.Contains("Loc.LanguageChanged -= HandleLanguageChanged;", screen, "until it is destroyed");
            StringAssert.Contains("protected virtual void RefreshLanguage()", screen);
            foreach (var name in new[] { "HomeScreen", "DailySpinScreen", "SettingsScreen", "ParentHomeScreen", "ParentAreaScreen" })
            {
                var code = Source("Scripts/UI/Screens/" + name + ".cs");
                StringAssert.Contains("protected override void RefreshLanguage()", code, name);
                StringAssert.DoesNotContain("Loc.LanguageChanged +=", code, name + ": no second, separate subscription");
            }
        }

        [Test]
        public void OneFailingListener_NeverStopsTheOthers()
        {
            int reached = 0;
            Action failing = () => throw new InvalidOperationException("test");
            Action counting = () => reached++;
            Loc.LanguageChanged += failing;
            Loc.LanguageChanged += counting;
            // The failure is expected: catch it here instead of the Console (no red error), and check it was reported.
            var reported = new List<Exception>();
            Loc.ListenerFailed = reported.Add;
            try
            {
                Loc.SetLanguage(Loc.Gujarati);
            }
            finally
            {
                Loc.ListenerFailed = Debug.LogException;
            }
            Assert.AreEqual(1, reached, "the other listener still ran");
            Assert.AreEqual(Loc.Gujarati, Loc.Language);
            Assert.AreEqual(1, reported.Count, "the failure is still reported, not swallowed");
            Assert.IsInstanceOf<InvalidOperationException>(reported[0]);
            Assert.AreEqual("test", reported[0].Message);
            UnityEngine.TestTools.LogAssert.NoUnexpectedReceived();
        }

        // ---- Switching players ----

        [Test]
        public void ParentSettingsForAPlayingChild_SavesThatChild_AndSwitchingLoadsEachChildsLanguage()
        {
            // Child_Two was playing; the PIN opened Settings in the parent area (no active profile).
            api.Current = ParentWithTwoChildren(active: null);
            var settings = new UserSettings(store, api);
            settings.ApplyLanguageOf(Loc.English);

            Wait(settings.SetLanguage(Loc.Gujarati, profileId: 5));
            Assert.AreEqual(Loc.Gujarati, Loc.Language, "at once");
            CollectionAssert.Contains(api.ProfileCalls, (5L, "gu"), "PATCH /profiles/5 {language}");
            Assert.AreEqual("gu", api.Current.profiles[0].language, "the cached child follows");
            Assert.AreEqual("en", api.Current.profiles[1].language, "the other child keeps its own");
            Assert.IsNull(store.Get(UserSettings.PendingProfileLanguagePrefix + 5), "sent");

            Switch(settings, 5);
            Assert.AreEqual(Loc.Gujarati, Loc.Language, "back to Child_Two: still Gujarati");
            Switch(settings, null);
            Assert.AreEqual(Loc.Gujarati, Loc.Language, "Who is playing?: the last one used, never English by default");
            Switch(settings, 6);
            Assert.AreEqual(Loc.English, Loc.Language, "Child_Three: its own language");
            Switch(settings, null);
            Assert.AreEqual(Loc.English, Loc.Language, "Who is playing?: the last one used");
            Switch(settings, 5);
            Assert.AreEqual(Loc.Gujarati, Loc.Language);
        }

        [Test]
        public void Offline_TheChoiceWaitsOnTheDevice_WinsOnSwitch_AndIsSentLater()
        {
            api.Current = ParentWithTwoChildren(active: null);
            api.Fail = new ApiException(0, "NETWORK", "offline");
            var settings = new UserSettings(store, api);
            Wait(settings.SetLanguage(Loc.Gujarati, profileId: 5));
            Assert.AreEqual("gu", store.Get(UserSettings.PendingProfileLanguagePrefix + 5));

            api.Current.profiles[0] = new ProfileView { id = 5, username = "Child_Two", isChild = true, language = "en" };   // an older server copy
            Switch(settings, 6);
            Switch(settings, 5);
            Assert.AreEqual(Loc.Gujarati, Loc.Language, "the waiting choice wins over the server's old value");

            api.Fail = null;
            Assert.IsFalse(Task.Run(() => settings.SyncLanguage()).Result, "a parent playing as a child: waits for the parent area");
            Assert.IsEmpty(api.ProfileCalls);
            Switch(settings, null);
            Assert.IsTrue(Task.Run(() => settings.SyncLanguage()).Result);
            CollectionAssert.Contains(api.ProfileCalls, (5L, "gu"));
            Assert.IsNull(store.Get(UserSettings.PendingProfileLanguagePrefix + 5));
        }

        [Test]
        public void SwitchTo_UsesTheActiveProfilesLanguage_AndKeepsTheLastOneForTheParentArea()
        {
            var services = Source("Scripts/Core/AppServices.cs");
            StringAssert.Contains("Settings.ApplyActiveLanguage();", services);
            StringAssert.DoesNotContain("Auth.Current?.account?.language", services, "the parent area never jumps to the account's language");
            StringAssert.Contains("new LanguageScreen(firstLaunch: false) { ForProfile = PlayingChild?.id }", Source("Scripts/UI/Screens/SettingsScreen.cs"));
            StringAssert.Contains("App.Settings.SetLanguage(language, ForProfile)", Source("Scripts/UI/Screens/LanguageScreen.cs"));
        }

        // ---- Restart ----

        [Test]
        public void Restart_KeepsTheLanguage()
        {
            api.Current = ParentWithTwoChildren(active: null);
            var settings = new UserSettings(store, api);
            Wait(settings.SetLanguage(Loc.Gujarati, profileId: 5));
            Switch(settings, 5);

            Loc.SetLanguage(Loc.English);   // a fresh start: Loc begins in English
            var nextStart = new UserSettings(store, api);
            nextStart.ApplySavedLanguage();
            Assert.AreEqual(Loc.Gujarati, Loc.Language, "the device remembers the last one used");
            nextStart.AdoptAccountLanguage();
            Assert.AreEqual(Loc.Gujarati, Loc.Language, "the account's language never overrides a saved device language");
            nextStart.ApplyActiveLanguage();
            Assert.AreEqual(Loc.Gujarati, Loc.Language, "Child_Two's own");
        }

        [Test]
        public void ContentLanguage_StaysPerProfile()
        {
            api.Current = ParentWithTwoChildren(active: 5);
            api.Current.profiles[0].contentLanguage = "en";
            api.Current.profiles[1].contentLanguage = "gu";
            var settings = new UserSettings(store, api);
            Assert.AreEqual("en", settings.ContentLanguage);
            api.Current.activeProfileId = 6;
            Assert.AreEqual("gu", settings.ContentLanguage);
            api.Current.activeProfileId = null;
            Wait(settings.SetLanguage(Loc.Gujarati, profileId: 5));
            Assert.AreEqual("en", api.Current.profiles[0].contentLanguage, "the app language never changes the content language");
        }

        /// <summary>What AppServices.SwitchTo does on the device after POST /me/active-profile.</summary>
        void Switch(UserSettings settings, long? profileId)
        {
            api.Current.activeProfileId = profileId;
            settings.ApplyActiveLanguage();
        }
    }
}
