using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace SatsangSpark.Core
{
    /// <summary>
    /// Encrypted storage for what must not sit in plain PlayerPrefs: the refresh token and the queued daily time.
    /// Android: AES-256-GCM with a key in the Android Keystore (<c>Plugins/Android/SatsangSecureStore.java</c>).
    /// iOS: Keychain, after first unlock, this device only (<c>Plugins/iOS/SecureStore.mm</c>, untested until a Mac).
    /// Editor / desktop: <see cref="DevSecureStore"/>, for development only. Nothing ever falls back to plain storage on a phone.
    /// </summary>
    public interface ISecureStore
    {
        string Get(string key);              // null when not set or no longer readable
        bool Set(string key, string value);  // false if it could not be saved
        void Delete(string key);
        void Clear();                        // every value of this app
    }

    public static class SecureStorage
    {
        /// <summary>Plain PlayerPrefs flag: set once secure storage was prepared for this install.</summary>
        public const string InstallMarkerKey = "ss_secure_ready";

        /// <summary>Every key kept in secure storage (the desktop fallback cannot list its own values).</summary>
        public static readonly string[] Keys = { Networking.SecureTokenStore.RefreshKey, ActivityTracker.StoreKey, InstallId.Key, LoginMemory.EmailKey };

        /// <summary>The secure store of this platform.</summary>
        public static ISecureStore ForThisDevice()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return new AndroidKeystoreStore();
#elif UNITY_IOS && !UNITY_EDITOR
            return new IosKeychainStore();
#else
            if (!Application.isEditor) BootLog.Problem("Secure storage: desktop fallback in use (development only)");
            return new DevSecureStore();
#endif
        }

        /// <summary>
        /// iOS keeps Keychain items after the app is deleted; PlayerPrefs are deleted with it. A missing marker means a
        /// new install: a session left by an earlier install is wiped, so a reinstall never signs anyone in by itself.
        /// </summary>
        public static void ResetIfNewInstall(ISecureStore secure, IKeyValueStore plain)
        {
            if (plain.Get(InstallMarkerKey) != null) return;
            secure.Clear();
            plain.Set(InstallMarkerKey, "1");
        }

        /// <summary>
        /// Moves a value that older builds kept in plain PlayerPrefs into secure storage, once, and deletes the plain
        /// copy. If it cannot be stored securely it is dropped rather than left in plain text (the user logs in again).
        /// </summary>
        public static void MoveFromPlain(ISecureStore secure, IKeyValueStore plain, string key)
        {
            var old = plain.Get(key);
            if (old == null) return;
            if (old.Length > 0 && secure.Get(key) == null && !secure.Set(key, old))
                BootLog.Problem($"Secure storage: '{key}' could not be moved; dropped");
            plain.Delete(key);
        }
    }

    /// <summary>An <see cref="IKeyValueStore"/> view of secure storage (ActivityTracker keeps its queue through it).</summary>
    public sealed class SecureKeyValueStore : IKeyValueStore
    {
        readonly ISecureStore secure;
        public SecureKeyValueStore(ISecureStore secure) { this.secure = secure; }
        public string Get(string key) => secure.Get(key);
        public void Set(string key, string value) { if (!secure.Set(key, value)) BootLog.Problem($"Secure storage: '{key}' not saved"); }
        public void Delete(string key) => secure.Delete(key);
    }

    /// <summary>
    /// Editor and desktop builds only (development): PlayerPrefs under a separate prefix. Not encrypted; phones never
    /// use it.
    /// </summary>
    public sealed class DevSecureStore : ISecureStore
    {
        const string Prefix = "ss_dev_secure_";
        public string Get(string key) => PlayerPrefs.HasKey(Prefix + key) ? PlayerPrefs.GetString(Prefix + key) : null;

        public bool Set(string key, string value)
        {
            PlayerPrefs.SetString(Prefix + key, value);
            PlayerPrefs.Save();
            return true;
        }

        public void Delete(string key)
        {
            PlayerPrefs.DeleteKey(Prefix + key);
            PlayerPrefs.Save();
        }

        public void Clear()
        {
            foreach (var key in SecureStorage.Keys) PlayerPrefs.DeleteKey(Prefix + key);
            PlayerPrefs.Save();
        }
    }

    /// <summary>In-memory secure store for tests.</summary>
    public sealed class MemorySecureStore : ISecureStore
    {
        public readonly Dictionary<string, string> Values = new Dictionary<string, string>();
        public bool Fails { get; set; }   // simulate a Keystore / Keychain that refuses to save
        public string Get(string key) => Values.TryGetValue(key, out var v) ? v : null;

        public bool Set(string key, string value)
        {
            if (Fails) return false;
            Values[key] = value;
            return true;
        }

        public void Delete(string key) => Values.Remove(key);
        public void Clear() => Values.Clear();
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    /// <summary>Android Keystore through the Java plugin (one JNI call per read / write; main thread).</summary>
    sealed class AndroidKeystoreStore : ISecureStore
    {
        const string PluginClass = "org.loyadham.satsangspark.secure.SatsangSecureStore";
        AndroidJavaClass plugin;
        AndroidJavaObject context;
        bool failed;

        bool Ready()
        {
            if (plugin != null) return true;
            if (failed) return false;
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                context = activity.Call<AndroidJavaObject>("getApplicationContext");
                plugin = new AndroidJavaClass(PluginClass);
                return true;
            }
            catch (Exception e)
            {
                failed = true;   // nothing is stored in plain text instead: the session lasts until the app closes
                BootLog.Problem("Secure storage: Android plugin not available: " + e.GetType().Name);
                return false;
            }
        }

        public string Get(string key) => Call<string>("get", key);
        public bool Set(string key, string value) => Call<bool>("set", key, value);
        public void Delete(string key) => Call<bool>("delete", key);
        public void Clear() => Call<bool>("clear");

        T Call<T>(string method, params string[] args)
        {
            if (!Ready()) return default;
            try
            {
                var all = new object[args.Length + 1];
                all[0] = context;
                for (int i = 0; i < args.Length; i++) all[i + 1] = args[i];
                return plugin.CallStatic<T>(method, all);
            }
            catch (Exception e)
            {
                BootLog.Problem($"Secure storage: {method} failed: " + e.GetType().Name);
                return default;
            }
        }
    }
#endif

#if UNITY_IOS && !UNITY_EDITOR
    /// <summary>iOS Keychain through SecureStore.mm. UNTESTED: needs a Mac with Xcode and an iPhone.</summary>
    sealed class IosKeychainStore : ISecureStore
    {
        [DllImport("__Internal")] [return: MarshalAs(UnmanagedType.I1)] static extern bool _SatsangSpark_SecureSet(string name, string value);
        [DllImport("__Internal")] static extern string _SatsangSpark_SecureGet(string name);
        [DllImport("__Internal")] [return: MarshalAs(UnmanagedType.I1)] static extern bool _SatsangSpark_SecureDelete(string name);
        [DllImport("__Internal")] [return: MarshalAs(UnmanagedType.I1)] static extern bool _SatsangSpark_SecureClear();

        public string Get(string key) => _SatsangSpark_SecureGet(key);
        public bool Set(string key, string value) => _SatsangSpark_SecureSet(key, value);
        public void Delete(string key) => _SatsangSpark_SecureDelete(key);
        public void Clear() => _SatsangSpark_SecureClear();
    }
#endif
}
