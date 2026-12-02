param([string]$Src = "docs/client-home-originals/nav_home.png", [string]$Dst = "Assets/_Project/UI/Resources/Art/home/nav_home_white.png")
# One-time (2 Dec 2026): the unselected Home tab icon in the style of the client's white nav icons (Play, Learn,
# Dressup). Takes the white house + "Home" from the client's orange nav_home.png, scales it to the size the other
# white icons fill on the same 1536 x 1024 canvas and adds a soft white glow. Run from the repo root:
#   powershell -ExecutionPolicy Bypass -File docs/client-home-originals/make_nav_home_white.ps1
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class NavHomeWhite
{
    static byte[] Read(Bitmap b, out int stride)
    {
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        stride = d.Stride;
        var px = new byte[stride * b.Height];
        Marshal.Copy(d.Scan0, px, 0, px.Length);
        b.UnlockBits(d);
        return px;
    }

    static float[] Blur(float[] src, int w, int h, int r)
    {
        var tmp = new float[w * h];
        var dst = new float[w * h];
        float n = 2 * r + 1;
        for (int y = 0; y < h; y++)
        {
            float sum = 0;
            for (int x = -r; x <= r; x++) sum += src[y * w + Math.Min(w - 1, Math.Max(0, x))];
            for (int x = 0; x < w; x++)
            {
                tmp[y * w + x] = sum / n;
                sum += src[y * w + Math.Min(w - 1, x + r + 1)] - src[y * w + Math.Max(0, x - r)];
            }
        }
        for (int x = 0; x < w; x++)
        {
            float sum = 0;
            for (int y = -r; y <= r; y++) sum += tmp[Math.Min(h - 1, Math.Max(0, y)) * w + x];
            for (int y = 0; y < h; y++)
            {
                dst[y * w + x] = sum / n;
                sum += tmp[Math.Min(h - 1, y + r + 1) * w + x] - tmp[Math.Max(0, y - r) * w + x];
            }
        }
        return dst;
    }

    public static string Make(string src, string dst)
    {
        using (var input = new Bitmap(src))
        {
            int w = input.Width, h = input.Height, stride;
            var px = Read(input, out stride);
            // 1. The white glyphs (house + "Home") inside the button: whiteness = the smallest channel (orange has little blue).
            int x0 = (int)(w * 0.24), x1 = (int)(w * 0.75), y0 = (int)(h * 0.19), y1 = (int)(h * 0.80);
            var mask = new float[w * h];
            int minX = w, minY = h, maxX = 0, maxY = 0;
            for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                int o = y * stride + x * 4;
                int lo = Math.Min(px[o], Math.Min(px[o + 1], px[o + 2]));
                float m = Math.Max(0f, Math.Min(1f, (lo - 150) / 80f)) * (px[o + 3] / 255f);
                mask[y * w + x] = m;
                if (m > 0.5f) { minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y); }
            }
            // 2. Scale the glyph box to the height the client's white icons fill (about 85 % of the canvas), centred.
            float target = h * 0.82f;
            float scale = target / (maxY - minY + 1);
            float cx = (minX + maxX) / 2f, cy = (minY + maxY) / 2f;
            var outMask = new float[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float sx = cx + (x - w / 2f) / scale, sy = cy + (y - h / 2f) / scale;
                int ix = (int)Math.Floor(sx), iy = (int)Math.Floor(sy);
                if (ix < 0 || iy < 0 || ix >= w - 1 || iy >= h - 1) continue;
                float fx = sx - ix, fy = sy - iy;
                float a = mask[iy * w + ix] * (1 - fx) * (1 - fy) + mask[iy * w + ix + 1] * fx * (1 - fy)
                        + mask[(iy + 1) * w + ix] * (1 - fx) * fy + mask[(iy + 1) * w + ix + 1] * fx * fy;
                outMask[y * w + x] = a;
            }
            // 3. Soft white glow (two blurs, like the neon halo of the other nav icons), kept below the glyph.
            var near = Blur(Blur(outMask, w, h, 14), w, h, 14);
            var far = Blur(Blur(outMask, w, h, 45), w, h, 45);
            var result = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var d = result.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            var o2 = new byte[d.Stride * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                float glow = Math.Min(1f, near[i] * 0.9f + far[i] * 0.6f);
                float a = Math.Max(outMask[i], glow * 0.35f);
                int o = y * d.Stride + x * 4;
                o2[o] = o2[o + 1] = o2[o + 2] = 255;
                o2[o + 3] = (byte)Math.Round(Math.Min(1f, a) * 255f);
            }
            Marshal.Copy(o2, 0, d.Scan0, o2.Length);
            result.UnlockBits(d);
            result.Save(dst, ImageFormat.Png);
            result.Dispose();
            return string.Format("glyph box {0},{1}-{2},{3} scale {4:F2}", minX, minY, maxX, maxY, scale);
        }
    }
}
"@
[NavHomeWhite]::Make((Resolve-Path $Src).Path, [System.IO.Path]::GetFullPath($Dst))
