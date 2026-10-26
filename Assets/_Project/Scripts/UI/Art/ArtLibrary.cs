using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Every image slot in the app. In UXML: &lt;ui:VisualElement class="art art--logo" /&gt;. If
    /// Assets/_Project/UI/Resources/Art/&lt;key&gt;.png exists it is shown (fit inside the slot); otherwise a vector
    /// placeholder is drawn (PlaceholderArt). So Om's artwork replaces a placeholder by dropping in one PNG with
    /// the right name — no code or UXML change.
    /// </summary>
    public static class ArtLibrary
    {
        public const string ResourcesFolder = "Art";
        public const string SlotClass = "art";
        const string KeyPrefix = "art--";

        /// <summary>The slots the app uses today (see CLAUDE.md "Design &amp; Motion" for sizes Om should deliver).</summary>
        public static readonly string[] Keys =
        {
            "logo", "diya", "lotus", "petal", "spark", "glow", "check",
            "sanatan", "satsang", "offline", "update", "comingsoon", "mail", "eye", "lock", "settings", "farewell",
        };

        public static string KeyOf(VisualElement el) =>
            el.GetClasses().FirstOrDefault(c => c.StartsWith(KeyPrefix))?.Substring(KeyPrefix.Length);

        /// <summary>Fills an .art slot with its image or placeholder. Safe to call more than once.</summary>
        public static void Apply(VisualElement el)
        {
            var key = KeyOf(el);
            if (key == null || el.userData is ArtMarker) return;
            el.userData = new ArtMarker();
            el.pickingMode = PickingMode.Ignore;

            var texture = Resources.Load<Texture2D>(ResourcesFolder + "/" + key);
            if (texture != null)
            {
                el.style.backgroundImage = new StyleBackground(texture);
                return;
            }
            el.AddToClassList("art--placeholder");
            el.generateVisualContent += mgc => PlaceholderArt.Draw(key, mgc.painter2D, el.contentRect);
        }

        sealed class ArtMarker { }
    }

    /// <summary>An art slot created from code (celebration petals, ambient particles).</summary>
    public sealed class ArtElement : VisualElement
    {
        public ArtElement(string key, float size)
        {
            AddToClassList(ArtLibrary.SlotClass);
            AddToClassList("art--" + key);
            if (size > 0)   // 0: size comes from USS
            {
                style.width = size;
                style.height = size;
            }
            ArtLibrary.Apply(this);
        }
    }
}
