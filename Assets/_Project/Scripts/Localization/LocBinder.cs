using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace SatsangSpark.Localization
{
    /// <summary>
    /// Fills a UI tree with localized text and refreshes it when the language changes. In UXML, write the key with a
    /// leading '#' (text="#common.ok", placeholder-text="#login.email"); text set from code goes through <see cref="Set"/>.
    /// </summary>
    public sealed class LocBinder : IDisposable
    {
        public const char KeyPrefix = '#';

        readonly Dictionary<TextElement, (string key, object[] args)> texts = new Dictionary<TextElement, (string, object[])>();
        readonly Dictionary<TextField, string> placeholders = new Dictionary<TextField, string>();

        public LocBinder(VisualElement root)
        {
            root.Query<TextElement>().ForEach(t =>
            {
                if (IsKey(t.text)) texts[t] = (t.text.Substring(1), null);
            });
            root.Query<TextField>().ForEach(f =>
            {
                var p = f.textEdition.placeholder;
                if (IsKey(p)) placeholders[f] = p.Substring(1);
            });
            Loc.LanguageChanged += Apply;
            Apply();
        }

        public static bool IsKey(string text) => text != null && text.Length > 1 && text[0] == KeyPrefix;

        public void Set(TextElement element, string key, params object[] args)
        {
            texts[element] = (key, args);
            element.text = Loc.Get(key, args);
        }

        public void Apply()
        {
            foreach (var pair in texts) pair.Key.text = Loc.Get(pair.Value.key, pair.Value.args);
            foreach (var pair in placeholders) pair.Key.textEdition.placeholder = Loc.Get(pair.Value);
        }

        public void Dispose() => Loc.LanguageChanged -= Apply;
    }
}
