using SatsangSpark.Core;

namespace SatsangSpark.Networking
{
    /// <summary>
    /// The session tokens. The access token is short-lived and kept in memory only; the refresh token is kept in
    /// secure storage (Android Keystore / iOS Keychain, see <see cref="ISecureStore"/>), never in plain PlayerPrefs.
    /// </summary>
    public interface ITokenStore
    {
        string AccessToken { get; set; }
        string RefreshToken { get; set; }

        /// <summary>
        /// Login "Remember me". On (default): the refresh token is kept in secure storage, so the next app start resumes
        /// the session. Off: it is kept in memory only, while the app runs, and any stored one is deleted at once, so
        /// the next start goes to Welcome. Rotated refresh tokens follow the same rule. The password is never stored.
        /// </summary>
        bool Persist { get; set; }

        void Clear();
    }

    public class SecureTokenStore : ITokenStore
    {
        public const string RefreshKey = "ss_refresh";   // also the plain PlayerPrefs key used before Part 9

        readonly ISecureStore secure;
        string refresh;
        bool loaded;

        /// <param name="legacy">Plain PlayerPrefs: a refresh token left there by an older build is moved once.</param>
        public SecureTokenStore(ISecureStore secure, IKeyValueStore legacy = null)
        {
            this.secure = secure;
            if (legacy != null) SecureStorage.MoveFromPlain(secure, legacy, RefreshKey);
        }

        public string AccessToken { get; set; }   // memory only: short-lived

        bool persist = true;

        public bool Persist
        {
            get => persist;
            set
            {
                persist = value;
                if (persist) Save();
                else secure.Delete(RefreshKey);   // "Remember me" off: nothing stays on the device
            }
        }

        public string RefreshToken
        {
            get
            {
                if (!loaded) { refresh = secure.Get(RefreshKey); loaded = true; }
                return refresh;
            }
            set
            {
                refresh = string.IsNullOrEmpty(value) ? null : value;
                loaded = true;
                Save();
            }
        }

        void Save()
        {
            if (!loaded) return;   // nothing read or set yet: leave storage as it is
            if (refresh == null || !persist) secure.Delete(RefreshKey);
            else if (!secure.Set(RefreshKey, refresh)) BootLog.Problem("Secure storage: session kept in memory only (until the app closes)");
        }

        public void Clear() { AccessToken = null; RefreshToken = null; }
    }

    /// <summary>In-memory store for tests.</summary>
    public class MemoryTokenStore : ITokenStore
    {
        public string AccessToken { get; set; }
        public string RefreshToken { get; set; }
        public bool Persist { get; set; } = true;
        public void Clear() { AccessToken = null; RefreshToken = null; }
    }
}
