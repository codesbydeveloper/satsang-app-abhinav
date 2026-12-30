using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using SatsangSpark.Networking;
using UnityEngine;

namespace SatsangSpark.Core
{
    // ---- API models (backend chunk 2.4A, docs/postman-music.md; see /api-docs.json) ----

    /// <summary>A track title in both languages; gu is null when Loyadham wrote none (the app then shows English).</summary>
    public class MusicTitle
    {
        public string en;
        public string gu;
    }

    /// <summary>
    /// One featured track of GET /music. The url contains the file's SHA-256 and never changes content; version is its
    /// first 16 characters, so a new file = a new version = download again.
    /// </summary>
    public class MusicTrack
    {
        public long id;
        public int slot;            // 1–3: the order the app offers them in
        public MusicTitle title;
        public string url;
        public string version;
        public string mimeType;     // audio/mpeg, audio/ogg, audio/mp4
        public double duration;     // seconds
        public long size;           // bytes
    }

    /// <summary>GET /music: the up to 3 active, featured tracks in slot order; empty = "No Music" only.</summary>
    public class MusicList
    {
        public List<MusicTrack> tracks;
    }

    public enum SoundEffect { Tap, Spin, Reward }

    /// <summary>
    /// Why music would play now: nothing, Home (softly, only when switched on), a game / puzzle, the Music screen, or the
    /// onboarding loop (Welcome, Language, Login, Sign Up, Verify email, profile / Explore setup, Add child).
    /// </summary>
    public enum MusicContext { None, Home, Game, Preview, Onboarding }

    /// <summary>
    /// What a screen does with the onboarding loop: plays it (the startup and setup screens), stops it (fades out: Home,
    /// games, every other screen), or keeps whatever was playing (pickers and gates opened from both kinds of screens:
    /// Country / region, the parental gate, the Parent PIN).
    /// </summary>
    public enum OnboardingSound { Off, On, Keep }

    /// <summary>Volumes, fades and limits of the audio player (one place, like AnimationConfig for motion).</summary>
    public static class AudioConfig
    {
        public const float GameMusicVolume = 0.6f;
        public const float HomeMusicVolume = 0.2f;      // "softly" (brief 2.4B)
        public const float PreviewMusicVolume = 0.5f;   // the Music screen: hear what you pick
        public const float EffectsVolume = 0.7f;
        public const float JingleVolume = 0.8f;
        public const float OnboardingMusicVolume = 0.25f;   // the onboarding loop: "softly" under the sign-up screens
        public const float CongratsVolume = 0.8f;           // the one-shot on the Congratulations page
        public const float CongratsMaxDelaySeconds = 4f;    // a congrats sound starting later than this after the page appeared is skipped
        public const float MusicFadeSeconds = 0.8f;     // 0 → full (and back) in this time
        public const float TapMinGapSeconds = 0.06f;    // two taps in one frame / a double tap: one sound
        public const float SilentCheckSeconds = 2f;     // the phone's ringer mode is read at most this often
        public const float JingleMaxDelaySeconds = 6f;  // an opening sound that would start later than this is skipped
        public const long StreamStartBytes = 192 * 1024;   // a track not cached yet starts once this much has arrived
        public const int DownloadTimeoutSeconds = 180;
        public const int JingleTimeoutSeconds = 8;
        public const int MaxFeatured = 3;
        public const string EffectsFolder = "Audio/Sfx/";   // Resources: placeholder sounds until Om's final ones
        public const string CacheFolderName = "audio";      // under Application.persistentDataPath
    }

    /// <summary>
    /// The sound choices of this device (brief 2.4B: PlayerPrefs is fine; nothing personal): Music on/off (default on:
    /// music plays in games), Sound effects on/off (default on), Music on Home (default off), the last chosen track and
    /// the volumes. Also the last known opening jingle, so it plays offline from the cache.
    /// </summary>
    public sealed class AudioPrefs
    {
        public const string MusicOnKey = "ss_audio_music_on";
        public const string EffectsOnKey = "ss_audio_effects_on";
        public const string HomeMusicKey = "ss_audio_home_music";
        public const string TrackKey = "ss_audio_track";
        public const string MusicVolumeKey = "ss_audio_music_volume";
        public const string EffectsVolumeKey = "ss_audio_effects_volume";
        public const string JingleUrlKey = "ss_audio_jingle_url";
        public const string JingleVersionKey = "ss_audio_jingle_version";
        public const string OnboardingUrlKey = "ss_audio_onboarding_url";
        public const string OnboardingVersionKey = "ss_audio_onboarding_version";
        public const string CongratsUrlKey = "ss_audio_congrats_url";
        public const string CongratsVersionKey = "ss_audio_congrats_version";

        readonly IKeyValueStore store;

        /// <summary>Any switch, the track or a volume changed (the player re-applies).</summary>
        public event Action Changed;

        public AudioPrefs(IKeyValueStore store) { this.store = store; }

        public bool MusicOn { get => Bool(MusicOnKey, true); set => SetBool(MusicOnKey, value); }
        public bool EffectsOn { get => Bool(EffectsOnKey, true); set => SetBool(EffectsOnKey, value); }
        public bool HomeMusicOn { get => Bool(HomeMusicKey, false); set => SetBool(HomeMusicKey, value); }
        public float MusicVolume { get => Volume(MusicVolumeKey); set => SetVolume(MusicVolumeKey, value); }
        public float EffectsVolume { get => Volume(EffectsVolumeKey); set => SetVolume(EffectsVolumeKey, value); }

        /// <summary>Null = never chosen (the first track plays), <see cref="MusicRules.NoMusic"/>, or a track id.</summary>
        public string SelectedTrack
        {
            get => store.Get(TrackKey);
            set
            {
                if (store.Get(TrackKey) == value) return;
                if (value == null) store.Delete(TrackKey);
                else store.Set(TrackKey, value);
                Changed?.Invoke();
            }
        }

        public string JingleUrl => store.Get(JingleUrlKey);
        public string JingleVersion => store.Get(JingleVersionKey);

        /// <summary>/meta/config's jingle (null = none uploaded: nothing plays, also offline).</summary>
        public void SetJingle(string url, string version) => SetSound(JingleUrlKey, JingleVersionKey, url, version);

        public string OnboardingUrl => store.Get(OnboardingUrlKey);
        public string OnboardingVersion => store.Get(OnboardingVersionKey);

        /// <summary>
        /// /meta/config's onboarding loop (null = none uploaded: nothing plays, also offline). A change raises
        /// <see cref="Changed"/>: the loop may be playing right now, so the player re-applies.
        /// </summary>
        public void SetOnboarding(string url, string version)
        {
            if (SetSound(OnboardingUrlKey, OnboardingVersionKey, url, version)) Changed?.Invoke();
        }

        public string CongratsUrl => store.Get(CongratsUrlKey);
        public string CongratsVersion => store.Get(CongratsVersionKey);

        /// <summary>/meta/config's congrats sound (null = none uploaded: nothing plays, also offline).</summary>
        public void SetCongrats(string url, string version) => SetSound(CongratsUrlKey, CongratsVersionKey, url, version);

        /// <summary>Remembers (or forgets) one uploaded sound. True when the stored url or version changed.</summary>
        bool SetSound(string urlKey, string versionKey, string url, string version)
        {
            string newUrl = string.IsNullOrWhiteSpace(url) ? null : url;
            string newVersion = newUrl == null || string.IsNullOrEmpty(version) ? null : version;
            bool changed = store.Get(urlKey) != newUrl || store.Get(versionKey) != newVersion;
            if (newUrl == null) store.Delete(urlKey);
            else store.Set(urlKey, newUrl);
            if (newVersion == null) store.Delete(versionKey);
            else store.Set(versionKey, newVersion);
            return changed;
        }

        bool Bool(string key, bool fallback)
        {
            var v = store.Get(key);
            return v == null ? fallback : v == "1";
        }

        void SetBool(string key, bool value)
        {
            var text = value ? "1" : "0";
            if (store.Get(key) == text) return;
            store.Set(key, text);
            Changed?.Invoke();
        }

        float Volume(string key)
        {
            var v = store.Get(key);
            return v != null && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? Mathf.Clamp01(f) : 1f;
        }

        void SetVolume(string key, float value)
        {
            store.Set(key, Mathf.Clamp01(value).ToString("0.###", CultureInfo.InvariantCulture));
            Changed?.Invoke();
        }
    }

    /// <summary>The rules of the music player and the sound switches (pure, EditMode-tested).</summary>
    public static class MusicRules
    {
        /// <summary>The stored choice "No Music".</summary>
        public const string NoMusic = "none";

        public const string TrackPrefix = "track_";
        public const string JinglePrefix = "jingle_";
        public const string OnboardingPrefix = "onboarding_";
        public const string CongratsPrefix = "congrats_";

        /// <summary>What the app offers: tracks with an id, a url and a slot 1–3, once each, in slot order, at most 3.</summary>
        public static List<MusicTrack> Featured(IEnumerable<MusicTrack> tracks) =>
            (tracks ?? Enumerable.Empty<MusicTrack>())
            .Where(t => t != null && t.id > 0 && !string.IsNullOrWhiteSpace(t.url) && t.slot >= 1 && t.slot <= AudioConfig.MaxFeatured)
            .GroupBy(t => t.id).Select(g => g.First())
            .OrderBy(t => t.slot)
            .Take(AudioConfig.MaxFeatured)
            .ToList();

        /// <summary>
        /// The track to play: "No Music" → none; a remembered track that is still offered → it; never chosen, or the
        /// remembered one was taken away → the first one offered (none when there are no tracks).
        /// </summary>
        public static MusicTrack Resolve(string saved, IReadOnlyList<MusicTrack> tracks)
        {
            if (saved == NoMusic || tracks == null || tracks.Count == 0) return null;
            return tracks.FirstOrDefault(t => ValueOf(t) == saved) ?? tracks[0];
        }

        /// <summary>The choice card's value: the track id, or <see cref="NoMusic"/>.</summary>
        public static string ValueOf(MusicTrack track) => track == null ? NoMusic : track.id.ToString(CultureInfo.InvariantCulture);

        /// <summary>The title in the app language; Gujarati falls back to English when empty.</summary>
        public static string Title(MusicTrack track, string language)
        {
            var t = track?.title;
            if (t == null) return string.Empty;
            bool gujarati = language != null && language.StartsWith("gu", StringComparison.OrdinalIgnoreCase);
            if (gujarati && !string.IsNullOrWhiteSpace(t.gu)) return t.gu.Trim();
            return (t.en ?? t.gu ?? string.Empty).Trim();
        }

        /// <summary>"3:03" (minutes:seconds); empty when unknown.</summary>
        public static string Duration(double seconds)
        {
            if (double.IsNaN(seconds) || seconds <= 0) return string.Empty;
            int total = (int)Math.Round(seconds);
            return (total / 60).ToString(CultureInfo.InvariantCulture) + ":" + (total % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>The Music screen wins, then a game / puzzle, then Home, then the onboarding loop.</summary>
        public static MusicContext ContextFor(bool preview, bool game, bool home, bool onboarding = false) =>
            preview ? MusicContext.Preview : game ? MusicContext.Game : home ? MusicContext.Home
            : onboarding ? MusicContext.Onboarding : MusicContext.None;

        /// <summary>Whether the onboarding loop is wanted after a screen with <paramref name="screen"/> appeared (Keep = unchanged).</summary>
        public static bool OnboardingAfter(bool wasOn, OnboardingSound screen) =>
            screen == OnboardingSound.Keep ? wasOn : screen == OnboardingSound.On;

        /// <summary>
        /// Music plays only with the Music switch on and a track chosen: always in games and on the Music screen, on Home
        /// only when "Music on Home" is on (default off). The onboarding loop follows the Music switch too
        /// (<paramref name="hasTrack"/> = an onboarding sound is uploaded).
        /// </summary>
        public static bool ShouldPlay(MusicContext context, bool musicOn, bool homeMusicOn, bool hasTrack)
        {
            if (!musicOn || !hasTrack) return false;
            switch (context)
            {
                case MusicContext.Game:
                case MusicContext.Preview:
                case MusicContext.Onboarding: return true;
                case MusicContext.Home: return homeMusicOn;
                default: return false;
            }
        }

        public static float Volume(MusicContext context)
        {
            switch (context)
            {
                case MusicContext.Game: return AudioConfig.GameMusicVolume;
                case MusicContext.Preview: return AudioConfig.PreviewMusicVolume;
                case MusicContext.Home: return AudioConfig.HomeMusicVolume;
                case MusicContext.Onboarding: return AudioConfig.OnboardingMusicVolume;
                default: return 0f;
            }
        }

        /// <summary>Sound effects (and the opening jingle) need the switch on and the phone not on silent.</summary>
        public static bool EffectsAllowed(bool effectsOn, bool silent) => effectsOn && !silent;

        /// <summary>Android AudioManager.getRingerMode(): 0 = silent, 1 = vibrate, 2 = normal. Silent and vibrate count as silent.</summary>
        public static bool IsSilentRinger(int ringerMode) => ringerMode == 0 || ringerMode == 1;

        /// <summary>The opening jingle: once per app start, only when one is uploaded and sound effects may play.</summary>
        public static bool JingleShouldPlay(bool effectsOn, bool silent, string url, bool alreadyPlayed) =>
            !alreadyPlayed && !string.IsNullOrWhiteSpace(url) && EffectsAllowed(effectsOn, silent);

        /// <summary>The congrats sound: once per Congratulations page, only when one is uploaded and sound effects may play.</summary>
        public static bool CongratsShouldPlay(bool effectsOn, bool silent, string url, bool alreadyPlayed) =>
            !alreadyPlayed && !string.IsNullOrWhiteSpace(url) && EffectsAllowed(effectsOn, silent);

        // ---- the offline cache (file names by id + version) ----

        /// <summary>The track prefix, its id, an underscore, its version and the extension: a new version is a new file; the old one is pruned.</summary>
        public static string TrackFileName(MusicTrack t) =>
            t == null ? null : TrackPrefix + t.id.ToString(CultureInfo.InvariantCulture) + "_" + SafeVersion(t.version, t.url) + Extension(t.url, t.mimeType);

        /// <summary>The jingle prefix, its version and the extension; null when there is no jingle.</summary>
        public static string JingleFileName(string url, string version) =>
            SoundFileName(JinglePrefix, url, version);

        /// <summary>The onboarding loop's cached file (by version, like the jingle); null when there is none.</summary>
        public static string OnboardingFileName(string url, string version) => SoundFileName(OnboardingPrefix, url, version);

        /// <summary>The congrats sound's cached file (by version, like the jingle); null when there is none.</summary>
        public static string CongratsFileName(string url, string version) => SoundFileName(CongratsPrefix, url, version);

        static string SoundFileName(string prefix, string url, string version) =>
            string.IsNullOrWhiteSpace(url) ? null : prefix + SafeVersion(version, url) + Extension(url, null);

        /// <summary>The version as a safe file-name part (letters and digits, ≤ 32); without one, a hash of the url.</summary>
        public static string SafeVersion(string version, string url)
        {
            var clean = new string((version ?? string.Empty).Where(c => c < 128 && char.IsLetterOrDigit(c)).Take(32).ToArray());
            return clean.Length > 0 ? clean : Fnv1a(url ?? string.Empty);
        }

        /// <summary>.mp3 / .ogg / .m4a from the url (query ignored), else from the type; .mp3 when unknown.</summary>
        public static string Extension(string url, string mimeType)
        {
            var path = (url ?? string.Empty).Split('?', '#')[0];
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".mp3" || ext == ".ogg" || ext == ".m4a") return ext;
            switch ((mimeType ?? string.Empty).ToLowerInvariant())
            {
                case "audio/ogg": return ".ogg";
                case "audio/mp4":
                case "audio/x-m4a":
                case "audio/aac": return ".m4a";
                default: return ".mp3";
            }
        }

        /// <summary>The decoder Unity needs for a file (M4A = AAC: not verified on every phone yet).</summary>
        public static AudioType AudioTypeFor(string fileName)
        {
            switch (Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant())
            {
                case ".ogg": return AudioType.OGGVORBIS;
                case ".m4a": return AudioType.ACC;
                default: return AudioType.MPEG;
            }
        }

        /// <summary>The order to download in: the chosen track first, then the others in slot order.</summary>
        public static List<MusicTrack> DownloadOrder(IReadOnlyList<MusicTrack> tracks, string saved)
        {
            var list = (tracks ?? new List<MusicTrack>()).ToList();
            var chosen = Resolve(saved, list);
            if (chosen != null)
            {
                list.Remove(chosen);
                list.Insert(0, chosen);
            }
            return list;
        }

        /// <summary>Cached files with <paramref name="prefix"/> that are no longer wanted (old versions, removed tracks, unfinished parts).</summary>
        public static List<string> Stale(IEnumerable<string> fileNames, string prefix, IEnumerable<string> keep)
        {
            var wanted = new HashSet<string>((keep ?? Enumerable.Empty<string>()).Where(k => k != null), StringComparer.OrdinalIgnoreCase);
            return (fileNames ?? Enumerable.Empty<string>())
                .Where(f => f != null && f.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && !wanted.Contains(f))
                .ToList();
        }

        static string Fnv1a(string s)
        {
            unchecked
            {
                uint h = 2166136261;
                foreach (char c in s) { h ^= c; h *= 16777619; }
                return h.ToString("x8", CultureInfo.InvariantCulture);
            }
        }
    }

    /// <summary>
    /// The downloaded tracks and jingle on this device (Application.persistentDataPath/audio). A download goes to
    /// "&lt;name&gt;.part" first and becomes the real file only when complete, so a half file is never played.
    /// iOS: the folder and every finished file stay out of the iCloud backup (<see cref="NoBackup"/>).
    /// </summary>
    public sealed class AudioFileCache
    {
        public const string PartSuffix = ".part";

        public string Folder { get; }

        public AudioFileCache(string folder)
        {
            Folder = folder;
            if (Directory.Exists(folder)) NoBackup.Mark(folder);   // made by an older version of the app
        }

        public string PathFor(string name) => Path.Combine(Folder, name);

        public string PartPathFor(string name) => PathFor(name) + PartSuffix;

        public void EnsureFolder()
        {
            Directory.CreateDirectory(Folder);
            NoBackup.Mark(Folder);   // before the first byte arrives: the ".part" file in it is covered too
        }

        /// <summary>A complete, non-empty file is cached under this name.</summary>
        public bool Has(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            try
            {
                var file = new FileInfo(PathFor(name));
                return file.Exists && file.Length > 0;
            }
            catch (Exception) { return false; }
        }

        /// <summary>"file:///…" for UnityWebRequest (spaces and other characters escaped).</summary>
        public string UriFor(string name) => new Uri(PathFor(name)).AbsoluteUri;

        /// <summary>
        /// The finished ".part" becomes the cached file. False (and the part deleted) when it is empty or not the size the
        /// server announced (<paramref name="expectedSize"/> ≤ 0 = unknown).
        /// </summary>
        public bool Commit(string name, long expectedSize)
        {
            var part = PartPathFor(name);
            try
            {
                var info = new FileInfo(part);
                if (!info.Exists || info.Length == 0 || (expectedSize > 0 && info.Length != expectedSize))
                {
                    Discard(name);
                    return false;
                }
                var final = PathFor(name);
                if (File.Exists(final)) File.Delete(final);
                File.Move(part, final);
                NoBackup.Mark(final);
                return true;
            }
            catch (Exception)
            {
                Discard(name);
                return false;
            }
        }

        public void Discard(string name)
        {
            try
            {
                var part = PartPathFor(name);
                if (File.Exists(part)) File.Delete(part);
            }
            catch (Exception) { /* nothing to clean */ }
        }

        /// <summary>Deletes the files with <paramref name="prefix"/> not in <paramref name="keep"/> (and their parts). Returns how many.</summary>
        public int Prune(string prefix, IEnumerable<string> keep)
        {
            if (!Directory.Exists(Folder)) return 0;
            var keepList = (keep ?? Enumerable.Empty<string>()).Where(k => k != null).ToList();
            var keepAll = keepList.Concat(keepList.Select(k => k + PartSuffix));   // a download in progress stays
            int removed = 0;
            foreach (var name in MusicRules.Stale(Directory.GetFiles(Folder).Select(Path.GetFileName), prefix, keepAll))
            {
                try
                {
                    File.Delete(PathFor(name));
                    removed++;
                }
                catch (Exception) { /* in use: next time */ }
            }
            return removed;
        }
    }

    /// <summary>
    /// GET /music (public: Explore mode too), kept in plain device storage (titles and urls only, nothing personal) so the
    /// choice and the cached files work offline. <see cref="Fetched"/> is true once a fresh list arrived this session:
    /// only then are removed tracks' files deleted.
    /// </summary>
    public sealed class MusicService
    {
        public const string ListKey = "ss_music_list";

        readonly Func<Task<MusicList>> fetch;
        readonly IKeyValueStore store;
        Task<IReadOnlyList<MusicTrack>> running;

        public IReadOnlyList<MusicTrack> Tracks { get; private set; }

        /// <summary>The last refresh could not reach the server (the saved list is shown).</summary>
        public bool IsOffline { get; private set; }

        /// <summary>A list from the server arrived in this app session.</summary>
        public bool Fetched { get; private set; }

        /// <summary>The list (or its offline flag) changed.</summary>
        public event Action Changed;

        public MusicService(Func<Task<MusicList>> fetch, IKeyValueStore store)
        {
            this.fetch = fetch;
            this.store = store;
            Tracks = Load(store);
        }

        static IReadOnlyList<MusicTrack> Load(IKeyValueStore store)
        {
            try { return MusicRules.Featured(JsonConvert.DeserializeObject<List<MusicTrack>>(store?.Get(ListKey) ?? "")); }
            catch (Exception) { return new List<MusicTrack>(); }
        }

        /// <summary>Fresh list from the server; offline / errors keep the saved one (never throws). Calls made while one runs share it.</summary>
        public Task<IReadOnlyList<MusicTrack>> Refresh()
        {
            if (running != null) return running;
            var run = DoRefresh();
            if (!run.IsCompleted) running = run;
            return run;
        }

        async Task<IReadOnlyList<MusicTrack>> DoRefresh()
        {
            try
            {
                var list = await fetch();
                Tracks = MusicRules.Featured(list?.tracks);
                store?.Set(ListKey, JsonConvert.SerializeObject(Tracks));
                IsOffline = false;
                Fetched = true;
            }
            catch (ApiException e) { IsOffline = e.IsNetwork; }
            catch (Exception e)
            {
                Debug.LogException(e);
                IsOffline = true;
            }
            finally { running = null; }
            Changed?.Invoke();
            return Tracks;
        }
    }
}
