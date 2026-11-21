using SatsangSpark.Core;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The small "Loyadham Online Classes" status chip (client, 21 Nov 2026): Not answered / Pending verification /
    /// Verified student / Interested / Interested – confirmed / Not enrolled. Settings (independent), Edit child and the
    /// parent area's child cards. Looks: Theme.uss .student-chip (+ --done / --waiting / --neutral).
    /// </summary>
    public static class StudentChip
    {
        public const string ClassName = "student-chip";
        static readonly string[] Modifiers = { "student-chip--done", "student-chip--waiting", "student-chip--neutral" };

        public static Label Create(TextSetter setText, string status)
        {
            var chip = new Label { pickingMode = PickingMode.Ignore };
            chip.AddToClassList("chip");
            Apply(chip, setText, status);
            return chip;
        }

        /// <summary>Shows <paramref name="status"/> on an existing chip (the class follows the status).</summary>
        public static void Apply(Label chip, TextSetter setText, string status)
        {
            chip.AddToClassList(ClassName);
            foreach (var m in Modifiers) chip.RemoveFromClassList(m);
            chip.AddToClassList(StudentStatus.ChipModifier(status));
            setText(chip, StudentStatus.ChipKey(status));
        }
    }
}
