using System;
using System.Collections.Generic;

namespace SatsangSpark.Core
{
    // Jigsaw (Milestone 3, contract 6.6: Hint, Rotate, Pause; backend 7573339, 77b6aa7, migration 040): POST
    // /puzzles/{id}/start gives one picture, its size, rows × cols and whether the pieces can be turned; the app cuts the
    // pieces and checks the board itself; complete sends { durationSeconds, hintsUsed, moves } (the server checks the time
    // and the number of moves). The app never computes Sparks. Pure rules here (EditMode-tested); the drawing is
    // UI/Art/JigsawArt.cs, the screen UI/Screens/JigsawScreen.cs.

    /// <summary>A point; in a <see cref="JigsawCut"/> in picture units (the picture is 1 high and "aspect" wide, y down).</summary>
    public readonly struct JigsawPoint
    {
        public readonly float X, Y;

        public JigsawPoint(float x, float y)
        {
            X = x;
            Y = y;
        }
    }

    public static class JigsawRules
    {
        /// <summary>The server's default (Admin → Sparks config, minSecondsPerPiece); its 400 PUZZLE_TOO_FAST says the real one.</summary>
        public const int MinSecondsPerPiece = 2;

        /// <summary>The most the server accepts in complete.</summary>
        public const int MaxMoves = 100000, MaxHints = 1000;

        /// <summary>A piece snaps when its centre is this near its place: a share of the cell's shorter side, at least the floor (dp).</summary>
        public const float SnapShare = 0.3f, MinSnap = 14f;

        /// <summary>Small pieces are held this much above the finger (dp), so the finger does not hide them.</summary>
        public const float SmallCell = 56f, SmallCellLift = 24f;

        /// <summary>The session can be played: a picture with a known shape and a grid of at least 2 pieces.</summary>
        public static bool Usable(PuzzleContent c) =>
            c != null && !string.IsNullOrWhiteSpace(c.image?.url) && Aspect(c) > 0f && c.rows > 0 && c.cols > 0 && c.rows * c.cols > 1;

        /// <summary>Width / height of the picture (the content's size, else the image's); 0 = unknown.</summary>
        public static float Aspect(PuzzleContent c)
        {
            if (c == null) return 0f;
            if (c.width > 0 && c.height > 0) return (float)c.width / c.height;
            return c.image != null && c.image.width > 0 && c.image.height > 0 ? (float)c.image.width / c.image.height : 0f;
        }

        public static float SnapDistance(float cellW, float cellH) => Math.Max(MinSnap, SnapShare * Math.Min(cellW, cellH));

        /// <summary>Near enough to its place (dx, dy: centre to centre in dp) and the right way up.</summary>
        public static bool Snaps(float dx, float dy, int turns, float cellW, float cellH)
        {
            float d = SnapDistance(cellW, cellH);
            return Turns(turns) == 0 && dx * dx + dy * dy <= d * d;
        }

        /// <summary>Quarter turns as 0..3 (0 = upright).</summary>
        public static int Turns(int turns) => ((turns % 4) + 4) % 4;

        /// <summary>When complete may be sent: pieces × 2 s, or the server's details.minSeconds when it said more.</summary>
        public static int MinSeconds(int pieces, int? serverMinSeconds = null) =>
            Math.Max(Math.Max(0, pieces) * MinSecondsPerPiece, serverMinSeconds ?? 0);

        /// <summary>The server refuses fewer moves (400 TOO_FEW_MOVES).</summary>
        public static int MinMoves(int pieces) => Math.Max(0, pieces - 1);

        public static float Lift(float cellW, float cellH) => Math.Min(cellW, cellH) < SmallCell ? SmallCellLift : 0f;
    }

    /// <summary>
    /// One piece of a cut: its place in the grid and its classic jigsaw outline around the centre of its cell (clockwise on
    /// screen, the first point not repeated), ready as triangles. Picture units.
    /// </summary>
    public sealed class JigsawPiece
    {
        public readonly int Index, Row, Col;
        public readonly float CentreX, CentreY;
        public readonly JigsawPoint[] Outline;
        public readonly ushort[] Triangles;

        public JigsawPiece(int index, int row, int col, float centreX, float centreY, JigsawPoint[] outline)
        {
            Index = index;
            Row = row;
            Col = col;
            CentreX = centreX;
            CentreY = centreY;
            Outline = outline;
            Triangles = JigsawCut.Triangulate(outline);
        }
    }

    /// <summary>
    /// The picture cut into rows × cols pieces, once per started puzzle (kept, also when the screen size changes: the
    /// units are the picture's). Every inner edge has one round tab, in or out at random; both neighbours use the very same
    /// edge points, so the pieces fit without gaps. The picture's border is straight.
    /// </summary>
    public sealed class JigsawCut
    {
        // The tab, in shares of the cell's shorter side (round also when the cells are not square).
        const float Radius = 0.115f, NeckHalf = 0.07f, NeckOut = 0.04f, Shoulder = 0.16f, Shift = 0.05f;
        const int NeckSteps = 4, HeadSteps = 14;
        static readonly float HeadCentre = NeckOut + (float)Math.Sqrt(Radius * Radius - NeckHalf * NeckHalf);

        /// <summary>How far a tab stands out of its cell (share of the cell's shorter side).</summary>
        public static readonly float TabDepth = HeadCentre + Radius;

        public int Rows { get; }
        public int Cols { get; }
        public float Aspect { get; }
        public float CellW { get; }
        public float CellH { get; }
        public IReadOnlyList<JigsawPiece> Pieces { get; }

        public JigsawCut(int rows, int cols, float aspect, Random rng)
        {
            if (rows < 1 || cols < 1) throw new ArgumentException("A jigsaw needs rows and columns");
            Rows = rows;
            Cols = cols;
            Aspect = aspect > 0f ? aspect : 1f;
            CellW = Aspect / cols;
            CellH = 1f / rows;
            rng ??= new Random();

            // right[r, c]: between columns c and c + 1 (along = down, out = to the right); below[r, c]: between rows r and
            // r + 1 (along = to the right, out = down).
            var right = new JigsawPoint[rows, cols][];
            var below = new JigsawPoint[rows, cols][];
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                if (c < cols - 1) right[r, c] = Edge(CellH, rng);
                if (r < rows - 1) below[r, c] = Edge(CellW, rng);
            }

            var pieces = new JigsawPiece[rows * cols];
            float x1 = CellW / 2f, y1 = CellH / 2f;
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                var o = new List<JigsawPoint>(96) { new JigsawPoint(-x1, -y1) };
                if (r > 0) foreach (var p in below[r - 1, c]) o.Add(new JigsawPoint(-x1 + p.X, -y1 + p.Y));
                o.Add(new JigsawPoint(x1, -y1));
                if (c < cols - 1) foreach (var p in right[r, c]) o.Add(new JigsawPoint(x1 + p.Y, -y1 + p.X));
                o.Add(new JigsawPoint(x1, y1));
                if (r < rows - 1) for (int i = below[r, c].Length - 1; i >= 0; i--) o.Add(new JigsawPoint(-x1 + below[r, c][i].X, y1 + below[r, c][i].Y));
                o.Add(new JigsawPoint(-x1, y1));
                if (c > 0) for (int i = right[r, c - 1].Length - 1; i >= 0; i--) o.Add(new JigsawPoint(-x1 + right[r, c - 1][i].Y, -y1 + right[r, c - 1][i].X));
                int index = r * cols + c;
                pieces[index] = new JigsawPiece(index, r, c, (c + 0.5f) * CellW, (r + 0.5f) * CellH, o.ToArray());
            }
            Pieces = pieces;
        }

        /// <summary>An inner edge without its two corners: X = along the edge, Y = out of it (in or out at random).</summary>
        JigsawPoint[] Edge(float length, Random rng)
        {
            float size = Math.Min(CellW, CellH);
            float sign = rng.Next(2) == 0 ? -1f : 1f;
            float middle = length / 2f + ((float)rng.NextDouble() * 2f - 1f) * Shift * size;
            var half = new List<JigsawPoint> { new JigsawPoint(-Shoulder, 0f) };
            // From the straight edge into the neck; the curve arrives in the direction of the round head.
            float tx = -(HeadCentre - NeckOut) / Radius, ty = NeckHalf / Radius;
            var b = new[]
            {
                new JigsawPoint(-Shoulder, 0f), new JigsawPoint(-0.06f, 0f),
                new JigsawPoint(-NeckHalf - tx * 0.03f, NeckOut - ty * 0.03f), new JigsawPoint(-NeckHalf, NeckOut),
            };
            for (int i = 1; i <= NeckSteps; i++) half.Add(Bezier(b, i / (float)NeckSteps));
            var points = new List<JigsawPoint>(half);
            double from = Math.Atan2(NeckOut - HeadCentre, -NeckHalf), sweep = 2.0 * Math.PI - 2.0 * Math.Asin(NeckHalf / Radius);
            for (int i = 1; i < HeadSteps; i++)
            {
                double a = from - sweep * i / HeadSteps;   // over the left side to the top and down the right side
                points.Add(new JigsawPoint((float)Math.Cos(a) * Radius, HeadCentre + (float)Math.Sin(a) * Radius));
            }
            for (int i = half.Count - 1; i >= 0; i--) points.Add(new JigsawPoint(-half[i].X, half[i].Y));

            var edge = new JigsawPoint[points.Count];
            for (int i = 0; i < edge.Length; i++) edge[i] = new JigsawPoint(middle + points[i].X * size, sign * points[i].Y * size);
            return edge;
        }

        static JigsawPoint Bezier(JigsawPoint[] b, float t)
        {
            float s = 1f - t, b0 = s * s * s, b1 = 3f * s * s * t, b2 = 3f * s * t * t, b3 = t * t * t;
            return new JigsawPoint(b0 * b[0].X + b1 * b[1].X + b2 * b[2].X + b3 * b[3].X,
                b0 * b[0].Y + b1 * b[1].Y + b2 * b[2].Y + b3 * b[3].Y);
        }

        /// <summary>Twice the signed area; positive = clockwise on screen (y down).</summary>
        static double Cross(JigsawPoint a, JigsawPoint b, JigsawPoint c) =>
            ((double)b.X - a.X) * ((double)c.Y - a.Y) - ((double)b.Y - a.Y) * ((double)c.X - a.X);

        /// <summary>Ear clipping: the outline (clockwise on screen, no crossings) as triangles, clockwise as UI Toolkit wants them.</summary>
        public static ushort[] Triangulate(JigsawPoint[] p)
        {
            const double flat = 1e-10;
            int left = p.Length;
            var next = new int[left];
            var prev = new int[left];
            for (int k = 0; k < left; k++)
            {
                next[k] = (k + 1) % left;
                prev[k] = (k + left - 1) % left;
            }
            var result = new List<ushort>((left - 2) * 3);
            int i = 0, misses = 0;
            while (left > 2)
            {
                int a = prev[i], b = next[i];
                double turn = Cross(p[a], p[i], p[b]);
                bool straight = Math.Abs(turn) <= flat;       // on the line between its neighbours: no triangle needed
                bool forced = misses > left;                  // cannot happen with our outlines; never an endless loop
                if (!straight && !forced && !(turn > 0 && IsEar(p, next, a, i, b)))
                {
                    i = b;
                    misses++;
                    continue;
                }
                if (!straight)
                {
                    result.Add((ushort)a);
                    result.Add((ushort)i);
                    result.Add((ushort)b);
                }
                next[a] = b;
                prev[b] = a;
                left--;
                misses = 0;
                i = b;
            }
            return result.ToArray();
        }

        static bool IsEar(JigsawPoint[] p, int[] next, int a, int i, int b)
        {
            for (int k = next[b]; k != a; k = next[k])
                if (Cross(p[a], p[i], p[k]) >= 0 && Cross(p[i], p[b], p[k]) >= 0 && Cross(p[b], p[a], p[k]) >= 0) return false;
            return true;
        }
    }

    /// <summary>Where a piece is: in the tray, lying loose on the board, or locked in its place.</summary>
    public enum JigsawPlace { Tray, Loose, Locked }

    /// <summary>What a drop (or a turn) did.</summary>
    public enum JigsawDrop { None, Tray, Loose, Locked }

    /// <summary>
    /// One Jigsaw being played (memory only): the cut, where every piece is and how it is turned, the moves and hints.
    /// Every drop is one move (also back into the tray); a tap that turns a piece is none. A locked piece never moves again.
    /// </summary>
    public sealed class JigsawGame
    {
        readonly JigsawPlace[] places;
        readonly int[] turns;
        readonly JigsawPoint[] loosePoints;   // the centre in 0..1 of the board (kept when the board's size changes)
        readonly List<int> tray = new List<int>();
        readonly List<int> loose = new List<int>();

        public PuzzleSession Session { get; }
        public JigsawCut Cut { get; }
        public bool RotationOn { get; }
        public int Moves { get; private set; }
        public int HintsUsed { get; private set; }
        public int PlacedCount { get; private set; }

        public JigsawGame(PuzzleSession session, Random rng = null)
        {
            Session = session ?? throw new ArgumentNullException(nameof(session));
            var c = session.content;
            if (!JigsawRules.Usable(c)) throw new ArgumentException("A jigsaw needs a picture and a grid", nameof(session));
            rng ??= new Random();
            Cut = new JigsawCut(c.rows, c.cols, JigsawRules.Aspect(c), rng);
            RotationOn = c.rotation;
            places = new JigsawPlace[Count];
            turns = new int[Count];
            loosePoints = new JigsawPoint[Count];
            for (int i = 0; i < Count; i++)
            {
                if (RotationOn) turns[i] = rng.Next(4);
                tray.Insert(rng.Next(tray.Count + 1), i);
            }
        }

        public int Count => Cut.Pieces.Count;
        public bool AllPlaced => PlacedCount >= Count;
        public IReadOnlyList<int> Tray => tray;

        /// <summary>The pieces lying on the board, the topmost last.</summary>
        public IReadOnlyList<int> Loose => loose;

        public JigsawPlace PlaceOf(int piece) => places[piece];
        public int TurnsOf(int piece) => turns[piece];

        /// <summary>The centre of a piece on a board of this size (dp): its own place when locked, else where it lies.</summary>
        public JigsawPoint CentreOf(int piece, float boardW, float boardH) =>
            places[piece] == JigsawPlace.Loose
                ? new JigsawPoint(loosePoints[piece].X * boardW, loosePoints[piece].Y * boardH)
                : TargetOf(piece, boardW, boardH);

        public JigsawPoint TargetOf(int piece, float boardW, float boardH)
        {
            var p = Cut.Pieces[piece];
            return new JigsawPoint((p.Col + 0.5f) * boardW / Cut.Cols, (p.Row + 0.5f) * boardH / Cut.Rows);
        }

        /// <summary>
        /// A piece let go with its centre at (x, y) of the board (dp; outside the board = into the tray, at
        /// <paramref name="traySlot"/>). Counts one move. Near its place and upright → locked; else it stays where it is
        /// (whole on the board).
        /// </summary>
        public JigsawDrop Drop(int piece, float x, float y, float boardW, float boardH, int traySlot)
        {
            if (piece < 0 || piece >= Count || places[piece] == JigsawPlace.Locked || !(boardW > 0f) || !(boardH > 0f)) return JigsawDrop.None;
            Moves++;
            tray.Remove(piece);
            loose.Remove(piece);
            if (!(x >= 0f && x <= boardW && y >= 0f && y <= boardH))
            {
                places[piece] = JigsawPlace.Tray;
                tray.Insert(Math.Max(0, Math.Min(traySlot, tray.Count)), piece);
                return JigsawDrop.Tray;
            }
            places[piece] = JigsawPlace.Loose;
            loose.Add(piece);
            bool sideways = turns[piece] % 2 != 0;
            float w = boardW / Cut.Cols, h = boardH / Cut.Rows;
            loosePoints[piece] = new JigsawPoint(Inside(x, sideways ? h : w, boardW) / boardW, Inside(y, sideways ? w : h, boardH) / boardH);
            return TryLock(piece, boardW, boardH) ? JigsawDrop.Locked : JigsawDrop.Loose;
        }

        static float Inside(float centre, float size, float board) =>
            size >= board ? board / 2f : Math.Max(size / 2f, Math.Min(board - size / 2f, centre));

        /// <summary>A tap: a quarter turn clockwise (only when the puzzle has rotation). A loose piece that now fits locks.</summary>
        public JigsawDrop Turn(int piece, float boardW, float boardH)
        {
            if (!RotationOn || piece < 0 || piece >= Count || places[piece] == JigsawPlace.Locked) return JigsawDrop.None;
            turns[piece] = JigsawRules.Turns(turns[piece] + 1);
            if (places[piece] == JigsawPlace.Tray) return JigsawDrop.Tray;
            return TryLock(piece, boardW, boardH) ? JigsawDrop.Locked : JigsawDrop.Loose;
        }

        bool TryLock(int piece, float boardW, float boardH)
        {
            var at = CentreOf(piece, boardW, boardH);
            var target = TargetOf(piece, boardW, boardH);
            if (!JigsawRules.Snaps(at.X - target.X, at.Y - target.Y, turns[piece], boardW / Cut.Cols, boardH / Cut.Rows)) return false;
            loose.Remove(piece);
            places[piece] = JigsawPlace.Locked;
            PlacedCount++;
            return true;
        }

        /// <summary>
        /// The piece a hint shows, counted: the topmost one lying loose on the board, else the tray's at
        /// <paramref name="traySlot"/> (the first the player sees). -1 when every piece is placed (not counted).
        /// </summary>
        public int Hint(int traySlot)
        {
            int piece = loose.Count > 0 ? loose[loose.Count - 1]
                : tray.Count > 0 ? tray[Math.Max(0, Math.Min(traySlot, tray.Count - 1))] : -1;
            if (piece >= 0) HintsUsed++;
            return piece;
        }

        public int MinSeconds(int? serverMinSeconds = null) => JigsawRules.MinSeconds(Count, serverMinSeconds);

        /// <summary>Always true once every piece is placed: each one was dropped at least once.</summary>
        public bool EnoughMoves => Moves >= JigsawRules.MinMoves(Count);

        public PuzzleCompleteRequest ToRequest(int durationSeconds) => new PuzzleCompleteRequest
        {
            foundWords = null,
            durationSeconds = Math.Max(0, durationSeconds),
            hintsUsed = Math.Min(HintsUsed, JigsawRules.MaxHints),
            moves = Math.Min(Moves, JigsawRules.MaxMoves),
        };
    }

    /// <summary>What a finger moving on the tray does.</summary>
    public enum JigsawGesture { Wait, Scroll, Drag }

    /// <summary>
    /// The game page's sizes (dp; the values of Puzzles.uss .jg* rules: keep in step, Jigsaw17DecTests). The board as wide
    /// as the screen, the tray of pieces below it; on a short phone the board shrinks so the tray always has room and the
    /// page never scrolls. On a wide, low page (tablet in landscape) the tray goes to the right of the board. The tray
    /// scrolls along its long side, so moving a piece towards the board always picks it up.
    /// </summary>
    public static class JigsawLayout
    {
        public const float PagePad = 8f;      // .ws padding (every side)
        public const float Top = 48f;         // .ws__top
        public const float Gap = 8f;          // margin-top of the progress block, the field and the tools; board ↔ tray
        public const float Progress = 62f;    // .jg__progress: puzzle title 22 + instruction 20 + 2 + "N of M placed" 18
        public const float Tools = 76f;       // .ws__tools
        public const float TrayMin = 96f, TrayMax = 320f;
        public const float MinBoard = 80f;
        public const float MaxBoard = 720f;   // the longer side on large tablets
        public const float SideGain = 1.15f;
        public const float SlotPad = 6f, SlotMin = 48f, SlotMax = 112f;   // 48: an easy tap target also for the smallest pieces
        public const float Slop = 8f;         // a finger that moved less is a tap

        /// <summary>Everything above and below the field (board + tray).</summary>
        public const float Fixed = PagePad * 2f + Top + Gap + Progress + Gap + Gap + Tools;

        public readonly struct Plan
        {
            public readonly float FieldW, FieldH;
            public readonly PictureRect Board, Tray;   // in the field
            public readonly bool TrayAtSide;
            public readonly float CellW, CellH;
            public readonly int Lanes;                 // rows of pieces in the tray (columns when it is at the side)
            public readonly float SlotAlong, SlotAcross, TrayScale;

            public Plan(float fieldW, float fieldH, PictureRect board, PictureRect tray, bool atSide, int rows, int cols)
            {
                FieldW = fieldW;
                FieldH = fieldH;
                Board = board;
                Tray = tray;
                TrayAtSide = atSide;
                CellW = board.W / cols;
                CellH = board.H / rows;
                float extent = Math.Max(CellW, CellH) + 2f * JigsawCut.TabDepth * Math.Min(CellW, CellH);   // turned pieces too
                float across = atSide ? tray.W : tray.H;
                float wanted = Math.Max(SlotMin, Math.Min(SlotMax, (extent + SlotPad) * 0.8f));
                Lanes = Math.Max(1, (int)(across / wanted));
                SlotAcross = across / Lanes;
                TrayScale = Math.Min(1f, (SlotAcross - SlotPad) / extent);
                SlotAlong = Math.Max(SlotMin, extent * TrayScale + SlotPad);
            }

            public float TrayLength => TrayAtSide ? Tray.H : Tray.W;

            /// <summary>The length of the whole row of pieces.</summary>
            public float ContentLength(int count) => (count + Lanes - 1) / Lanes * SlotAlong;

            public float MaxScroll(int count) => Math.Max(0f, ContentLength(count) - TrayLength);

            /// <summary>Few pieces stand in the middle of the tray.</summary>
            float Lead(int count) => Math.Max(0f, (TrayLength - ContentLength(count)) / 2f);

            /// <summary>The centre of a slot in the tray's unscrolled content (x, y in dp).</summary>
            public JigsawPoint SlotCentre(int slot, int count)
            {
                float along = Lead(count) + (slot / Lanes + 0.5f) * SlotAlong, across = (slot % Lanes + 0.5f) * SlotAcross;
                return TrayAtSide ? new JigsawPoint(across, along) : new JigsawPoint(along, across);
            }

            /// <summary>The slot at a point of the unscrolled content (may be ≥ count; never negative).</summary>
            public int SlotAt(float x, float y, int count)
            {
                float along = (TrayAtSide ? y : x) - Lead(count), across = TrayAtSide ? x : y;
                int step = Math.Max(0, (int)Math.Floor(along / SlotAlong));
                int lane = Math.Max(0, Math.Min(Lanes - 1, (int)Math.Floor(across / SlotAcross)));
                return step * Lanes + lane;
            }
        }

        public static Plan For(float pageW, float pageH, float aspect, int rows, int cols)
        {
            if (!(aspect > 0f)) aspect = 1f;
            rows = Math.Max(1, rows);
            cols = Math.Max(1, cols);
            float inner = Math.Max(0f, pageW - PagePad * 2f), room = Math.Max(0f, pageH - Fixed);
            float most = MaxBoard * Math.Min(1f, aspect);
            float belowW = Math.Min(Math.Min(inner, most), Math.Max(0f, room - Gap - TrayMin) * aspect);
            float sideW = Math.Min(Math.Min(Math.Max(0f, inner - Gap - TrayMin), most), room * aspect);
            bool side = sideW > belowW * SideGain;
            float w = (float)Math.Floor(Math.Max(Math.Min(MinBoard, inner), side ? sideW : belowW)), h = w / aspect;
            if (side)
            {
                float across = Clamp(inner - w - Gap, TrayMin, TrayMax), fieldH = Math.Max(room, h);
                float x = Math.Max(0f, (inner - w - Gap - across) / 2f);
                return new Plan(inner, fieldH, new PictureRect(x, (fieldH - h) / 2f, w, h),
                    new PictureRect(x + w + Gap, 0f, across, fieldH), true, rows, cols);
            }
            float tray = Clamp((float)Math.Floor(room - h - Gap), TrayMin, TrayMax);
            return new Plan(inner, h + Gap + tray, new PictureRect((inner - w) / 2f, 0f, w, h),
                new PictureRect(0f, h + Gap, inner, tray), false, rows, cols);
        }

        static float Clamp(float v, float min, float max) => Math.Max(min, Math.Min(max, v));

        /// <summary>
        /// A finger that went down on a tray piece and moved: along the tray scrolls it, towards (or away from) the board
        /// picks the piece up; a tray that does not scroll always picks it up.
        /// </summary>
        public static JigsawGesture Decide(float along, float across, bool scrolls)
        {
            if (along * along + across * across < Slop * Slop) return JigsawGesture.Wait;
            return !scrolls || Math.Abs(across) >= Math.Abs(along) * 0.7f ? JigsawGesture.Drag : JigsawGesture.Scroll;
        }
    }
}
