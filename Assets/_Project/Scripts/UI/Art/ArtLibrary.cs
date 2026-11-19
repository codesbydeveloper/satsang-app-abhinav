using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Every image slot in the app. In UXML: &lt;ui:VisualElement class="art art--logo" /&gt;. If
    /// Assets/_Project/UI/Resources/Art/&lt;key&gt;.png exists it is shown (fit inside the slot); otherwise a vector
    /// placeholder is drawn (PlaceholderArt). So Om's artwork replaces a placeholder by dropping in one PNG with
    /// the right name — no code or UXML change. <c>logo</c> is the final layered mark. Every <c>spark</c> slot (chips,
    /// list icons, button badges, loading, sparkles) shows it too (client, 31 Oct 2026: the old simple Spark is gone),
    /// from a sharp copy sized for the slot (<see cref="LogoArtFor"/>).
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
            // Client, 3 Nov 2026: the arrow of "Continue →" buttons (white on orange) and the Congratulations mascot.
            "arrow", "mascot",
            // Client, 18 Nov 2026: the white Spark (Art/client/spark_white_clear.png) for white icon spots on navy / orange.
            "spark-white",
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

            if (key == SparkKey) key = LogoKey;   // the layered logo in every Spark slot
            var texture = Resources.Load<Texture2D>(ResourcesFolder + "/" + (key == SparkWhiteKey ? SparkWhiteResource : key));
            if (texture != null)
            {
                el.style.backgroundImage = new StyleBackground(texture);
                if (key == LogoKey)
                {
                    el.RegisterCallback<GeometryChangedEvent>(_ => UseLogo(el, texture));
                    return;
                }
                var small = Resources.Load<Texture2D>(ResourcesFolder + "/" + key + SmallSuffix);
                var tiny = Resources.Load<Texture2D>(ResourcesFolder + "/" + key + TinySuffix);
                if (small != null || tiny != null) el.RegisterCallback<GeometryChangedEvent>(_ => UseSize(el, texture, small, tiny));
                return;
            }
            el.AddToClassList("art--placeholder");
            el.generateVisualContent += mgc => PlaceholderArt.Draw(key, mgc.painter2D, el.contentRect, Brand.IsNavy(el));
            if (PlaceholderArt.ShowsLogo(key)) AddLogo(el);
        }

        /// <summary>The class of the official logo laid on a placeholder circle (Theme.uss: centred, aspect kept, padding).</summary>
        public const string LogoInCircleClass = "art__logo";

        /// <summary>
        /// The official Spark logo image (logo.png, a sharp copy for the size) centred on a placeholder circle such as the
        /// "Your account has been deleted" mark (client, 19 Nov 2026): never the drawn star. On a navy card the circle is
        /// light, so the coloured logo is used (the white Spark is only for marks straight on navy / orange).
        /// </summary>
        static void AddLogo(VisualElement el)
        {
            var logo = new ArtElement(LogoKey, 0) { pickingMode = PickingMode.Ignore };
            logo.AddToClassList(LogoInCircleClass);
            el.Add(logo);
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

        /// <summary><c>spark</c> is a slot name only: it shows the <c>logo</c> image (there is no spark.png any more).</summary>
        public const string SparkKey = "spark", LogoKey = "logo";

        /// <summary>
        /// The client's white Spark (18 Nov 2026), made transparent from spark_white.png (black removed, soft edges kept):
        /// white icon spots only (Explore info list, the orange Sign Up button and banner, the Explore Sparks tile). Chips,
        /// loaders and big marks keep the layered logo.
        /// </summary>
        public const string SparkWhiteKey = "spark-white", SparkWhiteResource = "client/spark_white_clear";

        /// <summary>
        /// Sharp downscaled copies of logo.png ("logo-48.png" … "logo-256.png", made with good-quality resampling).
        /// The art has no mipmaps, so a 1024 px logo squeezed into a 22 dp badge would look rough.
        /// </summary>
        public static readonly int[] LogoCopies = { 48, 64, 128, 256 };

        /// <summary>Screen pixels per dp to plan for (phones are about 2.6–3; UiScale keeps ~412 dp across).</summary>
        public const float PxPerDp = 3f;

        /// <summary>Which image a logo / Spark slot of this size shows: the smallest copy with at least
        /// <see cref="PxPerDp"/> pixels per dp, else the full "logo".</summary>
        public static string LogoArtFor(float width, float height)
        {
            float need = Mathf.Max(width, height) * PxPerDp;
            foreach (var px in LogoCopies)
                if (px >= need) return LogoKey + "-" + px;
            return LogoKey;
        }

        static readonly System.Collections.Generic.Dictionary<string, Texture2D> logoCopies = new System.Collections.Generic.Dictionary<string, Texture2D>();

        static void UseLogo(VisualElement el, Texture2D full)
        {
            var r = el.contentRect;
            if (float.IsNaN(r.width) || r.width <= 0) return;
            var name = LogoArtFor(r.width, r.height);
            Texture2D want = full;
            if (name != LogoKey)
            {
                if (!logoCopies.TryGetValue(name, out var copy) || copy == null)
                    logoCopies[name] = copy = Resources.Load<Texture2D>(ResourcesFolder + "/" + name);
                want = copy ?? full;
            }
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
