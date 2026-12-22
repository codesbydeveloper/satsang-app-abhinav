using System;
using UnityEngine;

namespace SatsangSpark.Core
{
    /// <summary>
    /// How the local Thakorji Shangar is SHOWN on the Dressing stage (22 Dec 2026). The client's compositor
    /// (<see cref="ThakorjiShangarCompositor"/>) is unchanged. The preview composes Thakorji without the scene and places
    /// him with <see cref="Place"/>. A chosen Background is cut out of its atlas into its own picture and shown twice behind
    /// him: exactly where it is in the Download Image (same scale and offset as Thakorji), and under that, enlarged to cover
    /// the stage and dimmed, so the stage has no empty edges where the picture is narrower than the stage (chosen 22 Dec
    /// 2026: "exact + soft fill"; at Thakorji's size the picture covers only about 51–71 % of a phone stage's width). Download Image still composes the full 990 × 1760 picture with the scene.
    /// </summary>
    public static class ThakorjiShangarStage
    {
        /// <summary>
        /// Thakorji's part of the 990 × 1760 stage (0..1), used to fit him to the stage height. It depends on the Kalgi
        /// (taller crest) and the Gadi (seat below him), never on the Background.
        /// </summary>
        public static FigureBounds FigureBoundsFor(ShangarOutfit outfit)
        {
            float topY = outfit != null && outfit.Kalgi > 0 ? 10f : 35f;
            float bottomY = outfit != null && outfit.Gadi > 0 ? 1705f : 1565f;
            return new FigureBounds(114f / ThakorjiShangarCatalog.StageWidth, topY / ThakorjiShangarCatalog.StageHeight,
                724f / ThakorjiShangarCatalog.StageWidth, (bottomY - topY) / ThakorjiShangarCatalog.StageHeight);
        }

        /// <summary>The gap between the picture and the category column (dp).</summary>
        public const float ColumnGap = 8f;

        /// <summary>Thakorji's feet and mojaris in the 990 × 1760 picture (stage px): the Save button never covers them.</summary>
        public static readonly Rect FeetArea = new Rect(340f, 1420f, 310f, 145f);

        /// <summary>The Gadi (seat) in the picture (stage px; ThakorjiShangarCatalog "gadi" placement 245, 1502, 500 × 190).</summary>
        public static readonly Rect GadiArea = new Rect(245f, 1502f, 500f, 190f);

        /// <summary>What the Save button must leave free: the feet, and the Gadi when one is chosen.</summary>
        public static Rect GroundArea(ShangarOutfit outfit)
        {
            if (outfit == null || outfit.Gadi <= 0) return FeetArea;
            return Rect.MinMaxRect(Mathf.Min(FeetArea.xMin, GadiArea.xMin), Mathf.Min(FeetArea.yMin, GadiArea.yMin),
                Mathf.Max(FeetArea.xMax, GadiArea.xMax), Mathf.Max(FeetArea.yMax, GadiArea.yMax));
        }

        /// <summary>The right edge of the free area: the category column's left edge minus <see cref="ColumnGap"/>.</summary>
        public static float FreeRight(FigureArea area) =>
            area.RailLeft > 0f ? Mathf.Min(area.Width, area.RailLeft - ColumnGap) : area.Width;

        /// <summary>
        /// Where the whole 990 × 1760 picture (the Download Image) sits on the stage (layout fix 22 Dec 2026):
        /// <list type="number">
        /// <item>Thakorji's size: as <see cref="FigureFit.Place"/> makes it (<see cref="FigureBoundsFor"/>), smaller only
        /// when the whole picture would not fit between the stage's left edge and the column (minus 8 dp).</item>
        /// <item>The picture centred in that free area, so the column never covers the scene.</item>
        /// <item>Feet near the bottom (FigureFit), then the picture moved up or down as little as possible so it covers the
        /// stage height where it is tall enough (the window stays inside the picture).</item>
        /// <item>The Save button never covers the feet or the Gadi, and the Full view button never covers the picture
        /// and the Save Shangar icon below it (they need <see cref="FullViewRoom"/> left of or <see cref="IconStackRoom"/> above it): the picture moves right (at most to the free area's
        /// edge); only if that is not enough, it gets just as much smaller as needed.</item>
        /// </list>
        /// It never depends on the Background, so choosing or changing one never moves or resizes Thakorji. Thakorji's canvas
        /// AND the exact scene layer both use this one placement: the stage shows a window of the Download Image.
        /// </summary>
        public static FigurePlacement Place(ShangarOutfit outfit, FigureArea area)
        {
            var bounds = FigureBoundsFor(outfit);
            var fitted = FigureFit.Place(ThakorjiShangarCatalog.StageWidth, ThakorjiShangarCatalog.StageHeight, bounds, area);
            if (fitted.CanvasWidth <= 0f) return fitted;
            const float w = ThakorjiShangarCatalog.StageWidth;
            float freeRight = FreeRight(area);
            if (freeRight <= 0f) return default;
            float scale = Mathf.Min(fitted.Scale, freeRight / w);
            var p = At(bounds, area, scale, (freeRight - w * scale) / 2f);

            var ground = GroundArea(outfit);
            bool save = SaveCovers(p, ground, area), button = !FullViewFits(p);
            float need = float.NegativeInfinity;
            if (save) need = area.SaveRight + FigureFit.Gap - ground.xMin * scale;   // the ground's left edge right of Save
            if (button) need = Mathf.Max(need, FullViewRoom);                         // room for the button left of it
            if (need <= p.CanvasLeft) return p;
            if (need <= freeRight - w * scale) return At(bounds, area, scale, need);
            // Moving right is not enough: just as much smaller as needed, the picture at the free area's right edge.
            if (save) scale = Mathf.Min(scale, (freeRight - area.SaveRight - FigureFit.Gap) / (w - ground.xMin));
            if (button) scale = Mathf.Min(scale, (freeRight - FullViewRoom) / w);
            if (scale <= 0f) return default;
            return At(bounds, area, scale, freeRight - w * scale);
        }

        /// <summary>The placement at <paramref name="scale"/> with the picture's left edge at <paramref name="canvasLeft"/>.</summary>
        static FigurePlacement At(FigureBounds bounds, FigureArea area, float scale, float canvasLeft)
        {
            const float w = ThakorjiShangarCatalog.StageWidth, h = ThakorjiShangarCatalog.StageHeight;
            float margin = area.Height * FigureFit.MarginShare;
            var p = new FigurePlacement
            {
                Scale = scale,
                CanvasWidth = w * scale,
                CanvasHeight = h * scale,
                FigureWidth = bounds.W * w * scale,
                FigureHeight = bounds.H * h * scale,
                CanvasLeft = canvasLeft,
            };
            p.FigureTop = area.Height - margin - p.FigureHeight;   // feet near the bottom, as FigureFit
            p.CanvasTop = p.FigureTop - bounds.Y * p.CanvasHeight;
            float dy = Shift(p.CanvasTop, p.CanvasHeight, area.Height);
            p.CanvasTop += dy;
            p.FigureTop += dy;
            p.FigureLeft = p.CanvasLeft + bounds.X * p.CanvasWidth;
            return p;
        }

        /// <summary>True when the Save button (bottom-left) would cover the ground area (feet / Gadi) at this placement.</summary>
        public static bool SaveCovers(FigurePlacement p, Rect ground, FigureArea area)
        {
            if (area.SaveRight <= 0f) return false;
            var g = ToScreen(p, ground);
            return g.xMin < area.SaveRight + FigureFit.Gap - 0.01f && g.yMax > area.SaveTop + 0.01f;
        }

        /// <summary>A rectangle of the picture (stage px) on the stage (dp).</summary>
        public static Rect ToScreen(FigurePlacement p, Rect stageRect)
        {
            var min = ToScreen(p, stageRect.xMin, stageRect.yMin);
            return new Rect(min.x, min.y, stageRect.width * p.Scale, stageRect.height * p.Scale);
        }

        /// <summary>The Full view button's visible circle (dp) and its gap from the stage edges. The Save Shangar icon
        /// (local Shangar, 22 Dec 2026) is the same size, <see cref="IconGap"/> below it.</summary>
        public const float FullViewSize = 32f;
        public const float FullViewInset = 4f;

        /// <summary>The gap (dp) between the Full view circle and the Save Shangar circle below it.</summary>
        public const float IconGap = 8f;

        /// <summary>The height (dp) of the two icons stacked: Full view, the gap, Save Shangar.</summary>
        public const float IconStackHeight = 2f * FullViewSize + IconGap;

        /// <summary>The strip (dp) the icons need beside the picture: 2 dp, the circle, 2 dp.</summary>
        public const float FullViewRoom = FullViewSize + 4f;

        /// <summary>The strip (dp) the stacked icons need above the picture: 2 dp, both circles and the gap, 2 dp.</summary>
        public const float IconStackRoom = IconStackHeight + 4f;

        /// <summary>True when the icons fit left of or above the picture (<see cref="FullViewSpot"/> then never covers it).</summary>
        public static bool FullViewFits(FigurePlacement p) => p.CanvasLeft >= FullViewRoom - 0.01f || p.CanvasTop >= IconStackRoom - 0.01f;

        /// <summary>
        /// Where the Full view button's circle goes (its top-left, stage dp), with the Save Shangar icon right below it
        /// (<see cref="SaveSpot"/>): the stage's top-left corner when the two are clear of the picture there; else just
        /// left of the picture, else just above it; else (both strips too narrow) the very corner (<see cref="Place"/>
        /// keeps the room free, so that only happens for odd sizes). So they never cover Thakorji or the scene's arch.
        /// </summary>
        public static Vector2 FullViewSpot(FigurePlacement p)
        {
            const float size = FullViewSize, edge = 2f;
            var corner = new Vector2(FullViewInset, FullViewInset);
            if (corner.x + size <= p.CanvasLeft - edge || corner.y + IconStackHeight <= p.CanvasTop - edge) return corner;
            if (p.CanvasLeft - edge - size >= edge - 0.01f) return new Vector2(Mathf.Max(0f, p.CanvasLeft - edge - size), FullViewInset);
            if (p.CanvasTop - edge - IconStackHeight >= edge - 0.01f) return new Vector2(FullViewInset, Mathf.Max(0f, p.CanvasTop - edge - IconStackHeight));
            return new Vector2(edge, edge);
        }

        /// <summary>Where the Save Shangar icon's circle goes (local Shangar): directly below the Full view circle.</summary>
        public static Vector2 SaveSpot(FigurePlacement p)
        {
            var spot = FullViewSpot(p);
            return new Vector2(spot.x, spot.y + FullViewSize + IconGap);
        }

        /// <summary>
        /// How far to move a span [start, start + size] so it covers [0, box]: the smallest move, and none when the span
        /// is smaller than the box (then the soft fill shows beside it) or already covers it.
        /// </summary>
        public static float Shift(float start, float size, float box)
        {
            if (size < box) return 0f;
            if (start > 0f) return -start;
            if (start + size < box) return box - (start + size);
            return 0f;
        }

        /// <summary>A point of the 990 × 1760 picture (stage pixels, top-left origin) on the stage (dp), for a placement.</summary>
        public static Vector2 ToScreen(FigurePlacement p, float stageX, float stageY) =>
            new Vector2(p.CanvasLeft + stageX * p.Scale, p.CanvasTop + stageY * p.Scale);

        /// <summary>The exact scene layer's box: the whole picture, as Thakorji's canvas (the compositor stretches the scene over it).</summary>
        public static Rect SceneRect(FigurePlacement p) => new Rect(p.CanvasLeft, p.CanvasTop, p.CanvasWidth, p.CanvasHeight);

        /// <summary>The chosen Background part, or null when none is chosen (Scene &lt; 0).</summary>
        public static ShangarPart ScenePart(ShangarOutfit outfit)
        {
            if (outfit == null || outfit.Scene < 0) return null;
            var part = ThakorjiShangarCatalog.GetPart("scene", outfit.Scene);
            return part == null || part.IsNone || part.Crop.IsEmpty ? null : part;
        }

        /// <summary>
        /// Copies <paramref name="crop"/> (top-left origin, as in the catalog) out of <paramref name="sheet"/> into a
        /// crop-sized pixel buffer in Unity's bottom-up row order, ready for Texture2D.SetPixels32. Pixels are copied as
        /// they are: no scaling, no stretching.
        /// </summary>
        public static Color32[] CropPixels(ShangarSheetPixels sheet, AtlasRect crop)
        {
            if (!sheet.IsValid || crop.IsEmpty) return null;
            var pixels = new Color32[crop.W * crop.H];
            for (int r = 0; r < crop.H; r++)   // r = destination row, 0 = bottom
            {
                int sheetY = Mathf.Clamp(crop.Y + crop.H - 1 - r, 0, sheet.Height - 1);   // from the top
                int src = (sheet.Height - 1 - sheetY) * sheet.Width;
                for (int c = 0; c < crop.W; c++)
                    pixels[r * crop.W + c] = sheet.Pixels[src + Mathf.Clamp(crop.X + c, 0, sheet.Width - 1)];
            }
            return pixels;
        }

        /// <summary>
        /// Where a <paramref name="imageWidth"/> × <paramref name="imageHeight"/> picture is drawn with cover scaling in a
        /// box: centred, aspect kept, at least as large as the box on both sides (the edges outside the box are cropped).
        /// The same rule as USS background-size: cover.
        /// </summary>
        public static Rect Cover(float boxWidth, float boxHeight, float imageWidth, float imageHeight)
        {
            if (boxWidth <= 0f || boxHeight <= 0f || imageWidth <= 0f || imageHeight <= 0f) return default;
            float scale = Math.Max(boxWidth / imageWidth, boxHeight / imageHeight);
            float w = imageWidth * scale, h = imageHeight * scale;
            return new Rect((boxWidth - w) * 0.5f, (boxHeight - h) * 0.5f, w, h);
        }
    }
}
