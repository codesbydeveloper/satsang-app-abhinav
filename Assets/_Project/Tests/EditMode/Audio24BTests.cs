using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Networking;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Milestone 2, chunk 2.4B: background music, sound switches, the offline cache and the opening jingle
    /// (backend 2.4A: GET /music, /meta/config jingleUrl + jingleVersion; docs/postman-music.md).
    /// </summary>
    public class Audio24BTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        /// <summary>
        /// NEEDS CLIENT REVIEW (27 Nov 2026): the Gujarati texts of chunk 2.4B were written by us. Remove a key once
        /// Loyadham approved its gu.json text.
        /// </summary>
        public static readonly string[] GujaratiNeedsClientReview =
        {
            "settings.sound", "music.title", "music.hint", "music.switch_music", "music.choose", "music.none", "music.off",
            "music.saved_offline", "music.empty", "music.offline", "music.more", "music.switch_home", "music.home_hint",
            "music.switch_effects", "music.effects_hint", "music.games_note",
        };

        // The shape the backend sends (routes/public.js GET /music → utils/music.js trackView).
        const string SampleList = @"{ ""tracks"": [
  { ""id"": 7, ""slot"": 3, ""title"": { ""en"": ""Evening Aarti"", ""gu"": null },
    ""url"": ""http://localhost:3000/media/music/bbbb.ogg"", ""version"": ""bbbbbbbbbbbbbbbb"", ""mimeType"": ""audio/ogg"", ""duration"": 95.2, ""size"": 1200 },
  { ""id"": 4, ""slot"": 1, ""title"": { ""en"": ""Morning Bhajan"", ""gu"": ""સવારનું ભજન"" },
    ""url"": ""http://localhost:3000/media/music/aaaa.mp3"", ""version"": ""1a2b3c4d5e6f7a8b"", ""mimeType"": ""audio/mpeg"", ""duration"": 183.4, ""size"": 2048 }
] }";

        static List<MusicTrack> Sample() => MusicRules.Featured(JsonConvert.DeserializeObject<MusicList>(SampleList).tracks);

        // ---- the list ----

        [Test]
        public void List_ParsesTheBackendShape_InSlotOrder()
        {
            var tracks = Sample();
            Assert.AreEqual(2, tracks.Count);
            Assert.AreEqual(4, tracks[0].id, "slot 1 first");
            Assert.AreEqual(7, tracks[1].id);
            Assert.AreEqual("1a2b3c4d5e6f7a8b", tracks[0].version);
            Assert.AreEqual(183.4, tracks[0].duration, 0.001);
            Assert.AreEqual("સવારનું ભજન", MusicRules.Title(tracks[0], "gu"));
            Assert.AreEqual("Morning Bhajan", MusicRules.Title(tracks[0], "en"));
            Assert.AreEqual("Evening Aarti", MusicRules.Title(tracks[1], "gu"), "no Gujarati title: English");
            Assert.AreEqual("3:03", MusicRules.Duration(183.4));
            Assert.AreEqual("1:35", MusicRules.Duration(95.2));
            Assert.AreEqual("", MusicRules.Duration(0));
        }

        [Test]
        public void Featured_AtMostThree_OncePerTrack_OnlyValidSlots()
        {
            var input = new List<MusicTrack>
            {
                new MusicTrack { id = 1, slot = 2, url = "u1" },
                new MusicTrack { id = 2, slot = 1, url = "u2" },
                new MusicTrack { id = 2, slot = 1, url = "u2" },     // the same twice
                new MusicTrack { id = 3, slot = 0, url = "u3" },     // not featured
                new MusicTrack { id = 4, slot = 3, url = "" },       // no file
                new MusicTrack { id = 5, slot = 4, url = "u5" },     // no such slot
                new MusicTrack { id = 6, slot = 3, url = "u6" },
                null,
            };
            CollectionAssert.AreEqual(new long[] { 2, 1, 6 }, MusicRules.Featured(input).Select(t => t.id));
            CollectionAssert.IsEmpty(MusicRules.Featured(null));
        }

        [Test]
        public void Selection_RememberedTrack_NoMusic_AndFallbacks()
        {
            var tracks = Sample();
            Assert.AreEqual(4, MusicRules.Resolve(null, tracks).id, "never chosen: the first featured track");
            Assert.AreEqual(7, MusicRules.Resolve("7", tracks).id, "the remembered track");
            Assert.IsNull(MusicRules.Resolve(MusicRules.NoMusic, tracks), "No Music stays No Music");
            Assert.AreEqual(4, MusicRules.Resolve("99", tracks).id, "the remembered track was taken away: the first one");
            Assert.IsNull(MusicRules.Resolve(null, new List<MusicTrack>()), "no tracks: nothing plays (No Music only)");
            Assert.AreEqual("none", MusicRules.ValueOf(null));
            Assert.AreEqual("7", MusicRules.ValueOf(tracks[1]));
        }

        // ---- the switches ----

        [Test]
        public void Prefs_Defaults_MusicOnEffectsOn_HomeOff_AndRememberedPerDevice()
        {
            var store = new MemoryStore();
            var prefs = new AudioPrefs(store);
            Assert.IsTrue(prefs.MusicOn, "music on by default (it plays in games)");
            Assert.IsTrue(prefs.EffectsOn);
            Assert.IsFalse(prefs.HomeMusicOn, "Home music is off by default");
            Assert.IsNull(prefs.SelectedTrack);
            Assert.AreEqual(1f, prefs.MusicVolume);

            int changes = 0;
            prefs.Changed += () => changes++;
            prefs.MusicOn = false;
            prefs.EffectsOn = false;
            prefs.HomeMusicOn = true;
            prefs.SelectedTrack = "7";
            prefs.SelectedTrack = "7";   // no change: no event
            Assert.AreEqual(4, changes);

            var again = new AudioPrefs(store);   // after a restart
            Assert.IsFalse(again.MusicOn);
            Assert.IsFalse(again.EffectsOn);
            Assert.IsTrue(again.HomeMusicOn);
            Assert.AreEqual("7", again.SelectedTrack);
            CollectionAssert.IsSubsetOf(store.Values.Keys, new[]
            {
                AudioPrefs.MusicOnKey, AudioPrefs.EffectsOnKey, AudioPrefs.HomeMusicKey, AudioPrefs.TrackKey,
                AudioPrefs.MusicVolumeKey, AudioPrefs.EffectsVolumeKey, AudioPrefs.JingleUrlKey, AudioPrefs.JingleVersionKey,
            }, "only sound choices are stored (nothing personal)");
        }

        [Test]
        public void Music_PlaysInGames_OnHomeOnlyWhenSwitchedOn_NeverWhenOff()
        {
            Assert.IsTrue(MusicRules.ShouldPlay(MusicContext.Game, musicOn: true, homeMusicOn: false, hasTrack: true));
            Assert.IsFalse(MusicRules.ShouldPlay(MusicContext.Home, true, false, true), "Home: off by default");
            Assert.IsTrue(MusicRules.ShouldPlay(MusicContext.Home, true, true, true));
            Assert.IsFalse(MusicRules.ShouldPlay(MusicContext.Game, false, true, true), "Music switch off: never");
            Assert.IsFalse(MusicRules.ShouldPlay(MusicContext.Game, true, true, false), "No Music / no tracks");
            Assert.IsFalse(MusicRules.ShouldPlay(MusicContext.None, true, true, true));
            Assert.IsTrue(MusicRules.ShouldPlay(MusicContext.Preview, true, false, true), "the Music screen lets you hear it");

            Assert.AreEqual(MusicContext.Game, MusicRules.ContextFor(preview: false, game: true, home: true), "a game wins over Home");
            Assert.AreEqual(MusicContext.Preview, MusicRules.ContextFor(true, true, true));
            Assert.AreEqual(MusicContext.Home, MusicRules.ContextFor(false, false, true));
            Assert.Less(MusicRules.Volume(MusicContext.Home), MusicRules.Volume(MusicContext.Game), "softly on Home");
            Assert.AreEqual(0f, MusicRules.Volume(MusicContext.None));
        }

        [Test]
        public void Effects_And_Jingle_FollowTheSwitch_AndSilentMode()
        {
            Assert.IsTrue(MusicRules.EffectsAllowed(effectsOn: true, silent: false));
            Assert.IsFalse(MusicRules.EffectsAllowed(false, false));
            Assert.IsFalse(MusicRules.EffectsAllowed(true, true), "the phone is on silent");
            Assert.IsTrue(MusicRules.IsSilentRinger(0), "Android RINGER_MODE_SILENT");
            Assert.IsTrue(MusicRules.IsSilentRinger(1), "vibrate counts as silent");
            Assert.IsFalse(MusicRules.IsSilentRinger(2), "normal");

            const string url = "http://localhost:3000/media/jingle/cccc.mp3";
            Assert.IsTrue(MusicRules.JingleShouldPlay(true, false, url, alreadyPlayed: false));
            Assert.IsFalse(MusicRules.JingleShouldPlay(true, false, url, alreadyPlayed: true), "once per app start");
            Assert.IsFalse(MusicRules.JingleShouldPlay(false, false, url, false), "sound effects off");
            Assert.IsFalse(MusicRules.JingleShouldPlay(true, true, url, false), "silent");
            Assert.IsFalse(MusicRules.JingleShouldPlay(true, false, null, false), "none uploaded: skip");
        }

        [Test]
        public void Jingle_IsRemembered_FromConfig_AndClearedWhenRemoved()
        {
            var config = JsonConvert.DeserializeObject<AppConfig>(
                @"{ ""minAppVersion"": ""1.0.0"", ""jingleUrl"": ""http://x/media/jingle/cc.mp3"", ""jingleVersion"": ""cccccccccccccccc"" }");
            Assert.AreEqual("cccccccccccccccc", config.jingleVersion, "AppConfig reads the backend's names");
            var prefs = new AudioPrefs(new MemoryStore());
            prefs.SetJingle(config.jingleUrl, config.jingleVersion);
            Assert.AreEqual("jingle_cccccccccccccccc.mp3", MusicRules.JingleFileName(prefs.JingleUrl, prefs.JingleVersion));
            prefs.SetJingle(null, null);   // the admin removed it
            Assert.IsNull(prefs.JingleUrl);
            Assert.IsNull(MusicRules.JingleFileName(prefs.JingleUrl, prefs.JingleVersion));
            var none = JsonConvert.DeserializeObject<AppConfig>(@"{ ""jingleUrl"": null, ""jingleVersion"": null }");
            Assert.IsNull(none.jingleUrl);
        }

        // ---- the offline cache ----

        [Test]
        public void CacheNames_ById_AndVersion_NewVersionIsANewFile()
        {
            var t = Sample()[0];
            Assert.AreEqual("track_4_1a2b3c4d5e6f7a8b.mp3", MusicRules.TrackFileName(t));
            var newer = new MusicTrack { id = 4, slot = 1, url = t.url, version = "ffffffffffffffff", mimeType = t.mimeType };
            Assert.AreNotEqual(MusicRules.TrackFileName(t), MusicRules.TrackFileName(newer), "a new version is downloaded again");
            Assert.AreEqual("track_7_bbbbbbbbbbbbbbbb.ogg", MusicRules.TrackFileName(Sample()[1]));
            Assert.AreEqual(".m4a", MusicRules.Extension("http://x/a", "audio/mp4"));
            Assert.AreEqual(".mp3", MusicRules.Extension("http://x/a.mp3?x=1", "audio/ogg"), "the url's extension wins");
            Assert.AreEqual("abc", MusicRules.SafeVersion("../a/b\\c", null), "never a path in a file name");
            Assert.AreEqual(8, MusicRules.SafeVersion(null, "http://x/a.mp3").Length, "no version: a hash of the url");
            Assert.AreEqual(AudioType.OGGVORBIS, MusicRules.AudioTypeFor("track_7_b.ogg"));
            Assert.AreEqual(AudioType.MPEG, MusicRules.AudioTypeFor("track_4_a.mp3"));
        }

        [Test]
        public void Cache_KeepsCurrentVersions_DeletesOldOnes_AndHalfDownloads()
        {
            var folder = Path.Combine(Path.GetTempPath(), "ss_audio_test_" + Guid.NewGuid().ToString("N"));
            var cache = new AudioFileCache(folder);
            try
            {
                cache.EnsureFolder();
                var current = MusicRules.TrackFileName(Sample()[0]);
                File.WriteAllBytes(cache.PartPathFor(current), new byte[2048]);
                Assert.IsFalse(cache.Has(current), "a part is never played");
                Assert.IsTrue(cache.Commit(current, 2048));
                Assert.IsTrue(cache.Has(current));

                File.WriteAllBytes(cache.PartPathFor("track_7_x.ogg"), new byte[10]);
                Assert.IsFalse(cache.Commit("track_7_x.ogg", 1200), "not the size the server announced");
                Assert.IsFalse(File.Exists(cache.PartPathFor("track_7_x.ogg")));
                File.WriteAllBytes(cache.PartPathFor("track_7_y.ogg"), new byte[0]);
                Assert.IsFalse(cache.Commit("track_7_y.ogg", 0), "empty");

                File.WriteAllBytes(cache.PathFor("track_4_oldversion.mp3"), new byte[5]);
                File.WriteAllBytes(cache.PathFor("track_9_removed.mp3"), new byte[5]);
                File.WriteAllBytes(cache.PathFor("jingle_old.mp3"), new byte[5]);
                Assert.AreEqual(2, cache.Prune(MusicRules.TrackPrefix, new[] { current }));
                Assert.IsTrue(cache.Has(current));
                Assert.IsFalse(File.Exists(cache.PathFor("track_4_oldversion.mp3")), "old version deleted");
                Assert.IsTrue(File.Exists(cache.PathFor("jingle_old.mp3")), "another prefix is not touched");
                Assert.AreEqual(1, cache.Prune(MusicRules.JinglePrefix, new string[] { null }), "the jingle was removed");
                StringAssert.StartsWith("file:", cache.UriFor(current));
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        [Test]
        public void DownloadOrder_ChosenTrackFirst()
        {
            CollectionAssert.AreEqual(new long[] { 7, 4 }, MusicRules.DownloadOrder(Sample(), "7").Select(t => t.id));
            CollectionAssert.AreEqual(new long[] { 4, 7 }, MusicRules.DownloadOrder(Sample(), MusicRules.NoMusic).Select(t => t.id));
        }

        [Test]
        public void MusicService_SavesTheList_KeepsItOffline_EmptyMeansNoMusicOnly()
        {
            var store = new MemoryStore();
            var online = new MusicService(() => Task.FromResult(JsonConvert.DeserializeObject<MusicList>(SampleList)), store);
            Assert.AreEqual(0, online.Tracks.Count);
            online.Refresh().Wait();
            Assert.AreEqual(2, online.Tracks.Count);
            Assert.IsTrue(online.Fetched);
            Assert.IsFalse(online.IsOffline);

            var offline = new MusicService(() => Task.FromException<MusicList>(new ApiException(0, "NETWORK", "offline")), store);
            Assert.AreEqual(2, offline.Tracks.Count, "the saved list after a restart");
            int changed = 0;
            offline.Changed += () => changed++;
            offline.Refresh().Wait();
            Assert.AreEqual(2, offline.Tracks.Count, "offline: kept, never thrown");
            Assert.IsTrue(offline.IsOffline);
            Assert.IsFalse(offline.Fetched, "nothing is deleted from the cache offline");
            Assert.AreEqual(1, changed);

            var emptied = new MusicService(() => Task.FromResult(new MusicList { tracks = new List<MusicTrack>() }), store);
            emptied.Refresh().Wait();
            Assert.AreEqual(0, emptied.Tracks.Count, "all music taken away: No Music only");
            Assert.AreEqual(0, new MusicService(null, store).Tracks.Count);
        }

        // ---- the app ----

        [Test]
        public void Placeholder_SoundEffects_AreInResources()
        {
            foreach (SoundEffect e in Enum.GetValues(typeof(SoundEffect)))
            {
                var file = Path.Combine(Project, "Audio/Resources", AudioConfig.EffectsFolder + AudioManager.EffectName(e) + ".wav");
                Assert.IsTrue(File.Exists(file), file);
                Assert.Greater(new FileInfo(file).Length, 44, "not an empty WAV");
            }
        }

        [Test]
        public void Bootstrap_CreatesOnePlayer_PlaysJingle_TapSound()
        {
            var boot = Source("Scripts/Core/AppBootstrap.cs");
            StringAssert.Contains("AudioManager.Create(gameObject", boot, "one persistent player on the bootstrap object");
            StringAssert.Contains("Context.Audio.AppOpened()", boot);
            StringAssert.Contains("Context.Audio?.OnConfig(result.Config)", boot);
            StringAssert.Contains("RegisterCallback<ClickEvent>(OnAnyClick", boot);
            StringAssert.Contains("PlaySound(SoundEffect.Tap)", boot);

            var player = Source("Scripts/Core/AudioManager.cs");
            StringAssert.Contains("void OnApplicationPause(bool pausedNow)", player);
            StringAssert.Contains("music.Pause()", player, "music pauses in the background");
            StringAssert.Contains("getRingerMode", player, "Android silent mode");
            StringAssert.Contains("public void PlayGameMusic()", player);
            StringAssert.Contains("public void StopGameMusic()", player);
            StringAssert.Contains("streamAudio = !cached", player, "not cached yet: streamed");
            StringAssert.Contains("cache.Prune(MusicRules.TrackPrefix", player);
            StringAssert.DoesNotContain("Input.", player, "Input System only");
        }

        [Test]
        public void IPhone_SilentSwitch_IsRespected_AmbientSession()
        {
            var settings = File.ReadAllText(Path.Combine(Application.dataPath, "../ProjectSettings/ProjectSettings.asset"));
            StringAssert.Contains("muteOtherAudioSources: 0", settings, "Ambient category: the Ring/Silent switch mutes the app");
        }

        [Test]
        public void Screens_HomeMusicCard_SettingsRow_SoundHooks()
        {
            var home = Source("UI/Resources/Screens/Home.uxml");
            StringAssert.Contains("name=\"music-status\"", home);
            StringAssert.DoesNotContain("name=\"music-card\" class=\"card home-section home-section--soon\"", home, "no longer Coming Soon");
            var homeCs = Source("Scripts/UI/Screens/HomeScreen.cs");
            StringAssert.DoesNotContain("\"music-card\" })", homeCs);
            StringAssert.Contains("new MusicScreen()", homeCs);
            StringAssert.Contains("SetHomeShowing(true)", homeCs);
            StringAssert.Contains("SetHomeShowing(false)", homeCs);
            StringAssert.Contains("PlaySound(SoundEffect.Reward)", homeCs);
            var spin = Source("Scripts/UI/Screens/DailySpinScreen.cs");
            StringAssert.Contains("PlaySound(SoundEffect.Spin)", spin);
            StringAssert.Contains("PlaySound(SoundEffect.Reward)", spin);

            foreach (var uxml in new[] { "Settings.uxml", "ExploreSettings.uxml" })
                StringAssert.Contains("name=\"music-row\"", Source("UI/Resources/Screens/" + uxml), uxml);
            var music = Source("UI/Resources/Screens/Music.uxml");
            foreach (var name in new[] { "music-switch", "home-switch", "effects-switch", "track-list" })
                StringAssert.Contains("name=\"" + name + "\"", music, name);
            StringAssert.Contains("class=\"switch-row", music, "themed switches, never Unity's Toggle");
            StringAssert.Contains("MusicRules.NoMusic", Source("Scripts/UI/Screens/MusicScreen.cs"), "No Music is always offered");
        }

        [Test]
        public void Texts_InEnglishAndGujarati()
        {
            var en = JsonConvert.DeserializeObject<Dictionary<string, string>>(Source("Localization/en.json"));
            var gu = JsonConvert.DeserializeObject<Dictionary<string, string>>(Source("Localization/gu.json"));
            foreach (var key in GujaratiNeedsClientReview.Concat(new[] { "preview.game_music_play", "preview.game_music_stop" }))
            {
                Assert.IsTrue(en.ContainsKey(key), "en: " + key);
                Assert.IsTrue(gu.ContainsKey(key), "gu: " + key);
                Assert.AreNotEqual(en[key], gu[key], key + ": translated");
            }
            Assert.AreEqual("No Music", en["music.none"]);
            Assert.AreEqual("Sound effects", en["music.switch_effects"]);
        }

        // ---- Apply is safe without its pieces (bug fix 10 Dec 2026: NullReferenceException in Apply when the editor
        // lost focus; OnApplicationPause → Apply with no prefs / a destroyed source / during shutdown) ----

        static void Pause(AudioManager m, bool paused) =>
            typeof(AudioManager).GetMethod("OnApplicationPause", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(m, new object[] { paused });

        static void ApplyNow(AudioManager m) =>
            typeof(AudioManager).GetMethod("Apply", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(m, null);

        [Test]
        public void Apply_WithoutCreate_NoPrefs_DoesNothing()
        {
            var host = new GameObject("audio-test");
            try
            {
                var bare = host.AddComponent<AudioManager>();   // never set up by Create: no prefs, no sources
                Assert.DoesNotThrow(() => Pause(bare, true));
                Assert.DoesNotThrow(() => Pause(bare, false), "focus back: Apply must not throw");
                Assert.DoesNotThrow(() => ApplyNow(bare));
                Assert.DoesNotThrow(() => bare.PlayGameMusic());
                Assert.DoesNotThrow(() => bare.StopGameMusic());
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [Test]
        public void Apply_AfterTheSourcesAreDestroyed_DoesNothing()
        {
            var host = new GameObject("audio-test");
            try
            {
                var m = AudioManager.Create(host, new AudioPrefs(new MemoryStore()), new MusicService(null, new MemoryStore()),
                    new AudioFileCache(Path.Combine(Path.GetTempPath(), "satsang-audio-test")));
                Assert.DoesNotThrow(() => Pause(m, false), "set up: nothing to play, nothing thrown");
                // A script reload in play mode keeps the AudioSources but loses the plain-C# prefs: the reported crash.
                var prefs = m.Prefs;
                typeof(AudioManager).GetProperty(nameof(AudioManager.Prefs)).SetValue(m, null);
                Assert.DoesNotThrow(() => Pause(m, true));
                Assert.DoesNotThrow(() => Pause(m, false), "sources there, prefs gone: Apply does nothing");
                typeof(AudioManager).GetProperty(nameof(AudioManager.Prefs)).SetValue(m, prefs);
                foreach (var source in host.GetComponents<AudioSource>()) UnityEngine.Object.DestroyImmediate(source);
                Assert.DoesNotThrow(() => Pause(m, true));
                Assert.DoesNotThrow(() => Pause(m, false), "destroyed sources (shutdown): Apply does nothing");
                Assert.DoesNotThrow(() => m.PlayGameMusic());
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [Test]
        public void Apply_IsGuarded_InTheCode()
        {
            var player = Source("Scripts/Core/AudioManager.cs");
            StringAssert.Contains("internal bool CanApply => this != null && !quitting && music != null && Prefs != null && cache != null;", player);
            var apply = player.Substring(player.IndexOf("        void Apply()", StringComparison.Ordinal));
            StringAssert.StartsWith("        void Apply()", apply);
            StringAssert.Contains("if (!CanApply) return;", apply.Substring(0, 120), "the first thing Apply does");
            StringAssert.Contains("void OnApplicationQuit() => quitting = true;", player, "nothing restarts during shutdown");
        }
    }
}
