using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace SatsangSpark.Core
{
    /// <summary>The look of an idol's card on the Shringar screen (contract mockup, 5 Dec 2026).</summary>
    public enum IdolTheme { Warm, Blue }

    /// <summary>One round button of the category column on the dressing screen (contract mockup, 5 Dec 2026).</summary>
    public struct RailEntry
    {
        public string Key;                // the category key (or a locked future key)
        public DressUpCategory Category;  // null for a locked future entry
        public bool Locked;               // Backgrounds / Special Effects: Coming Soon
        public string LabelKey;           // the Loc key of a locked entry's label (real categories use the server's name)

        public override string ToString() => Key + (Locked ? " (locked)" : "");
    }

    /// <summary>
    /// Dress Up redesign (5 Dec 2026, contract mockups docs/dressup-mockup-*.png): pure rules for the Shringar choice, the
    /// dressing screen's category column and item strip, and Previous Shangars. Pictures the client may send later are
    /// optional Resources paths: when present they replace the drawn placeholder, no code change.
    /// </summary>
    public static class DressUpDesign
    {
        public const string ArtFolder = "Art/dressup/";

        /// <summary>Optional client picture behind the idol (temple arch). Missing: the drawn warm arch.</summary>
        public const string StageImage = ArtFolder + "stage_bg";

        /// <summary>
        /// The client's picture of an idol's whole card on the Shringar page (14 Dec 2026: square, title and "Open" drawn in
        /// it; Art/dressup/shringar_card_ + the idol's key). Missing (an idol added later): the drawn card.
        /// </summary>
        public static string CardImage(string idolKey) => ShringarPage.CardPrefix + (idolKey ?? "").ToLowerInvariant();

        /// <summary>Optional client icon of a category (Art/dressup/icons/upper_wear.png …). Missing: the drawn icon.</summary>
        public static string CategoryIcon(string key) => ArtFolder + "icons/" + (key ?? "");

        /// <summary>Krishna's card is soft blue, every other idol (Thakorji) warm cream / gold.</summary>
        public static IdolTheme ThemeOf(string idolKey) =>
            string.Equals(idolKey, "krishna", StringComparison.OrdinalIgnoreCase) ? IdolTheme.Blue : IdolTheme.Warm;

        public static string ThemeClass(string idolKey) => ThemeOf(idolKey) == IdolTheme.Blue ? "dressup-card--blue" : "dressup-card--warm";

        /// <summary>The short text on an idol's card (our texts; an idol added later gets the general one).</summary>
        public static string DescriptionKey(string idolKey)
        {
            switch ((idolKey ?? "").ToLowerInvariant())
            {
                case "thakorji": return "dressup.card_thakorji";
                case "krishna": return "dressup.card_krishna";
                default: return "dressup.card_other";
            }
        }

        /// <summary>The mockup's order of the category column (server categories not listed here follow by layer order).</summary>
        public static readonly string[] RailOrder =
            { "upper_wear", "lower_wear", "shoes", "earrings", "bracelets", "headwear", "accessories", "flute" };

        /// <summary>No items yet: at the end of the column, locked (a tap says "Coming soon!") until the server has items for them.</summary>
        public static readonly string[] LockedRail = { "backgrounds", "special_effects" };

        /// <summary>
        /// The label key of a locked entry: full literal keys only (LocalizationTests checks every key in code exists in
        /// en + gu). The server's categories show the server's name, so only the locked entries need keys.
        /// </summary>
        public static string LockedLabelKey(string key)
        {
            switch (key)
            {
                case "backgrounds": return "dressup.rail_backgrounds";
                case "special_effects": return "dressup.rail_effects";
                default: return "home.coming_soon_chip";   // a future entry without its own text yet
            }
        }

        /// <summary>
        /// The idol's categories in the mockup's order (<paramref name="pictures"/>: in the order of the client's pictures,
        /// <see cref="DressingPage.Order"/>), then Backgrounds and Special Effects: locked until the server has items for them.
        /// </summary>
        public static List<RailEntry> Rail(DressUpIdol idol, bool pictures = false)
        {
            var order = pictures ? DressingPage.Order : RailOrder;
            var open = DressUpRules.Categories(idol)
                .Where(c => Array.IndexOf(LockedRail, c.key) < 0 || DressUpRules.Items(c).Count > 0)
                .Select(c => new RailEntry { Key = c.key, Category = c })
                .ToList();
            var locked = LockedRail.Where(key => open.TrueForAll(e => e.Key != key))
                .Select(key => new RailEntry { Key = key, Locked = true, LabelKey = LockedLabelKey(key) });
            // OrderBy is stable: the same rank (a category not in the order) keeps the server's layer order.
            return open.Concat(locked).OrderBy(e => Rank(order, e.Key)).ToList();
        }

        static int Rank(string[] order, string key)
        {
            int i = Array.IndexOf(order, key);
            if (i >= 0) return i;
            int last = Array.IndexOf(LockedRail, key);
            return last >= 0 ? order.Length + 1 + last : order.Length;
        }

        /// <summary>The first category of the column (opened when the screen opens).</summary>
        public static string FirstCategory(DressUpIdol idol)
        {
            foreach (var e in Rail(idol)) if (!e.Locked) return e.Key;
            return null;
        }

        // ---- Card titles ("Thakorji Shangar"): one line when possible, else two tight lines (polish, 5 Dec 2026) ----

        /// <summary>The card title's size in DressUp.uss (.dressup-card__title, dp).</summary>
        public const float CardTitleSize = 23f;

        /// <summary>Line height of the card title, in font sizes (Baloo's own spacing is much taller).</summary>
        public const float TitleLineHeight = 1.1f;

        /// <summary>One line is kept down to this share of the size; below it the title goes to two lines.</summary>
        public const float TitleOneLineMin = 0.8f;

        /// <summary>Never smaller than this share of the size.</summary>
        public const float TitleMinScale = 0.6f;

        public struct TitlePlan
        {
            public int Lines;
            public float Size;
            public string First, Second;   // Second is null for one line

            public override string ToString() => Lines + " × " + Size.ToString("0.#", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Fits a card title into <paramref name="available"/> dp: one line at ≥ 80 % of <paramref name="baseSize"/>, else
        /// two lines split at the last space (each line fitted, ≥ 60 %). <paramref name="widthAtBase"/> measures a text at
        /// the base size.
        /// </summary>
        public static TitlePlan FitTitle(string text, Func<string, float> widthAtBase, float available, float baseSize)
        {
            text = (text ?? "").Trim();
            if (available <= 0 || widthAtBase == null) return new TitlePlan { Lines = 1, Size = baseSize, First = text };
            float full = widthAtBase(text);
            float one = full <= 0 ? 1f : Math.Min(1f, available / full);
            int split = text.LastIndexOf(' ');
            if (one >= TitleOneLineMin || split <= 0)
                return new TitlePlan { Lines = 1, Size = baseSize * Math.Max(one, TitleMinScale), First = text };
            string a = text.Substring(0, split).Trim(), b = text.Substring(split + 1).Trim();
            float wide = Math.Max(widthAtBase(a), widthAtBase(b));
            float two = wide <= 0 ? 1f : Math.Min(1f, available / wide);
            return new TitlePlan { Lines = 2, Size = baseSize * Math.Max(two, TitleMinScale), First = a, Second = b };
        }

        // ---- Tight lines: no overlaps, no clipped text (phone screenshots, 5 Dec 2026) ----

        /// <summary>The Shringar title's size and its fixed line box (DressUp.uss .dressup-hero__title: 40 px × 1.1 = 44 px).</summary>
        public const float HeroTitleSize = 40f;

        /// <summary>The Previous Shangars title: one line, its font shrunk to fit (down to this share of the size).</summary>
        public const float GalleryTitleMinScale = 0.55f;

        /// <summary>A saved look's name in its row: at most two lines, each this many font sizes tall (Gujarati marks fit).</summary>
        public const int RowNameLines = 2;
        public const float RowNameLineHeight = 1.15f;

        /// <summary>The row's "2 Dec 2026, 17:22": one line, shrunk down to this share of the size before "…".</summary>
        public const float RowDateMinScale = 0.75f;

        public const string Ellipsis = "…";

        /// <summary>The font size that fits <paramref name="text"/> on one line: the base size, else smaller (≥ min share).</summary>
        public static float FitOneLine(string text, Func<string, float> widthAtBase, float available, float baseSize, float minScale)
        {
            if (available <= 0 || widthAtBase == null || string.IsNullOrEmpty(text)) return baseSize;
            float full = widthAtBase(text);
            if (full <= available) return baseSize;
            return baseSize * Math.Max(minScale, available / full);
        }

        /// <summary>
        /// Wraps <paramref name="text"/> into at most <paramref name="maxLines"/> lines of <paramref name="available"/>
        /// width (word by word; a word wider than a line is cut by text elements, so Gujarati letters never split from
        /// their marks). What does not fit ends the last line with "…". <paramref name="width"/> measures at the shown size.
        /// </summary>
        public static List<string> WrapLines(string text, Func<string, float> width, float available, int maxLines)
        {
            var lines = new List<string>();
            text = (text ?? "").Trim();
            if (text.Length == 0 || maxLines <= 0) return lines;
            if (available <= 0 || width == null) { lines.Add(text); return lines; }
            var words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string current = "";
            for (int i = 0; i < words.Length; i++)
            {
                string attempt = current.Length == 0 ? words[i] : current + " " + words[i];
                if (width(attempt) <= available) { current = attempt; continue; }
                if (current.Length > 0)
                {
                    if (lines.Count == maxLines - 1) { lines.Add(WithEllipsis(attempt, width, available)); return lines; }
                    lines.Add(current);
                    current = "";
                    i--;   // the word starts the next line
                    continue;
                }
                // One word wider than a whole line.
                if (lines.Count == maxLines - 1)
                {
                    string rest = string.Join(" ", words, i, words.Length - i);
                    lines.Add(WithEllipsis(rest, width, available));
                    return lines;
                }
                var (head, tail) = Cut(words[i], width, available);
                lines.Add(head);
                words[i] = tail;
                i--;
            }
            if (current.Length > 0) lines.Add(current);
            return lines;
        }

        /// <summary><paramref name="s"/> if it fits, else as many text elements as fit followed by "…".</summary>
        public static string WithEllipsis(string s, Func<string, float> width, float available)
        {
            if (width(s) <= available) return s;
            var parts = Elements(s);
            for (int n = parts.Count - 1; n > 0; n--)
            {
                string candidate = string.Concat(parts.GetRange(0, n)).TrimEnd() + Ellipsis;
                if (width(candidate) <= available) return candidate;
            }
            return Ellipsis;
        }

        static (string head, string tail) Cut(string word, Func<string, float> width, float available)
        {
            var parts = Elements(word);
            int n = 1;
            while (n < parts.Count && width(string.Concat(parts.GetRange(0, n + 1))) <= available) n++;
            return (string.Concat(parts.GetRange(0, n)), string.Concat(parts.GetRange(n, parts.Count - n)));
        }

        static List<string> Elements(string s)
        {
            var list = new List<string>();
            var e = StringInfo.GetTextElementEnumerator(s);
            while (e.MoveNext()) list.Add((string)e.Current);
            return list;
        }

        /// <summary>
        /// The min height a wrapping text needs so its last line is never covered (the Shringar card description):
        /// the text measured at its real width plus its padding, rounded up, with 2 px slack; −1 when the box is already
        /// tall enough (nothing to change: no layout loop).
        /// </summary>
        public static float TextMinHeight(float measuredText, float padding, float currentHeight)
        {
            if (measuredText <= 0) return -1f;
            float need = (float)Math.Ceiling(measuredText + padding) + 2f;
            return currentHeight + 0.5f >= need ? -1f : need;
        }

        // ---- The category column: every button reachable (polish, 5 Dec 2026) ----

        public const float RailCircleMax = 46f, RailCircleMin = 32f;

        public struct RailSizes
        {
            public float Circle, Icon, Font, Gap, Width;
            public bool Scrolls;   // even the smallest buttons do not all fit: the column scrolls (fade at the bottom)

            public override string ToString() => Circle.ToString("0", CultureInfo.InvariantCulture) + (Scrolls ? " scrolls" : "");
        }

        public static float RailFont(float circle) => Math.Max(8.5f, Math.Min(10f, circle * 0.22f));

        public static float RailGap(float circle) => circle >= 40f ? 6f : 3f;

        /// <summary>One button's height: circle + label (1.5 lines on average: "Special Effects" wraps) + padding + gap.</summary>
        public static float RailEntryHeight(float circle) => circle + RailFont(circle) * 1.3f * 1.5f + 8f + RailGap(circle);

        /// <summary>
        /// The biggest buttons (46 → 32 dp circles) that let all <paramref name="count"/> entries fit into
        /// <paramref name="height"/>; if even 32 dp does not fit, the smallest size and the column scrolls.
        /// </summary>
        public static RailSizes RailFor(float height, int count)
        {
            float c = RailCircleMax;
            bool scrolls = false;
            if (count > 0 && height > 0)
            {
                while (c > RailCircleMin && count * RailEntryHeight(c) > height) c -= 1f;
                scrolls = count * RailEntryHeight(c) > height;
            }
            return new RailSizes
            {
                Circle = c, Icon = (float)Math.Round(c * 0.65f), Font = RailFont(c), Gap = RailGap(c),
                Width = Math.Max(60f, c + 26f), Scrolls = scrolls,
            };
        }

        /// <summary>Below this height (dp) the dressing screen tightens: smaller rail buttons, item cards and title (16:9).</summary>
        public const float CompactHeight = 720f;

        public static bool Compact(float screenHeight) => screenHeight > 0 && screenHeight < CompactHeight;

        /// <summary>The file name of the look being dressed when it is downloaded without saving (no personal data).</summary>
        public static string LookFileName(string idolKey, DateTime local) =>
            DressUpConfig.ExportPrefix + Safe(idolKey) + "_" + local.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".png";

        static string Safe(string key)
        {
            var sb = new StringBuilder();
            foreach (var ch in key ?? "") if (ch < 128 && (char.IsLetterOrDigit(ch) || ch == '_')) sb.Append(ch);
            return sb.Length > 0 ? sb.ToString() : "look";
        }
    }

    /// <summary>
    /// The dressing screen of an idol with the client's pictures (Thakorji, 15 Dec 2026): a full-page background
    /// (Art/dressup/ + idol key + _page_bg, cover scaling) and one square picture per category in the side column
    /// (idol key + _cat_ + category key; name, frame and the lock of Backgrounds / Special Effects are drawn in it). An idol
    /// without a page background (Krishna for now) keeps the drawn look; its pictures only need the same names.
    /// Sizes in dp = DressUp.uss .dressing--pictures (keep in step).
    /// </summary>
    public static class DressingPage
    {
        /// <summary>The column, top to bottom (flute: Krishna's, later); Backgrounds and Special Effects follow at the end.</summary>
        public static readonly string[] Order =
            { "upper_wear", "lower_wear", "headwear", "shoes", "earrings", "bracelets", "accessories", "flute" };

        public static string Background(string idolKey) => Prefix(idolKey) + "_page_bg";

        public static string CategoryImage(string idolKey, string category) => Prefix(idolKey) + "_cat_" + (category ?? "");

        static string Prefix(string idolKey) => DressUpDesign.ArtFolder + (idolKey ?? "").ToLowerInvariant();

        /// <summary>A picture's side and the column around it; the small size on short or narrow phones.</summary>
        public const float Tile = 74f, SmallTile = 66f, Column = 90f, SmallColumn = 82f;

        /// <summary>
        /// The open category is a little larger (its real size, no scale transform inside the scrolling column); its gold glow
        /// reaches <see cref="GlowOutset"/> outside the picture.
        /// </summary>
        public const float SelectedTile = 80f, SmallSelectedTile = 72f, GlowOutset = 5f;

        /// <summary>Below this width the pictures are the small size, so the idol keeps the whole stage height.</summary>
        public const float NarrowWidth = 380f;

        public static bool Small(float screenWidth, float screenHeight) =>
            DressUpDesign.Compact(screenHeight) || (screenWidth > 0f && screenWidth < NarrowWidth);
    }

    /// <summary>
    /// The Shringar page with the client's pictures (14 Dec 2026): a full-page background (shringar_bg, cover scaling,
    /// centred), one square picture card per idol (about 85 % of the screen width, the whole card is the tap area) and
    /// four locked "coming soon" tiles (Backgrounds removed by the client, 15 Dec 2026) in one row that scrolls sideways (their text and lock are in the pictures).
    /// Pure rules; the screen is DressUpScreen.
    /// </summary>
    public static class ShringarPage
    {
        /// <summary>The page background (client, 14 Dec 2026; new picture 18 Dec 2026 under the same name; cover).</summary>
        public const string Background = DressUpDesign.ArtFolder + "shringar_bg";
        public const string CardPrefix = DressUpDesign.ArtFolder + "shringar_card_";
        public const string SoonPrefix = DressUpDesign.ArtFolder + "shringar_soon_";

        /// <summary>The future sections, in the row's order (10-Second Shorts, Abhishek, Dhyan, Aarti).</summary>
        public static readonly string[] SoonKeys = { "shorts", "abhishek", "dhyan", "aarti" };

        public static string SoonImage(string key) => SoonPrefix + key;

        /// <summary>The tile's Button name in DressUp.uxml.</summary>
        public static string SoonButton(string key) => "soon-" + key;

        /// <summary>The tile's name (tooltip; shown only when its picture is missing). Full literal keys (LocalizationTests).</summary>
        public static string SoonLabelKey(string key)
        {
            switch (key)
            {
                case "shorts": return "dressup.soon_shorts";
                case "abhishek": return "dressup.soon_abhishek";
                case "dhyan": return "dressup.soon_dhyan";
                case "aarti": return "dressup.soon_aarti";
                default: return "home.coming_soon_chip";
            }
        }

        // One screen without scrolling (client, 16 Dec 2026): the two cards side by side, the four tiles in one row below.

        /// <summary>A card is this share of the screen width (two side by side) …</summary>
        public const float CardShare = 0.46f;

        /// <summary>… never wider than half its column (this gap between the two), never wider than this (tablets, landscape).</summary>
        public const float CardGap = 6f, CardMax = 260f;

        /// <summary>The page's padding left and right (DressUp.uss .shringar-screen .dressup-page: keep in step).</summary>
        public const float PagePad = 8f;

        /// <summary>
        /// The tiles: as many as <see cref="SoonKeys"/> across the column with this gap, at most SoonTileMax. On a narrow phone
        /// the spacing shrinks first (client, 16 Dec 2026): down to none, over the page's side padding too, to keep SoonTileMin
        /// (360 dp = 4 × 90; the pictures have 7–10 % transparent margins, so they still look apart).
        /// </summary>
        public const float SoonGap = 8f, SoonTileMax = 112f, SoonTileMin = 90f;

        /// <summary>The side of a square card: 46 % of the screen width, so two fit next to each other in the column.</summary>
        public static float CardSize(float screenWidth, float columnWidth)
        {
            if (screenWidth <= 0) return 0f;
            float size = screenWidth * CardShare;
            if (columnWidth > 0) size = Math.Min(size, (columnWidth - CardGap) / 2f);
            return (float)Math.Floor(Math.Max(0f, Math.Min(size, CardMax)));
        }

        /// <summary>The side of a square Coming soon tile: all of them fit across the page (the column + its side padding), nothing scrolls sideways.</summary>
        public static float SoonTileSize(float columnWidth)
        {
            int n = SoonKeys.Length;
            if (!(columnWidth > 0f)) return 0f;
            float size = (columnWidth - SoonGap * (n - 1)) / n;
            if (size < SoonTileMin) size = Math.Min(SoonTileMin, (columnWidth + 2f * PagePad) / n);
            return (float)Math.Floor(Math.Min(size, SoonTileMax) + 0.01f);   // 0.01: a 359.99 dp layout is 360
        }

        /// <summary>A new size is applied only when it differs by more than this (no layout loop).</summary>
        public const float ResizeTolerance = 0.5f;

        // ---- The title picture (client, 18 Dec 2026): replaces the text title "Shangar" and its ornament ----

        /// <summary>The gold "DRESSUP" title picture (English). The text title stays only as the fallback when it is missing.</summary>
        public const string Title = DressUpDesign.ArtFolder + "dressup_title";

        /// <summary>A Gujarati title picture, when the client sends one, is the same name + this (dressup_title_gu).</summary>
        public const string GujaratiSuffix = "_gu";

        /// <summary>The app language code of Gujarati (Loc.Gujarati; Core does not reference Localization).</summary>
        const string Gujarati = "gu";

        /// <summary>
        /// The title pictures to try for the app language, in order: the Gujarati copy first (Gujarati only), then the English
        /// one. There is no Gujarati picture yet, so Gujarati shows the English title; adding the _gu file is all it takes later.
        /// </summary>
        public static string[] TitleCandidates(string language) =>
            language == Gujarati ? new[] { Title + GujaratiSuffix, Title } : new[] { Title };

        /// <summary>The delivered picture's shape (2172 × 724, about 3 : 1); the loaded texture's own size wins when known.</summary>
        public const float TitleAspect = 2172f / 724f;

        /// <summary>The title is about this share of the screen width …</summary>
        public const float TitleShare = 0.75f;

        /// <summary>… never wider than this (75 % of the 520 dp column: tablets, landscape) …</summary>
        public const float TitleMax = 390f;

        /// <summary>
        /// … and never taller than this share of the screen height, so the page stays one screen without scrolling on short
        /// phones (360 × 640 with system bars: about 59 % of the width); 360 × 800 and taller phones get about 75 %.
        /// </summary>
        public const float TitleHeightShare = 0.11f;

        /// <summary>
        /// The title picture's width in dp: 75 % of the screen width, within the page column, at most <see cref="TitleMax"/>,
        /// and low enough for <see cref="TitleHeightShare"/>. 0 while the screen has no size yet.
        /// </summary>
        public static float TitleWidth(float screenWidth, float screenHeight, float columnWidth, float aspect = TitleAspect)
        {
            if (!(screenWidth > 0f)) return 0f;
            if (!(aspect > 0f)) aspect = TitleAspect;
            float w = Math.Min(screenWidth * TitleShare, TitleMax);
            if (columnWidth > 0f) w = Math.Min(w, columnWidth);
            if (screenHeight > 0f) w = Math.Min(w, screenHeight * TitleHeightShare * aspect);
            return (float)Math.Floor(Math.Max(0f, w));
        }

        /// <summary>The height that keeps the picture's shape for a width (never stretched).</summary>
        public static float TitleHeight(float width, float aspect = TitleAspect) =>
            width > 0f ? (float)Math.Round(width / (aspect > 0f ? aspect : TitleAspect), 1) : 0f;
    }

    /// <summary>
    /// The optional name of a saved Shangar ("Janmashtami Special"; 5 Dec 2026). Sent with POST …/shangars and stored on
    /// the server (backend b95b38a: ≤ 40, 400 SHANGAR_NAME_BLOCKED for a blocked word); the row shows the server's name.
    /// A copy on this device (secure storage) is only the fallback when the server's Shangar has no name (e.g. saved
    /// before the backend had names). Without any name the row says "{Idol} Shangar".
    /// </summary>
    public static class ShangarNames
    {
        public const int MaxLength = 40;

        /// <summary>The name a row shows: the server's, else the device copy, else null ("{Idol} Shangar").</summary>
        public static string Shown(Shangar shangar, string deviceName) => Clean(shangar?.name) ?? Clean(deviceName);

        /// <summary>Trimmed, one line, inner spaces collapsed, at most <see cref="MaxLength"/>; empty → null.</summary>
        public static string Clean(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var sb = new StringBuilder();
            bool space = false;
            foreach (var ch in raw.Trim())
            {
                if (char.IsWhiteSpace(ch) || char.IsControl(ch))
                {
                    space = sb.Length > 0;
                    continue;
                }
                if (space) sb.Append(' ');
                space = false;
                sb.Append(ch);
            }
            var s = sb.ToString();
            if (s.Length > MaxLength) s = s.Substring(0, MaxLength).TrimEnd();
            return s.Length == 0 ? null : s;
        }
    }

    /// <summary>
    /// Shangar Backgrounds are locked (client decision, 23 Dec 2026: opened later, after launch). The same rule as before
    /// the local Thakorji Shangar: they open only when the server sends the <c>backgrounds</c> category with items
    /// (<see cref="DressUpDesign.Rail"/>), so no app change is needed to open them. While locked: the category keeps its
    /// lock, a tap says <see cref="SoonKey"/>, and no scene is worn, shown, downloaded or in Full view; presets keep
    /// everything except their scene.
    /// </summary>
    public static class ShangarBackgrounds
    {
        /// <summary>The category key of Backgrounds (server and <see cref="ThakorjiShangarCatalog.AppCategoryGroups"/>).</summary>
        public const string Key = "backgrounds";

        /// <summary>The local Shangar group of the scenes.</summary>
        public const string SceneGroup = "scene";

        /// <summary>The toast of a tap on the locked Backgrounds (en + gu).</summary>
        public const string SoonKey = "dressup.backgrounds_soon";

        /// <summary>The toast of any other locked category (Special Effects).</summary>
        public const string OtherSoonKey = "home.coming_soon_toast";

        /// <summary>
        /// True only when the Thakorji Shangar catalogue from the server says Backgrounds are unlocked (part 3, 24 Dec 2026:
        /// the server lock replaced the local rule). No catalogue yet (loading, error): locked.
        /// </summary>
        public static bool IsOpen(ThakorjiShangarState state) => state != null && !ThakorjiShangarRules.CategoryLocked(state, Key);

        /// <summary>Local Shangar: a category with local items opens unless the server locks it (Backgrounds today).</summary>
        public static bool LocalOpens(string categoryKey, ThakorjiShangarState state) =>
            ThakorjiShangarCatalog.GroupsForAppCategory(categoryKey).Length > 0
            && !ThakorjiShangarRules.CategoryLocked(state, categoryKey)
            && (categoryKey != Key || state != null);

        /// <summary>The toast key of a tap on a locked category.</summary>
        public static string LockedToastKey(string categoryKey) => categoryKey == Key ? SoonKey : OtherSoonKey;

        /// <summary>
        /// Local Shangar: a locked rail entry with local items opens, except Backgrounds while the server keeps them locked.
        /// </summary>
        public static bool LocalUnlocks(string categoryKey, bool backgroundsOpen) =>
            ThakorjiShangarCatalog.GroupsForAppCategory(categoryKey).Length > 0 && (categoryKey != Key || backgroundsOpen);

        /// <summary>True when a local item of this group may be worn (the scene only while Backgrounds are open).</summary>
        public static bool CanWear(string groupKey, bool backgroundsOpen) => groupKey != SceneGroup || backgroundsOpen;

        /// <summary>Takes a worn scene off while Backgrounds are locked; true when it changed the outfit.</summary>
        public static bool Enforce(ShangarOutfit outfit, bool backgroundsOpen)
        {
            if (backgroundsOpen || outfit == null || outfit.Scene < 0) return false;
            outfit.Scene = -1;
            return true;
        }

        /// <summary>A preset's look: everything, and its scene only while Backgrounds are open.</summary>
        public static ShangarOutfit FromPreset(ShangarPreset preset, bool backgroundsOpen)
        {
            if (preset == null) return null;
            var outfit = preset.Outfit.Clone();
            Enforce(outfit, backgroundsOpen);
            return outfit;
        }

        /// <summary>Whether Download Image / Full view compose the scene: only a worn one while Backgrounds are open.</summary>
        public static bool IncludesScene(ShangarOutfit outfit, bool backgroundsOpen) =>
            backgroundsOpen && outfit != null && outfit.Scene >= 0;
    }
}
