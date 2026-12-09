using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// A small pill with the profile's age group (contract 3.3: Shishu … Vadil) in the current language. The group
    /// always comes from the server (ProfileView.ageGroup); the phone never works it out and never sees a DOB.
    /// Hidden when the group is missing or unknown. Reused for child profiles (Part 8).
    /// </summary>
    public sealed class AgeGroupBadge : Label
    {
        public const string ClassName = "age-badge";

        public string Group { get; private set; }
        public string LocKey => AgeGroups.LocKey(Group);

        public AgeGroupBadge()
        {
            AddToClassList(ClassName);
            pickingMode = PickingMode.Ignore;
            RegisterCallback<AttachToPanelEvent>(_ => { Loc.LanguageChanged -= Render; Loc.LanguageChanged += Render; Render(); });   // a cached screen shown again
            RegisterCallback<DetachFromPanelEvent>(_ => Loc.LanguageChanged -= Render);
            Render();
        }

        public void SetGroup(string serverKey)
        {
            Group = serverKey;
            Render();
        }

        void Render()
        {
            var key = LocKey;
            text = key == null ? "" : Loc.Get(key);
            style.display = key == null ? DisplayStyle.None : DisplayStyle.Flex;
        }
    }
}
