using UnityEngine;

namespace SatsangSpark.Networking
{
    /// <summary>
    /// Keeps the refresh token on the device. PlayerPrefs is plain storage: before release, move this behind
    /// Android Keystore / iOS Keychain (a small native plugin) without changing this interface.
    /// </summary>
    public interface ITokenStore
    {
        string AccessToken { get; set; }
        string RefreshToken { get; set; }
        void Clear();
    }

    public class PlayerPrefsTokenStore : ITokenStore
    {
        const string RefreshKey = "ss_refresh";
        public string AccessToken { get; set; }   // memory only: short-lived

        public string RefreshToken
        {
            get => PlayerPrefs.GetString(RefreshKey, null);
            set { if (string.IsNullOrEmpty(value)) PlayerPrefs.DeleteKey(RefreshKey); else PlayerPrefs.SetString(RefreshKey, value); PlayerPrefs.Save(); }
        }

        public void Clear() { AccessToken = null; RefreshToken = null; }
    }

    /// <summary>In-memory store for tests.</summary>
    public class MemoryTokenStore : ITokenStore
    {
        public string AccessToken { get; set; }
        public string RefreshToken { get; set; }
        public void Clear() { AccessToken = null; RefreshToken = null; }
    }
}
