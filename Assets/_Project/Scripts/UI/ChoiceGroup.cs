using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>A set of big "choice-card" buttons where exactly one can be selected (Language, Mode), or of small
    /// ".choice-chip" buttons (<see cref="Chips"/>: Gender on "Your details").</summary>
    public sealed class ChoiceGroup
    {
        public const string SelectedClass = "choice-card--selected";
        public const string ChipSelectedClass = "choice-chip--selected";

        readonly Dictionary<string, Button> cards = new Dictionary<string, Button>();
        readonly string selectedClass = SelectedClass;
        readonly bool glow = true;

        public ChoiceGroup() { }

        ChoiceGroup(string selectedClass, bool glow)
        {
            this.selectedClass = selectedClass;
            this.glow = glow;
        }

        /// <summary>Chips: the selected one gets <see cref="ChipSelectedClass"/> (orange border and tint, USS transition).</summary>
        public static ChoiceGroup Chips() => new ChoiceGroup(ChipSelectedClass, glow: false);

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
            foreach (var pair in cards) pair.Value.EnableInClassList(selectedClass, pair.Key == value);
            // Gold border + glow transition in USS; the check mark blooms in (only on a tap, not on pre-selection).
            if (glow && notify && changed) Motion.GlowSelect(cards[value]);
            if (notify && changed) Changed?.Invoke(value);   // a tap on the selected card changes nothing
        }
    }
}
