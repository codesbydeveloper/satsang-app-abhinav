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

        /// <summary>
        /// Where the whole 990 × 1760 picture (the Download Image) sits on the stage: Thakorji at his fitted size
        /// (<see cref="FigureFit.Place"/> with <see cref="FigureBoundsFor"/>), then the picture moved as little as possible
        /// so it covers the stage on each side where it is large enough (the window stays inside the picture). It never
        /// depends on the Background, so choosing or changing one never moves or resizes Thakorji. Thakorji's canvas
        /// AND the exact scene layer both use this one placement: the stage shows a window of the Download Image.
        /// </summary>
        public static FigurePlacement Place(ShangarOutfit outfit, FigureArea area)
        {
            var p = FigureFit.Place(ThakorjiShangarCatalog.StageWidth, ThakorjiShangarCatalog.StageHeight, FigureBoundsFor(outfit), area);
            if (p.CanvasWidth <= 0f) return p;
            float dx = Shift(p.CanvasLeft, p.CanvasWidth, area.Width);
            float dy = Shift(p.CanvasTop, p.CanvasHeight, area.Height);
            p.CanvasLeft += dx;
            p.FigureLeft += dx;
            p.CanvasTop += dy;
            p.FigureTop += dy;
            return p;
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
