using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// The festive background of profile setup (client change and reference "REFERENCE FOR BG", 16 Nov 2026): Sign Up
    /// steps after the email code, Path, Explore setup and Add child (<see cref="AppScreen.FestiveBackground"/>). Not on
    /// Login or Home. Back to front:
    ///   sky    — a deep blue → royal → violet night sky (vertex-coloured mesh) with two thin golden arcs;
    ///   glow   — warm golden light and soft rays behind the Mandir, pulsing very slowly;
    ///   mandir — the client's Mandir (Art/client/Mandir, the only texture) anchored to the bottom, as wide as the screen
    ///            (never stretched: the height follows the picture; on wide screens it is capped and centred). The JPEG has
    ///            its own sky, so it is drawn as a grid mesh whose vertex alpha follows the temple's outline
    ///            (<see cref="MandirAlpha"/>): the sky and grey horizon fade away, the top of the spire fades softly into
    ///            the gradient, the grass stays only as a faint ground, and a dark ground gradient closes the bottom;
    ///   stars  — the Spark art twinkling gently.
    /// Cheap on low-end phones: every mesh is built only when the size changes (no per-frame work or allocation); the
    /// motion only changes opacity of a few elements, 20 times a second, while the screen is shown. Reduce motion: still.
    /// </summary>
    public sealed class SetupBackground : VisualElement
    {
        public const string ClassName = "setup-background";
        public const string FestiveClass = "screen--festive";
        public const string PanelClass = "setup-panel";
        public const string MandirResource = "Art/client/Mandir";

        /// <summary>The Mandir never takes more than this share of the screen height (landscape, tablets).</summary>
        public const float MandirMaxHeightShare = 0.42f;

        /// <summary>Where the spire sits in the picture (0 = top, 1 = bottom): the centre of the glow and rays.</summary>
        public const float SpireV = 0.3f;

        const int Cols = 80, Rows = 48;   // the Mandir's mesh: soft outline, built once per size
        const int GlowSegments = 40, Rays = 13;

        static Texture2D mandirTexture;
        static bool mandirLoaded;

        readonly VisualElement sky, glow, mandir, stars;
        readonly List<VisualElement> starList = new List<VisualElement>();
        readonly float[] starPhase, starPeriod, starBase;
        long elapsed;
        bool stillApplied;

        // Stars: x, y as a share of the screen (upper part, around the content), size in dp.
        static readonly float[] StarX = { 0.06f, 0.18f, 0.31f, 0.47f, 0.62f, 0.78f, 0.92f, 0.11f, 0.86f, 0.24f, 0.71f, 0.95f, 0.04f, 0.55f };
        static readonly float[] StarY = { 0.08f, 0.04f, 0.13f, 0.06f, 0.11f, 0.03f, 0.15f, 0.31f, 0.27f, 0.47f, 0.43f, 0.52f, 0.58f, 0.22f };
        static readonly float[] StarSize = { 12f, 8f, 10f, 7f, 9f, 13f, 10f, 8f, 11f, 7f, 9f, 12f, 8f, 6f };

        public SetupBackground()
        {
            AddToClassList(ClassName);
            pickingMode = PickingMode.Ignore;
            sky = Layer("setup-background__sky");
            glow = Layer("setup-background__glow");
            mandir = Layer("setup-background__mandir");
            stars = Layer("setup-background__stars");
            sky.generateVisualContent += DrawSky;
            glow.generateVisualContent += DrawGlow;
            mandir.generateVisualContent += DrawMandir;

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
                starBase[i] = 0.55f + 0.4f * (float)rng.NextDouble();
            }

            RegisterCallback<GeometryChangedEvent>(_ =>
            {
                sky.MarkDirtyRepaint();
                glow.MarkDirtyRepaint();
                mandir.MarkDirtyRepaint();
            });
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

        // ---- Motion: twinkle + glow pulse (opacity only; nothing allocated per tick) ----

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
            float g = (elapsed % AnimationConfig.SetupGlowPulse) / (float)AnimationConfig.SetupGlowPulse;
            glow.style.opacity = Mathf.Lerp(0.8f, 1f, 0.5f - 0.5f * Mathf.Cos(g * Mathf.PI * 2f));
        }

        void ApplyStill()
        {
            stillApplied = true;
            for (int i = 0; i < starList.Count; i++) starList[i].style.opacity = starBase[i] * 0.8f;
            glow.style.opacity = 0.9f;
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
        /// The Mandir's rectangle in a <paramref name="width"/> × <paramref name="height"/> screen: anchored to the
        /// bottom, as wide as the screen, height from the picture's <paramref name="aspect"/> (width / height), never
        /// stretched; capped at <see cref="MandirMaxHeightShare"/> of the height (then narrower and centred).
        /// </summary>
        public static Rect MandirRect(float width, float height, float aspect)
        {
            if (width <= 0 || height <= 0 || aspect <= 0) return Rect.zero;
            float w = width, h = width / aspect;
            float max = height * MandirMaxHeightShare;
            if (h > max)
            {
                h = max;
                w = h * aspect;
            }
            return new Rect((width - w) / 2f, height - h, w, h);
        }

        static float Aspect => MandirTexture != null && MandirTexture.height > 0 ? MandirTexture.width / (float)MandirTexture.height : 16f / 9f;

        static Texture2D MandirTexture
        {
            get
            {
                if (!mandirLoaded)
                {
                    mandirLoaded = true;
                    mandirTexture = Resources.Load<Texture2D>(MandirResource);
                }
                return mandirTexture;
            }
        }

        // ---- The Mandir's soft outline (the picture's own sky and horizon are faded out) ----

        // Half width of the temple (share of the picture's width, from its centre) at height v (0 top, 1 bottom),
        // measured from the client's render: flag and spire, domes, side pavilions, the wide plinth, the front stairs.
        static readonly float[] OutlineV = { 0.07f, 0.15f, 0.19f, 0.23f, 0.28f, 0.34f, 0.38f, 0.42f, 0.46f, 0.48f, 0.62f, 0.66f, 0.685f, 0.77f, 0.80f, 0.86f, 0.925f, 0.96f, 1.0f };
        static readonly float[] OutlineHalf = { 0.014f, 0.012f, 0.02f, 0.034f, 0.064f, 0.074f, 0.11f, 0.14f, 0.165f, 0.235f, 0.24f, 0.30f, 0.46f, 0.46f, 0.30f, 0.22f, 0.13f, 0.07f, 0.07f };
        const float OutlineSoft = 0.014f;
        const float GrassAlpha = 0.28f;   // the lawn stays only as a faint dark ground

        public static float HalfWidth(float v)
        {
            if (v < OutlineV[0]) return 0f;
            for (int i = 1; i < OutlineV.Length; i++)
                if (v <= OutlineV[i])
                    return Mathf.Lerp(OutlineHalf[i - 1], OutlineHalf[i], Mathf.InverseLerp(OutlineV[i - 1], OutlineV[i], v));
            return OutlineHalf[OutlineHalf.Length - 1];
        }

        static float Smooth(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        /// <summary>How much of the picture shows at (u, v) (0..1, v from the top): 1 on the temple, 0 in its sky.</summary>
        public static float MandirAlpha(float u, float v)
        {
            float temple = Inside(u, v) * Smooth(0.04f, 0.22f, v);   // the top of the spire fades softly into the sky
            float lawn = GrassAlpha * Smooth(0.62f, 0.74f, v);        // below the horizon line only
            float sides = Smooth(0f, 0.06f, u) * Smooth(1f, 0.94f, u);   // no hard edge at the picture's sides
            return Mathf.Max(temple, lawn) * sides;
        }

        static float Inside(float u, float v)
        {
            float half = HalfWidth(v);
            if (half <= 0f) return 0f;
            return 1f - Smooth(half - OutlineSoft, half + OutlineSoft, Mathf.Abs(u - 0.5f));
        }

        // The grid's alpha and tint are the same at every size: worked out once.
        static Color32[] gridTint;
        static ushort[] gridIndices;

        /// <summary>Builds the grid's colours and triangles once; false if there is nothing to draw.</summary>
        static bool BuildGrid()
        {
            if (gridTint != null) return gridIndices.Length > 0;
            gridTint = new Color32[(Cols + 1) * (Rows + 1)];
            var alpha = new float[gridTint.Length];
            for (int r = 0; r <= Rows; r++)
            for (int c = 0; c <= Cols; c++)
            {
                float u = c / (float)Cols, v = r / (float)Rows;
                float a = MandirAlpha(u, v);
                float inside = Inside(u, v);
                var tint = Color.Lerp(AnimationConfig.SetupMandirTint, Color.white, Smooth(0.15f, 0.55f, v));   // warm light on top
                tint *= Mathf.Lerp(0.55f, 1f, inside);   // the faint lawn darker than the temple
                tint.a = a;
                alpha[r * (Cols + 1) + c] = a;
                gridTint[r * (Cols + 1) + c] = tint;
            }
            var indices = new List<ushort>();
            for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Cols; c++)
            {
                int tl = r * (Cols + 1) + c, tr = tl + 1, bl = tl + Cols + 1, br = bl + 1;
                if (alpha[tl] <= 0.003f && alpha[tr] <= 0.003f && alpha[bl] <= 0.003f && alpha[br] <= 0.003f) continue;   // nothing to draw
                indices.Add((ushort)tl); indices.Add((ushort)tr); indices.Add((ushort)br);   // clockwise
                indices.Add((ushort)br); indices.Add((ushort)bl); indices.Add((ushort)tl);
            }
            gridIndices = indices.ToArray();
            return gridIndices.Length > 0;
        }

        // ---- Drawing (only when the size changes) ----

        static readonly float[] SkyAt = { 0f, 0.3f, 0.55f, 0.8f, 1f };
        static readonly Color[] SkyColors =
        {
            AnimationConfig.SetupSkyTop, AnimationConfig.SetupSkyHigh, AnimationConfig.SetupSkyMid,
            AnimationConfig.SetupSkyLow, AnimationConfig.SetupSkyHorizon,
        };
        static readonly float[] ArcFrom = { 195f, 302f };   // degrees, screen space (0 = right, 90 = down)
        static readonly float[] ArcTo = { 238f, 345f };

        void DrawSky(MeshGenerationContext mgc)
        {
            var r = sky.contentRect;
            if (r.width <= 0 || r.height <= 0) return;
            var at = SkyAt;
            var colors = SkyColors;
            var md = mgc.Allocate(at.Length * 2, (at.Length - 1) * 6);
            for (int i = 0; i < at.Length; i++)
            {
                float y = r.height * at[i];
                md.SetNextVertex(V(0, y, colors[i]));
                md.SetNextVertex(V(r.width, y, colors[i]));
            }
            for (int i = 0; i < at.Length - 1; i++)
            {
                ushort tl = (ushort)(i * 2), tr = (ushort)(i * 2 + 1), bl = (ushort)(i * 2 + 2), br = (ushort)(i * 2 + 3);
                md.SetNextIndex(tl); md.SetNextIndex(tr); md.SetNextIndex(br);
                md.SetNextIndex(br); md.SetNextIndex(bl); md.SetNextIndex(tl);
            }

            // Two thin golden arcs on the sides, above the Mandir (a soft wide stroke under a thin bright one).
            var m = MandirRect(r.width, r.height, Aspect);
            var center = new Vector2(r.width / 2f, m.y + m.height * SpireV + r.width * 0.55f);
            float radius = r.width * 0.85f;
            var p = mgc.painter2D;
            p.lineCap = LineCap.Round;
            for (int i = 0; i < ArcFrom.Length; i++)
            {
                float from = ArcFrom[i], to = ArcTo[i];
                p.strokeColor = WithAlpha(AnimationConfig.SetupArc, 0.10f);
                p.lineWidth = 9f;
                p.BeginPath();
                p.Arc(center, radius, Angle.Degrees(from), Angle.Degrees(to));
                p.Stroke();
                p.strokeColor = WithAlpha(AnimationConfig.SetupArc, 0.55f);
                p.lineWidth = 1.6f;
                p.BeginPath();
                p.Arc(center, radius, Angle.Degrees(from), Angle.Degrees(to));
                p.Stroke();
            }
        }

        void DrawGlow(MeshGenerationContext mgc)
        {
            var r = glow.contentRect;
            if (r.width <= 0 || r.height <= 0) return;
            var m = MandirRect(r.width, r.height, Aspect);
            var c = new Vector2(m.x + m.width / 2f, m.y + m.height * SpireV);
            float radius = Mathf.Max(r.width * 0.6f, m.width * 0.75f);

            // Rays: thin wedges fanning upwards, bright at the Mandir, gone at their tips.
            var rays = mgc.Allocate(Rays * 3, Rays * 3);
            for (int i = 0; i < Rays; i++)
            {
                float a = Mathf.Lerp(200f, 340f, i / (float)(Rays - 1)) * Mathf.Deg2Rad;
                float half = (i % 2 == 0 ? 2.2f : 1.4f) * Mathf.Deg2Rad;
                float len = radius * (i % 2 == 0 ? 1.15f : 0.85f);
                rays.SetNextVertex(V(c.x, c.y, WithAlpha(AnimationConfig.SetupRay, 0.22f)));
                rays.SetNextVertex(V(c.x + Mathf.Cos(a - half) * len, c.y + Mathf.Sin(a - half) * len, WithAlpha(AnimationConfig.SetupRay, 0f)));
                rays.SetNextVertex(V(c.x + Mathf.Cos(a + half) * len, c.y + Mathf.Sin(a + half) * len, WithAlpha(AnimationConfig.SetupRay, 0f)));
                rays.SetNextIndex((ushort)(i * 3)); rays.SetNextIndex((ushort)(i * 3 + 1)); rays.SetNextIndex((ushort)(i * 3 + 2));
            }

            // The warm glow: soft rings, brightest behind the spire, fully transparent at the edge (never a disc).
            float[] ringAt = { 0.3f, 0.65f, 1f };
            float[] ringAlpha = { 0.32f, 0.1f, 0f };
            int n = GlowSegments;
            var md = mgc.Allocate(1 + n * ringAt.Length, n * 3 + n * 6 * (ringAt.Length - 1));
            md.SetNextVertex(V(c.x, c.y, WithAlpha(AnimationConfig.SetupGlow, 0.55f)));
            for (int ring = 0; ring < ringAt.Length; ring++)
            for (int s = 0; s < n; s++)
            {
                float a = s / (float)n * Mathf.PI * 2f;
                md.SetNextVertex(V(c.x + Mathf.Cos(a) * radius * ringAt[ring], c.y + Mathf.Sin(a) * radius * ringAt[ring] * 0.8f,
                    WithAlpha(AnimationConfig.SetupGlow, ringAlpha[ring])));
            }
            for (int s = 0; s < n; s++)
            {
                md.SetNextIndex(0); md.SetNextIndex((ushort)(1 + s)); md.SetNextIndex((ushort)(1 + (s + 1) % n));
            }
            for (int ring = 0; ring < ringAt.Length - 1; ring++)
            for (int s = 0; s < n; s++)
            {
                ushort in0 = (ushort)(1 + ring * n + s), in1 = (ushort)(1 + ring * n + (s + 1) % n);
                ushort out0 = (ushort)(in0 + n), out1 = (ushort)(in1 + n);
                md.SetNextIndex(in0); md.SetNextIndex(out0); md.SetNextIndex(out1);
                md.SetNextIndex(out1); md.SetNextIndex(in1); md.SetNextIndex(in0);
            }
        }

        void DrawMandir(MeshGenerationContext mgc)
        {
            var r = mandir.contentRect;
            if (r.width <= 0 || r.height <= 0) return;
            var m = MandirRect(r.width, r.height, Aspect);
            var texture = MandirTexture;
            if (texture != null && BuildGrid())
            {
                var md = mgc.Allocate(gridTint.Length, gridIndices.Length, texture);
                var uv = md.uvRegion;
                for (int row = 0; row <= Rows; row++)
                for (int col = 0; col <= Cols; col++)
                {
                    float u = col / (float)Cols, v = row / (float)Rows;
                    md.SetNextVertex(new Vertex
                    {
                        position = new Vector3(m.x + u * m.width, m.y + v * m.height, Vertex.nearZ),
                        tint = gridTint[row * (Cols + 1) + col],
                        uv = new Vector2(uv.x + u * uv.width, uv.y + (1f - v) * uv.height),   // texture rows start at the bottom
                    });
                }
                md.SetAllIndices(gridIndices);
            }

            // The dark ground at the very bottom (the reference's night ground), over the faint lawn.
            float top = r.height - m.height * 0.22f;
            var ground = mgc.Allocate(4, 6);
            ground.SetNextVertex(V(0, top, WithAlpha(AnimationConfig.SetupGround, 0f)));
            ground.SetNextVertex(V(r.width, top, WithAlpha(AnimationConfig.SetupGround, 0f)));
            ground.SetNextVertex(V(r.width, r.height, WithAlpha(AnimationConfig.SetupGround, 0.7f)));
            ground.SetNextVertex(V(0, r.height, WithAlpha(AnimationConfig.SetupGround, 0.7f)));
            ground.SetNextIndex(0); ground.SetNextIndex(1); ground.SetNextIndex(2);
            ground.SetNextIndex(2); ground.SetNextIndex(3); ground.SetNextIndex(0);
        }

        static Vertex V(float x, float y, Color color) =>
            new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = color };

        static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);
    }
}
