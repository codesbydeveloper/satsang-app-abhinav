using SatsangSpark.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The game-style Home background (client art home_bg, 2160 × 3840, no transparency; 2 Dec 2026). HomeScreen places
    /// it with the scene (<see cref="HomeRing"/>): the picture is never stretched, the Mandir's base sits on the bottom
    /// bar's top edge, and the ring icons sit on its gold ring. It lives inside the scroll content (first child, behind
    /// everything), so the picture and the icons always move together.
    /// Where the picture does not reach (a taller screen: above it; a scene smaller than the screen: beside it; under the
    /// bar: below it) the gap is filled with the picture's own edge pixels stretched outwards (its first / last column or
    /// row), so the sky, the sunset and the plaza continue without a seam; the side fills get a soft dark fade towards the
    /// screen edge. The base colour is the picture's top purple (<see cref="AnimationConfig.HomeTopFill"/>).
    /// </summary>
    public sealed class HomeBackground : VisualElement
    {
        public const string ClassName = "home-background";

        static Texture2D texture, leftShade, rightShade;
        static bool loaded;

        readonly VisualElement image, left, right, top, bottom, leftFade, rightFade;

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
            left = Part("left");
            right = Part("right");
            top = Part("top");
            bottom = Part("bottom");
            image = Part("image");
            leftFade = Part("left-fade");
            rightFade = Part("right-fade");
            var tex = Texture;
            if (tex != null)
            {
                foreach (var e in new[] { image, left, right, top, bottom }) e.style.backgroundImage = new StyleBackground(tex);
                // The rect already has the picture's aspect, so 100 % × 100 % never distorts it.
                image.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(Length.Percent(100), Length.Percent(100)));
                right.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Right);
                bottom.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Bottom);
            }
            leftFade.style.backgroundImage = new StyleBackground(LeftShade);
            rightFade.style.backgroundImage = new StyleBackground(RightShade);
            Place(default, 0, 0);
        }

        VisualElement Part(string name)
        {
            var e = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            e.AddToClassList(ClassName + "__" + name);
            e.style.position = Position.Absolute;
            Add(e);
            return e;
        }

        /// <summary>The picture at <paramref name="rect"/> in a <paramref name="width"/> × <paramref name="height"/> area.</summary>
        public void Place(HomeRing.Box rect, float width, float height)
        {
            bool has = !rect.IsEmpty && Texture != null;
            Set(image, has, rect.X, rect.Y, rect.Width, rect.Height);
            if (!has)
            {
                foreach (var e in new[] { left, right, top, bottom, leftFade, rightFade }) e.style.display = DisplayStyle.None;
                return;
            }
            float texW = Texture.width, texH = Texture.height;
            // Beside the picture: its first / last pixel column, as wide as the gap (each texel drawn gap-wide).
            float gapL = Mathf.Max(0f, rect.X), gapR = Mathf.Max(0f, width - rect.Right);
            Set(left, gapL > 0.5f, 0, rect.Y, gapL, rect.Height);
            Set(leftFade, gapL > 0.5f, 0, 0, gapL, height);
            left.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(gapL * texW, rect.Height));
            Set(right, gapR > 0.5f, rect.Right, rect.Y, gapR, rect.Height);
            Set(rightFade, gapR > 0.5f, rect.Right, 0, gapR, height);
            right.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(gapR * texW, rect.Height));
            // Above / below: its first / last pixel row.
            float gapT = Mathf.Max(0f, rect.Y), gapB = Mathf.Max(0f, height - rect.Bottom);
            Set(top, gapT > 0.5f, rect.X, 0, rect.Width, gapT);
            top.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(rect.Width, gapT * texH));
            Set(bottom, gapB > 0.5f, rect.X, rect.Bottom, rect.Width, gapB);
            bottom.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(rect.Width, gapB * texH));
        }

        static void Set(VisualElement e, bool shown, float x, float y, float w, float h)
        {
            e.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (!shown) return;
            e.style.left = x;
            e.style.top = y;
            e.style.width = w;
            e.style.height = h;
        }

        /// <summary>home_bg's width / height (the measured value when the texture is missing).</summary>
        public static float Aspect => Texture != null && Texture.height > 0 ? Texture.width / (float)Texture.height : HomeRing.ImageAspect;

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

        /// <summary>Dark at the screen edge, clear at the picture's edge.</summary>
        static Texture2D LeftShade => leftShade != null ? leftShade : leftShade = BrandArt.Gradient(64, 1, t => Shade(1f - t));

        static Texture2D RightShade => rightShade != null ? rightShade : rightShade = BrandArt.Gradient(64, 1, Shade);

        static Color Shade(float strength)
        {
            var c = AnimationConfig.HomeSideShade;
            float s = strength * strength * (3f - 2f * strength);
            return new Color(c.r, c.g, c.b, c.a * s);
        }
    }
}
