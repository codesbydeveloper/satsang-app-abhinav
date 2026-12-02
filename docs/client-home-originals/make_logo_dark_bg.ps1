# One-time script (2 Dec 2026): makes home_logo_dark_bg.png from the client's home_logo.png for the dark Home
# background. Only the navy / blue pixels of the word "Satsang" (the text box at the top right) become white; the shading
# is kept as a light tint (a darker blue → a slightly greyer white), so the letters keep their bevel. The orange "Spark",
# the gold / orange Spark symbol (and its blue leaves, left of the text box), every edge and all transparency stay as
# they are. The original file is not changed.
#   powershell -ExecutionPolicy Bypass -File make_logo_dark_bg.ps1 -Source <home_logo.png> -Target <home_logo_dark_bg.png>
param(
    [Parameter(Mandatory = $true)][string]$Source,
    [Parameter(Mandatory = $true)][string]$Target,
    # The word "Satsang" in the 1774 x 887 logo (measured): right of the symbol, above "Spark", including the descender
    # of the "g" (down to y 560; the blue leaves of the symbol start lower, at y ~600, and left of x 766).
    [int]$Left = 700, [int]$Top = 120, [int]$Right = 1774, [int]$Bottom = 560
)
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
public static class LogoWhite
{
    public static int Run(string src, string dst, int left, int top, int right, int bottom)
    {
        var bmp = new Bitmap(src);
        var copy = new Bitmap(bmp.Width, bmp.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(copy)) { g.DrawImage(bmp, 0, 0, bmp.Width, bmp.Height); }
        bmp.Dispose();
        var rect = new Rectangle(0, 0, copy.Width, copy.Height);
        var data = copy.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        var px = new byte[data.Stride * copy.Height];
        Marshal.Copy(data.Scan0, px, 0, px.Length);
        int changed = 0;
        for (int y = Math.Max(0, top); y < Math.Min(copy.Height, bottom); y++)
        for (int x = Math.Max(0, left); x < Math.Min(copy.Width, right); x++)
        {
            int i = y * data.Stride + x * 4;
            int b = px[i], gr = px[i + 1], r = px[i + 2], a = px[i + 3];
            if (a == 0) continue;
            // Blue / navy: blue clearly above red and not orange or gold (those have red >> blue).
            int blueness = b - Math.Max(r, gr);
            if (blueness < 18) continue;
            // How strongly blue (0..1): faint blue-grey edge pixels get only part of the change, so edges stay soft.
            float t = Math.Min(1f, (blueness - 18) / 40f);
            // Keep the bevel: light blue highlights → pure white, deep navy → a soft cool white.
            float lum = (0.3f * r + 0.59f * gr + 0.11f * b) / 255f;
            float shade = 0.86f + 0.14f * Math.Min(1f, lum * 2.2f);
            int wr = (int)(255 * shade), wg = (int)(255 * shade), wb = Math.Min(255, (int)(255 * shade) + 8);
            px[i + 2] = (byte)(r + (wr - r) * t);
            px[i + 1] = (byte)(gr + (wg - gr) * t);
            px[i] = (byte)(b + (wb - b) * t);
            changed++;
        }
        Marshal.Copy(px, 0, data.Scan0, px.Length);
        copy.UnlockBits(data);
        copy.Save(dst, ImageFormat.Png);
        copy.Dispose();
        return changed;
    }
}
"@ -ReferencedAssemblies System.Drawing
$n = [LogoWhite]::Run((Resolve-Path $Source).Path, $Target, $Left, $Top, $Right, $Bottom)
"recoloured $n pixels → $Target"
