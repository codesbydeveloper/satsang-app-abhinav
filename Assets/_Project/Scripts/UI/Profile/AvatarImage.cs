using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// One of the 16 fixed avatars. Shows the artwork from Assets/_Project/UI/Resources/Art/avatars/&lt;avatarId&gt;.png
    /// (1.png … 16.png, the ids of GET /avatars), as delivered: each PNG has its own round gold frame, so nothing is
    /// drawn or clipped behind it. The WHOLE picture is shown (16 Nov 2026: fox ears, polar bear and panda heads were
    /// cut): scaled to fit (contain, never cover/crop), centred, with an inset of <see cref="InsetFraction"/> on every
    /// side so ears and heads never touch the edge. The fit is worked out from the real size, so it holds on any
    /// element (grid tile, preview, cards, Home). Only when a PNG is missing: a themed vector placeholder disc (animal or
    /// human silhouette) with the avatar number. Id 0 = nothing chosen yet (an empty peach circle). Size comes from USS
    /// (class "avatar") or the constructor.
    /// </summary>
    public sealed class AvatarImage : VisualElement
    {
        public const string ClassName = "avatar";
        public const string PlaceholderClass = "avatar--placeholder";
        public const string EmptyClass = "avatar--empty";
        public const string ResourceFolder = "Art/avatars";
        public const int Count = 16, AnimalCount = 10;

        /// <summary>Inner padding on each side, as a fraction of the smaller side (the art is 90% of the circle).</summary>
        public const float InsetFraction = 0.05f;

        /// <summary>The inset of this avatar (a share of the smaller side): 0 where a frame around it already keeps the distance (Home).</summary>
        public float Inset
        {
            get => inset;
            set
            {
                inset = Mathf.Clamp(value, 0f, 0.5f);
                FitArt();
            }
        }

        float inset = InsetFraction;

        /// <summary>Side of the drawn picture for an element of <paramref name="width"/> × <paramref name="height"/>:
        /// the largest square that fits (contain), minus the inset on both sides.</summary>
        public static float ArtSize(float width, float height, float inset = InsetFraction)
        {
            if (float.IsNaN(width) || float.IsNaN(height)) return 0f;
            return Mathf.Max(0f, Mathf.Min(width, height) * (1f - 2f * inset));
        }

        readonly Label number;
        string kind;
        bool placeholder = true;

        public int AvatarId { get; private set; }

        public static string ResourcePath(int avatarId) => ResourceFolder + "/" + avatarId;

        /// <summary>The client's names by id (3 Nov 2026, backend migration 010): the server keys, shown via Loc "avatar.&lt;id&gt;".</summary>
        public static readonly string[] Keys =
        {
            "shadow", "frosty", "waddles", "turbo", "blaze", "zippy", "bamboo", "ace", "mango", "coco",
            "young_boy", "young_man", "gentleman", "young_girl", "young_woman", "lady",
        };

        /// <summary>Localization key of the avatar's name (en + gu), e.g. "avatar.1" = Shadow / શેડો.</summary>
        public static string NameKey(int avatarId) => "avatar." + avatarId;

        /// <summary>
        /// Kind when only the id is known (a profile has just avatarId): ids 1–10 animal (Shadow … Coco), 11–16 human
        /// (Young Boy … Lady), backend migrations 001 + 010. GET /avatars sends the kind itself.
        /// </summary>
        public static string KindOf(int avatarId) => avatarId > AnimalCount ? "human" : "animal";

        public AvatarImage(float size = 0)
        {
            AddToClassList(ClassName);
            pickingMode = PickingMode.Ignore;
            if (size > 0)
            {
                style.width = size;
                style.height = size;
            }
            number = new Label { pickingMode = PickingMode.Ignore };
            number.AddToClassList("avatar__number");
            Add(number);
            generateVisualContent += Draw;
            RegisterCallback<GeometryChangedEvent>(_ => FitArt());
            Set(0);
        }

        /// <summary>Contain + centre + inset, in pixels from the real size (USS gives the same as a percentage until then).</summary>
        void FitArt()
        {
            float side = ArtSize(resolvedStyle.width, resolvedStyle.height, inset);
            if (side <= 0f) return;
            var length = new Length(side, LengthUnit.Pixel);
            style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(length, length));
        }

        public void Set(int avatarId, string avatarKind = null)
        {
            AvatarId = avatarId;
            kind = avatarKind ?? KindOf(avatarId);
            var texture = avatarId > 0 ? Resources.Load<Texture2D>(ResourcePath(avatarId)) : null;
            placeholder = texture == null;
            style.backgroundImage = texture != null ? new StyleBackground(texture) : new StyleBackground(StyleKeyword.None);
            EnableInClassList(PlaceholderClass, placeholder);
            EnableInClassList(EmptyClass, avatarId <= 0);
            bool showNumber = placeholder && avatarId > 0;
            number.text = showNumber ? avatarId.ToString() : "";
            number.style.display = showNumber ? DisplayStyle.Flex : DisplayStyle.None;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext mgc)
        {
            if (placeholder) PlaceholderArt.DrawAvatar(AvatarId, kind, mgc.painter2D, contentRect);
        }
    }
}
