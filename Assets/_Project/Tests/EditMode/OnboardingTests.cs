using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;

namespace SatsangSpark.Tests
{
    public class OnboardingTests
    {
        /// <summary>Records the PATCH calls; answers like the backend, or fails with <see cref="FailWith"/>.</summary>
        class FakeAccountApi : IAccountApi
        {
            public AuthResponse Current { get; set; }
            public ApiException FailWith;
            public readonly List<(long id, ProfilePatch patch)> ProfileCalls = new List<(long, ProfilePatch)>();
            public readonly List<AccountPatch> AccountCalls = new List<AccountPatch>();

            public Task<ProfileView> UpdateProfile(long profileId, ProfilePatch patch)
            {
                ProfileCalls.Add((profileId, patch));
                if (FailWith != null) return Task.FromException<ProfileView>(FailWith);
                var p = Current.profiles.First(x => x.id == profileId);
                if (patch.mode != null) p.mode = patch.mode;
                if (patch.language != null) p.language = patch.language;
                return Task.FromResult(p);
            }

            public Task<AccountView> UpdateAccount(AccountPatch patch)
            {
                AccountCalls.Add(patch);
                if (FailWith != null) return Task.FromException<AccountView>(FailWith);
                Current.account.language = patch.language;
                return Task.FromResult(Current.account);
            }
        }

        static AuthResponse Session(string mode = null, long? activeProfileId = 7) => new AuthResponse
        {
            accessToken = "a",
            refreshToken = "r",
            account = new AccountView { id = 1, email = "a@b.c", accountType = "adult", language = "gu" },
            profiles = new List<ProfileView> { new ProfileView { id = 7, username = "Asha", mode = mode } },
            activeProfileId = activeProfileId,
        };

        MemoryStore store;
        FakeAccountApi api;
        UserSettings settings;

        // The fakes complete synchronously, so waiting on these tasks cannot deadlock.
        static T Wait<T>(Task<T> task) => task.GetAwaiter().GetResult();
        static void Wait(Task task) => task.GetAwaiter().GetResult();

        [SetUp]
        public void SetUp()
        {
            Loc.Reset();
            Loc.Load(Loc.English, "{\"language.title\":\"Choose your language\"}");
            Loc.Load(Loc.Gujarati, "{\"language.title\":\"ભાષા પસંદ કરો\"}");
            store = new MemoryStore();
            api = new FakeAccountApi();
            settings = new UserSettings(store, api);
        }

        [TearDown]
        public void TearDown() => Loc.Reset();

        // ---- Start route ----

        [Test]
        public void FirstLaunch_LoggedOut_ShowsLanguage()
        {
            Assert.IsFalse(settings.HasChosenLanguage);
            Assert.AreEqual(StartScreen.Language, StartRoute.For(BootOutcome.LoggedOut, settings.HasChosenLanguage, settings.NeedsProfileSetup, settings.NeedsMode));
        }

        [Test]
        public void SavedLanguage_SkipsLanguage_AndIsAppliedOnNextStart()
        {
            Wait(settings.SetLanguage(Loc.Gujarati));
            Assert.AreEqual("gu", store.Get(UserSettings.LanguageKey));

            // Next app start: fresh Loc state, same device storage.
            Loc.SetLanguage(Loc.English);
            var nextStart = new UserSettings(store, new FakeAccountApi());
            Assert.IsTrue(nextStart.HasChosenLanguage);
            nextStart.ApplySavedLanguage();
            Assert.AreEqual(Loc.Gujarati, Loc.Language);
            Assert.AreEqual(StartScreen.Welcome, StartRoute.For(BootOutcome.LoggedOut, nextStart.HasChosenLanguage, nextStart.NeedsProfileSetup, nextStart.NeedsMode));
        }

        [Test]
        public void LoggedIn_WithoutMode_ShowsMode_ThenHomeOnceChosen()
        {
            api.Current = Session(mode: null);
            Assert.IsTrue(settings.NeedsMode);
            Assert.AreEqual(StartScreen.Mode, StartRoute.For(BootOutcome.LoggedIn, true, settings.NeedsProfileSetup, settings.NeedsMode));

            Wait(settings.SetMode(UserSettings.Satsang));
            Assert.AreEqual(StartScreen.Home, StartRoute.For(BootOutcome.LoggedIn, true, settings.NeedsProfileSetup, settings.NeedsMode));
        }

        [TestCase(BootOutcome.UpdateRequired, StartScreen.UpdateRequired)]
        [TestCase(BootOutcome.Offline, StartScreen.Offline)]
        public void UpdateAndOffline_WinOverOnboarding(BootOutcome outcome, StartScreen expected)
        {
            Assert.AreEqual(expected, StartRoute.For(outcome, hasChosenLanguage: false, needsProfileSetup: true, needsMode: true));
        }

        [Test]
        public void ReturningLoggedInUser_GoesHome_EvenWithoutLocalLanguage()
        {
            api.Current = Session(mode: UserSettings.Sanatan);
            Assert.AreEqual(StartScreen.Home, StartRoute.For(BootOutcome.LoggedIn, settings.HasChosenLanguage, settings.NeedsProfileSetup, settings.NeedsMode));
            settings.AdoptAccountLanguage();   // reinstall: take the account's language
            Assert.AreEqual(Loc.Gujarati, Loc.Language);
            Assert.IsTrue(settings.HasChosenLanguage);
        }

        // ---- Language ----

        [Test]
        public void SetLanguage_LoggedOut_StaysOnDevice()
        {
            Wait(settings.SetLanguage(Loc.Gujarati));
            Assert.AreEqual(Loc.Gujarati, Loc.Language);
            Assert.IsEmpty(api.AccountCalls);
            Assert.IsEmpty(api.ProfileCalls);
        }

        [Test]
        public void SetLanguage_LoggedIn_SavesToAccountAndActiveProfile()
        {
            api.Current = Session(mode: UserSettings.Sanatan);
            Wait(settings.SetLanguage(Loc.English));
            Assert.AreEqual("en", api.AccountCalls.Single().language);
            Assert.AreEqual(7, api.ProfileCalls.Single().id);
            Assert.AreEqual("en", api.ProfileCalls.Single().patch.language);
            Assert.IsNull(store.Get(UserSettings.PendingLanguageKey));
        }

        [Test]
        public void SetLanguage_RejectsUnknownLanguage()
        {
            Assert.Throws<ArgumentException>(() => settings.SetLanguage("fr"));
        }

        // ---- Mode ----

        [Test]
        public void SetMode_Online_SavesToActiveProfile()
        {
            api.Current = Session(mode: null);
            int changed = 0;
            settings.ModeChanged += () => changed++;

            Assert.AreEqual(SaveResult.Saved, Wait(settings.SetMode(UserSettings.Satsang)));

            var call = api.ProfileCalls.Single();
            Assert.AreEqual(7, call.id);
            Assert.AreEqual("satsang", call.patch.mode);
            Assert.IsNull(call.patch.pin, "the active profile needs no Parent PIN");
            Assert.AreEqual(UserSettings.Satsang, settings.Mode);
            Assert.IsFalse(settings.NeedsMode);
            Assert.IsNull(store.Get(UserSettings.PendingModePrefix + 7));
            Assert.AreEqual(1, changed);
        }

        [Test]
        public void SetMode_Offline_KeptOnDevice_ThenSyncedLater()
        {
            api.Current = Session(mode: null);
            api.FailWith = new ApiException(0, "NETWORK", "offline");

            Assert.AreEqual(SaveResult.SavedOnDevice, Wait(settings.SetMode(UserSettings.Sanatan)));
            Assert.AreEqual(UserSettings.Sanatan, settings.Mode, "the choice is kept on the device");
            Assert.IsFalse(settings.NeedsMode);
            Assert.AreEqual("sanatan", store.Get(UserSettings.PendingModePrefix + 7));

            api.FailWith = null;
            Wait(settings.SyncPending());
            Assert.AreEqual(2, api.ProfileCalls.Count);
            Assert.AreEqual(UserSettings.Sanatan, api.Current.profiles[0].mode);
            Assert.IsNull(store.Get(UserSettings.PendingModePrefix + 7));
        }

        [Test]
        public void SetMode_RejectedByServer_Throws_AndKeepsNothing()
        {
            api.Current = Session(mode: null);
            api.FailWith = new ApiException(400, "VALIDATION", "bad");
            Assert.Throws<ApiException>(() => Wait(settings.SetMode(UserSettings.Satsang)));
            Assert.IsNull(settings.Mode);
            Assert.IsTrue(settings.NeedsMode);
        }

        [Test]
        public void SetMode_WithoutActiveProfile_ReturnsNoProfile()
        {
            api.Current = Session(activeProfileId: null);   // parent in parent mode
            Assert.IsFalse(settings.NeedsMode);
            Assert.AreEqual(SaveResult.NoProfile, Wait(settings.SetMode(UserSettings.Sanatan)));
            Assert.IsEmpty(api.ProfileCalls);
        }

        [Test]
        public void SetMode_RejectsUnknownMode()
        {
            api.Current = Session();
            Assert.Throws<ArgumentException>(() => Wait(settings.SetMode("other")));
        }

        // ---- Loc.GetIn (bilingual Language title) ----

        [Test]
        public void GetIn_ReturnsTextInRequestedLanguage_WhateverTheCurrentOne()
        {
            var dir = Path.Combine(Application.dataPath, "_Project/Localization");
            Loc.Load(Loc.English, File.ReadAllText(Path.Combine(dir, "en.json")));
            Loc.Load(Loc.Gujarati, File.ReadAllText(Path.Combine(dir, "gu.json")));
            Loc.SetLanguage(Loc.Gujarati);
            Assert.AreEqual("App Language", Loc.GetIn(Loc.English, "language.title"));
            Assert.AreEqual("એપ ભાષા", Loc.GetIn(Loc.Gujarati, "language.title"));
            var screen = File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Scripts/UI/Screens/LanguageScreen.cs"));
            StringAssert.Contains("Loc.GetIn(Loc.English, \"language.title\")", screen);
            StringAssert.Contains("Loc.GetIn(Loc.Gujarati, \"language.title\")", screen);
        }
    }
}
