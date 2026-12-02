using SatsangSpark.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The game-style Home background (client art home_bg, 2160 × 3840, no transparency; 2 Dec 2026): the picture as
    /// wide as the screen, never stretched, anchored to the BOTTOM so the Mandir is always whole. A taller screen (20:9)
    /// leaves a gap at the top that is filled with the picture's own top purple (<see cref="AnimationConfig.HomeTopFill"/>);
    /// a shorter or wider one crops the plain sky at the top. Only when the Mandir part would take more than
    /// <see cref="MandirMaxHeightShare"/> of the height (landscape, tablets) is the picture smaller and centred, with the
    /// same purple at the sides. One element (first child of the screen, behind the content, fixed while it scrolls);
    /// laid out only when the size changes.
    /// </summary>
    public sealed class HomeBackground : VisualElement
    {
        public const string ClassName = "home-background";

        /// <summary>The picture's width / height when the texture is missing.</summary>
        public const float DefaultAspect = 2160f / 3840f;

        /// <summary>Where the Mandir (from its flag down) starts in the picture (0 = top, 1 = bottom).</summary>
        public const float MandirTopV = 0.60f;

        /// <summary>The Mandir part never takes more than this share of the screen height.</summary>
        public const float MandirMaxHeightShare = 0.55f;

        static Texture2D texture;
        static bool loaded;

        readonly VisualElement image;

        public HomeBackground()
        {
            AddToClassList(ClassName);
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0;
            style.top = 0;
            style.right = 0;
            style.bottom = 0;
            style.backgroundColor = AnimationConfig.HomeTopFill;
            image = new VisualElement { pickingMode = PickingMode.Ignore };
            image.AddToClassList(ClassName + "__image");
            image.style.position = Position.Absolute;
            if (Texture != null)
            {
                image.style.backgroundImage = new StyleBackground(Texture);
                // The rect already has the picture's aspect, so 100 % × 100 % never distorts it.
                image.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(Length.Percent(100), Length.Percent(100)));
            }
            Add(image);
            RegisterCallback<GeometryChangedEvent>(_ => Place());
        }

        void Place()
        {
            var r = contentRect;
            if (float.IsNaN(r.width) || r.width <= 0 || r.height <= 0) return;
            var m = ImageRect(r.width, r.height, Aspect);
            image.style.left = m.x;
            image.style.top = m.y;
            image.style.width = m.width;
            image.style.height = m.height;
        }

        /// <summary>
        /// The picture's rectangle in a <paramref name="width"/> × <paramref name="height"/> screen: as wide as the
        /// screen, bottom edge on the screen's bottom; smaller and centred only when the Mandir part would exceed
        /// <see cref="MandirMaxHeightShare"/> of the height.
        /// </summary>
        public static Rect ImageRect(float width, float height, float aspect)
        {
            if (width <= 0 || height <= 0 || aspect <= 0) return Rect.zero;
            float w = width, h = width / aspect;
            float maxH = height * MandirMaxHeightShare / (1f - MandirTopV);
            if (h > maxH)
            {
                h = maxH;
                w = h * aspect;
            }
            return new Rect((width - w) / 2f, height - h, w, h);
        }

        /// <summary>The y where the Mandir starts on this screen (the ring stays above it when there is room).</summary>
        public static float MandirTop(float width, float height)
        {
            var r = ImageRect(width, height, Aspect);
            return r.y + r.height * MandirTopV;
        }

        public static float Aspect => Texture != null && Texture.height > 0 ? Texture.width / (float)Texture.height : DefaultAspect;

        static Texture2D Texture
        {
            get
            {
                if (!loaded)
                {
                    loaded = true;
                    texture = Resources.Load<Texture2D>(HomeIcons.Background);
                }
                return texture;
            }
        }
    }
}
