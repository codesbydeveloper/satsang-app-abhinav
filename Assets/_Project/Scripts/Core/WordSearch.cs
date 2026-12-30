using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace SatsangSpark.Core
{
    /// <summary>A grid position (row from the top, column from the left).</summary>
    public readonly struct GridCell : IEquatable<GridCell>
    {
        public readonly int Row, Col;
        public GridCell(int row, int col) { Row = row; Col = col; }
        public bool Equals(GridCell o) => Row == o.Row && Col == o.Col;
        public override bool Equals(object o) => o is GridCell c && Equals(c);
        public override int GetHashCode() => Row * 397 ^ Col;
        public override string ToString() => "(" + Row.ToString(CultureInfo.InvariantCulture) + "," + Col.ToString(CultureInfo.InvariantCulture) + ")";
    }

    /// <summary>A straight direction on the grid: one step of rows and columns (each -1, 0 or 1).</summary>
    public readonly struct GridDirection : IEquatable<GridDirection>
    {
        public readonly int DRow, DCol;
        public GridDirection(int dRow, int dCol) { DRow = dRow; DCol = dCol; }
        public bool Equals(GridDirection o) => DRow == o.DRow && DCol == o.DCol;
        public override bool Equals(object o) => o is GridDirection d && Equals(d);
        public override int GetHashCode() => DRow * 3 + DCol;

        public static readonly GridDirection Right = new GridDirection(0, 1), Down = new GridDirection(1, 0),
            DownRight = new GridDirection(1, 1), UpRight = new GridDirection(-1, 1), Left = new GridDirection(0, -1),
            Up = new GridDirection(-1, 0), UpLeft = new GridDirection(-1, -1), DownLeft = new GridDirection(1, -1);

        /// <summary>Left-to-right and top-to-bottom: the young age groups.</summary>
        public static readonly GridDirection[] Forward = { Right, Down };

        /// <summary>Also diagonal and backwards: the older age groups.</summary>
        public static readonly GridDirection[] All = { Right, Down, DownRight, UpRight, Left, Up, UpLeft, DownLeft };
    }

    /// <summary>Where one word lies on the grid.</summary>
    public sealed class WordPlacement
    {
        public int WordIndex { get; }
        public GridCell Start { get; }
        public GridDirection Direction { get; }
        public int Length { get; }

        public WordPlacement(int wordIndex, GridCell start, GridDirection direction, int length)
        {
            WordIndex = wordIndex;
            Start = start;
            Direction = direction;
            Length = length;
        }

        public IEnumerable<GridCell> Cells()
        {
            for (int i = 0; i < Length; i++) yield return new GridCell(Start.Row + Direction.DRow * i, Start.Col + Direction.DCol * i);
        }
    }

    /// <summary>
    /// Word Search rules (Milestone 3, contract 6.6), pure and EditMode-tested. Each <c>letters</c> item from the server is
    /// one cell, exactly as sent: Gujarati letter groups (vowel signs, conjuncts) are never split on the device.
    /// </summary>
    public static class WordSearchRules
    {
        /// <summary>The server's default for PUZZLE_TOO_FAST (3 s per word); details.minSeconds wins when it answers so.</summary>
        public const int MinSecondsPerWord = 3;

        /// <summary>The grid never grows past this (20 words of 12 cells still fit).</summary>
        public const int MaxSize = 20;

        static readonly string[] Small = { "Shishu", "Bals/Balikas A" };
        static readonly string[] Medium = { "Bals/Balikas B", "Bals/Balikas C" };
        static readonly string[] Young = { "Shishu", "Bals/Balikas A", "Bals/Balikas B" };

        /// <summary>6 × 6 for Shishu and Bals A, 8 × 8 for Bals B / C, 10 × 10 from Kishors (13–25; also the
        /// retired Kishors A / B keys) on, every direction; unknown → 8 × 8.</summary>
        public static int BaseSize(string ageGroup) =>
            Small.Contains(ageGroup) ? 6 : Medium.Contains(ageGroup) ? 8 : AgeGroups.LocKey(ageGroup) != null ? 10 : 8;

        /// <summary>Up to Bals B (9 years) words only run left-to-right and top-to-bottom; unknown counts as young.</summary>
        public static bool IsYoung(string ageGroup) => Young.Contains(ageGroup) || AgeGroups.LocKey(ageGroup) == null;

        public static GridDirection[] Directions(string ageGroup) => IsYoung(ageGroup) ? GridDirection.Forward : GridDirection.All;

        /// <summary>The age group's size, grown so the longest word fits in one line.</summary>
        public static int StartSize(string ageGroup, IEnumerable<IReadOnlyList<string>> words) =>
            Math.Min(MaxSize, Math.Max(BaseSize(ageGroup), words.Select(w => w.Count).DefaultIfEmpty(0).Max()));

        /// <summary>The cells of a word: the server's letters as sent (only empty items are left out).</summary>
        public static List<string> CellsOf(PuzzleWord w) =>
            w?.letters?.Where(l => !string.IsNullOrEmpty(l)).ToList() ?? new List<string>();

        /// <summary>A word the grid can hold: a word to send back and 1–<see cref="MaxSize"/> cells.</summary>
        public static bool Usable(PuzzleWord w)
        {
            int n = CellsOf(w).Count;
            return w != null && !string.IsNullOrWhiteSpace(w.word) && n >= 1 && n <= MaxSize;
        }

        /// <summary>The filler: every different cell of the puzzle's own words, in first-seen order.</summary>
        public static List<string> LetterSet(IEnumerable<IReadOnlyList<string>> words)
        {
            var set = new List<string>();
            foreach (var w in words)
            foreach (var cell in w)
                if (!set.Any(s => Same(s, cell))) set.Add(cell);
            return set;
        }

        /// <summary>Two cells match: Unicode NFC, English without regard to case (as the server compares).</summary>
        public static bool Same(string a, string b) =>
            string.Equals(Normal(a), Normal(b), StringComparison.OrdinalIgnoreCase);

        static string Normal(string s) => (s ?? string.Empty).Normalize(NormalizationForm.FormC);

        /// <summary>The seconds that must have passed before complete is sent (the default rule, or the server's answer).</summary>
        public static int MinSeconds(int wordCount, int? serverMinSeconds = null) =>
            Math.Max(Math.Max(0, wordCount) * MinSecondsPerWord, serverMinSeconds ?? 0);

        /// <summary>
        /// The straight line from <paramref name="from"/> towards <paramref name="to"/> (snapped to the nearest of the 8
        /// directions), cut at the grid's edge. A drag can go any way; only the words decide what counts.
        /// </summary>
        public static List<GridCell> Line(GridCell from, GridCell to, int size)
        {
            var cells = new List<GridCell>();
            if (!Inside(from, size)) return cells;
            int dr = to.Row - from.Row, dc = to.Col - from.Col;
            int n = Math.Max(Math.Abs(dr), Math.Abs(dc));
            var dir = new GridDirection(0, 0);
            if (n > 0)
            {
                double angle = Math.Atan2(dr, dc);
                int k = (int)Math.Round(angle / (Math.PI / 4));
                dir = new GridDirection((int)Math.Round(Math.Sin(k * Math.PI / 4)), (int)Math.Round(Math.Cos(k * Math.PI / 4)));
                // the length along the snapped direction: the larger step for diagonals, the matching one for straights
                n = dir.DRow != 0 && dir.DCol != 0 ? n : dir.DRow != 0 ? Math.Abs(dr) : Math.Abs(dc);
            }
            for (int i = 0; i <= n; i++)
            {
                var c = new GridCell(from.Row + dir.DRow * i, from.Col + dir.DCol * i);
                if (!Inside(c, size)) break;
                cells.Add(c);
            }
            return cells;
        }

        public static bool Inside(GridCell c, int size) => c.Row >= 0 && c.Col >= 0 && c.Row < size && c.Col < size;

        /// <summary>
        /// Every cell of a grid has the SAME font size (client, 16 Dec 2026: conjuncts were drawn smaller than single
        /// letters and looked like another size): this share of the cell. A line of Gujarati with a sign above and below
        /// (about 1.2 × the font) still fits the cell's height.
        /// </summary>
        public const float GridFontShare = 0.56f;

        /// <summary>The widest a cell's text may be, as a share of the cell: only a group wider than this is drawn smaller.</summary>
        public const float LetterRoomShare = 0.88f;

        public const float MinLetterFont = 8f;

        /// <summary>The grid's one font size (whole dp).</summary>
        public static float GridFont(float cellSize) => Math.Max(MinLetterFont, (float)Math.Round(cellSize * GridFontShare));

        /// <summary>
        /// The font size of one cell: <see cref="GridFont"/>, or just as much smaller as its text needs to fit the cell's
        /// width. <paramref name="widthAtGridFont"/> = its measured width at the grid font (0 = not measured yet).
        /// </summary>
        public static float LetterFont(float cellSize, float widthAtGridFont)
        {
            float font = GridFont(cellSize), room = cellSize * LetterRoomShare;
            if (float.IsNaN(widthAtGridFont) || widthAtGridFont <= room) return font;
            return Math.Max(MinLetterFont, (float)Math.Floor(font * room / widthAtGridFont * 4f) / 4f);
        }

        /// <summary>How many letter widths a text takes: vowel signs none, a letter after the virama (half form) half.</summary>
        public static float TextUnits(string text)
        {
            float units = 0f;
            bool afterVirama = false;
            foreach (char ch in text ?? string.Empty)
            {
                var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
                bool mark = cat == UnicodeCategory.NonSpacingMark || cat == UnicodeCategory.SpacingCombiningMark || cat == UnicodeCategory.EnclosingMark;
                if (!mark) units += afterVirama ? 0.5f : 1f;
                afterVirama = ch == '્';
            }
            return units;
        }
    }

    /// <summary>A built grid: every word placed in bounds, overlaps only on identical cells, the rest filler.</summary>
    public sealed class WordSearchGrid
    {
        const int AttemptsPerSize = 20;

        public int Size { get; }
        public List<WordPlacement> Placements { get; }
        readonly string[,] cells;

        WordSearchGrid(int size, string[,] cells, List<WordPlacement> placements)
        {
            Size = size;
            this.cells = cells;
            Placements = placements;
        }

        public string this[GridCell c] => cells[c.Row, c.Col];
        public string this[int row, int col] => cells[row, col];

        public WordPlacement PlacementOf(int wordIndex) => Placements.FirstOrDefault(p => p.WordIndex == wordIndex);

        /// <param name="words">Word index → its cells (only these are placed).</param>
        /// <param name="filler">The letter set for the empty cells (never empty when words are given).</param>
        public static WordSearchGrid Build(IReadOnlyDictionary<int, IReadOnlyList<string>> words, int startSize,
            IReadOnlyList<GridDirection> directions, IReadOnlyList<string> filler, Random rng)
        {
            if (directions == null || directions.Count == 0) throw new ArgumentException("No directions", nameof(directions));
            int longest = words.Values.Select(w => w.Count).DefaultIfEmpty(1).Max();
            int largest = Math.Max(WordSearchRules.MaxSize, Math.Max(longest, words.Count));
            for (int size = Math.Max(Math.Max(1, startSize), longest); size <= largest; size++)
            {
                WordSearchGrid grid = null;
                for (int attempt = 0; attempt < AttemptsPerSize && grid == null; attempt++) grid = TryBuild(words, size, directions, rng);
                grid ??= Pack(words, size);   // many long words for a young age: row by row before the grid grows
                if (grid == null) continue;
                var set = filler != null && filler.Count > 0 ? filler : new[] { "A" };
                for (int r = 0; r < size; r++)
                for (int c = 0; c < size; c++)
                    if (grid.cells[r, c] == null) grid.cells[r, c] = set[rng.Next(set.Count)];
                return grid;
            }
            throw new InvalidOperationException("The words do not fit on a grid");   // never: one word per row always fits
        }

        /// <summary>
        /// The fallback: each word left-to-right at the first free place, row by row (left-to-right is allowed for every
        /// age). With one word per row it always fits once the grid has as many rows as words.
        /// </summary>
        static WordSearchGrid Pack(IReadOnlyDictionary<int, IReadOnlyList<string>> words, int size)
        {
            var cells = new string[size, size];
            var placements = new List<WordPlacement>();
            foreach (var entry in words.OrderByDescending(w => w.Value.Count).ThenBy(w => w.Key))
            {
                WordPlacement placed = null;
                for (int r = 0; r < size && placed == null; r++)
                for (int c = 0; c < size && placed == null; c++)
                    if (Fits(cells, size, entry.Value, new GridCell(r, c), GridDirection.Right))
                        placed = new WordPlacement(entry.Key, new GridCell(r, c), GridDirection.Right, entry.Value.Count);
                if (placed == null) return null;
                int i = 0;
                foreach (var cell in placed.Cells()) cells[cell.Row, cell.Col] = entry.Value[i++];
                placements.Add(placed);
            }
            placements.Sort((a, b) => a.WordIndex.CompareTo(b.WordIndex));
            return new WordSearchGrid(size, cells, placements);
        }

        static WordSearchGrid TryBuild(IReadOnlyDictionary<int, IReadOnlyList<string>> words, int size,
            IReadOnlyList<GridDirection> directions, Random rng)
        {
            var cells = new string[size, size];
            var placements = new List<WordPlacement>();
            var candidates = new List<(GridCell start, GridDirection dir)>();
            foreach (var entry in words.OrderByDescending(w => w.Value.Count).ThenBy(w => w.Key))
            {
                var word = entry.Value;
                candidates.Clear();
                foreach (var dir in directions)
                for (int r = 0; r < size; r++)
                for (int c = 0; c < size; c++)
                    if (Fits(cells, size, word, new GridCell(r, c), dir)) candidates.Add((new GridCell(r, c), dir));
                if (candidates.Count == 0) return null;
                var (start, d) = candidates[rng.Next(candidates.Count)];
                var placement = new WordPlacement(entry.Key, start, d, word.Count);
                int i = 0;
                foreach (var cell in placement.Cells()) cells[cell.Row, cell.Col] = word[i++];
                placements.Add(placement);
            }
            placements.Sort((a, b) => a.WordIndex.CompareTo(b.WordIndex));
            return new WordSearchGrid(size, cells, placements);
        }

        static bool Fits(string[,] cells, int size, IReadOnlyList<string> word, GridCell start, GridDirection dir)
        {
            int endRow = start.Row + dir.DRow * (word.Count - 1), endCol = start.Col + dir.DCol * (word.Count - 1);
            if (!WordSearchRules.Inside(new GridCell(endRow, endCol), size)) return false;
            for (int i = 0; i < word.Count; i++)
            {
                var existing = cells[start.Row + dir.DRow * i, start.Col + dir.DCol * i];
                if (existing != null && !string.Equals(existing, word[i], StringComparison.Ordinal)) return false;
            }
            return true;
        }
    }

    /// <summary>
    /// Seconds of play, paused while the pause menu is open or the app is away. The time source is passed in (tests).
    /// </summary>
    public sealed class PlayClock
    {
        readonly Func<double> now;
        double total;
        double? since;

        public PlayClock(Func<double> nowSeconds) { now = nowSeconds; }

        public bool Running => since.HasValue;

        public void Resume()
        {
            if (!since.HasValue) since = now();
        }

        public void Pause()
        {
            if (!since.HasValue) return;
            total += Math.Max(0, now() - since.Value);
            since = null;
        }

        /// <summary>Whole seconds played (what complete sends as durationSeconds).</summary>
        public int Seconds => (int)Math.Floor(total + (since.HasValue ? Math.Max(0, now() - since.Value) : 0));
    }

    /// <summary>
    /// One Word Search being played (memory only): the session's words, the grid, what was found, the hints used. The
    /// server checks the finish; the app never computes Sparks.
    /// </summary>
    public sealed class WordSearchGame
    {
        readonly Random rng;
        readonly bool[] found;
        readonly List<int> foundOrder = new List<int>();
        readonly Dictionary<int, List<GridCell>> foundCells = new Dictionary<int, List<GridCell>>();
        readonly List<string> letterSet;
        int hintCursor;

        public PuzzleSession Session { get; }
        public string AgeGroup { get; }
        public IReadOnlyList<PuzzleWord> Words { get; }
        public IReadOnlyList<IReadOnlyList<string>> WordCells { get; }
        public WordSearchGrid Grid { get; private set; }
        public int HintsUsed { get; private set; }

        public WordSearchGame(PuzzleSession session, string ageGroup, Random rng = null)
        {
            var words = session?.content?.words?.Where(WordSearchRules.Usable).ToList();
            if (words == null || words.Count == 0) throw new ArgumentException("A word search needs words", nameof(session));
            Session = session;
            AgeGroup = ageGroup;
            this.rng = rng ?? new Random();
            Words = words;
            WordCells = words.Select(w => (IReadOnlyList<string>)WordSearchRules.CellsOf(w)).ToList();
            found = new bool[words.Count];
            letterSet = WordSearchRules.LetterSet(WordCells);
            BuildGrid();
        }

        public int Count => Words.Count;
        public bool IsFound(int wordIndex) => found[wordIndex];
        public int FoundCount => foundOrder.Count;
        public bool AllFound => foundOrder.Count == Words.Count;

        /// <summary>The cells to keep highlighted per found word (only those found on the current grid).</summary>
        public IReadOnlyDictionary<int, List<GridCell>> FoundCells => foundCells;

        /// <summary>
        /// A finished drag: the word it spells (forwards or backwards), if that word is not found yet; else null. Letters
        /// decide, so a word that also appears by chance in the filler counts too.
        /// </summary>
        public int? Select(IReadOnlyList<GridCell> cells)
        {
            if (cells == null || cells.Count < 1) return null;
            for (int i = 0; i < Words.Count; i++)
            {
                if (found[i] || WordCells[i].Count != cells.Count) continue;
                if (!Spells(cells, WordCells[i], reverse: false) && !Spells(cells, WordCells[i], reverse: true)) continue;
                found[i] = true;
                foundOrder.Add(i);
                foundCells[i] = cells.ToList();
                return i;
            }
            return null;
        }

        bool Spells(IReadOnlyList<GridCell> cells, IReadOnlyList<string> word, bool reverse)
        {
            for (int k = 0; k < cells.Count; k++)
            {
                if (!WordSearchRules.Inside(cells[k], Grid.Size)) return false;
                if (!WordSearchRules.Same(Grid[cells[k]], word[reverse ? word.Count - 1 - k : k])) return false;
            }
            return true;
        }

        /// <summary>The Hint button: the first cell of a word not found yet (taking turns); null when all are found.</summary>
        public GridCell? Hint()
        {
            for (int step = 0; step < Words.Count; step++)
            {
                int i = (hintCursor + step) % Words.Count;
                if (found[i]) continue;
                var placement = Grid.PlacementOf(i);
                if (placement == null) continue;
                hintCursor = i + 1;
                HintsUsed++;
                return placement.Start;
            }
            return null;
        }

        /// <summary>The Shuffle button: a new grid with only the words not found yet (found ones stay found in the list).</summary>
        public void Shuffle()
        {
            foundCells.Clear();
            BuildGrid();
        }

        void BuildGrid()
        {
            var open = new Dictionary<int, IReadOnlyList<string>>();
            for (int i = 0; i < Words.Count; i++)
                if (!found[i]) open[i] = WordCells[i];
            IEnumerable<IReadOnlyList<string>> sized = open.Count > 0 ? open.Values : (IEnumerable<IReadOnlyList<string>>)WordCells;
            int size = WordSearchRules.StartSize(AgeGroup, sized);
            Grid = WordSearchGrid.Build(open, size, WordSearchRules.Directions(AgeGroup), letterSet, rng);
        }

        /// <summary>The complete body: the found words' own <c>word</c> values (never the letters), seconds, hints.</summary>
        public PuzzleCompleteRequest ToRequest(int durationSeconds) => new PuzzleCompleteRequest
        {
            foundWords = foundOrder.Select(i => Words[i].word).ToList(),
            durationSeconds = Math.Max(0, Math.Min(86400, durationSeconds)),
            hintsUsed = Math.Min(1000, HintsUsed),
        };

        /// <summary>How long to wait before complete may be sent (PUZZLE_TOO_FAST otherwise).</summary>
        public int MinSeconds(int? serverMinSeconds = null) => WordSearchRules.MinSeconds(Words.Count, serverMinSeconds);
    }

    /// <summary>
    /// The Word Search page (redesign 10 Dec 2026, a classic word search look): top bar, word panel, "N of M found",
    /// the grid as wide as the screen, the round Hint / Shuffle buttons. Sizes in dp = the values in Puzzles.uss
    /// (keep in step; Puzzles10DecTests). Computed from the page size only, never from what it changes (no layout loop).
    /// </summary>
    public static class WordSearchLayout
    {
        public const float SideMargin = 8f;      // .ws padding left / right
        public const float PageY = 16f;          // .ws padding top + bottom
        public const float TopBar = 48f;         // .ws__top height
        public const float Gap = 8f;             // between the blocks (.ws__panel, .ws__progress, .ws__board, .ws__tools margin-top)
        public const float Progress = 20f;       // .ws__progress height
        public const float Tools = 76f;          // .ws__tools height: 52 circle + 4 + 20 label
        public const float ToolCircle = 52f;     // .ws-tool__circle
        public const float PanelPadX = 12f, PanelPadY = 10f;   // .ws__panel padding
        public const float PanelHeader = 26f;    // .ws__panel-title height
        public const float WordRow = 34f;        // .ws-word min-height 30 + margin 2 × 2
        public const float WordFont = 16f;       // --font-wordsearch-word
        public const float WordPadX = 10f;       // .ws-word padding left / right
        public const float CharWidthShare = 0.62f;   // a bold letter is at most about this wide (share of the font size)
        public const float BoardPad = 4f;        // .ws__board padding: the cream board around the cells
        public const float MinGrid = 160f;
        public const float MaxGrid = 640f;       // large tablets: the letters stay a normal size, the page keeps its centre
        public const float ContentMax = 520f;    // --content-max-width: the panel on tablets / landscape
        public const int MinPanelRows = 2;       // always room for two rows of words (more scroll inside the panel)

        public const float HintRow = 24f;        // .ws__word-hint: its own row below the words (height 20 + margin-top 4)

        public static float PanelMin => PanelPadY * 2f + PanelHeader + WordRow * MinPanelRows + HintRow;

        /// <summary>Everything but the panel and the grid, for a page of this height.</summary>
        public static float Fixed => PageY + TopBar + Progress + Tools + Gap * 4f;

        public readonly struct Plan
        {
            public readonly float GridSide, PanelMax, PanelWidth;
            public Plan(float gridSide, float panelMax, float panelWidth) { GridSide = gridSide; PanelMax = panelMax; PanelWidth = panelWidth; }
        }

        /// <summary>
        /// The grid is as wide as the screen (small side margins, at most MaxGrid) unless the height needs it smaller: the panel always
        /// keeps two rows of words. What is left above that is the panel's most (it scrolls inside when it has more).
        /// </summary>
        public static Plan For(float pageWidth, float pageHeight)
        {
            float width = Math.Max(0f, pageWidth - SideMargin * 2f);
            float grid = Math.Min(Math.Min(width, MaxGrid), pageHeight - Fixed - PanelMin);
            grid = Math.Max(grid, Math.Min(MinGrid, width));
            grid = (float)Math.Floor(grid);
            float panelMax = Math.Max(PanelMin, pageHeight - Fixed - grid);
            return new Plan(grid, panelMax, Math.Min(width, ContentMax));
        }

        /// <summary>The cell size for a grid of n × n inside the board.</summary>
        public static float CellSize(float gridSide, int n) => n <= 0 ? 0f : (float)Math.Floor((gridSide - BoardPad * 2f) / n);

        /// <summary>
        /// A word's text width at a font size, estimated (vowel signs none, a half form half; spaces count as letters):
        /// used until the real text is measured, and by the tests. A word is always ONE line (white-space: nowrap).
        /// </summary>
        public static float TextWidth(string word, float font = WordFont) =>
            WordSearchRules.TextUnits(word) * font * CharWidthShare;

        /// <summary>The room a word needs in its column: its text + the chip's padding + a little slack.</summary>
        public static float WordWidth(string word, float font = WordFont) => TextWidth(word, font) + WordPadX * 2f + WordSlack;

        public const float WordSlack = 4f;       // rounding / measuring differences: never a wrap or a cut
        public const float MinWordFont = 12f;    // smaller only with one column and a very long word
        public const float MinAnyFont = 8f;

        /// <summary>The word list: columns, the font size of every word, each column's width in dp (never 0, never %).</summary>
        public readonly struct WordList
        {
            public readonly int Columns;
            public readonly float Font, CellWidth;
            public WordList(int columns, float font, float cellWidth) { Columns = columns; Font = font; CellWidth = cellWidth; }

            /// <summary>The room a text of this width (at WordFont) has, and needs, at this plan's font.</summary>
            public bool Fits(float textWidthAtWordFont) =>
                textWidthAtWordFont * Font / WordFont + WordPadX * 2f + WordSlack <= CellWidth + 0.01f;
        }

        /// <summary>
        /// 3 columns when every word fits a third of the panel at the normal size; else 2; else 2 with a smaller font
        /// (≥ <see cref="MinWordFont"/>); else 1 column (the font only as small as that word needs). Never more columns
        /// than words, and every word stays on one line: never letter-per-line text.
        /// <paramref name="textWidths"/> = each word's text width at <see cref="WordFont"/> (measured, or <see cref="TextWidth"/>).
        /// </summary>
        public static WordList PlanWords(float panelWidth, IList<float> textWidths)
        {
            float inner = Math.Max(1f, panelWidth - PanelPadX * 2f);
            int count = textWidths?.Count ?? 0;
            if (count == 0) return new WordList(1, WordFont, (float)Math.Floor(inner));
            float widest = textWidths.Max();
            float room(int cols) => (float)Math.Floor(inner / cols);
            float pad = WordPadX * 2f + WordSlack;

            for (int cols = Math.Min(3, count); cols >= 2; cols--)
                if (widest + pad <= room(cols)) return new WordList(cols, WordFont, room(cols));

            if (count >= 2)
            {
                float font = HalfSteps(WordFont * (room(2) - pad) / widest);
                if (font >= MinWordFont) return new WordList(2, font, room(2));
            }

            float one = room(1);
            float single = widest + pad <= one ? WordFont : Math.Max(MinAnyFont, HalfSteps(WordFont * (one - pad) / widest));
            return new WordList(1, single, one);
        }

        public static WordList PlanWords(float panelWidth, IEnumerable<string> words) =>
            PlanWords(panelWidth, (words ?? Enumerable.Empty<string>()).Select(w => TextWidth(w)).ToList());

        static float HalfSteps(float size) => (float)Math.Floor(size * 2f) / 2f;

        /// <summary>The column count of <see cref="PlanWords(float, IEnumerable{string})"/>.</summary>
        public static int Columns(float panelWidth, IEnumerable<string> words) => PlanWords(panelWidth, words).Columns;

        /// <summary>How many rows the word list needs.</summary>
        public static int Rows(int count, int columns) => columns <= 0 ? count : (count + columns - 1) / columns;
    }

    /// <summary>
    /// Where the "found" strike line crosses a word (fix 10 Dec 2026: in Gujarati it sat at the bottom like an
    /// underline). It goes through the middle of the BASE letters, not of the text box: Latin = the x-height band
    /// (baseline → 546 / 1000 em, Noto Sans Bold); Gujarati = the base letters (baseline → 603 / 1000 em, Noto Sans
    /// Gujarati Bold, measured from the glyph outlines), ignoring the room for top vowel signs (િ ી up to 896) and bottom
    /// marks (ુ ૂ down to −268). The text box comes from the label's measured text (after layout); where its baseline sits
    /// in that box is the one per-script constant (<see cref="BaselineShare"/>). All values here, nowhere else.
    /// </summary>
    public static class StrikeLine
    {
        public enum Script { Latin, Gujarati }

        public const float Thickness = 2f;              // = .ws-word__strike height (same in both languages)

        /// <summary>The base-letter band above the baseline, in em.</summary>
        public const float LatinBandEm = 0.546f;        // x-height (Noto Sans Bold OS/2 sxHeight)
        public const float GujaratiBandEm = 0.603f;     // top of ક વ ન મ … (Noto Sans Gujarati Bold glyphs)

        /// <summary>
        /// The baseline's place in the measured text box, as a share of its height from the top. Latin: the Noto Sans
        /// line box (ascent 1.069, descent 0.293 em → 0.785). Gujarati: tuned from Play mode — the old line at the box's
        /// middle sat on the baseline of the base letters, so the baseline is at 0.5. Change only these two to re-tune.
        /// </summary>
        public const float LatinBaselineShare = 1.069f / (1.069f + 0.293f);
        public const float GujaratiBaselineShare = 0.5f;

        /// <summary>The line box in em, used only until the label's text can be measured.</summary>
        public const float FallbackBoxEm = 1.069f + 0.293f;

        public static Script ScriptOf(string text)
        {
            foreach (char ch in text ?? string.Empty)
                if (ch >= '઀' && ch <= '૿') return Script.Gujarati;
            return Script.Latin;
        }

        public static float BandEm(Script s) => s == Script.Gujarati ? GujaratiBandEm : LatinBandEm;
        public static float BaselineShare(Script s) => s == Script.Gujarati ? GujaratiBaselineShare : LatinBaselineShare;

        /// <summary>The baseline's y (from the label's top) for a text box starting at boxTop, boxHeight tall.</summary>
        public static float Baseline(Script s, float boxTop, float boxHeight) => boxTop + boxHeight * BaselineShare(s);

        /// <summary>The base-letter band (top y, bottom y) for this font size.</summary>
        public static (float Top, float Bottom) Band(Script s, float boxTop, float boxHeight, float font)
        {
            float baseline = Baseline(s, boxTop, boxHeight);
            return (baseline - BandEm(s) * font, baseline);
        }

        /// <summary>The line's top (its centre = the band's middle, minus half its thickness).</summary>
        public static float Top(Script s, float boxTop, float boxHeight, float font)
        {
            var band = Band(s, boxTop, boxHeight, font);
            return (band.Top + band.Bottom) / 2f - Thickness / 2f;
        }

        /// <summary>The text box inside the label: vertically centred (-unity-text-align middle-center).</summary>
        public static float BoxTop(float contentTop, float contentHeight, float textHeight) =>
            contentTop + (contentHeight - textHeight) / 2f;
    }
}
