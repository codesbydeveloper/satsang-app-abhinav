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
    /// texture wraps with Clamp. Its top rows are one plain navy, which also fills the room above it on a tall phone
    /// (<see cref="AnimationConfig.HomeNavy"/>). The purple header with the glowing divider line is its own picture
    /// (home_header, cut from the same client picture) over it, so the line is always right below the top bar
    /// (<see cref="HomeRing.HeaderFor"/>, client 16 Dec 2026); above it the header's own top-row sky colours
    /// (<see cref="AnimationConfig.HomeSkyTop"/>, a smooth left → right gradient without a seam). No other background.
    /// It lives inside the scroll content (first child, behind everything), so the picture and the ring icons always move
    /// together.
    /// </summary>
    public sealed class HomeBackground : VisualElement
    {
        public const string ClassName = "home-background";

        static Texture2D texture, sky;
        static bool loaded;

        readonly VisualElement image, header, navyFill, skyFill;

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
            navyFill = Fill("navy");
            navyFill.style.backgroundColor = AnimationConfig.HomeNavy;
            image = Picture("image", Texture);
            skyFill = Fill("sky");
            skyFill.style.backgroundImage = new StyleBackground(Sky);
            header = Picture("header", HomeArt.Load(HomeIcons.Header));   // over the picture: the divider line always whole
        }

        /// <summary>A full-width strip from the top of the scene (hidden until <see cref="Place"/> needs it).</summary>
        VisualElement Fill(string part)
        {
            var e = Part(part);
            e.style.left = 0;
            e.style.right = 0;
            e.style.top = 0;
            return e;
        }

        VisualElement Picture(string part, Texture2D tex)
        {
            var e = Part(part);
            if (tex == null) return e;
            e.style.backgroundImage = new StyleBackground(tex);
            // The rect has the picture's own aspect, so 100 % × 100 % shows it exactly once, never distorted.
            e.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(Length.Percent(100), Length.Percent(100)));
            e.style.backgroundRepeat = new StyleBackgroundRepeat(new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat));
            return e;
        }

        VisualElement Part(string part)
        {
            var e = new VisualElement { name = part, pickingMode = PickingMode.Ignore };
            e.AddToClassList(ClassName + "__" + part);
            e.style.position = Position.Absolute;
            e.style.display = DisplayStyle.None;
            Add(e);
            return e;
        }

        /// <summary>
        /// The picture at <paramref name="rect"/> (<see cref="HomeRing.Scene.Image"/>) and the header with the divider line at
        /// <paramref name="headerRect"/> (<see cref="HomeRing.HeaderFor"/>), each with its own colour above it.
        /// </summary>
        public void Place(HomeRing.Box rect, HomeRing.Box headerRect)
        {
            Show(image, navyFill, rect);
            Show(header, skyFill, headerRect);
        }

        static void Show(VisualElement picture, VisualElement fill, HomeRing.Box rect)
        {
            bool has = !rect.IsEmpty, room = has && rect.Y > 0.5f;
            picture.style.display = has ? DisplayStyle.Flex : DisplayStyle.None;
            fill.style.display = room ? DisplayStyle.Flex : DisplayStyle.None;
            if (room) fill.style.height = rect.Y + 1f;   // 1 dp under the picture: no hairline between them
            if (!has) return;
            picture.style.left = rect.X;
            picture.style.top = rect.Y;
            picture.style.width = rect.Width;
            picture.style.height = rect.Height;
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
