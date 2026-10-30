using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Every image slot in the app. In UXML: &lt;ui:VisualElement class="art art--logo" /&gt;. If
    /// Assets/_Project/UI/Resources/Art/&lt;key&gt;.png exists it is shown (fit inside the slot); otherwise a vector
    /// placeholder is drawn (PlaceholderArt). So Om's artwork replaces a placeholder by dropping in one PNG with
    /// the right name — no code or UXML change. <c>logo</c> is the final layered mark and does
    /// not fall back to <c>spark</c>. A <c>spark</c> slot of 32 dp or more shows the logo too (<see cref="SparkArtFor"/>);
    /// below 32 dp it stays the simple Spark (chips, lists, buttons, loading).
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
            "sanatan", "satsang", "offline", "update", "comingsoon", "mail", "eye", "eye-off", "lock", "settings", "farewell",
            // Startup brand (navy + orange): Welcome / Explore icons, chevron, Explore info list, ember particles.
            "ember", "compass", "signup", "login", "chevron", "cloud", "phone", "trophy", "restore",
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
                var small = Resources.Load<Texture2D>(ResourcesFolder + "/" + key + SmallSuffix);
                var tiny = Resources.Load<Texture2D>(ResourcesFolder + "/" + key + TinySuffix);
                if (key == SparkKey)
                {
                    // The layered logo for every Spark slot of LogoMinDp or more (client, 30 Oct); simple Spark below.
                    var logo = Resources.Load<Texture2D>(ResourcesFolder + "/" + LogoKey);
                    var logoSmall = Resources.Load<Texture2D>(ResourcesFolder + "/" + LogoKey + SmallSuffix);
                    el.RegisterCallback<GeometryChangedEvent>(_ => UseSpark(el, texture, small, tiny, logo, logoSmall));
                    return;
                }
                if (small != null || tiny != null) el.RegisterCallback<GeometryChangedEvent>(_ => UseSize(el, texture, small, tiny));
                return;
            }
            el.AddToClassList("art--placeholder");
            el.generateVisualContent += mgc => PlaceholderArt.Draw(key, mgc.painter2D, el.contentRect, Brand.IsNavy(el));
        }

        /// <summary>
        /// Small slots show a smaller copy when one exists: "&lt;key&gt;-tiny.png" (64 px) up to 20 dp,
        /// "&lt;key&gt;-small.png" (128 px) up to 40 dp. The art textures have no mipmaps, so a 512 px image squeezed into
        /// 16–28 dp would look rough. Chosen again whenever the slot's size changes.
        /// </summary>
        public const float TinyMaxDp = 20f, SmallMaxDp = 40f;
        public const string TinySuffix = "-tiny", SmallSuffix = "-small";

        /// <summary>Which copy a slot of this size shows: "" (the full image), <see cref="SmallSuffix"/> or <see cref="TinySuffix"/>.</summary>
        public static string VariantFor(float width, float height)
        {
            float size = Mathf.Max(width, height);
            return size <= TinyMaxDp ? TinySuffix : size <= SmallMaxDp ? SmallSuffix : "";
        }

        public const string SparkKey = "spark", LogoKey = "logo";

        /// <summary>From this size on, a <c>spark</c> slot shows the layered logo (Sparks tiles, large badges).</summary>
        public const float LogoMinDp = 32f;

        /// <summary>Which image a <c>spark</c> slot of this size shows: "spark-tiny", "spark-small", "logo-small" or "logo".</summary>
        public static string SparkArtFor(float width, float height)
        {
            float size = Mathf.Max(width, height);
            if (size >= LogoMinDp) return LogoKey + (size <= SmallMaxDp ? SmallSuffix : "");
            return SparkKey + VariantFor(width, height);
        }

        static void UseSpark(VisualElement el, Texture2D spark, Texture2D small, Texture2D tiny, Texture2D logo, Texture2D logoSmall)
        {
            var r = el.contentRect;
            if (float.IsNaN(r.width) || r.width <= 0) return;
            var name = SparkArtFor(r.width, r.height);
            var want = name == LogoKey + SmallSuffix ? logoSmall ?? logo
                : name == LogoKey ? logo
                : name == SparkKey + TinySuffix ? tiny ?? small
                : name == SparkKey + SmallSuffix ? small : null;
            want = want ?? spark;
            if (el.resolvedStyle.backgroundImage.texture != want) el.style.backgroundImage = new StyleBackground(want);
        }

        static void UseSize(VisualElement el, Texture2D large, Texture2D small, Texture2D tiny)
        {
            var r = el.contentRect;
            if (float.IsNaN(r.width) || r.width <= 0) return;
            var variant = VariantFor(r.width, r.height);
            var want = variant == TinySuffix ? tiny ?? small ?? large : variant == SmallSuffix ? small ?? large : large;
            if (el.resolvedStyle.backgroundImage.texture != want) el.style.backgroundImage = new StyleBackground(want);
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
