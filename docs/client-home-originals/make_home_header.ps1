param([string]$Src, [string]$OutBackground, [string]$OutHeader)
# One-time split of the client's home_bg (16 Dec 2026), so the glowing divider line can always sit right below the top bar:
#  * home_header.png: the top of the picture (purple sky, the divider line, the two corner ornaments), see-through below the line;
#  * home_bg.png: the rest; the line and the ornaments are replaced by the navy around them.
# Nothing is redrawn: every header pixel is the client's, un-blended from the navy behind it.
#   .\make_home_header.ps1 -Src home_bg.png -OutBackground <Art/home/home_bg.png> -OutHeader <Art/home/home_header.png>
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class HomeHeaderSplit
{
    const int HeaderRows = 880;   // the ornaments end at row ~790

    static double Smooth(double a, double b, double v)
    {
        double t = Math.Max(0, Math.Min(1, (v - a) / (b - a)));
        return t * t * (3 - 2 * t);
    }

    // The first row that is the client's plain navy again: below the line in the middle, below the ornaments at the sides.
    static double CleanFrom(double u) { return 520 + 330 * Smooth(0.20, 0.30, Math.Abs(u - 0.5)); }

    static Bitmap Read(string path)
    {
        using (var input = new Bitmap(path))
            return input.Clone(new Rectangle(0, 0, input.Width, input.Height), PixelFormat.Format32bppArgb);
    }

    static void Write(byte[] px, int w, int h, string path, PixelFormat format)
    {
        using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
        {
            var d = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(px, 0, d.Scan0, w * h * 4);
            bmp.UnlockBits(d);
            if (format == PixelFormat.Format32bppArgb) { bmp.Save(path, ImageFormat.Png); return; }
            using (var rgb = bmp.Clone(new Rectangle(0, 0, w, h), format)) rgb.Save(path, ImageFormat.Png);
        }
    }

    public static void Run(string src, string outBackground, string outHeader)
    {
        int w, h; byte[] px;
        using (var bmp = Read(src))
        {
            w = bmp.Width; h = bmp.Height;
            px = new byte[w * h * 4];
            var d = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(d.Scan0, px, 0, px.Length);
            bmp.UnlockBits(d);
        }
        // The navy behind the line: the client's own navy in the middle, between the line and the ring (one colour).
        var navy = new double[3]; int n = 0;
        for (int y = 560; y < 640; y++)
        for (int x = 600; x < 840; x++, n++)
            for (int c = 0; c < 3; c++) navy[c] += px[(y * w + x) * 4 + c];
        for (int c = 0; c < 3; c++) navy[c] /= n;
        Console.WriteLine("navy #{0:X2}{1:X2}{2:X2}", (int)Math.Round(navy[2]), (int)Math.Round(navy[1]), (int)Math.Round(navy[0]));

        // The header: opaque down to the line's lower edge, then only what differs from the navy.
        var head = new byte[w * HeaderRows * 4];
        for (int x = 0; x < w; x++)
        {
            int edge = 300;   // the lowest bright row of the line / ribbon in this column
            for (int y = 300; y < 440; y++)
            {
                int i = (y * w + x) * 4;
                if (Math.Max(px[i + 2], px[i + 1]) > 150) edge = y;
            }
            // In the middle the line's glow fades out at once (the ring's top ornament comes close on short phones).
            double side = Smooth(0.26, 0.31, Math.Abs(x / (double)w - 0.5));
            double end = (edge + 75) * (1 - side) + CleanFrom(x / (double)w) * side;
            for (int y = 0; y < HeaderRows; y++)
            {
                int i = (y * w + x) * 4;
                double a = 1;
                if (y > edge - 12)
                {
                    a = 0;
                    for (int c = 0; c < 3; c++)
                    {
                        double diff = px[i + c] - navy[c];
                        a = Math.Max(a, diff > 0 ? diff / (255 - navy[c]) : navy[c] > 8 ? -diff / navy[c] : 0);
                    }
                    a = 1 - Math.Pow(1 - Math.Min(1, a), 3);              // firmer than the least possible: less noise in the colours
                    a *= Smooth(0.02, 0.12, a);                           // the navy's own grain is not header
                    a = Math.Max(a, 1 - Smooth(edge - 12, edge, y));
                    a *= 1 - Smooth(end - 60, end, y);
                }
                for (int c = 0; c < 3; c++)
                {
                    double v = a > 0.004 ? navy[c] + (px[i + c] - navy[c]) / a : px[i + c];
                    if (y > edge && a < 0.004) v = navy[c];
                    head[i + c] = (byte)Math.Max(0, Math.Min(255, Math.Round(v)));
                }
                head[i + 3] = (byte)Math.Round(255 * a);
            }
        }
        Write(head, w, HeaderRows, outHeader, PixelFormat.Format32bppArgb);

        // The background: navy down to the first clean row, then softly the client's picture.
        for (int y = 0; y < 900; y++)
        for (int x = 0; x < w; x++)
        {
            double end = CleanFrom(x / (double)w), keep = Smooth(end - 10, end + 45, y);
            int i = (y * w + x) * 4;
            for (int c = 0; c < 3; c++) px[i + c] = (byte)Math.Round(navy[c] + (px[i + c] - navy[c]) * keep);
        }
        Write(px, w, h, outBackground, PixelFormat.Format24bppRgb);
    }
}
"@
[HomeHeaderSplit]::Run($Src, $OutBackground, $OutHeader)
