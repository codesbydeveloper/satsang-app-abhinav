using System;
using System.Collections.Generic;

namespace SatsangSpark.Core
{
    // Guess the Difference (Milestone 3, contract 6.6; backend 8b4bb52): pictures A and B from POST /puzzles/{id}/start,
    // every tap checked by the server (POST /puzzle-sessions/{id}/tap, x / y in 0..1 of the picture), one hint area at a
    // time (POST .../hint), complete with { durationSeconds, hintsUsed } once every difference was found. The app never
    // knows where the differences are and never computes Sparks. Pure rules here (EditMode-tested); the screen is
    // UI/Screens/GuessDifferenceScreen.cs.

    /// <summary>Where a picture is drawn inside its box, in dp (the box's own coordinates).</summary>
    public readonly struct PictureRect
    {
        public readonly float X, Y, W, H;

        public PictureRect(float x, float y, float w, float h)
        {
            X = x;
            Y = y;
            W = w;
            H = h;
        }

        /// <summary>The shorter side: a difference's radius is a share of it (the server's rule).</summary>
        public float Short => Math.Min(W, H);
    }

    public static class DifferenceRules
    {
        /// <summary>The server's default (Admin → Sparks config, minSecondsPerDifference); its 400 PUZZLE_TOO_FAST says the real one.</summary>
        public const int MinSecondsPerDifference = 4;

        /// <summary>A found ring whose area the server did not send: this share of the picture's shorter side.</summary>
        public const float DefaultRingShare = 0.07f;

        /// <summary>Rings are never smaller than this (dp), so a small difference still shows a clear circle.</summary>
        public const float MinRingRadius = 14f;

        public static float Clamp01(float v) => float.IsNaN(v) ? 0f : Math.Max(0f, Math.Min(1f, v));

        /// <summary>The session can be played: both pictures, a size and at least one difference.</summary>
        public static bool Usable(PuzzleContent c) =>
            c != null && c.differenceCount > 0 && UsableImage(c.imageA) && UsableImage(c.imageB) && Aspect(c) > 0f;

        static bool UsableImage(PuzzleImage i) => i != null && !string.IsNullOrWhiteSpace(i.url);

        /// <summary>Width / height of the pictures (the content's size, else picture A's, else B's); 0 = unknown.</summary>
        public static float Aspect(PuzzleContent c)
        {
            if (c == null) return 0f;
            if (c.width > 0 && c.height > 0) return (float)c.width / c.height;
            var i = c.imageA != null && c.imageA.width > 0 && c.imageA.height > 0 ? c.imageA : c.imageB;
            return i != null && i.width > 0 && i.height > 0 ? (float)i.width / i.height : 0f;
        }

        /// <summary>
        /// The picture drawn "scale to fit" in a box: as large as fits, the ratio kept, centred (bars left / right or above /
        /// below when the box has another shape).
        /// </summary>
        public static PictureRect Fit(float boxW, float boxH, float aspect)
        {
            if (!(boxW > 0f) || !(boxH > 0f) || !(aspect > 0f)) return new PictureRect(0f, 0f, 0f, 0f);
            float w = boxW, h = boxW / aspect;
            if (h > boxH)
            {
                h = boxH;
                w = boxH * aspect;
            }
            return new PictureRect((boxW - w) / 2f, (boxH - h) / 2f, w, h);
        }

        /// <summary>
        /// A point in the box (dp, e.g. from WorldToLocal) → 0..1 of the picture, or null when it is on a bar beside the
        /// picture (letterboxing) or outside the box. The picture's edge itself counts (0 and 1).
        /// </summary>
        public static bool ToPicture(float localX, float localY, float boxW, float boxH, float aspect, out float x, out float y)
        {
            x = y = 0f;
            var r = Fit(boxW, boxH, aspect);
            if (r.W <= 0f || r.H <= 0f) return false;
            float px = (localX - r.X) / r.W, py = (localY - r.Y) / r.H;
            if (float.IsNaN(px) || float.IsNaN(py) || px < 0f || px > 1f || py < 0f || py > 1f) return false;
            x = px;
            y = py;
            return true;
        }

        /// <summary>0..1 of the picture → dp in the box (the same rect as <see cref="ToPicture"/>).</summary>
        public static (float x, float y) FromPicture(float x, float y, PictureRect r) => (r.X + Clamp01(x) * r.W, r.Y + Clamp01(y) * r.H);

        /// <summary>A ring's radius in dp: the server's r (share of the shorter side) when known, else the default share.</summary>
        public static float RingRadius(float? r, PictureRect rect)
        {
            float share = r.HasValue && r.Value > 0f ? r.Value : DefaultRingShare;
            return Math.Max(MinRingRadius, share * rect.Short);
        }

        // The hint highlight (client, 14 Dec 2026: the old soft yellow glow vanished on yellow objects). dp; the two line
        // widths are the border widths of .gd-hint (orange) and .gd-hint__white in Puzzles.uss (keep in step).
        public const float HintGap = 6f;      // between the difference's area and the white line: the object stays uncovered
        public const float HintWhite = 3f;    // inner line: shows on dark areas
        public const float HintOrange = 4f;   // outer line: shows on light / white areas

        /// <summary>
        /// The hint highlight's circles, all centred on the hint (radii in dp): the white line's outer radius, the orange
        /// line's outer radius (= the ring element), the hole in the dimming cover (= the whole ring stays bright) and the
        /// cover's border width (the cover is one big circle whose thick border darkens everything outside the hole; it is
        /// at least the picture's diagonal, so every corner is covered wherever the hint is).
        /// </summary>
        public readonly struct HintRings
        {
            public readonly float Area, White, Orange, Hole, DimBorder;

            public HintRings(float area, float white, float orange, float hole, float dimBorder)
            {
                Area = area;
                White = white;
                Orange = orange;
                Hole = hole;
                DimBorder = dimBorder;
            }

            /// <summary>The white line's inner edge: never over the difference itself.</summary>
            public float InnerEdge => White - HintWhite;

            /// <summary>The dimming circle's radius (hole + border).</summary>
            public float DimRadius => Hole + DimBorder;
        }

        public static HintRings Hint(float? r, PictureRect rect)
        {
            float area = RingRadius(r, rect);
            float white = area + HintGap + HintWhite;
            float orange = white + HintOrange;
            float diagonal = (float)Math.Sqrt(rect.W * rect.W + rect.H * rect.H);
            return new HintRings(area, white, orange, orange, (float)Math.Ceiling(diagonal) + 1f);
        }

        /// <summary>When complete may be sent: differences × 4 s, or the server's details.minSeconds when it said more.</summary>
        public static int MinSeconds(int differenceCount, int? serverMinSeconds = null) =>
            Math.Max(Math.Max(0, differenceCount) * MinSecondsPerDifference, serverMinSeconds ?? 0);
    }

    /// <summary>
    /// The game page's sizes (dp; the values of Puzzles.uss .gd* rules: keep in step, GuessDifference14DecTests). Picture A
    /// above picture B, both the same size, as wide as the screen allows and the ratio kept; on a short phone both shrink so
    /// everything fits without scrolling. Only when the page is wide and low (landscape tablet) and the pictures would be
    /// clearly larger side by side, A goes left of B.
    /// </summary>
    public static class DifferenceLayout
    {
        public const float PagePad = 8f;        // .ws padding (every side)
        public const float Top = 48f;           // .ws__top
        public const float Gap = 8f;            // margin-top of the progress block, the pictures and the tools; the gap A ↔ B
        public const float Progress = 80f;      // .gd__progress: puzzle title 22 + instruction 20 + dots 16 + "N of M found" 18 + 4
        public const float Tools = 76f;         // .ws__tools
        public const float ContentMax = 520f;   // --content-max-width
        public const float InstructionFont = 14f;   // .gd__instruction at full size (one line, shrunk to fit)
        public const float MinPicture = 80f;    // never smaller (a tiny screen scrolls nothing: the pictures just get small)
        public const float SideBySideGain = 1.15f;

        /// <summary>Everything above, between and below the pictures (one picture gap included).</summary>
        public const float Fixed = PagePad * 2f + Top + Gap + Progress + Gap + Gap + Gap + Tools;

        public readonly struct Plan
        {
            public readonly float PictureW, PictureH;
            public readonly bool SideBySide;

            public Plan(float w, float h, bool sideBySide)
            {
                PictureW = w;
                PictureH = h;
                SideBySide = sideBySide;
            }
        }

        public static Plan For(float pageW, float pageH, float aspect)
        {
            if (!(aspect > 0f)) aspect = 1f;
            float inner = Math.Max(0f, pageW - PagePad * 2f);
            float room = Math.Max(0f, pageH - Fixed);   // for the pictures (stacked: two heights; side by side: one)

            // Stacked: A on top of B.
            float stackW = Math.Min(Math.Min(inner, ContentMax), room / 2f * aspect);
            // Side by side: A left of B.
            float sideW = Math.Min((inner - Gap) / 2f, (room + Gap) * aspect);

            bool side = sideW > stackW * SideBySideGain;
            float w = (float)Math.Floor(Math.Max(Math.Min(MinPicture, inner), side ? sideW : stackW));
            float h = (float)Math.Floor(w / aspect);
            return new Plan(w, h, side);
        }

        /// <summary>The height everything takes with this plan (≤ the page height unless the page is tiny).</summary>
        public static float Height(Plan p) => Fixed - (p.SideBySide ? Gap : 0f) + (p.SideBySide ? p.PictureH : p.PictureH * 2f);
    }

    /// <summary>What a tap's answer means for the screen.</summary>
    public enum TapOutcome { Found, AlreadyFound, Miss }

    /// <summary>A found difference's ring: its centre (0..1) and the server's radius when known (else the default).</summary>
    public readonly struct DifferenceMark
    {
        public readonly int Index;
        public readonly float X, Y;
        public readonly float? R;

        public DifferenceMark(int index, float x, float y, float? r)
        {
            Index = index;
            X = x;
            Y = y;
            R = r;
        }
    }

    /// <summary>
    /// One Guess the Difference being played (memory only): how many differences, which were found (the server's count is
    /// the truth), the rings, the hint areas, and whether a tap / hint request is on its way (only one at a time).
    /// </summary>
    public sealed class DifferenceGame
    {
        readonly HashSet<int> found = new HashSet<int>();
        readonly List<DifferenceMark> marks = new List<DifferenceMark>();
        readonly Dictionary<int, DifferenceHint> hints = new Dictionary<int, DifferenceHint>();
        int serverHints;

        public PuzzleSession Session { get; }
        public int Total { get; private set; }
        public int FoundCount { get; private set; }
        public float Aspect { get; }

        /// <summary>A tap or hint request is on its way: every other tap is ignored until it answers.</summary>
        public bool Waiting { get; private set; }

        public DifferenceGame(PuzzleSession session)
        {
            Session = session ?? throw new ArgumentNullException(nameof(session));
            Total = Math.Max(1, session.content?.differenceCount ?? 1);
            Aspect = DifferenceRules.Aspect(session.content);
        }

        public IReadOnlyList<DifferenceMark> Marks => marks;
        public bool AllFound => FoundCount >= Total;
        public bool IsFound(int index) => found.Contains(index);

        /// <summary>The hints used: the server's count (it is stored at completion), else the areas shown here.</summary>
        public int HintsUsed => Math.Max(serverHints, hints.Count);

        /// <summary>Progress dots: the first <see cref="FoundCount"/> of <see cref="Total"/> filled.</summary>
        public bool[] Dots()
        {
            var dots = new bool[Total];
            for (int i = 0; i < Total; i++) dots[i] = i < FoundCount;
            return dots;
        }

        /// <summary>Starts a request; false while another one is on its way (the tap is ignored).</summary>
        public bool TryBegin()
        {
            if (Waiting || AllFound) return false;
            Waiting = true;
            return true;
        }

        public void End() => Waiting = false;

        /// <summary>
        /// The server's answer to a tap at (x, y): a new difference gets a ring (the server's area when it sends one, else
        /// the hint's area when this difference was hinted, else where the finger was); counts follow the server.
        /// </summary>
        public TapOutcome Apply(DifferenceTapResult r, float x, float y)
        {
            if (r == null) return TapOutcome.Miss;
            if (r.total > 0) Total = r.total;
            if (!r.hit)
            {
                FoundCount = Math.Max(FoundCount, Math.Min(r.found, Total));
                return TapOutcome.Miss;
            }
            int index = r.index ?? -(marks.Count + 1);   // an older answer without an index still gets its ring
            bool known = found.Contains(index);
            FoundCount = Math.Max(FoundCount, Math.Min(r.found, Total));
            if (r.alreadyFound || known) return TapOutcome.AlreadyFound;
            found.Add(index);
            if (r.x.HasValue && r.y.HasValue) marks.Add(new DifferenceMark(index, r.x.Value, r.y.Value, r.r));
            else if (hints.TryGetValue(index, out var h)) marks.Add(new DifferenceMark(index, h.x, h.y, h.r));
            else marks.Add(new DifferenceMark(index, DifferenceRules.Clamp01(x), DifferenceRules.Clamp01(y), null));
            if (FoundCount < found.Count) FoundCount = Math.Min(found.Count, Total);
            return TapOutcome.Found;
        }

        /// <summary>A hint's area (kept: a later hit on it gets its ring there).</summary>
        public void Remember(DifferenceHint h)
        {
            if (h == null) return;
            hints[h.index] = h;
            serverHints = Math.Max(serverHints, h.hintsUsed);
            if (h.total > 0) Total = h.total;
            FoundCount = Math.Max(FoundCount, Math.Min(h.found, Total));
        }

        /// <summary>The server says every difference is found (409 ALL_DIFFERENCES_FOUND to a hint).</summary>
        public void MarkAllFound() => FoundCount = Total;

        public int MinSeconds(int? serverMinSeconds = null) => DifferenceRules.MinSeconds(Total, serverMinSeconds);

        /// <summary>Complete: no found words (the server recorded the taps), the time played and the hints.</summary>
        public PuzzleCompleteRequest ToRequest(int durationSeconds) =>
            new PuzzleCompleteRequest { foundWords = null, durationSeconds = Math.Max(0, durationSeconds), hintsUsed = HintsUsed };
    }
}
