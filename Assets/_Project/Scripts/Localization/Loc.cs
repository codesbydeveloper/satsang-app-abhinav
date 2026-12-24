using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace SatsangSpark.Localization
{
    /// <summary>
    /// UI strings for English and Gujarati, loaded from Assets/_Project/Localization/{en,gu}.json (flat "key": "text").
    /// A key missing in the current language falls back to English; a key missing everywhere returns the key itself.
    /// </summary>
    public static class Loc
    {
        public const string English = "en";
        public const string Gujarati = "gu";
        public const string FallbackLanguage = English;

        static readonly Dictionary<string, Dictionary<string, string>> Tables = new Dictionary<string, Dictionary<string, string>>();
        static readonly HashSet<string> WarnedKeys = new HashSet<string>();

        public static string Language { get; private set; } = English;
        public static event Action LanguageChanged;

        /// <summary>
        /// Where a failing LanguageChanged listener is reported (default: the Console). A test that makes one fail on
        /// purpose replaces it, so the expected exception is checked without a red Console error; Reset restores it.
        /// </summary>
        public static Action<Exception> ListenerFailed = Debug.LogException;

        public static Dictionary<string, string> Parse(string json) =>
            JsonConvert.DeserializeObject<Dictionary<string, string>>(json) ?? new Dictionary<string, string>();

        public static void Load(string language, string json) => Tables[language] = Parse(json);

        public static bool HasLanguage(string language) => language != null && Tables.ContainsKey(language);

        /// <summary>The language is loaded with at least one string.</summary>
        public static bool HasStrings(string language) => language != null && Tables.TryGetValue(language, out var t) && t.Count > 0;

        /// <summary>Switches language and notifies every bound screen. Unknown languages are ignored.</summary>
        public static void SetLanguage(string language)
        {
            if (!HasLanguage(language))
            {
                Debug.LogWarning($"Loc: language '{language}' is not loaded.");
                return;
            }
            if (language == Language) return;
            Language = language;
            // Every listener runs, even when one fails (a failing screen must not leave the others in the old language).
            var listeners = LanguageChanged;
            if (listeners == null) return;
            foreach (Action listener in listeners.GetInvocationList())
            {
                try { listener(); }
                catch (Exception e) { (ListenerFailed ?? Debug.LogException)(e); }
            }
        }

        public static string Get(string key, params object[] args)
        {
            if (TryGet(Language, key, out var text) || TryGet(FallbackLanguage, key, out text))
                return Format(text, args);
            // Only when the strings are really loaded: a test that loads empty tables on purpose ("{}") is not a missing key.
            if (HasStrings(FallbackLanguage) && WarnedKeys.Add(key)) Debug.LogWarning($"Loc: missing key '{key}'.");
            return key;
        }

        /// <summary>
        /// A count text in the singular or plural (<see cref="Plural.Key"/>): "1 question" / "2 questions". Formatted with
        /// <paramref name="args"/>, or with the count itself when none are given.
        /// </summary>
        public static string Count(string key, long count, params object[] args) =>
            Get(Plural.Key(key, count), args == null || args.Length == 0 ? new object[] { count } : args);

        /// <summary>The text in a specific language, whatever the current one is (e.g. the bilingual Language screen title).</summary>
        public static string GetIn(string language, string key, params object[] args)
        {
            if (TryGet(language, key, out var text) || TryGet(FallbackLanguage, key, out text))
                return Format(text, args);
            return key;
        }

        static bool TryGet(string language, string key, out string text)
        {
            text = null;
            return key != null && Tables.TryGetValue(language, out var table) && table.TryGetValue(key, out text) && !string.IsNullOrEmpty(text);
        }

        static string Format(string text, object[] args)
        {
            if (args == null || args.Length == 0) return text;
            try { return string.Format(text, args); }
            catch (FormatException) { return text; }
        }

        /// <summary>Clears all strings and listeners (tests, and play mode without domain reload).</summary>
        public static void Reset()
        {
            Tables.Clear();
            WarnedKeys.Clear();
            Language = English;
            LanguageChanged = null;
            ListenerFailed = Debug.LogException;
        }
    }
}
