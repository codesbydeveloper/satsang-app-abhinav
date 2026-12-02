using SatsangSpark.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The game-style Home background: the client's home_bg (2160 × 3840, no transparency). HomeScreen places it with
    /// <see cref="HomeRing.Fit"/> (phone fit, 2 Dec 2026): exactly as wide as the screen so the whole gold ring is visible,
    /// bottom-anchored (the Mandir whole); the part outside the scene is clipped (this element clips its child), the picture
    /// is drawn once at 100 % × 100 % of its own rectangle: UVs stay inside 0–1, nothing is stretched or repeated, the
    /// texture wraps with Clamp. On a tall phone the room above the picture shows the picture's own top-row sky colours
    /// (<see cref="AnimationConfig.HomeSkyTop"/>, a smooth left → right gradient: the top row has no detail, so it joins
    /// the picture without a seam). No other background.
    /// It lives inside the scroll content (first child, behind everything), so the picture and the ring icons always move
    /// together.
    /// </summary>
    public sealed class HomeBackground : VisualElement
    {
        public const string ClassName = "home-background";

        static Texture2D texture, sky;
        static bool loaded;

        readonly VisualElement image, skyFill;

        public HomeBackground()
        {
            AddToClassList(ClassName);
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0;
            style.top = 0;
            style.right = 0;
            style.bottom = 0;
            style.overflow = Overflow.Hidden;   // whatever reaches past the scene is cut off, never squeezed
            skyFill = new VisualElement { name = "sky", pickingMode = PickingMode.Ignore };
            skyFill.AddToClassList(ClassName + "__sky");
            skyFill.style.position = Position.Absolute;
            skyFill.style.left = 0;
            skyFill.style.right = 0;
            skyFill.style.top = 0;
            skyFill.style.backgroundImage = new StyleBackground(Sky);
            skyFill.style.display = DisplayStyle.None;
            Add(skyFill);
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

        /// <summary>The picture at <paramref name="rect"/> (from <see cref="HomeRing.Fit"/>), the sky above it.</summary>
        public void Place(HomeRing.Box rect)
        {
            bool has = !rect.IsEmpty && Texture != null;
            image.style.display = has ? DisplayStyle.Flex : DisplayStyle.None;
            bool room = has && rect.Y > 0.5f;
            skyFill.style.display = room ? DisplayStyle.Flex : DisplayStyle.None;
            if (room) skyFill.style.height = rect.Y + 1f;   // 1 dp under the picture: no hairline between them
            if (!has) return;
            image.style.left = rect.X;
            image.style.top = rect.Y;
            image.style.width = rect.Width;
            image.style.height = rect.Height;
        }

        /// <summary>The top-row sky colours, left → right (a 64 × 1 texture, smooth between the 9 samples).</summary>
        static Texture2D Sky => sky != null ? sky : sky = BrandArt.Gradient(64, 1, t =>
        {
            var c = AnimationConfig.HomeSkyTop;
            float at = t * (c.Length - 1);
            int i = Mathf.Min(c.Length - 2, (int)at);
            return Color.Lerp(c[i], c[i + 1], at - i);
        });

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
