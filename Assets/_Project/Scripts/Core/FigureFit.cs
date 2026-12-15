using System;
using System.Globalization;

namespace SatsangSpark.Core
{
    /// <summary>The visible (non-transparent) part of a picture, as shares of its canvas (0–1, origin top-left).</summary>
    public struct FigureBounds
    {
        public float X, Y, W, H;

        public FigureBounds(float x, float y, float w, float h)
        {
            X = x;
            Y = y;
            W = w;
            H = h;
        }

        /// <summary>The whole canvas (used until the base picture is measured, or when it is fully transparent).</summary>
        public static readonly FigureBounds Whole = new FigureBounds(0f, 0f, 1f, 1f);

        public bool IsEmpty => W <= 0f || H <= 0f;

        public override string ToString() =>
            string.Format(CultureInfo.InvariantCulture, "({0:0.###}, {1:0.###}) {2:0.###} × {3:0.###}", X, Y, W, H);
    }

    /// <summary>
    /// The dressing screen's stage (dp, origin top-left) and what lies over it: the category column on the right and the
    /// Save Shangar button at the bottom-left. 0 = not there.
    /// </summary>
    public struct FigureArea
    {
        public float Width, Height;
        public float RailLeft;              // x where the category column starts (0 = no column)
        public float SaveRight, SaveTop;    // the Save button's right edge and top (SaveRight 0 = no button)

        public bool IsValid => Width > 0f && Height > 0f;

        public bool Same(FigureArea o, float tolerance) =>
            Math.Abs(Width - o.Width) <= tolerance && Math.Abs(Height - o.Height) <= tolerance
            && Math.Abs(RailLeft - o.RailLeft) <= tolerance && Math.Abs(SaveRight - o.SaveRight) <= tolerance
            && Math.Abs(SaveTop - o.SaveTop) <= tolerance;
    }

    /// <summary>Where the whole layer stack (the canvas) goes on the stage, and where the figure ends up (dp).</summary>
    public struct FigurePlacement
    {
        public float CanvasLeft, CanvasTop, CanvasWidth, CanvasHeight;
        public float FigureLeft, FigureTop, FigureWidth, FigureHeight;

        /// <summary>dp per canvas pixel (the same for the base and every item layer).</summary>
        public float Scale;

        public float FigureRight => FigureLeft + FigureWidth;
        public float FigureBottom => FigureTop + FigureHeight;

        public override string ToString() =>
            string.Format(CultureInfo.InvariantCulture, "canvas ({0:0.#}, {1:0.#}) {2:0.#} × {3:0.#}; figure ({4:0.#}, {5:0.#}) {6:0.#} × {7:0.#}",
                CanvasLeft, CanvasTop, CanvasWidth, CanvasHeight, FigureLeft, FigureTop, FigureWidth, FigureHeight);
    }

    /// <summary>
    /// The idol as large as the dressing stage allows (client, 14 Dec 2026): the square canvas (e.g. 2048 × 2048 with a
    /// tall, narrow figure in the middle) used to be fitted to the stage WIDTH, so the figure looked small with empty
    /// space above and beside it. Now the base picture's visible bounds are fitted into the stage HEIGHT with a small
    /// margin (<see cref="MarginShare"/> top and bottom), the feet near the bottom of the arch, centred left of the
    /// category column and never under it or under the Save button (the figure shrinks only if the free width needs it).
    /// One transform moves the whole canvas, so every item layer stays aligned with the base; the canvas' empty sides may
    /// be cut off by the stage. Pure maths (no Unity), tested in DressUpFigureFit14DecTests.
    /// </summary>
    public static class FigureFit
    {
        /// <summary>Free space above the head and below the feet, as a share of the stage height.</summary>
        public const float MarginShare = 0.04f;

        /// <summary>Space kept between the figure and the category column / the Save button (dp).</summary>
        public const float Gap = 6f;

        /// <summary>A pixel with an alpha above this (0–255) is part of the figure (soft edges and specks below it are not).</summary>
        public const byte AlphaThreshold = 8;

        /// <summary>The base picture is measured at most this large (one small readable copy per file, then cached).</summary>
        public const int MeasurePixels = 512;

        /// <summary>
        /// The figure in the server's placeholder base (a grey doll with a soft halo and a caption, dressupPlaceholders.js). The
        /// halo and the caption fill the whole canvas, so measuring them would make the figure tiny (15 Dec 2026).
        /// </summary>
        public static readonly FigureBounds PlaceholderFigure = new FigureBounds(0.21f, 0.145f, 0.58f, 0.765f);

        /// <summary>
        /// Places the canvas (<paramref name="canvasWidth"/> × <paramref name="canvasHeight"/> px) so that
        /// <paramref name="bounds"/> fills the stage height (minus the margins), centred in the free width.
        /// </summary>
        public static FigurePlacement Place(int canvasWidth, int canvasHeight, FigureBounds bounds, FigureArea area)
        {
            if (!area.IsValid || canvasWidth <= 0 || canvasHeight <= 0) return default;
            if (bounds.IsEmpty) bounds = FigureBounds.Whole;

            float figureW = bounds.W * canvasWidth, figureH = bounds.H * canvasHeight;   // canvas pixels
            float margin = area.Height * MarginShare;

            // The free width: right of the Save button (it sits at the bottom, beside the feet), left of the column.
            float right = area.RailLeft > 0f ? Math.Min(area.Width, area.RailLeft - Gap) : area.Width;
            float left = area.SaveRight > 0f && area.SaveTop < area.Height - margin ? area.SaveRight + Gap : 0f;
            float freeW = Math.Max(1f, right - left);

            float scale = (area.Height - 2f * margin) / figureH;                // fill the height …
            if (figureW * scale > freeW) scale = freeW / figureW;               // … unless the free width is narrower
            if (scale <= 0f) return default;

            var p = new FigurePlacement { Scale = scale, FigureWidth = figureW * scale, FigureHeight = figureH * scale };
            // Centred left of the column, then moved right just enough to clear the Save button.
            float centre = Clamp(right / 2f, left + p.FigureWidth / 2f, right - p.FigureWidth / 2f);
            p.FigureLeft = centre - p.FigureWidth / 2f;
            p.FigureTop = area.Height - margin - p.FigureHeight;               // feet near the bottom of the arch
            p.CanvasWidth = canvasWidth * scale;
            p.CanvasHeight = canvasHeight * scale;
            p.CanvasLeft = p.FigureLeft - bounds.X * p.CanvasWidth;
            p.CanvasTop = p.FigureTop - bounds.Y * p.CanvasHeight;
            return p;
        }

        static float Clamp(float v, float min, float max) => max < min ? min : Math.Max(min, Math.Min(max, v));

        /// <summary>
        /// The visible bounds of a picture: every pixel whose alpha is above <see cref="AlphaThreshold"/>.
        /// <paramref name="alphaAt"/> gives the alpha of pixel index <c>y * width + x</c>; <paramref name="bottomUp"/> =
        /// row 0 is the bottom (Unity's GetPixels32). Fully transparent → <see cref="FigureBounds.Whole"/>.
        /// </summary>
        public static FigureBounds VisibleBounds(int width, int height, Func<int, byte> alphaAt, bool bottomUp)
        {
            if (width <= 0 || height <= 0 || alphaAt == null) return FigureBounds.Whole;
            int minX = width, maxX = -1, minRow = height, maxRow = -1;
            for (int row = 0; row < height; row++)
            {
                int start = row * width;
                for (int x = 0; x < width; x++)
                {
                    if (alphaAt(start + x) <= AlphaThreshold) continue;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (row < minRow) minRow = row;
                    if (row > maxRow) maxRow = row;
                }
            }
            if (maxX < 0) return FigureBounds.Whole;
            int top = bottomUp ? height - 1 - maxRow : minRow;
            int bottom = bottomUp ? height - 1 - minRow : maxRow;
            return new FigureBounds((float)minX / width, (float)top / height, (float)(maxX - minX + 1) / width, (float)(bottom - top + 1) / height);
        }
    }
}
