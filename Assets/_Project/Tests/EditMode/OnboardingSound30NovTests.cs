using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Networking;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// 30 Nov 2026: the onboarding loop (Welcome, Language, Login, Sign Up, Verify email, profile / Explore setup, Add
    /// child; Music switch; fades out on Home / in games) and the congrats sound (once on the Congratulations page; Sound
    /// effects switch). Backend: /meta/config onboardingUrl / onboardingVersion, congratsUrl / congratsVersion (null =
    /// not uploaded: nothing plays). Both cached by version like the jingle.
    /// </summary>
    public class OnboardingSound30NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        // ---- /meta/config and the remembered sounds ----

        [Test]
        public void Config_ReadsTheBackendNames()
        {
            var config = JsonConvert.DeserializeObject<AppConfig>(@"{ ""minAppVersion"": ""1.0.0"",
  ""onboardingUrl"": ""http://x/media/onboarding/aa.mp3"", ""onboardingVersion"": ""aaaaaaaaaaaaaaaa"",
  ""congratsUrl"": ""http://x/media/congrats/bb.ogg"", ""congratsVersion"": ""bbbbbbbbbbbbbbbb"" }");
            Assert.AreEqual("http://x/media/onboarding/aa.mp3", config.onboardingUrl);
            Assert.AreEqual("aaaaaaaaaaaaaaaa", config.onboardingVersion);
            Assert.AreEqual("http://x/media/congrats/bb.ogg", config.congratsUrl);
            Assert.AreEqual("bbbbbbbbbbbbbbbb", config.congratsVersion);

            var none = JsonConvert.DeserializeObject<AppConfig>(@"{ ""onboardingUrl"": null, ""congratsUrl"": null }");
            Assert.IsNull(none.onboardingUrl, "not uploaded");
            Assert.IsNull(none.congratsUrl, "not uploaded");
        }

        [Test]
        public void Prefs_RememberBothSounds_ForOffline_AndForgetThemWhenRemoved()
        {
            var store = new MemoryStore();
            var prefs = new AudioPrefs(store);
            int changes = 0;
            prefs.Changed += () => changes++;

            prefs.SetOnboarding("http://x/o.mp3", "v1");
            prefs.SetCongrats("http://x/c.ogg", "v2");
            Assert.AreEqual(1, changes, "a new onboarding sound re-applies the player (it may be playing)");
            prefs.SetOnboarding("http://x/o.mp3", "v1");
            Assert.AreEqual(1, changes, "the same sound again: no change");

            var again = new AudioPrefs(store);   // after a restart (offline)
            Assert.AreEqual("http://x/o.mp3", again.OnboardingUrl);
            Assert.AreEqual("v1", again.OnboardingVersion);
            Assert.AreEqual("http://x/c.ogg", again.CongratsUrl);
            Assert.AreEqual("v2", again.CongratsVersion);
            Assert.IsNull(again.JingleUrl, "separate from the jingle");

            prefs.SetOnboarding(null, null);   // the admin removed them
            prefs.SetCongrats(null, "ignored");
            Assert.AreEqual(2, changes);
            Assert.IsNull(prefs.OnboardingUrl);
            Assert.IsNull(prefs.OnboardingVersion);
            Assert.IsNull(prefs.CongratsUrl);
            Assert.IsNull(prefs.CongratsVersion);
            Assert.AreEqual(0, store.Values.Count, "nothing left behind");

            CollectionAssert.AllItemsAreUnique(new[]
            {
                AudioPrefs.JingleUrlKey, AudioPrefs.JingleVersionKey, AudioPrefs.OnboardingUrlKey,
                AudioPrefs.OnboardingVersionKey, AudioPrefs.CongratsUrlKey, AudioPrefs.CongratsVersionKey,
            });
        }

        // ---- the offline cache (by version, like the jingle) ----

        [Test]
        public void FileNames_ByVersion_OwnPrefix_NullWhenNotSet()
        {
            Assert.AreEqual("onboarding_aaaaaaaaaaaaaaaa.mp3", MusicRules.OnboardingFileName("http://x/media/onboarding/aa.mp3", "aaaaaaaaaaaaaaaa"));
            Assert.AreEqual("congrats_bbbbbbbbbbbbbbbb.ogg", MusicRules.CongratsFileName("http://x/media/congrats/bb.ogg?x=1", "bbbbbbbbbbbbbbbb"));
            Assert.AreNotEqual(MusicRules.OnboardingFileName("http://x/a.mp3", "v1"), MusicRules.OnboardingFileName("http://x/a.mp3", "v2"),
                "a new version is a new file");
            Assert.IsNull(MusicRules.OnboardingFileName(null, "v1"), "not set: nothing to cache or play");
            Assert.IsNull(MusicRules.CongratsFileName(" ", null));
            Assert.IsNotNull(MusicRules.CongratsFileName("http://x/c.mp3", null), "no version: a hash of the url");

            var prefixes = new[] { MusicRules.TrackPrefix, MusicRules.JinglePrefix, MusicRules.OnboardingPrefix, MusicRules.CongratsPrefix };
            foreach (var a in prefixes)
                foreach (var b in prefixes)
                    if (a != b) Assert.IsFalse(a.StartsWith(b), a + " / " + b + ": pruning one never deletes the other");
        }

        [Test]
        public void Cache_PrunesOldVersions_OnlyOfTheSameSound()
        {
            var folder = Path.Combine(Path.GetTempPath(), "ss-audio-test-" + Guid.NewGuid().ToString("N"));
            var cache = new AudioFileCache(folder);
            try
            {
                cache.EnsureFolder();
                foreach (var name in new[] { "onboarding_old.mp3", "onboarding_new.mp3", "congrats_old.mp3", "congrats_new.mp3", "jingle_j.mp3" })
                    File.WriteAllText(cache.PathFor(name), "x");
                Assert.AreEqual(1, cache.Prune(MusicRules.OnboardingPrefix, new[] { "onboarding_new.mp3" }));
                Assert.AreEqual(1, cache.Prune(MusicRules.CongratsPrefix, new[] { "congrats_new.mp3" }));
                Assert.IsTrue(cache.Has("onboarding_new.mp3"));
                Assert.IsTrue(cache.Has("congrats_new.mp3"));
                Assert.IsTrue(cache.Has("jingle_j.mp3"), "the jingle is not touched");
                Assert.IsFalse(cache.Has("onboarding_old.mp3"));
                Assert.AreEqual(1, cache.Prune(MusicRules.CongratsPrefix, new string[] { null }), "removed by the admin: deleted");
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        // ---- the rules ----

        [Test]
        public void OnboardingLoop_FollowsTheMusicSwitch_Softly_AndGivesWayToHomeAndGames()
        {
            Assert.AreEqual(MusicContext.Onboarding, MusicRules.ContextFor(false, false, false, onboarding: true));
            Assert.AreEqual(MusicContext.Game, MusicRules.ContextFor(false, true, false, onboarding: true), "a game starts: its music");
            Assert.AreEqual(MusicContext.Home, MusicRules.ContextFor(false, false, true, onboarding: true), "Home wins");
            Assert.AreEqual(MusicContext.None, MusicRules.ContextFor(false, false, false), "older callers: unchanged");

            Assert.IsTrue(MusicRules.ShouldPlay(MusicContext.Onboarding, musicOn: true, homeMusicOn: false, hasTrack: true));
            Assert.IsFalse(MusicRules.ShouldPlay(MusicContext.Onboarding, musicOn: false, homeMusicOn: true, hasTrack: true), "Music switch off");
            Assert.IsFalse(MusicRules.ShouldPlay(MusicContext.Onboarding, true, true, hasTrack: false), "none uploaded: nothing plays");

            float soft = MusicRules.Volume(MusicContext.Onboarding);
            Assert.Greater(soft, 0f);
            Assert.Less(soft, MusicRules.Volume(MusicContext.Game), "softly");
        }

        [Test]
        public void OnboardingAfter_OnOffKeep()
        {
            Assert.IsTrue(MusicRules.OnboardingAfter(false, OnboardingSound.On));
            Assert.IsFalse(MusicRules.OnboardingAfter(true, OnboardingSound.Off), "Home / other screens: fades out");
            Assert.IsTrue(MusicRules.OnboardingAfter(true, OnboardingSound.Keep), "a picker opened from setup keeps it");
            Assert.IsFalse(MusicRules.OnboardingAfter(false, OnboardingSound.Keep), "the same picker from Settings stays silent");
        }

        [Test]
        public void Congrats_FollowsTheSoundEffectsSwitch_AndSilentMode()
        {
            const string url = "http://x/c.mp3";
            Assert.IsTrue(MusicRules.CongratsShouldPlay(effectsOn: true, silent: false, url, alreadyPlayed: false));
            Assert.IsFalse(MusicRules.CongratsShouldPlay(false, false, url, false), "Sound effects off");
            Assert.IsFalse(MusicRules.CongratsShouldPlay(true, true, url, false), "phone on silent");
            Assert.IsFalse(MusicRules.CongratsShouldPlay(true, false, null, false), "none uploaded: nothing plays");
            Assert.IsFalse(MusicRules.CongratsShouldPlay(true, false, url, alreadyPlayed: true), "once");
        }

        // ---- which screens play it ----

        [Test]
        public void Screens_OnboardingOnTheStartupAndSetupScreens_OffOnHome()
        {
            var on = new Dictionary<string, AppScreen>
            {
                ["Welcome"] = new WelcomeScreen(),
                ["Language (first launch)"] = new LanguageScreen(firstLaunch: true),
                ["Login"] = new LoginScreen(),
                ["Forgot password"] = new ForgotPasswordScreen(),
                ["Sign Up step 1"] = new AboutYouScreen(),
                ["Sign Up step 2"] = new RegisterScreen("adult", null, null),
                ["Verify email"] = new VerifyEmailScreen("someone@example.com"),
                ["Age gate"] = new AgeGateScreen(),
                ["Profile setup"] = new ProfileSetupScreen(),
                ["Profile setup (parent)"] = ProfileSetupScreen.ForParent(),
                ["Path after sign-up"] = new ModeScreen(onboarding: true),
                ["Explore setup"] = new ExploreSetupScreen(),
                ["Explore info"] = new ExploreInfoScreen(),
                ["Add child"] = new AddChildScreen(),
                ["Congratulations"] = new CongratulationsScreen("Radha", null),
            };
            foreach (var pair in on) Assert.AreEqual(OnboardingSound.On, pair.Value.Onboarding, pair.Key);

            var off = new Dictionary<string, AppScreen>
            {
                ["Home"] = new HomeScreen(),
                ["Explore Home"] = new ExploreHomeScreen(),
                ["Who is playing?"] = new ParentHomeScreen(),
                ["Settings"] = new SettingsScreen(),
                ["Language from Settings"] = new LanguageScreen(firstLaunch: false),
                ["Path from Settings"] = new ModeScreen(onboarding: false),
                ["Music"] = new MusicScreen(),
                ["Splash"] = new SplashScreen(),
            };
            foreach (var pair in off) Assert.AreEqual(OnboardingSound.Off, pair.Value.Onboarding, pair.Key);

            Assert.AreEqual(OnboardingSound.Keep, new CountryPickerScreen(null, _ => System.Threading.Tasks.Task.CompletedTask).Onboarding);
            Assert.AreEqual(OnboardingSound.Keep, new ParentalGateScreen(() => { }).Onboarding);
            Assert.AreEqual(OnboardingSound.Keep, ParentPinScreen.Change(() => { }).Onboarding);
        }

        // ---- the wiring ----

        [Test]
        public void Wiring_ScreenManager_Congratulations_Player()
        {
            StringAssert.Contains("Context?.Audio?.ScreenShown(to.Onboarding)", Source("Scripts/UI/ScreenManager.cs"), "every screen switch");
            StringAssert.Contains("App.Audio?.PlayCongrats()", Source("Scripts/UI/Screens/CongratulationsScreen.cs"));

            var player = Source("Scripts/Core/AudioManager.cs");
            StringAssert.Contains("Prefs.SetOnboarding(config.onboardingUrl, config.onboardingVersion)", player);
            StringAssert.Contains("Prefs.SetCongrats(config.congratsUrl, config.congratsVersion)", player);
            StringAssert.Contains("Download(Prefs.OnboardingUrl, onboardingFile, 0)", player, "cached for offline");
            StringAssert.Contains("Download(Prefs.CongratsUrl, congrats, 0)", player, "cached for offline");
            StringAssert.Contains("cache.Prune(MusicRules.OnboardingPrefix", player, "old versions deleted");
            StringAssert.Contains("cache.Prune(MusicRules.CongratsPrefix", player);
            StringAssert.Contains("switchAfterFade = true", player, "the loop fades out before a game's track loads");
            StringAssert.Contains("AudioConfig.CongratsVolume * Prefs.EffectsVolume", player, "the congrats sound is a sound effect");
        }
    }
}
