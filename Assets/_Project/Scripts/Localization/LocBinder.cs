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

        readonly Dictionary<TextElement, (string key, object[] args, Func<string, string> polish)> texts =
            new Dictionary<TextElement, (string, object[], Func<string, string>)>();
        readonly Dictionary<TextField, string> placeholders = new Dictionary<TextField, string>();

        public LocBinder(VisualElement root)
        {
            root.Query<TextElement>().ForEach(t =>
            {
                if (IsKey(t.text)) texts[t] = (t.text.Substring(1), null, null);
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

        public void Set(TextElement element, string key, params object[] args) => Set(element, (Func<string, string>)null, key, args);

        /// <summary>Like <see cref="Set(TextElement, string, object[])"/>, with <paramref name="polish"/> applied to the
        /// text in every language (e.g. <see cref="LineBreaks.NoWidow"/>).</summary>
        public void Set(TextElement element, Func<string, string> polish, string key, params object[] args)
        {
            texts[element] = (key, args, polish);
            element.text = Text(key, args, polish);
        }

        static string Text(string key, object[] args, Func<string, string> polish)
        {
            var text = Loc.Get(key, args);
            return polish != null ? polish(text) : text;
        }

        public void Apply()
        {
            foreach (var pair in texts) pair.Key.text = Text(pair.Value.key, pair.Value.args, pair.Value.polish);
            foreach (var pair in placeholders) pair.Key.textEdition.placeholder = Loc.Get(pair.Value);
        }

        public void Dispose() => Loc.LanguageChanged -= Apply;
    }
}
