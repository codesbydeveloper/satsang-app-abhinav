using System;
using System.Collections.Generic;
using UnityEngine;

namespace SatsangSpark.Core
{
    /// <summary>Pixel buffer wrapper (top-left origin helpers over Unity's bottom-up Color32[] layout).</summary>
    public readonly struct ShangarSheetPixels
    {
        public readonly int Width;
        public readonly int Height;
        public readonly Color32[] Pixels;   // Unity bottom-up row 0 = bottom

        public ShangarSheetPixels(int width, int height, Color32[] pixels)
        {
            Width = width;
            Height = height;
            Pixels = pixels;
        }

        public bool IsValid => Width > 0 && Height > 0 && Pixels != null && Pixels.Length >= Width * Height;
    }

    /// <summary>
    /// Pure C# port of thakorji-kids's SevaStage compositor (games/nitya-seva/stage.js).
    /// Composites Thakorji's murti, vastra, mukut, kalgi, ornaments, mojaris, chhadi staffs, gadi, shadows and
    /// backgrounds on the exact 990 × 1760 coordinate system — including the anti-aliased Bezier occlusion cutouts
    /// (arms, long-sleeve raised palm, trouser-into-shoe tuck, ankles, toes, and hand grip) so every dress and
    /// offering fits cleanly on the murti.
    /// </summary>
    public sealed class ThakorjiShangarCompositor
    {
        public const int StageW = ThakorjiShangarCatalog.StageWidth;
        public const int StageH = ThakorjiShangarCatalog.StageHeight;

        const float KalgiScale = 0.87f;
        const float KalgiPivotX = 495f;
        const float KalgiPivotY = 1660f;

        // alignMurti (-20, -120, 1144, 2288 in 1100 × 2200) drawn at (111, 180, 768, 1536) in 990 × 1760 stage space:
        const float MurtiClipX0 = 111f, MurtiClipY0 = 180f, MurtiClipX1 = 111f + 768f, MurtiClipY1 = 180f + 1536f;
        const float MurtiDrawX = 111f - 20f * (768f / 1100f);
        const float MurtiDrawY = 180f - 120f * (1536f / 2200f);
        const float MurtiDrawW = 1144f * (768f / 1100f);
        const float MurtiDrawH = 2288f * (1536f / 2200f);

        readonly Func<string, ShangarSheetPixels> sheetProvider;

        // Precomputed 990 × 1760 anti-aliased occlusion masks (0 = draw normally, 255 = excluded by cutout).
        static readonly object MaskLock = new object();
        static byte[] armsMask;
        static byte[] longSleevePalmMask;
        static byte[] gripMask;
        static byte[] lenghaShoeTuckMask;

        public ThakorjiShangarCompositor(Func<string, ShangarSheetPixels> sheetProvider)
        {
            this.sheetProvider = sheetProvider ?? throw new ArgumentNullException(nameof(sheetProvider));
        }

        /// <summary>
        /// Renders <paramref name="outfit"/> into a <paramref name="outWidth"/> × <paramref name="outHeight"/> bottom-up
        /// Unity Color32 buffer. Set <paramref name="includeScene"/> false to keep a transparent background behind Thakorji.
        /// </summary>
        public Color32[] ComposePixels(ShangarOutfit outfit, int outWidth = 495, int outHeight = 880, bool includeScene = true)
        {
            outfit ??= new ShangarOutfit();
            EnsureMasks();
            var canvas = new Color32[outWidth * outHeight];
            float sx = outWidth / (float)StageW;
            float sy = outHeight / (float)StageH;

            // 1. Optional scene background (unscaled by kalgi)
            if (includeScene && outfit.Scene >= 0)
            {
                var scenePart = ThakorjiShangarCatalog.GetPart("scene", outfit.Scene);
                if (scenePart != null && !scenePart.IsNone)
                    DrawPart(canvas, outWidth, outHeight, sx, sy, scenePart, scenePart.Placements[0], 1f, null, null);
            }

            float kScale = outfit.Kalgi > 0 ? KalgiScale : 1f;
            float floor = outfit.Shoes > 0 ? 1552f : 1543f;

            // 2. Gadi shadow & Gadi
            if (outfit.Gadi > 0)
            {
                DrawRadialShadow(canvas, outWidth, outHeight, sx, sy, 495f, 1660f, 321f, 55f, 0.46f, kScale);
                DrawGroup(canvas, outWidth, outHeight, sx, sy, "gadi", outfit.Gadi, kScale, null, null);
            }

            // 3. Floor & foot shadows
            DrawRadialShadow(canvas, outWidth, outHeight, sx, sy, 495f, floor - 4f, outfit.Gadi > 0 ? 196f : 270f, 35f, 0.32f, kScale);
            DrawRadialShadow(canvas, outWidth, outHeight, sx, sy, 419f, floor, 92f, 16f, 0.59f, kScale);
            DrawRadialShadow(canvas, outWidth, outHeight, sx, sy, 568f, floor, 92f, 16f, 0.59f, kScale);

            // 4. Staff shadow
            var handPart = ThakorjiShangarCatalog.GetPart("hand", outfit.Hand);
            bool isStaff = handPart != null && handPart.Sheet == "tk-staffs";
            float staffFloor = outfit.Gadi > 0 ? 1666f : 1571f;
            float tiltDeg = outfit.Gadi > 0 ? 6f : 7f;
            float tiltRad = tiltDeg * Mathf.Deg2Rad;
            if (isStaff)
            {
                float tipX = 145f + (staffFloor - 850f) * Mathf.Tan(tiltRad);
                DrawRadialShadow(canvas, outWidth, outHeight, sx, sy, tipX, staffFloor, 32f, 8f, 0.58f, kScale);
            }

            // 5. Khes (draped behind murti)
            if (outfit.Khes > 0)
                DrawGroup(canvas, outWidth, outHeight, sx, sy, "khes", outfit.Khes, kScale, null, null);

            // 6. Murti (with ankle/toe cutouts when lengha or shoes are worn)
            DrawMurti(canvas, outWidth, outHeight, sx, sy, kScale, outfit.Lengha > 0, outfit.Shoes > 0);

            // 7. Churidar (lengha): clipped behind arms, and tucked into mojaris when shoes are worn
            if (outfit.Lengha > 0)
            {
                byte[] tuckMask = outfit.Shoes > 0 ? lenghaShoeTuckMask : null;
                DrawGroup(canvas, outWidth, outHeight, sx, sy, "lengha", outfit.Lengha, kScale, armsMask, tuckMask);
            }

            // 8. Ghagharo (skirt): clipped behind arms, with soft grounded drop shadow
            if (outfit.Skirt > 0)
            {
                DrawGroupShadow(canvas, outWidth, outHeight, sx, sy, "skirt", outfit.Skirt, kScale, armsMask, 0f, 4f, 0.28f);
                DrawGroup(canvas, outWidth, outHeight, sx, sy, "skirt", outfit.Skirt, kScale, armsMask, null);
            }

            // 9. Top: long-sleeve tunics keep only the raised palm in front; short sleeves keep both arms in front
            if (outfit.Top > 0)
            {
                var topPart = ThakorjiShangarCatalog.GetPart("top", outfit.Top);
                if (topPart != null && !topPart.IsNone)
                {
                    byte[] topCutout = topPart.Sheet == "tk-tunics" ? longSleevePalmMask : armsMask;
                    DrawPartShadow(canvas, outWidth, outHeight, sx, sy, topPart, topPart.Placements[0], kScale, topCutout, 0f, 3f, 0.22f);
                    DrawPart(canvas, outWidth, outHeight, sx, sy, topPart, topPart.Placements[0], kScale, topCutout, null);
                }
            }

            // 10. Mukut & pagh
            if (outfit.Head > 0)
                DrawGroup(canvas, outWidth, outHeight, sx, sy, "head", outfit.Head, kScale, null, null);

            // 11. Kalgi (seated dynamically on shorter crowns as well as taller crests)
            if (outfit.Kalgi > 0)
            {
                var crown = ThakorjiShangarCatalog.GetPart("head", outfit.Head);
                float crownTop = crown != null && crown.Placements.Length > 0 ? crown.Placements[0].Y : 0f;
                float dy = Math.Max(0f, crownTop - 65f);
                var kalgiPart = ThakorjiShangarCatalog.GetPart("kalgi", outfit.Kalgi);
                if (kalgiPart != null && !kalgiPart.IsNone)
                {
                    foreach (var pl in kalgiPart.Placements)
                        DrawPart(canvas, outWidth, outHeight, sx, sy, kalgiPart, new StagePlacement(pl.X, pl.Y + dy, pl.W, pl.H, pl.AngleDeg), kScale, null, null);
                }
            }

            // 12. Earrings (left + right ear)
            if (outfit.Earrings > 0)
                DrawGroup(canvas, outWidth, outHeight, sx, sy, "earrings", outfit.Earrings, kScale, null, null);

            // 13. Footwear (left & right halves split from mojaris atlas)
            if (outfit.Shoes > 0)
                DrawFootwear(canvas, outWidth, outHeight, sx, sy, outfit, kScale);

            // 14. Haar (necklace)
            if (outfit.Haar > 0)
                DrawGroup(canvas, outWidth, outHeight, sx, sy, "haar", outfit.Haar, kScale, null, null);

            // 15. Flowers (garland)
            if (outfit.Flowers > 0)
                DrawGroup(canvas, outWidth, outHeight, sx, sy, "flowers", outfit.Flowers, kScale, null, null);

            // 16. Jewelry (hathphool index 2 = unclipped; waist belts index >= 3 = clipped behind arms)
            if (outfit.Jewelry > 0)
                DrawGroup(canvas, outWidth, outHeight, sx, sy, "jewelry", outfit.Jewelry, kScale, outfit.Jewelry >= 3 ? armsMask : null, null);

            // 17. Hand item (flower stem or tilted chhadi staff), tucked cleanly behind the fingers (grip cutout)
            if (outfit.Hand > 0 && handPart != null && !handPart.IsNone)
            {
                if (isStaff)
                {
                    float length = (staffFloor - 850f) / Mathf.Cos(tiltRad) + 365f;
                    float dy = length * 0.5f - 360f;
                    float cx = 145f + dy * Mathf.Sin(tiltRad);
                    float cy = 850f + dy * Mathf.Cos(tiltRad);
                    var staffPlacement = new StagePlacement(cx - 68.5f, cy - length * 0.5f, 137f, length, -tiltDeg);
                    DrawPart(canvas, outWidth, outHeight, sx, sy, handPart, staffPlacement, kScale, gripMask, null);
                }
                else
                {
                    foreach (var pl in handPart.Placements)
                        DrawPart(canvas, outWidth, outHeight, sx, sy, handPart, pl, kScale, gripMask, null);
                }
            }

            return canvas;
        }

        /// <summary>Renders an item's cropped icon into a square <paramref name="size"/> × <paramref name="size"/> texture.</summary>
        public Color32[] RenderIconPixels(ShangarPart part, int size = 128)
        {
            var pixels = new Color32[size * size];
            if (part == null || part.IsNone) return pixels;
            var sheet = sheetProvider(part.Sheet);
            if (!sheet.IsValid) return pixels;
            var crop = part.IconCrop;
            if (crop.IsEmpty) return pixels;
            float scale = size * 0.92f / Math.Max(crop.W, crop.H);
            float dw = crop.W * scale, dh = crop.H * scale;
            float dx = (size - dw) * 0.5f, dy = (size - dh) * 0.5f;
            BlitSprite(pixels, size, size, sheet, crop, dx, dy, dw, dh, 0f, 1f, 1f, 1f, null, null, null, 0f, false);
            return pixels;
        }

        void DrawMurti(Color32[] canvas, int outW, int outH, float sx, float sy, float kScale, bool clipAnkles, bool clipToes)
        {
            var sheet = sheetProvider(ThakorjiShangarCatalog.MurtiSheet);
            if (!sheet.IsValid) return;
            var crop = new AtlasRect(0, 0, sheet.Width, sheet.Height);

            // Transform clip box and draw rect into output pixels
            float x0 = StageToOutX(MurtiClipX0, kScale, sx), x1 = StageToOutX(MurtiClipX1, kScale, sx);
            float y0 = StageToOutY(MurtiClipY0, kScale, sy), y1 = StageToOutY(MurtiClipY1, kScale, sy);
            int minPx = Math.Max(0, (int)Math.Floor(x0));
            int maxPx = Math.Min(outW - 1, (int)Math.Ceiling(x1));
            int minPy = Math.Max(0, (int)Math.Floor(y0));
            int maxPy = Math.Min(outH - 1, (int)Math.Ceiling(y1));

            float invK = 1f / kScale;
            for (int py = minPy; py <= maxPy; py++)
            {
                float stageY = UnscaleY((py + 0.5f) / sy, invK);
                if (stageY < MurtiClipY0 || stageY > MurtiClipY1) continue;
                float v = (stageY - MurtiDrawY) / MurtiDrawH;
                if (v < 0f || v >= 1f) continue;
                float imgY = v * crop.H - 0.5f;

                int dstRow = (outH - 1 - py) * outW;
                for (int px = minPx; px <= maxPx; px++)
                {
                    float stageX = UnscaleX((px + 0.5f) / sx, invK);
                    if (stageX < MurtiClipX0 || stageX > MurtiClipX1) continue;
                    // Exact rect cutouts from stage.js: lengha ankles & shoe toes
                    if (clipAnkles && stageX >= 335f && stageX <= 654f && stageY >= 946f && stageY <= 1200f) continue;
                    if (clipToes && stageX >= 326f && stageX <= 664f && stageY >= 1472f && stageY <= 1560f) continue;

                    float u = (stageX - MurtiDrawX) / MurtiDrawW;
                    if (u < 0f || u >= 1f) continue;
                    var sample = SampleBilinear(sheet, crop, u * crop.W - 0.5f, imgY);
                    if (sample.a == 0) continue;
                    int di = dstRow + px;
                    canvas[di] = sample.a == 255 ? sample : ShangarCompositor.Over(sample, canvas[di]);
                }
            }
        }

        void DrawFootwear(Color32[] canvas, int outW, int outH, float sx, float sy, ShangarOutfit outfit, float kScale)
        {
            var pair = ThakorjiShangarCatalog.GetPart("shoes", outfit.Shoes);
            if (pair == null || pair.IsNone) return;
            var sheet = sheetProvider(pair.Sheet);
            if (!sheet.IsValid) return;

            var c = pair.Crop;
            int split = c.W / 2;
            bool hasLengha = outfit.Lengha > 0;
            float width = hasLengha ? 128f : 120f;
            float height = hasLengha ? 113f : 106f;
            float left = hasLengha ? 418f : 419f;
            float right = hasLengha ? 570f : 568f;

            var leftCrop = new AtlasRect(c.X, c.Y, split, c.H);
            var rightCrop = new AtlasRect(c.X + split, c.Y, c.W - split, c.H);
            BlitSprite(canvas, outW, outH, sheet, leftCrop, left - width * 0.5f, 1557f - height, width, height, 1f, sx, sy, kScale, null, null, null, 0f, false);
            BlitSprite(canvas, outW, outH, sheet, rightCrop, right - width * 0.5f, 1557f - height, width, height, -1f, sx, sy, kScale, null, null, null, 0f, false);
        }

        void DrawGroup(Color32[] canvas, int outW, int outH, float sx, float sy, string groupKey, int index,
            float kScale, byte[] maskA, byte[] maskB)
        {
            var part = ThakorjiShangarCatalog.GetPart(groupKey, index);
            if (part == null || part.IsNone) return;
            foreach (var pl in part.Placements)
                DrawPart(canvas, outW, outH, sx, sy, part, pl, kScale, maskA, maskB);
        }

        void DrawGroupShadow(Color32[] canvas, int outW, int outH, float sx, float sy, string groupKey, int index,
            float kScale, byte[] maskA, float dx, float dy, float opacity)
        {
            var part = ThakorjiShangarCatalog.GetPart(groupKey, index);
            if (part == null || part.IsNone) return;
            foreach (var pl in part.Placements)
                DrawPartShadow(canvas, outW, outH, sx, sy, part, pl, kScale, maskA, dx, dy, opacity);
        }

        void DrawPart(Color32[] canvas, int outW, int outH, float sx, float sy, ShangarPart part, StagePlacement pl,
            float kScale, byte[] maskA, byte[] maskB)
        {
            var sheet = sheetProvider(part.Sheet);
            if (!sheet.IsValid) return;
            BlitSprite(canvas, outW, outH, sheet, part.Crop, pl.X, pl.Y, pl.W, pl.H, pl.AngleDeg, sx, sy, kScale, maskA, maskB, null, 0f, false);
        }

        void DrawPartShadow(Color32[] canvas, int outW, int outH, float sx, float sy, ShangarPart part, StagePlacement pl,
            float kScale, byte[] maskA, float dx, float dy, float opacity)
        {
            var sheet = sheetProvider(part.Sheet);
            if (!sheet.IsValid) return;
            var tint = new Color32(60, 23, 4, 255);
            BlitSprite(canvas, outW, outH, sheet, part.Crop, pl.X + dx, pl.Y + dy, pl.W, pl.H, pl.AngleDeg, sx, sy, kScale, maskA, null, tint, opacity, true);
        }

        static void BlitSprite(Color32[] canvas, int outW, int outH, ShangarSheetPixels sheet, AtlasRect crop,
            float x, float y, float w, float h, float angleDeg, float sx, float sy, float kScale,
            byte[] maskA, byte[] maskB, Color32? shadowTint, float shadowOpacity, bool isShadow)
        {
            if (w <= 0f || h <= 0f || crop.IsEmpty) return;

            float cx = x + w * 0.5f;
            float cy = y + h * 0.5f;
            float hw = w * 0.5f;
            float hh = h * 0.5f;
            float rad = angleDeg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);

            // Compute axis-aligned bounding box of rotated placement in stage space
            float ex = Math.Abs(hw * cos) + Math.Abs(hh * sin);
            float ey = Math.Abs(hw * sin) + Math.Abs(hh * cos);
            float ox0 = StageToOutX(cx - ex, kScale, sx);
            float ox1 = StageToOutX(cx + ex, kScale, sx);
            float oy0 = StageToOutY(cy - ey, kScale, sy);
            float oy1 = StageToOutY(cy + ey, kScale, sy);

            int minPx = Math.Max(0, (int)Math.Floor(ox0));
            int maxPx = Math.Min(outW - 1, (int)Math.Ceiling(ox1));
            int minPy = Math.Max(0, (int)Math.Floor(oy0));
            int maxPy = Math.Min(outH - 1, (int)Math.Ceiling(oy1));
            if (minPx > maxPx || minPy > maxPy) return;

            float invK = 1f / kScale;
            float invW = 1f / w;
            float invH = 1f / h;
            Color32 tint = shadowTint ?? default;

            for (int py = minPy; py <= maxPy; py++)
            {
                float stageY = UnscaleY((py + 0.5f) / sy, invK);
                int my = (int)Math.Floor(stageY);
                bool maskRowOk = my >= 0 && my < StageH;
                int maskRow = maskRowOk ? my * StageW : -1;
                int dstRow = (outH - 1 - py) * outW;

                for (int px = minPx; px <= maxPx; px++)
                {
                    float stageX = UnscaleX((px + 0.5f) / sx, invK);

                    // Inverse rotate into sprite-local [-hw..hw, -hh..hh]
                    float dx = stageX - cx;
                    float dy = stageY - cy;
                    float lx = dx * cos + dy * sin;
                    float ly = -dx * sin + dy * cos;
                    float u = (lx + hw) * invW;
                    float v = (ly + hh) * invH;
                    if (u < 0f || u >= 1f || v < 0f || v >= 1f) continue;

                    // Check anti-aliased cutout masks (in unscaled 990 × 1760 stage space)
                    int keepAlpha = 255;
                    if (maskRowOk && (maskA != null || maskB != null))
                    {
                        int mx = (int)Math.Floor(stageX);
                        if (mx >= 0 && mx < StageW)
                        {
                            int mi = maskRow + mx;
                            if (maskA != null)
                            {
                                byte cut = maskA[mi];
                                if (cut == 255) continue;
                                if (cut > 0) keepAlpha = (keepAlpha * (255 - cut)) / 255;
                            }
                            if (maskB != null)
                            {
                                byte cut = maskB[mi];
                                if (cut == 255) continue;
                                if (cut > 0) keepAlpha = (keepAlpha * (255 - cut)) / 255;
                            }
                        }
                    }
                    if (keepAlpha <= 0) continue;

                    var sample = SampleBilinear(sheet, crop, u * crop.W - 0.5f, v * crop.H - 0.5f);
                    if (sample.a == 0) continue;

                    if (isShadow)
                    {
                        int sa = (int)Math.Round(sample.a * shadowOpacity * (keepAlpha / 255f));
                        if (sa <= 0) continue;
                        sample = new Color32(tint.r, tint.g, tint.b, (byte)Math.Min(255, sa));
                    }
                    else if (keepAlpha < 255)
                    {
                        sample.a = (byte)((sample.a * keepAlpha + 127) / 255);
                        if (sample.a == 0) continue;
                    }

                    int di = dstRow + px;
                    canvas[di] = sample.a == 255 ? sample : ShangarCompositor.Over(sample, canvas[di]);
                }
            }
        }

        static void DrawRadialShadow(Color32[] canvas, int outW, int outH, float sx, float sy,
            float cx, float cy, float rx, float ry, float opacity, float kScale)
        {
            if (rx <= 0f || ry <= 0f || opacity <= 0f) return;
            int minPx = Math.Max(0, (int)Math.Floor(StageToOutX(cx - rx, kScale, sx)));
            int maxPx = Math.Min(outW - 1, (int)Math.Ceiling(StageToOutX(cx + rx, kScale, sx)));
            int minPy = Math.Max(0, (int)Math.Floor(StageToOutY(cy - ry, kScale, sy)));
            int maxPy = Math.Min(outH - 1, (int)Math.Ceiling(StageToOutY(cy + ry, kScale, sy)));
            if (minPx > maxPx || minPy > maxPy) return;

            float invK = 1f / kScale;
            float invRx = 1f / rx;
            float invRy = 1f / ry;

            for (int py = minPy; py <= maxPy; py++)
            {
                float stageY = UnscaleY((py + 0.5f) / sy, invK);
                float ny = (stageY - cy) * invRy;
                float ny2 = ny * ny;
                if (ny2 >= 1f) continue;
                int dstRow = (outH - 1 - py) * outW;

                for (int px = minPx; px <= maxPx; px++)
                {
                    float stageX = UnscaleX((px + 0.5f) / sx, invK);
                    float nx = (stageX - cx) * invRx;
                    float d2 = nx * nx + ny2;
                    if (d2 >= 1f) continue;
                    float a = (1f - Mathf.Sqrt(d2)) * opacity;
                    byte ab = (byte)Math.Min(255, (int)Math.Round(a * 255f));
                    if (ab == 0) continue;
                    var s = new Color32(53, 22, 9, ab);
                    int di = dstRow + px;
                    canvas[di] = ShangarCompositor.Over(s, canvas[di]);
                }
            }
        }

        static Color32 SampleBilinear(ShangarSheetPixels sheet, AtlasRect crop, float fx, float fy)
        {
            int x0 = (int)Math.Floor(fx);
            int y0 = (int)Math.Floor(fy);
            float tx = fx - x0;
            float ty = fy - y0;

            int cx0 = Clamp(x0, 0, crop.W - 1);
            int cx1 = Clamp(x0 + 1, 0, crop.W - 1);
            int cy0 = Clamp(y0, 0, crop.H - 1);
            int cy1 = Clamp(y0 + 1, 0, crop.H - 1);

            int sx0 = Clamp(crop.X + cx0, 0, sheet.Width - 1);
            int sx1 = Clamp(crop.X + cx1, 0, sheet.Width - 1);
            int sy0 = Clamp(crop.Y + cy0, 0, sheet.Height - 1);
            int sy1 = Clamp(crop.Y + cy1, 0, sheet.Height - 1);
            int row0 = (sheet.Height - 1 - sy0) * sheet.Width;
            int row1 = (sheet.Height - 1 - sy1) * sheet.Width;

            var c00 = sheet.Pixels[row0 + sx0];
            var c10 = sheet.Pixels[row0 + sx1];
            var c01 = sheet.Pixels[row1 + sx0];
            var c11 = sheet.Pixels[row1 + sx1];

            // Premultiplied bilinear interpolation prevents dark fringes along transparent edges
            float w00 = (1f - tx) * (1f - ty);
            float w10 = tx * (1f - ty);
            float w01 = (1f - tx) * ty;
            float w11 = tx * ty;

            float a = c00.a * w00 + c10.a * w10 + c01.a * w01 + c11.a * w11;
            if (a < 0.5f) return new Color32(0, 0, 0, 0);

            float wa00 = w00 * c00.a, wa10 = w10 * c10.a, wa01 = w01 * c01.a, wa11 = w11 * c11.a;
            float invA = 1f / a;
            byte r = (byte)Math.Min(255, (int)Math.Round((c00.r * wa00 + c10.r * wa10 + c01.r * wa01 + c11.r * wa11) * invA));
            byte g = (byte)Math.Min(255, (int)Math.Round((c00.g * wa00 + c10.g * wa10 + c01.g * wa01 + c11.g * wa11) * invA));
            byte b = (byte)Math.Min(255, (int)Math.Round((c00.b * wa00 + c10.b * wa10 + c01.b * wa01 + c11.b * wa11) * invA));
            return new Color32(r, g, b, (byte)Math.Min(255, (int)Math.Round(a)));
        }

        static float StageToOutX(float stageX, float kScale, float sx) => (KalgiPivotX + (stageX - KalgiPivotX) * kScale) * sx;
        static float StageToOutY(float stageY, float kScale, float sy) => (KalgiPivotY + (stageY - KalgiPivotY) * kScale) * sy;
        static float UnscaleX(float scaledX, float invK) => KalgiPivotX + (scaledX - KalgiPivotX) * invK;
        static float UnscaleY(float scaledY, float invK) => KalgiPivotY + (scaledY - KalgiPivotY) * invK;
        static int Clamp(int v, int min, int max) => v < min ? min : (v > max ? max : v);

        // ---- Precomputed anti-aliased Bezier cutout masks (exact paths from games/nitya-seva/stage.js) ----

        static void EnsureMasks()
        {
            if (armsMask != null) return;
            lock (MaskLock)
            {
                if (armsMask != null) return;

                // arms: 'M104 794H339Q339 903 275 898L214 916H104Z M639 786H847V925H706Q639 902 639 786Z'
                var leftArm = new List<Vector2> { new Vector2(104, 794), new Vector2(339, 794) };
                AddQuad(leftArm, new Vector2(339, 794), new Vector2(339, 903), new Vector2(275, 898));
                leftArm.Add(new Vector2(214, 916));
                leftArm.Add(new Vector2(104, 916));

                var rightArm = new List<Vector2> { new Vector2(639, 786), new Vector2(847, 786), new Vector2(847, 925), new Vector2(706, 925) };
                AddQuad(rightArm, new Vector2(706, 925), new Vector2(639, 902), new Vector2(639, 786));

                // longSleevePalm: 'M710 900Q698 844 738 770L785 692H850V900Z'
                var palm = new List<Vector2> { new Vector2(710, 900) };
                AddQuad(palm, new Vector2(710, 900), new Vector2(698, 844), new Vector2(738, 770));
                palm.Add(new Vector2(785, 692));
                palm.Add(new Vector2(850, 692));
                palm.Add(new Vector2(850, 900));

                // grip: 'M124 817Q157 796 194 808L215 900Q176 912 146 901Z'
                var grip = new List<Vector2> { new Vector2(124, 817) };
                AddQuad(grip, new Vector2(124, 817), new Vector2(157, 796), new Vector2(194, 808));
                grip.Add(new Vector2(215, 900));
                AddQuad(grip, new Vector2(215, 900), new Vector2(176, 912), new Vector2(146, 901));

                // lenghaShoeTuck: 'M320 1414H367Q376 1430 379 1458H463Q467 1434 474 1414H514Q524 1444 526 1458H608Q611 1436 621 1414H680V1520H320Z'
                var tuck = new List<Vector2> { new Vector2(320, 1414), new Vector2(367, 1414) };
                AddQuad(tuck, new Vector2(367, 1414), new Vector2(376, 1430), new Vector2(379, 1458));
                tuck.Add(new Vector2(463, 1458));
                AddQuad(tuck, new Vector2(463, 1458), new Vector2(467, 1434), new Vector2(474, 1414));
                tuck.Add(new Vector2(514, 1414));
                AddQuad(tuck, new Vector2(514, 1414), new Vector2(524, 1444), new Vector2(526, 1458));
                tuck.Add(new Vector2(608, 1458));
                AddQuad(tuck, new Vector2(608, 1458), new Vector2(611, 1436), new Vector2(621, 1414));
                tuck.Add(new Vector2(680, 1414));
                tuck.Add(new Vector2(680, 1520));
                tuck.Add(new Vector2(320, 1520));

                longSleevePalmMask = RasterizeMask(palm);
                gripMask = RasterizeMask(grip);
                lenghaShoeTuckMask = RasterizeMask(tuck);
                armsMask = RasterizeMask(leftArm, rightArm);   // assign last (thread-safe visibility)
            }
        }

        static void AddQuad(List<Vector2> pts, Vector2 p0, Vector2 c, Vector2 p1, int steps = 16)
        {
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps;
                float u = 1f - t;
                pts.Add(u * u * p0 + 2f * u * t * c + t * t * p1);
            }
        }

        /// <summary>Rasterizes one or more stage-space polygons into a 990 × 1760 4×4 supersampled alpha mask.</summary>
        static byte[] RasterizeMask(params List<Vector2>[] polygons)
        {
            var mask = new byte[StageW * StageH];
            foreach (var poly in polygons)
            {
                if (poly.Count < 3) continue;
                float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
                foreach (var p in poly)
                {
                    if (p.x < minX) minX = p.x; if (p.x > maxX) maxX = p.x;
                    if (p.y < minY) minY = p.y; if (p.y > maxY) maxY = p.y;
                }
                int x0 = Math.Max(0, (int)Math.Floor(minX) - 1);
                int x1 = Math.Min(StageW - 1, (int)Math.Ceiling(maxX) + 1);
                int y0 = Math.Max(0, (int)Math.Floor(minY) - 1);
                int y1 = Math.Min(StageH - 1, (int)Math.Ceiling(maxY) + 1);

                for (int y = y0; y <= y1; y++)
                {
                    int row = y * StageW;
                    for (int x = x0; x <= x1; x++)
                    {
                        int hits = 0;
                        for (int sy = 0; sy < 4; sy++)
                        {
                            float py = y + (sy + 0.5f) * 0.25f;
                            for (int sx = 0; sx < 4; sx++)
                            {
                                if (PointInPolygon(poly, x + (sx + 0.5f) * 0.25f, py)) hits++;
                            }
                        }
                        if (hits == 0) continue;
                        byte v = hits == 16 ? (byte)255 : (byte)((hits * 255 + 8) / 16);
                        if (v > mask[row + x]) mask[row + x] = v;
                    }
                }
            }
            return mask;
        }

        static bool PointInPolygon(List<Vector2> poly, float px, float py)
        {
            bool inside = false;
            int n = poly.Count;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                var a = poly[i];
                var b = poly[j];
                if (((a.y > py) != (b.y > py)) &&
                    (px < (b.x - a.x) * (py - a.y) / (b.y - a.y) + a.x))
                    inside = !inside;
            }
            return inside;
        }
    }
}
