using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The festive background (client reference "REFERENCE FOR BG", 16 Nov 2026; Part 5b, 18 Nov 2026: the client's own
    /// picture instead of a drawn sky + Mandir cut-out): the startup screens (19 Nov 2026: Language on first launch,
    /// Welcome, Login, Forgot password, Sign Up steps 1–2, Verify email), profile setup (Sign Up steps after the email
    /// code, Path, Explore setup, Add child) and Congratulations (<see cref="AppScreen.FestiveBackground"/>). Never on
    /// Home, "Who is playing?", Settings or other inner screens. Back to front:
    ///   fill   — the picture's own top navy (<see cref="AnimationConfig.SetupTopFill"/>, sampled from its top row), so the
    ///            gap above the picture on tall phones blends in;
    ///   image  — Art/client/bg_festive (941 × 1672, no text; the only texture) scaled to cover the screen width, never
    ///            stretched, anchored to the BOTTOM so the Mandir is always whole (<see cref="ImageRect"/>). With a gap
    ///            above it the picture's top edge fades softly into the fill; when it is capped (landscape, tablets) its
    ///            sides fade too;
    ///   stars  — a few small Sparks twinkling very gently.
    /// The background is a sibling of the screen's ScrollView, so it stays fixed while the content scrolls. Cheap: the image
    /// mesh (12 vertices) is built only when the size changes; the stars change opacity 20 times a second while shown.
    /// Reduce motion: still.
    /// </summary>
    public sealed class SetupBackground : VisualElement
    {
        public const string ClassName = "setup-background";
        public const string FestiveClass = "screen--festive";
        public const string PanelClass = "setup-panel";
        public const string ImageResource = "Art/client/bg_festive";

        /// <summary>The picture's width / height when the texture is missing (941 × 1672).</summary>
        public const float DefaultAspect = 941f / 1672f;

        /// <summary>Where the Mandir (with its glow and flag) starts in the picture (0 = top, 1 = bottom).</summary>
        public const float MandirTopV = 0.70f;

        /// <summary>The tip of the Mandir's flag pole in the picture (measured in bg_festive.png, 941 × 1672: y ≈ 1195).
        /// Nothing may cover the flag or the spire; the sky above it may be used (Daily Spin, 3 Dec 2026).</summary>
        public const float FlagTopV = 1195f / 1672f;

        /// <summary>The Mandir part of the picture never takes more than this share of the screen height (landscape).</summary>
        public const float MandirMaxHeightShare = 0.5f;

        /// <summary>Soft edges (share of the picture) where it meets the fill colour.</summary>
        public const float TopFade = 0.035f, SideFade = 0.08f;

        static Texture2D imageTexture;
        static bool imageLoaded;

        readonly VisualElement image, stars;
        readonly List<VisualElement> starList = new List<VisualElement>();
        readonly float[] starPhase, starPeriod, starBase;
        long elapsed;
        bool stillApplied;
        float mandirMaxShare = MandirMaxHeightShare;
        float mandirDrop;

        /// <summary>
        /// How far (dp) the picture sits below its normal place on this screen, so the bottom of the Mandir is hidden
        /// under the screen's bottom edge (Daily Spin, 3 Dec 2026; default 0: the Mandir is whole).
        /// </summary>
        public float MandirDrop
        {
            get => mandirDrop;
            set
            {
                value = Mathf.Max(0f, value);
                if (Mathf.Abs(value - mandirDrop) < 0.5f) return;
                mandirDrop = value;
                image.MarkDirtyRepaint();
            }
        }

        /// <summary>
        /// This screen's cap on the Mandir part's share of the height (default <see cref="MandirMaxHeightShare"/>).
        /// Congratulations lowers it so its content fits above the temple on short phones (16:9; 18 Nov 2026).
        /// </summary>
        public float MandirMaxShare
        {
            get => mandirMaxShare;
            set
            {
                if (Mathf.Approximately(value, mandirMaxShare)) return;
                mandirMaxShare = value;
                image.MarkDirtyRepaint();
            }
        }

        // Stars: x, y as a share of the screen (upper and middle part, between the picture's own stars), size in dp.
        static readonly float[] StarX = { 0.08f, 0.27f, 0.44f, 0.63f, 0.81f, 0.15f, 0.90f, 0.36f, 0.72f, 0.05f };
        static readonly float[] StarY = { 0.20f, 0.09f, 0.16f, 0.07f, 0.24f, 0.38f, 0.45f, 0.52f, 0.33f, 0.58f };
        static readonly float[] StarSize = { 7f, 6f, 8f, 6f, 7f, 6f, 8f, 5f, 6f, 7f };

        public SetupBackground()
        {
            AddToClassList(ClassName);
            pickingMode = PickingMode.Ignore;
            style.backgroundColor = AnimationConfig.SetupTopFill;
            image = Layer("setup-background__image");
            stars = Layer("setup-background__stars");
            image.generateVisualContent += DrawImage;

            starPhase = new float[StarX.Length];
            starPeriod = new float[StarX.Length];
            starBase = new float[StarX.Length];
            var rng = new System.Random(16);
            for (int i = 0; i < StarX.Length; i++)
            {
                var star = new ArtElement("spark", StarSize[i]);
                star.pickingMode = PickingMode.Ignore;
                star.style.position = Position.Absolute;
                star.style.left = Length.Percent(StarX[i] * 100f);
                star.style.top = Length.Percent(StarY[i] * 100f);
                stars.Add(star);
                starList.Add(star);
                starPhase[i] = (float)rng.NextDouble();
                starPeriod[i] = Mathf.Lerp(AnimationConfig.SetupTwinkleMin, AnimationConfig.SetupTwinkleMax, (float)rng.NextDouble());
                starBase[i] = AnimationConfig.SetupStarMin + (AnimationConfig.SetupStarMax - AnimationConfig.SetupStarMin) * (float)rng.NextDouble();
            }

            RegisterCallback<GeometryChangedEvent>(_ => image.MarkDirtyRepaint());
            ApplyStill();
            schedule.Execute(Tick).Every(AnimationConfig.SetupTick);
        }

        VisualElement Layer(string className)
        {
            var layer = new VisualElement { pickingMode = PickingMode.Ignore };
            layer.AddToClassList("setup-background__layer");
            layer.AddToClassList(className);
            Add(layer);
            return layer;
        }

        /// <summary>
        /// Puts the background behind a screen (first child) and marks it festive. Light screens (white cards, dark text)
        /// get their content below the navy header on one light panel, so every text stays readable on the night sky.
        /// </summary>
        public static SetupBackground AttachTo(VisualElement screenRoot, bool lightScreen)
        {
            screenRoot.AddToClassList(FestiveClass);
            var background = new SetupBackground();
            screenRoot.Insert(0, background);
            if (lightScreen) WrapInPanels(screenRoot);
            return background;
        }

        /// <summary>In every .screen__content: everything after the navy header (all of it without one) goes onto a panel.</summary>
        public static void WrapInPanels(VisualElement screenRoot)
        {
            foreach (var content in screenRoot.Query(className: "screen__content").ToList())
            {
                if (content.Q(className: PanelClass) != null) continue;
                var children = new List<VisualElement>(content.Children());
                int start = children.FindIndex(c => c.ClassListContains("brand-header")) + 1;   // 0 without a header
                if (start >= children.Count) continue;
                var panel = new VisualElement();
                panel.AddToClassList(PanelClass);
                for (int i = start; i < children.Count; i++) panel.Add(children[i]);
                content.Add(panel);
            }
        }

        // ---- Motion: gentle twinkle (opacity only; nothing allocated per tick) ----

        void Tick(TimerState state)
        {
            if (AnimationConfig.ReduceMotion)
            {
                if (!stillApplied) ApplyStill();
                return;
            }
            if (!IsDisplayed()) return;   // off screen: paused
            stillApplied = false;
            elapsed += state.deltaTime;
            for (int i = 0; i < starList.Count; i++)
            {
                float phase = (elapsed / starPeriod[i] + starPhase[i]) % 1f;
                float k = 0.5f - 0.5f * Mathf.Cos(phase * Mathf.PI * 2f);   // 0 → 1 → 0, smooth
                starList[i].style.opacity = starBase[i] * Mathf.Lerp(0.25f, 1f, k);
            }
        }

        void ApplyStill()
        {
            stillApplied = true;
            for (int i = 0; i < starList.Count; i++) starList[i].style.opacity = starBase[i] * 0.7f;
        }

        bool IsDisplayed()
        {
            if (panel == null) return false;
            for (VisualElement e = this; e != null; e = e.parent)
                if (e.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        // ---- Layout (pure; tests) ----

        /// <summary>
        /// The picture's rectangle in a <paramref name="width"/> × <paramref name="height"/> screen (aspect = width /
        /// height of the picture): as wide as the screen (covers it, never stretched), bottom edge on the screen's bottom
        /// edge, so the Mandir is always whole; a taller screen leaves a gap at the top (the fill colour), a shorter one
        /// crops the picture's empty sky at the top. Only when the Mandir part would take more than
        /// <see cref="MandirMaxHeightShare"/> of the height (landscape, tablets) is the picture smaller, centred.
        /// </summary>
        public static Rect ImageRect(float width, float height, float aspect, float mandirMaxShare = MandirMaxHeightShare, float drop = 0f)
        {
            if (width <= 0 || height <= 0 || aspect <= 0) return Rect.zero;
            float w = width, h = width / aspect;
            float maxH = height * mandirMaxShare / (1f - MandirTopV);
            if (h > maxH)
            {
                h = maxH;
                w = h * aspect;
            }
            return new Rect((width - w) / 2f, height - h + Mathf.Max(0f, drop), w, h);
        }

        /// <summary>The y of the flag's tip in the screen (<see cref="FlagTopV"/> of <see cref="ImageRect"/>).</summary>
        public static float FlagTop(float width, float height, float aspect, float mandirMaxShare = MandirMaxHeightShare, float drop = 0f)
        {
            var r = ImageRect(width, height, aspect, mandirMaxShare, drop);
            return r.y + r.height * FlagTopV;
        }

        /// <summary>The Mandir's part of <see cref="ImageRect"/> (from the flag down).</summary>
        public static Rect MandirRect(float width, float height, float aspect, float mandirMaxShare = MandirMaxHeightShare)
        {
            var r = ImageRect(width, height, aspect, mandirMaxShare);
            float top = r.y + r.height * MandirTopV;
            return new Rect(r.x, top, r.width, r.yMax - top);
        }

        /// <summary>The picture's width / height (from the texture, else <see cref="DefaultAspect"/>).</summary>
        public static float ImageAspect => Aspect;

        static float Aspect =>ImageTexture != null && ImageTexture.height > 0 ? ImageTexture.width / (float)ImageTexture.height : DefaultAspect;

        static Texture2D ImageTexture
        {
            get
            {
                if (!imageLoaded)
                {
                    imageLoaded = true;
                    imageTexture = Resources.Load<Texture2D>(ImageResource);
                }
                return imageTexture;
            }
        }

        // ---- Drawing (only when the size changes) ----

        static readonly ushort[] GridIndices = BuildIndices();

        static ushort[] BuildIndices()
        {
            var indices = new List<ushort>();
            for (int r = 0; r < 2; r++)
            for (int c = 0; c < 3; c++)
            {
                int tl = r * 4 + c, tr = tl + 1, bl = tl + 4, br = bl + 1;
                indices.Add((ushort)tl); indices.Add((ushort)tr); indices.Add((ushort)br);   // clockwise
                indices.Add((ushort)br); indices.Add((ushort)bl); indices.Add((ushort)tl);
            }
            return indices.ToArray();
        }

        void DrawImage(MeshGenerationContext mgc)
        {
            var r = image.contentRect;
            var texture = ImageTexture;
            if (r.width <= 0 || r.height <= 0 || texture == null) return;
            var m = ImageRect(r.width, r.height, Aspect, mandirMaxShare, mandirDrop);
            bool fadeTop = m.y > 0.5f, fadeSides = m.x > 0.5f;
            float[] us = { 0f, fadeSides ? SideFade : 0f, fadeSides ? 1f - SideFade : 1f, 1f };
            float[] vs = { 0f, fadeTop ? TopFade : 0f, 1f };

            // A 4 × 3 grid: alpha 0 on the edges that meet the fill colour, 1 everywhere else.
            var md = mgc.Allocate(12, GridIndices.Length, texture);
            var uv = md.uvRegion;
            for (int row = 0; row < 3; row++)
            for (int col = 0; col < 4; col++)
            {
                float u = us[col], v = vs[row];
                bool edge = (fadeTop && row == 0) || (fadeSides && (col == 0 || col == 3));
                md.SetNextVertex(new Vertex
                {
                    position = new Vector3(m.x + u * m.width, m.y + v * m.height, Vertex.nearZ),
                    tint = new Color(1f, 1f, 1f, edge ? 0f : 1f),
                    uv = new Vector2(uv.x + u * uv.width, uv.y + (1f - v) * uv.height),   // texture rows start at the bottom
                });
            }
            md.SetAllIndices(GridIndices);
        }
    }
}
