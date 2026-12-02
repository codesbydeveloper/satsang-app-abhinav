using SatsangSpark.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The game-style Home background: the client's home_bg (2160 × 3840, no transparency) and nothing else (no fill
    /// colour, no gradient, no edge strips). HomeScreen places it with <see cref="HomeRing.Cover"/>: scale = max(width /
    /// picture width, height / picture height), aspect kept, centred horizontally, bottom-anchored (the Mandir whole); the
    /// part outside the screen is simply clipped (this element clips its child), so the picture is drawn once at 100 % ×
    /// 100 % of its own rectangle: UVs stay inside 0–1, nothing is stretched or repeated, and the texture wraps with Clamp.
    /// It lives inside the scroll content (first child, behind everything), so the picture and the ring icons always move
    /// together.
    /// </summary>
    public sealed class HomeBackground : VisualElement
    {
        public const string ClassName = "home-background";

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
            style.overflow = Overflow.Hidden;   // the cropped overflow of "cover"
            image = new VisualElement { name = "image", pickingMode = PickingMode.Ignore };
            image.AddToClassList(ClassName + "__image");
            image.style.position = Position.Absolute;
            var tex = Texture;
            if (tex != null)
            {
                image.style.backgroundImage = new StyleBackground(tex);
                // The rect has the picture's own aspect, so 100 % × 100 % shows it exactly once, never distorted.
                image.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(Length.Percent(100), Length.Percent(100)));
                image.style.backgroundRepeat = new StyleBackgroundRepeat(new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat));
            }
            image.style.display = DisplayStyle.None;   // until the first Place
            Add(image);
        }

        /// <summary>The picture at <paramref name="rect"/> (from <see cref="HomeRing.Cover"/>).</summary>
        public void Place(HomeRing.Box rect)
        {
            bool has = !rect.IsEmpty && Texture != null;
            image.style.display = has ? DisplayStyle.Flex : DisplayStyle.None;
            if (!has) return;
            image.style.left = rect.X;
            image.style.top = rect.Y;
            image.style.width = rect.Width;
            image.style.height = rect.Height;
        }

        static Texture2D Texture
        {
            get
            {
                if (!loaded)
                {
                    loaded = true;
                    texture = Resources.Load<Texture2D>(HomeIcons.Background);
                    if (texture != null) texture.wrapMode = TextureWrapMode.Clamp;   // never repeat an edge
                }
                return texture;
            }
        }
    }
}
