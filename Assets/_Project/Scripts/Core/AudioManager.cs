using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.Networking;

namespace SatsangSpark.Core
{
    /// <summary>
    /// The one audio player of the app (Milestone 2, chunk 2.4B; contract section 7), on AppBootstrap's persistent
    /// object: a background-music source (loops, fades, its own volume) and a sound-effects source (taps, spin, reward,
    /// the opening jingle; its own volume).
    /// <para>Music: the chosen featured track (or "No Music") plays in games / puzzles (<see cref="PlayGameMusic"/> /
    /// <see cref="StopGameMusic"/>), on the Music screen (preview) and softly on Home only when "Music on Home" is on.
    /// The Music switch stops it everywhere. A cached file plays from the device; a track not cached yet is streamed
    /// while the cache downloads it (by id + version; a new version is downloaded again and the old file deleted).</para>
    /// <para>Effects and the jingle need the Sound effects switch and, on Android, the phone not on silent / vibrate. On
    /// iPhone Unity's Ambient audio session (Mute Other Audio Sources off) is muted by the Ring/Silent switch itself.
    /// Music pauses while the app is in the background.</para>
    /// <para>Onboarding (30 Nov 2026, /meta/config onboardingUrl / congratsUrl): the onboarding loop plays softly on the
    /// music source while a startup / setup screen is shown (<see cref="ScreenShown"/>, Music switch) and fades out when
    /// Home opens or a game starts; the congrats sound plays once on the Congratulations page (<see cref="PlayCongrats"/>,
    /// Sound effects switch). Both are cached by version like the jingle; none uploaded = nothing plays.</para>
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        static bool jinglePlayed;   // once per app start (a "Try again" restart of the boot flow does not repeat it)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()   // play mode without domain reload keeps statics
        {
            Instance = null;
            jinglePlayed = false;
            quitting = false;
        }

        static bool quitting;   // the app / play mode is shutting down: nothing is (re)started any more

        void OnApplicationQuit() => quitting = true;

        /// <summary>
        /// Everything Apply needs is there: this player is alive, set up by <see cref="Create"/> (prefs, cache) and its
        /// music source not destroyed (Unity's == null), and the app is not shutting down. Otherwise Apply does nothing
        /// (focus / pause events can arrive during shutdown, in EditMode tests or before Create ran).
        /// </summary>
        internal bool CanApply => this != null && !quitting && music != null && Prefs != null && cache != null;

        AudioSource music, effects;
        AudioFileCache cache;
        readonly Dictionary<SoundEffect, AudioClip> effectClips = new Dictionary<SoundEffect, AudioClip>();
        readonly Dictionary<SoundEffect, float> lastEffect = new Dictionary<SoundEffect, float>();

        bool gameMusic, homeShowing, preview, onboarding, paused, resumeOnReturn;
        bool switchAfterFade;   // a different sound is wanted: the playing one fades out first, then it loads
        float targetVolume;
        string loadedName, loadingName;
        int loadId;
        UnityWebRequest streaming;   // a streamed track keeps downloading into its clip until it is replaced
        bool syncing, syncAgain, jingleFromServer;
        float nextSilentCheck;
        bool silent;

        public AudioPrefs Prefs { get; private set; }
        public MusicService Library { get; private set; }

        /// <summary>What music is for right now (Music screen > game > Home > onboarding loop > nothing).</summary>
        public MusicContext Context => MusicRules.ContextFor(preview, gameMusic, homeShowing, onboarding);

        /// <summary>The current screen wants the onboarding loop (it plays only with the Music switch on and a sound uploaded).</summary>
        public bool OnboardingWanted => onboarding;

        /// <summary>The track that would play (the remembered choice, else the first featured one; null = No Music / none).</summary>
        public MusicTrack CurrentTrack => MusicRules.Resolve(Prefs?.SelectedTrack, Library?.Tracks);

        public static AudioManager Create(GameObject host, AudioPrefs prefs, MusicService library, AudioFileCache cache)
        {
            var m = host.AddComponent<AudioManager>();
            m.Prefs = prefs;
            m.Library = library;
            m.cache = cache;
            m.Setup();
            return m;
        }

        void Setup()
        {
            Instance = this;
            // Boot.unity has no camera (UI Toolkit only): without a listener nothing is heard. Game scenes must not add a second one.
            if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.loop = true;
            music.volume = 0f;
            music.spatialBlend = 0f;
            music.priority = 0;   // never stolen by effects
            effects = gameObject.AddComponent<AudioSource>();
            effects.playOnAwake = false;
            effects.loop = false;
            effects.spatialBlend = 0f;
            foreach (SoundEffect e in Enum.GetValues(typeof(SoundEffect)))
            {
                var clip = Resources.Load<AudioClip>(AudioConfig.EffectsFolder + EffectName(e));
                if (clip != null) effectClips[e] = clip;
                else Debug.LogWarning($"Audio: placeholder sound '{EffectName(e)}' missing in Resources/{AudioConfig.EffectsFolder}");
            }
            Prefs.Changed += Apply;
            Library.Changed += OnLibraryChanged;
        }

        public static string EffectName(SoundEffect e) => e.ToString().ToLowerInvariant();   // tap, spin, reward

        // ---- public API ----

        /// <summary>A game or puzzle starts: its music loops (when the Music switch is on and a track is chosen).</summary>
        public void PlayGameMusic()
        {
            gameMusic = true;
            Apply();
        }

        /// <summary>The game or puzzle ends: back to Home's music (only if "Music on Home") or silence, fading out.</summary>
        public void StopGameMusic()
        {
            gameMusic = false;
            Apply();
        }

        /// <summary>Home is (no longer) on screen: soft music there only when the user switched it on.</summary>
        public void SetHomeShowing(bool showing)
        {
            if (homeShowing == showing) return;
            homeShowing = showing;
            Apply();
        }

        /// <summary>The Music screen is open: the chosen track plays so it can be heard (Music switch on).</summary>
        public void SetPreview(bool on)
        {
            if (preview == on) return;
            preview = on;
            Apply();
        }

        /// <summary>
        /// A screen appeared (ScreenManager, every switch): the startup / setup screens play the onboarding loop softly,
        /// Home, games and every other screen fade it out, pickers and gates keep it as it was.
        /// </summary>
        public void ScreenShown(OnboardingSound sound)
        {
            bool want = MusicRules.OnboardingAfter(onboarding, sound);
            if (want == onboarding) return;
            onboarding = want;
            Apply();
        }

        /// <summary>
        /// The Congratulations page appeared: its sound plays once (Sound effects switch on, not silent, one uploaded).
        /// Cached → from the device (offline too); else streamed and cached for next time. Skipped if it would start late.
        /// </summary>
        public void PlayCongrats()
        {
            if (effects == null || !MusicRules.CongratsShouldPlay(Prefs.EffectsOn, IsSilent(), Prefs.CongratsUrl, alreadyPlayed: false)) return;
            StartCoroutine(PlayCongratsRoutine(Prefs.CongratsUrl, Prefs.CongratsVersion));
        }

        /// <summary>A short sound (respects the Sound effects switch and silent mode).</summary>
        public void PlayEffect(SoundEffect effect)
        {
            if (effects == null || !MusicRules.EffectsAllowed(Prefs.EffectsOn, IsSilent())) return;
            if (!effectClips.TryGetValue(effect, out var clip)) return;
            float now = Time.unscaledTime;
            if (lastEffect.TryGetValue(effect, out var last) && now - last < AudioConfig.TapMinGapSeconds) return;
            lastEffect[effect] = now;
            effects.PlayOneShot(clip, AudioConfig.EffectsVolume * Prefs.EffectsVolume);
        }

        /// <summary>The app opened: the cached opening jingle plays at once (offline too). Without a cached one, <see cref="OnConfig"/> decides.</summary>
        public void AppOpened()
        {
            var name = MusicRules.JingleFileName(Prefs.JingleUrl, Prefs.JingleVersion);
            if (cache.Has(name)) PlayJingleOnce();
        }

        /// <summary>
        /// /meta/config arrived (null: the server was not reached). Its jingle is remembered (a new version is downloaded
        /// for the next start; none uploaded = nothing plays), the opening jingle plays if it has not yet and it is not
        /// too late, and the music list is refreshed and cached.
        /// </summary>
        public void OnConfig(AppConfig config)
        {
            if (config != null)
            {
                Prefs.SetJingle(config.jingleUrl, config.jingleVersion);
                Prefs.SetCongrats(config.congratsUrl, config.congratsVersion);
                Prefs.SetOnboarding(config.onboardingUrl, config.onboardingVersion);   // a change re-applies (Prefs.Changed)
                jingleFromServer = true;
            }
            if (Time.realtimeSinceStartup <= AudioConfig.JingleMaxDelaySeconds) PlayJingleOnce();
            RefreshLibrary();
        }

        /// <summary>GET /music again (Music screen, start-up); the player and the cache follow.</summary>
        public async void RefreshLibrary()
        {
            try { await Library.Refresh(); }   // never throws; Changed → OnLibraryChanged
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>The cached file of a track exists (shown as "Saved for offline").</summary>
        public bool IsCached(MusicTrack track) => cache.Has(MusicRules.TrackFileName(track));

        /// <summary>Raised when a download finished (the Music screen updates "Saved for offline").</summary>
        public event Action CacheChanged;

        // ---- music ----

        void OnLibraryChanged()
        {
            Apply();
            SyncCache();
        }

        /// <summary>Recomputes what should play: fades out, keeps playing, or loads the chosen track.</summary>
        void Apply()
        {
            if (!CanApply) return;
            var context = Context;
            // The onboarding loop is its own file; everything else plays the chosen featured track.
            string name, url, label;
            if (context == MusicContext.Onboarding)
            {
                url = Prefs.OnboardingUrl;
                name = MusicRules.OnboardingFileName(url, Prefs.OnboardingVersion);
                label = "the onboarding sound";
            }
            else
            {
                var track = CurrentTrack;
                url = track?.url;
                name = MusicRules.TrackFileName(track);
                label = track == null ? null : "track " + track.id;
            }
            if (!MusicRules.ShouldPlay(context, Prefs.MusicOn, Prefs.HomeMusicOn, name != null))
            {
                switchAfterFade = false;
                targetVolume = 0f;   // Update fades out, then stops (the clip stays loaded for a quick restart)
                return;
            }
            float volume = MusicRules.Volume(context) * Prefs.MusicVolume;
            if (name == loadedName)
            {
                switchAfterFade = false;
                targetVolume = volume;
                if (!paused && !music.isPlaying && music.clip != null) music.Play();
                return;
            }
            if (music.isPlaying && music.volume > 0.001f)
            {
                // Another sound is wanted (e.g. a game starts on top of the onboarding loop): fade this one out first.
                switchAfterFade = true;
                targetVolume = 0f;
                return;
            }
            switchAfterFade = false;
            targetVolume = volume;
            if (name == loadingName) return;
            StartCoroutine(LoadTrack(url, name, label, ++loadId));
        }

        IEnumerator LoadTrack(string url, string name, string label, int id)
        {
            loadingName = name;
            bool cached = cache.Has(name);
            var request = UnityWebRequestMultimedia.GetAudioClip(cached ? cache.UriFor(name) : url, MusicRules.AudioTypeFor(name));
            var handler = (DownloadHandlerAudioClip)request.downloadHandler;
            handler.streamAudio = !cached;   // not cached yet: play while it downloads
            handler.compressed = cached;     // a cached file stays compressed in memory (a 10 MB MP3, not ~60 MB of samples)
            // No timeout: a streamed track keeps downloading for as long as it plays (a timeout would cut it off).
            request.SendWebRequest();
            while (!request.isDone && (cached || request.downloadedBytes < AudioConfig.StreamStartBytes)) yield return null;

            AudioClip clip = null;
            bool failed = request.isDone && request.result != UnityWebRequest.Result.Success;
            if (!failed)
            {
                try { clip = handler.audioClip; }
                catch (Exception) { clip = null; }
            }
            if (id != loadId || this == null)   // another track was chosen meanwhile
            {
                request.Dispose();
                if (clip != null) Destroy(clip);
                yield break;
            }
            loadingName = null;
            if (clip == null)
            {
                long status = request.responseCode;
                Debug.LogWarning($"Audio: {label} could not be loaded (HTTP {status}, cached: {cached})");
                request.Dispose();
                yield break;
            }
            var old = music.clip;
            music.Stop();
            ReplaceStreaming(cached ? null : request);   // the old streamed track's download ends here
            if (cached) request.Dispose();
            music.clip = clip;
            music.volume = 0f;   // fades in (Update)
            loadedName = name;
            if (old != null && old != clip) Destroy(old);
            if (!paused && targetVolume > 0f) music.Play();
            if (!cached) SyncCache();   // download it for offline in the background
        }

        void ReplaceStreaming(UnityWebRequest next)
        {
            if (streaming != null && streaming != next) streaming.Dispose();
            streaming = next;
        }

        // ---- Sabha audio (Learn part 2, 24 Dec 2026): ONE source, so only one Sabha audio plays at a time ----

        AudioSource talk;
        AudioClip talkClip;
        bool talkClipOwned;   // downloaded (destroyed when replaced); a Resources clip is never destroyed
        int talkLoad;

        /// <summary>The Sabha audio: loading, playing, paused, stopped (also after it ended) or failed.</summary>
        public SabhaAudioState TalkState { get; private set; }

        public double TalkTime => talk != null && talk.clip != null ? talk.time : 0;

        public double TalkLength => talkClip != null ? talkClip.length : 0;

        /// <summary>
        /// Loads and plays a Sabha audio from the start (a "resource:" sample from Resources, else the URL); whatever
        /// Sabha audio played stops first. It is content the player asked for, so it plays with the Sound switches off.
        /// </summary>
        public void PlayTalk(string url)
        {
            if (this == null || quitting || string.IsNullOrWhiteSpace(url)) return;
            StopTalk();
            if (talk == null)
            {
                talk = gameObject.AddComponent<AudioSource>();
                talk.playOnAwake = false;
                talk.loop = false;
                talk.spatialBlend = 0f;
                talk.volume = 1f;
            }
            TalkState = SabhaAudioState.Loading;
            StartCoroutine(LoadTalk(url, ++talkLoad));
        }

        IEnumerator LoadTalk(string url, int id)
        {
            var resource = SabhaRules.ResourcePath(url);
            if (resource != null)
            {
                StartTalk(Resources.Load<AudioClip>(resource), false, id);
                yield break;
            }
            using (var request = UnityWebRequestMultimedia.GetAudioClip(url, MusicRules.AudioTypeFor(url.Split('?')[0])))
            {
                yield return request.SendWebRequest();
                if (id != talkLoad) yield break;   // another audio was asked for meanwhile
                AudioClip clip = null;
                if (request.result == UnityWebRequest.Result.Success)
                {
                    try { clip = DownloadHandlerAudioClip.GetContent(request); }
                    catch (Exception e) { Debug.LogWarning("Audio: Sabha audio unreadable (" + e.GetType().Name + ")"); }
                }
                else
                {
                    long status = request.responseCode;
                    Debug.LogWarning("Audio: Sabha audio failed (" + status + ")");   // never the URL
                }
                StartTalk(clip, true, id);
            }
        }

        void StartTalk(AudioClip clip, bool owned, int id)
        {
            if (id != talkLoad || talk == null) { if (owned && clip != null) Destroy(clip); return; }
            if (clip == null) { TalkState = SabhaAudioState.Failed; return; }
            ReleaseTalkClip();
            talkClip = clip;
            talkClipOwned = owned;
            talk.clip = clip;
            talk.time = 0f;
            talk.Play();
            TalkState = SabhaAudioState.Playing;
        }

        public void PauseTalk()
        {
            if (talk == null || TalkState != SabhaAudioState.Playing) return;
            talk.Pause();
            TalkState = SabhaAudioState.Paused;
        }

        public void ResumeTalk()
        {
            if (talk == null || TalkState != SabhaAudioState.Paused) return;
            talk.UnPause();
            TalkState = SabhaAudioState.Playing;
        }

        /// <summary>Stops the Sabha audio (leaving its page, another audio started) and frees a downloaded clip.</summary>
        public void StopTalk()
        {
            talkLoad++;   // a clip still loading is dropped when it arrives
            if (talk != null)
            {
                talk.Stop();
                talk.clip = null;
            }
            ReleaseTalkClip();
            TalkState = SabhaAudioState.Stopped;
        }

        void ReleaseTalkClip()
        {
            if (talkClip != null && talkClipOwned) Destroy(talkClip);
            talkClip = null;
            talkClipOwned = false;
        }

        void Update()
        {
            // The Sabha audio reached its end: stopped (Play starts it again from the beginning).
            if (talk != null && TalkState == SabhaAudioState.Playing && !paused && !talk.isPlaying) TalkState = SabhaAudioState.Stopped;
            if (music == null) return;
            float step = Time.unscaledDeltaTime / AudioConfig.MusicFadeSeconds;
            music.volume = Mathf.MoveTowards(music.volume, targetVolume, step);
            if (targetVolume <= 0f && music.volume <= 0.001f && music.isPlaying) music.Stop();
            if (switchAfterFade && !paused && !music.isPlaying)
            {
                switchAfterFade = false;
                Apply();   // the old sound has faded out: load the wanted one
            }
        }

        void OnApplicationPause(bool pausedNow)
        {
            paused = pausedNow;
            if (pausedNow && talk != null && TalkState == SabhaAudioState.Playing) PauseTalk();   // stays paused: the player taps Play again
            if (!CanApply) return;
            if (pausedNow)
            {
                resumeOnReturn = music.isPlaying;
                if (resumeOnReturn) music.Pause();   // no music while the app is in the background
                return;
            }
            nextSilentCheck = 0f;   // the ringer may have changed meanwhile
            if (resumeOnReturn && targetVolume > 0f) music.UnPause();
            resumeOnReturn = false;
            Apply();
        }

        // ---- the opening jingle ----

        void PlayJingleOnce()
        {
            if (!MusicRules.JingleShouldPlay(Prefs.EffectsOn, IsSilent(), Prefs.JingleUrl, jinglePlayed)) return;
            jinglePlayed = true;
            StartCoroutine(PlayJingle(Prefs.JingleUrl, Prefs.JingleVersion));
        }

        IEnumerator PlayJingle(string url, string version)
        {
            var name = MusicRules.JingleFileName(url, version);
            bool cached = cache.Has(name);
            if (!cached && Application.internetReachability == NetworkReachability.NotReachable) yield break;
            using (var request = UnityWebRequestMultimedia.GetAudioClip(cached ? cache.UriFor(name) : url, MusicRules.AudioTypeFor(name)))
            {
                request.timeout = AudioConfig.JingleTimeoutSeconds;
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success) yield break;
                AudioClip clip = null;
                try { clip = DownloadHandlerAudioClip.GetContent(request); }
                catch (Exception) { clip = null; }
                if (clip == null) yield break;
                // Still the opening moment, and the switch / silent mode still allow it.
                if (Time.realtimeSinceStartup > AudioConfig.JingleMaxDelaySeconds + AudioConfig.JingleTimeoutSeconds
                    || !MusicRules.EffectsAllowed(Prefs.EffectsOn, IsSilent()))
                {
                    Destroy(clip);
                    yield break;
                }
                effects.PlayOneShot(clip, AudioConfig.JingleVolume * Prefs.EffectsVolume);
                Destroy(clip, clip.length + 1f);
            }
            if (!cached) SyncCache();   // cached for the next start
        }

        // ---- the congrats sound ----

        IEnumerator PlayCongratsRoutine(string url, string version)
        {
            var name = MusicRules.CongratsFileName(url, version);
            bool cached = cache.Has(name);
            if (!cached && Application.internetReachability == NetworkReachability.NotReachable) yield break;   // offline, not cached: nothing
            float asked = Time.realtimeSinceStartup;
            using (var request = UnityWebRequestMultimedia.GetAudioClip(cached ? cache.UriFor(name) : url, MusicRules.AudioTypeFor(name)))
            {
                request.timeout = AudioConfig.JingleTimeoutSeconds;
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success) yield break;
                AudioClip clip = null;
                try { clip = DownloadHandlerAudioClip.GetContent(request); }
                catch (Exception) { clip = null; }
                if (clip == null) yield break;
                // Still the moment the page appeared, and the switch / silent mode still allow it.
                if (Time.realtimeSinceStartup - asked > AudioConfig.CongratsMaxDelaySeconds
                    || !MusicRules.EffectsAllowed(Prefs.EffectsOn, IsSilent()))
                {
                    Destroy(clip);
                    yield break;
                }
                effects.PlayOneShot(clip, AudioConfig.CongratsVolume * Prefs.EffectsVolume);
                Destroy(clip, clip.length + 1f);
            }
            if (!cached) SyncCache();   // cached for the next Congratulations page
        }

        // ---- the offline cache ----

        /// <summary>
        /// Downloads the missing tracks (the chosen one first), the jingle, the onboarding loop and the congrats sound, then
        /// deletes what is no longer wanted.
        /// </summary>
        public void SyncCache()
        {
            if (cache == null || !isActiveAndEnabled) return;
            if (syncing)
            {
                syncAgain = true;
                return;
            }
            StartCoroutine(SyncRoutine());
        }

        IEnumerator SyncRoutine()
        {
            syncing = true;
            do
            {
                syncAgain = false;
                foreach (var track in MusicRules.DownloadOrder(Library.Tracks, Prefs.SelectedTrack))
                {
                    var name = MusicRules.TrackFileName(track);
                    if (!cache.Has(name)) yield return Download(track.url, name, track.size);
                }
                var jingle = MusicRules.JingleFileName(Prefs.JingleUrl, Prefs.JingleVersion);
                if (jingle != null && !cache.Has(jingle)) yield return Download(Prefs.JingleUrl, jingle, 0);
                // The onboarding loop and the congrats sound: by version, like the jingle (offline from the cache).
                var onboardingFile = MusicRules.OnboardingFileName(Prefs.OnboardingUrl, Prefs.OnboardingVersion);
                if (onboardingFile != null && !cache.Has(onboardingFile)) yield return Download(Prefs.OnboardingUrl, onboardingFile, 0);
                var congrats = MusicRules.CongratsFileName(Prefs.CongratsUrl, Prefs.CongratsVersion);
                if (congrats != null && !cache.Has(congrats)) yield return Download(Prefs.CongratsUrl, congrats, 0);

                // Only what the server said this session counts as "removed" (offline, the saved list stays playable).
                if (Library.Fetched) cache.Prune(MusicRules.TrackPrefix, Library.Tracks.Select(MusicRules.TrackFileName));
                if (jingleFromServer)
                {
                    cache.Prune(MusicRules.JinglePrefix, new[] { jingle });
                    cache.Prune(MusicRules.CongratsPrefix, new[] { congrats });
                    // The loop's file may be playing (it was loaded compressed from the device): keep the loaded one too.
                    cache.Prune(MusicRules.OnboardingPrefix, new[] { onboardingFile, loadedName });
                }
            } while (syncAgain);
            syncing = false;
        }

        IEnumerator Download(string url, string name, long expectedSize)
        {
            if (Application.internetReachability == NetworkReachability.NotReachable) yield break;
            try { cache.EnsureFolder(); }
            catch (Exception e)
            {
                Debug.LogWarning($"Audio: no cache folder ({e.GetType().Name})");
                yield break;
            }
            var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET)
            {
                downloadHandler = new DownloadHandlerFile(cache.PartPathFor(name)) { removeFileOnAbort = true },
                timeout = AudioConfig.DownloadTimeoutSeconds,
            };
            yield return request.SendWebRequest();
            bool ok = request.result == UnityWebRequest.Result.Success;
            long status = request.responseCode;
            request.Dispose();   // closes the file before it is moved
            if (ok && cache.Commit(name, expectedSize)) CacheChanged?.Invoke();
            else
            {
                cache.Discard(name);
                Debug.LogWarning($"Audio: download of {name} failed (HTTP {status})");
            }
        }

        // ---- silent mode ----

        bool IsSilent()
        {
            if (Time.unscaledTime < nextSilentCheck) return silent;
            nextSilentCheck = Time.unscaledTime + AudioConfig.SilentCheckSeconds;
            silent = ReadSilentMode();
            return silent;
        }

        /// <summary>Android: the ringer mode (silent / vibrate = silent). iPhone: the system mutes us itself (Ambient session).</summary>
        static bool ReadSilentMode()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var manager = activity.Call<AndroidJavaObject>("getSystemService", "audio");
                return manager != null && MusicRules.IsSilentRinger(manager.Call<int>("getRingerMode"));
            }
            catch (Exception) { return false; }
#else
            return false;
#endif
        }

        void OnDestroy()
        {
            if (Prefs != null) Prefs.Changed -= Apply;
            if (Library != null) Library.Changed -= OnLibraryChanged;
            ReplaceStreaming(null);
            if (Instance == this) Instance = null;
        }
    }
}
