using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// A block that is hidden (<see cref="DisplayStyle.None"/>) from the moment it is created, set in code. A UXML
    /// <c>style="display: none;"</c> goes into the inline style sheet and is not reported by <c>element.style</c>, so
    /// rules like "the Pending row only when pending &gt; 0" rely on this instead. The screen shows it when needed.
    /// </summary>
    [UxmlElement]
    public partial class StartsHidden : VisualElement
    {
        public StartsHidden() { style.display = DisplayStyle.None; }
    }

    /// <summary>A Label that starts hidden (e.g. the "offline" note), like <see cref="StartsHidden"/>.</summary>
    [UxmlElement]
    public partial class StartsHiddenLabel : Label
    {
        public StartsHiddenLabel() { style.display = DisplayStyle.None; }
    }

    /// <summary>A Button that starts hidden (e.g. the Explore sign-up banner on Home), like <see cref="StartsHidden"/>.</summary>
    [UxmlElement]
    public partial class StartsHiddenButton : Button
    {
        public StartsHiddenButton() { style.display = DisplayStyle.None; }
    }
}
