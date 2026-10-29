using System;
using System.Globalization;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The "Country / region" field of Profile setup, Add child and Edit child: a Button styled like an input
    /// (.date-field) showing the chosen country's name in the app language, or the placeholder. A tap runs
    /// <see cref="Open"/> (the screen pushes CountryPickerScreen). UXML:
    /// &lt;ui:Button name="country-field" class="date-field date-field--empty"&gt; with a .date-field__value Label and a
    /// .date-field__chevron. Dispose it in the screen's OnDestroy (it follows language changes).
    /// </summary>
    public sealed class CountryField : IDisposable
    {
        public Button Button { get; }
        readonly Label value;
        public string Value { get; private set; }
        public event Action<string> Changed;

        /// <summary>Set by the screen: opens the picker with the current value.</summary>
        public Action Open;

        public CountryField(VisualElement root, string name, string initial)
        {
            Button = root.Q<Button>(name) ?? throw new InvalidOperationException($"Country field '{name}' not found.");
            value = Button.Q<Label>(className: "date-field__value");
            Button.clicked += () => Open?.Invoke();
            Value = Countries.IsValid(initial) ? initial : null;
            Loc.LanguageChanged += Render;
            Render();
        }

        public void Set(string code, bool notify = true)
        {
            Value = Countries.IsValid(code) ? code : null;
            Render();
            if (notify) Changed?.Invoke(Value);
        }

        void Render()
        {
            bool has = Value != null;
            value.text = Loc.Get(has ? Countries.NameKey(Value) : "country.placeholder");
            Button.EnableInClassList("date-field--empty", !has);
        }

        public void Dispose() => Loc.LanguageChanged -= Render;
    }

    /// <summary>The device's region as a country code, to pre-select it ("IN" on an Indian phone); null if unknown.</summary>
    public static class DeviceRegion
    {
        public static string Country()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var locale = new AndroidJavaClass("java.util.Locale"))
                using (var current = locale.CallStatic<AndroidJavaObject>("getDefault"))
                {
                    var code = Countries.FromRegion(current.Call<string>("getCountry"));
                    if (code != null) return code;
                }
            }
            catch (Exception e) { Debug.LogWarning("DeviceRegion: " + e.GetType().Name); }
#endif
            try
            {
                var code = Countries.FromRegion(RegionInfo.CurrentRegion.TwoLetterISORegionName);
                if (code != null) return code;
            }
            catch (Exception) { /* invariant culture: no region */ }
            try { return Countries.FromCulture(CultureInfo.CurrentCulture.Name); }
            catch (Exception) { return null; }
        }
    }
}
