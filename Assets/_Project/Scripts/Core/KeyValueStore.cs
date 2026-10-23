using System.Collections.Generic;
using UnityEngine;

namespace SatsangSpark.Core
{
    /// <summary>Small device settings (language choice, not-yet-synced values). PlayerPrefs on device, memory in tests.</summary>
    public interface IKeyValueStore
    {
        string Get(string key);          // null when not set
        void Set(string key, string value);
        void Delete(string key);
    }

    public class PlayerPrefsStore : IKeyValueStore
    {
        public string Get(string key) => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;

        public void Set(string key, string value)
        {
            PlayerPrefs.SetString(key, value);
            PlayerPrefs.Save();
        }

        public void Delete(string key)
        {
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }
    }

    public class MemoryStore : IKeyValueStore
    {
        public readonly Dictionary<string, string> Values = new Dictionary<string, string>();
        public string Get(string key) => Values.TryGetValue(key, out var v) ? v : null;
        public void Set(string key, string value) => Values[key] = value;
        public void Delete(string key) => Values.Remove(key);
    }
}
