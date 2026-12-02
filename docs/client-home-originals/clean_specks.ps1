param([string]$Src, [string]$Dst, [string]$Only = "", [string]$Mask = "", [int]$Strong = 40, [double]$Far = 0.012, [double]$Small = 0.02)
# One-time cleanup of the client's Home art (2 Dec 2026): removes small isolated alpha islands (stray coloured specks)
# far from the main shape, with their own faint fringe. Regions are found among clearly visible pixels (alpha >= Strong);
# the soft glow (faint pixels) is kept unless it is only the fringe of a removed speck.
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class SpeckCleaner3
{
    static void Chamfer(float[] dist, int w, int h)
    {
        const float S = 1f, D = 1.4142f;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int i = y * w + x; float v = dist[i];
            if (x > 0) v = Math.Min(v, dist[i - 1] + S);
            if (y > 0) v = Math.Min(v, dist[i - w] + S);
            if (x > 0 && y > 0) v = Math.Min(v, dist[i - w - 1] + D);
            if (x < w - 1 && y > 0) v = Math.Min(v, dist[i - w + 1] + D);
            dist[i] = v;
        }
        for (int y = h - 1; y >= 0; y--)
        for (int x = w - 1; x >= 0; x--)
        {
            int i = y * w + x; float v = dist[i];
            if (x < w - 1) v = Math.Min(v, dist[i + 1] + S);
            if (y < h - 1) v = Math.Min(v, dist[i + w] + S);
            if (x < w - 1 && y < h - 1) v = Math.Min(v, dist[i + w + 1] + D);
            if (x > 0 && y < h - 1) v = Math.Min(v, dist[i + w - 1] + D);
            dist[i] = v;
        }
    }

    public static string MaskPath;
    public static int Clean(string src, string dst, int strong, double bigShare, double smallShare, double farShare, out string report)
    {
        using (var input = new Bitmap(src))
        {
            int w = input.Width, h = input.Height;
            var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                g.DrawImage(input, new Rectangle(0, 0, w, h));
            }
            var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            int stride = data.Stride;
            var px = new byte[stride * h];
            Marshal.Copy(data.Scan0, px, 0, px.Length);
            Func<int, int> A = i => px[(i / w) * stride + (i % w) * 4 + 3];

            var label = new int[w * h];
            var areas = new List<int> { 0 };
            var stack = new Stack<int>();
            for (int i = 0; i < w * h; i++)
            {
                if (label[i] != 0 || A(i) < strong) continue;
                int id = areas.Count, area = 0;
                label[i] = id; stack.Push(i);
                while (stack.Count > 0)
                {
                    int p = stack.Pop(); area++;
                    int x = p % w, y = p / w;
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        int q = ny * w + nx;
                        if (label[q] != 0 || A(q) < strong) continue;
                        label[q] = id; stack.Push(q);
                    }
                }
                areas.Add(area);
            }
            int largest = 0;
            foreach (var a in areas) largest = Math.Max(largest, a);

            var big = new bool[areas.Count];
            for (int k = 1; k < areas.Count; k++) big[k] = areas[k] >= largest * bigShare;
            var dBig = new float[w * h];
            for (int i = 0; i < w * h; i++) dBig[i] = label[i] != 0 && big[label[i]] ? 0f : 1e9f;
            Chamfer(dBig, w, h);

            var minDist = new float[areas.Count];
            for (int k = 0; k < minDist.Length; k++) minDist[k] = 1e9f;
            for (int i = 0; i < w * h; i++) if (label[i] != 0) minDist[label[i]] = Math.Min(minDist[label[i]], dBig[i]);
            float far = (float)(Math.Max(w, h) * farShare);
            var remove = new bool[areas.Count];
            int removedRegions = 0;
            for (int k = 1; k < areas.Count; k++)
                if (!big[k] && areas[k] < largest * smallShare && minDist[k] > far) { remove[k] = true; removedRegions++; }

            // Distance to the kept strong pixels and to the removed specks: a faint pixel nearer a removed speck (within
            // a few px) is that speck's fringe.
            var dKept = new float[w * h];
            var dGone = new float[w * h];
            for (int i = 0; i < w * h; i++)
            {
                int l = label[i];
                dKept[i] = l != 0 && !remove[l] ? 0f : 1e9f;
                dGone[i] = l != 0 && remove[l] ? 0f : 1e9f;
            }
            Chamfer(dKept, w, h);
            Chamfer(dGone, w, h);
            float fringe = Math.Max(4f, Math.Max(w, h) * 0.006f);

            int cleared = 0;
            for (int i = 0; i < w * h; i++)
            {
                int o = (i / w) * stride + (i % w) * 4;
                if (px[o + 3] == 0) continue;
                int l = label[i];
                bool speck = l != 0 && remove[l];
                bool speckFringe = l == 0 && dGone[i] <= fringe && dGone[i] < dKept[i];
                if (speck || speckFringe)
                {
                    px[o] = px[o + 1] = px[o + 2] = px[o + 3] = 0;
                    cleared++;
                }
            }
            if (MaskPath != null)
            {
                using (var m = new Bitmap(w, h, PixelFormat.Format24bppRgb))
                {
                    for (int i = 0; i < w * h; i++)
                    {
                        int o2 = (i / w) * stride + (i % w) * 4;
                        int l = label[i];
                        bool gone = l != 0 && remove[l];
                        if (gone) m.SetPixel(i % w, i / w, Color.Magenta);
                        else if (px[o2 + 3] > 0) m.SetPixel(i % w, i / w, Color.FromArgb(px[o2 + 3] / 2, px[o2 + 3] / 2, px[o2 + 3] / 2));
                    }
                    m.Save(MaskPath, ImageFormat.Png);
                }
            }
            report = string.Format("{0}x{1} strongRegions={2} specksRemoved={3} pixelsCleared={4}", w, h, areas.Count - 1, removedRegions, cleared);
            if (cleared == 0) { bmp.UnlockBits(data); bmp.Dispose(); return 0; }
            Marshal.Copy(px, 0, data.Scan0, px.Length);
            bmp.UnlockBits(data);
            bmp.Save(dst + ".tmp", ImageFormat.Png);
            bmp.Dispose();
            if (System.IO.File.Exists(dst)) System.IO.File.Delete(dst);
            System.IO.File.Move(dst + ".tmp", dst);
            return cleared;
        }
    }
}
"@

Get-ChildItem (Join-Path $Src "*.png") | Where-Object { $_.Name -ne "home_bg.png" -and ($Only -eq "" -or $_.BaseName -eq $Only) } | ForEach-Object {
    $report = ""
    [SpeckCleaner3]::MaskPath = $(if ($Mask -ne "") { Join-Path $Mask ($_.BaseName + "_mask.png") } else { $null })
    $n = [SpeckCleaner3]::Clean($_.FullName, (Join-Path $Dst $_.Name), $Strong, 0.05, $Small, $Far, [ref]$report)
    "{0,-24} {1,-9} {2}" -f $_.Name, ($(if ($n -gt 0) { "CHANGED" } else { "unchanged" })), $report
}
