using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>A set of big "choice-card" buttons where exactly one can be selected (Language, Mode).</summary>
    public sealed class ChoiceGroup
    {
        public const string SelectedClass = "choice-card--selected";

        readonly Dictionary<string, Button> cards = new Dictionary<string, Button>();

        public string Selected { get; private set; }
        public event Action<string> Changed;

        public void Add(string value, Button card)
        {
            cards[value] = card;
            card.clicked += () => Select(value);
        }

        public void Select(string value, bool notify = true)
        {
            if (value == null || !cards.ContainsKey(value)) return;
            bool changed = Selected != value;
            Selected = value;
            foreach (var pair in cards) pair.Value.EnableInClassList(SelectedClass, pair.Key == value);
            // Gold border + glow transition in USS; the check mark blooms in (only on a tap, not on pre-selection).
            if (notify && changed) Motion.GlowSelect(cards[value]);
            if (notify) Changed?.Invoke(value);
        }
    }
}
