using System;
using System.Collections.Generic;
using System.Linq;

namespace SatsangSpark.Core
{
    /// <summary>Pixel rectangle in an atlas PNG (top-left origin, in source atlas pixels).</summary>
    public readonly struct AtlasRect
    {
        public readonly int X, Y, W, H;
        public AtlasRect(int x, int y, int w, int h) { X = x; Y = y; W = w; H = h; }
        public bool IsEmpty => W <= 0 || H <= 0;
    }

    /// <summary>Placement rectangle on the 990 × 1760 Shangar stage (top-left origin, clockwise degrees).</summary>
    public readonly struct StagePlacement
    {
        public readonly float X, Y, W, H, AngleDeg;
        public StagePlacement(float x, float y, float w, float h, float angleDeg = 0f)
        {
            X = x; Y = y; W = w; H = h; AngleDeg = angleDeg;
        }
    }

    /// <summary>One selectable Shangar garment, ornament, or background from the ported thakorji-kids atlas catalog.</summary>
    public sealed class ShangarPart
    {
        public int Index { get; }
        public string En { get; }
        public string Gu { get; }
        public string Sheet { get; }                  // null for "None"
        public AtlasRect Crop { get; }
        public AtlasRect IconCrop { get; }
        public StagePlacement[] Placements { get; }
        public bool Retired { get; }

        /// <summary>
        /// The stable server key "&lt;group&gt;:&lt;slug&gt;" (backend docs/thakorji-shangar-keys.md): the only name the server knows
        /// for this item (catalogue, buy, saved looks). Null for "None" and the retired slot. Never the position.
        /// </summary>
        public string Key { get; internal set; }

        public ShangarPart(int index, string en, string gu, string sheet, AtlasRect crop,
            StagePlacement[] placements, AtlasRect? iconCrop = null, bool retired = false)
        {
            Index = index;
            En = en;
            Gu = gu;
            Sheet = sheet;
            Crop = crop;
            IconCrop = iconCrop ?? crop;
            Placements = placements ?? Array.Empty<StagePlacement>();
            Retired = retired;
        }

        public bool IsNone => string.IsNullOrEmpty(Sheet);

        public string Name(string language) =>
            language != null && language.StartsWith("gu", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(Gu)
                ? Gu : En;
    }

    /// <summary>One category of Shangar items (e.g. Mukut, Tops, Ghagharo, Churidar, Mojaris).</summary>
    public sealed class ShangarGroup
    {
        public string Key { get; }
        public string En { get; }
        public string Gu { get; }
        public IReadOnlyList<ShangarPart> Parts { get; }

        public ShangarGroup(string key, string en, string gu, List<ShangarPart> parts)
        {
            Key = key;
            En = en;
            Gu = gu;
            Parts = parts;
        }

        public string Name(string language) =>
            language != null && language.StartsWith("gu", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(Gu)
                ? Gu : En;

        public List<ShangarPart> ActiveChoices() => Parts.Where(p => !p.Retired).ToList();
    }

    /// <summary>
    /// Complete Shangar outfit state (one index per group).
    /// Scene defaults to -1 (transparent background so the screen's own background shows through); 0..8 draws a scene.
    /// </summary>
    public sealed class ShangarOutfit
    {
        public int Head, Kalgi, Top, Skirt, Lengha, Khes, Haar, Flowers, Hand, Jewelry, Shoes, Earrings, Gadi;
        public int Scene = -1;

        public ShangarOutfit Clone() => new ShangarOutfit
        {
            Head = Head, Kalgi = Kalgi, Top = Top, Skirt = Skirt, Lengha = Lengha, Khes = Khes,
            Haar = Haar, Flowers = Flowers, Hand = Hand, Jewelry = Jewelry, Shoes = Shoes,
            Earrings = Earrings, Scene = Scene, Gadi = Gadi,
        };

        public int Get(string groupKey)
        {
            switch (groupKey)
            {
                case "head": return Head;
                case "kalgi": return Kalgi;
                case "top": return Top;
                case "skirt": return Skirt;
                case "lengha": return Lengha;
                case "khes": return Khes;
                case "haar": return Haar;
                case "flowers": return Flowers;
                case "hand": return Hand;
                case "jewelry": return Jewelry;
                case "shoes": return Shoes;
                case "earrings": return Earrings;
                case "scene": return Scene;
                case "gadi": return Gadi;
                default: return 0;
            }
        }

        public void Set(string groupKey, int value)
        {
            switch (groupKey)
            {
                case "head":
                    Head = value;
                    if (value <= 0) Kalgi = 0;
                    break;
                case "kalgi":
                    Kalgi = value;
                    if (value > 0 && Head <= 0) Head = 1;
                    break;
                case "top": Top = value; break;
                case "skirt": Skirt = value; break;
                case "lengha": Lengha = value; break;
                case "khes": Khes = value; break;
                case "haar": Haar = value; break;
                case "flowers": Flowers = value; break;
                case "hand": Hand = value; break;
                case "jewelry": Jewelry = value; break;
                case "shoes": Shoes = value; break;
                case "earrings": Earrings = value; break;
                case "scene": Scene = value; break;
                case "gadi": Gadi = value; break;
            }
        }

        public bool HasAnyItem() =>
            Head > 0 || Kalgi > 0 || Top > 0 || Skirt > 0 || Lengha > 0 || Khes > 0 ||
            Haar > 0 || Flowers > 0 || Hand > 0 || Jewelry > 0 || Shoes > 0 || Earrings > 0 || Gadi > 0 || Scene >= 0;
    }

    /// <summary>A curated full Shangar preset look (from thakorji-kids collections).</summary>
    public sealed class ShangarPreset
    {
        public string CollectionEn { get; }
        public string CollectionGu { get; }
        public string NameEn { get; }
        public string NameGu { get; }
        public ShangarOutfit Outfit { get; }

        public ShangarPreset(string collectionEn, string collectionGu, string nameEn, string nameGu, ShangarOutfit outfit)
        {
            CollectionEn = collectionEn;
            CollectionGu = collectionGu;
            NameEn = nameEn;
            NameGu = nameGu;
            Outfit = outfit;
        }

        public string Name(string language) =>
            language != null && language.StartsWith("gu", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(NameGu)
                ? NameGu : NameEn;
    }

    /// <summary>
    /// Complete catalog of Thakorji Shangar assets ported from thakorji-kids (games/nitya-seva/catalog.js).
    /// All placements use the shared 990 × 1760 stage coordinate space; atlas crops match the PNG files in
    /// Resources/Art/shangar/ pixel-for-pixel.
    /// </summary>
    public static class ThakorjiShangarCatalog
    {
        public const int StageWidth = 990;
        public const int StageHeight = 1760;
        public const string ArtFolder = "Art/shangar/";
        public const string MurtiSheet = "murti";

        public static readonly string[] GroupKeys =
        {
            "head", "kalgi", "top", "skirt", "lengha", "khes", "haar",
            "flowers", "hand", "jewelry", "shoes", "earrings", "scene", "gadi",
        };

        /// <summary>
        /// The server's stable keys per group, in the order of the group's items here (None and the retired slot are not
        /// items), exactly as backend docs/thakorji-shangar-keys.md (108 keys, 24 Dec 2026). A new item gets a new key at
        /// its place; a key that may have been bought or saved is never renamed or reused (renaming the shown name in the
        /// Admin Panel does not change it).
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string[]> StableKeys = new Dictionary<string, string[]>
        {
            ["head"] = new[] { "head:suvarna", "head:ruby", "head:lotus", "head:rose", "head:sky", "head:kesar", "head:white", "head:mayur", "head:violet", "head:red-dots", "head:emerald", "head:saffron", "head:kutch", "head:patola", "head:pearl" },
            ["kalgi"] = new[] { "kalgi:peacock", "kalgi:fan" },
            ["top"] = new[] { "top:suvarna", "top:ruby", "top:lotus", "top:rose", "top:sky", "top:kesar", "top:white", "top:mayur", "top:violet", "top:red-dots", "top:emerald", "top:saffron", "top:kutch", "top:patola", "top:pearl" },
            ["skirt"] = new[] { "skirt:suvarna", "skirt:ruby", "skirt:lotus", "skirt:rose", "skirt:sky", "skirt:kesar", "skirt:white", "skirt:mayur", "skirt:violet", "skirt:red-dots", "skirt:emerald", "skirt:saffron", "skirt:kutch", "skirt:patola", "skirt:pearl" },
            ["lengha"] = new[] { "lengha:suvarna", "lengha:ruby", "lengha:lotus", "lengha:rose", "lengha:sky", "lengha:kesar", "lengha:white", "lengha:mayur", "lengha:violet" },
            ["khes"] = new[] { "khes:suvarna", "khes:ruby", "khes:rose" },
            ["haar"] = new[] { "haar:sun", "haar:ruby", "haar:turquoise", "haar:pearls", "haar:emerald", "haar:ruby-pearls" },
            ["flowers"] = new[] { "flowers:rose-jasmine", "flowers:marigold", "flowers:lotus", "flowers:jasmine", "flowers:rose", "flowers:mixed" },
            ["hand"] = new[] { "hand:rose", "hand:lotus", "hand:gold-staff", "hand:daisy", "hand:sunflower", "hand:bouquet", "hand:peacock-staff", "hand:silver-staff", "hand:ruby-staff" },
            ["jewelry"] = new[] { "jewelry:hathphool", "jewelry:gold-belt", "jewelry:turquoise-belt", "jewelry:pink-belt" },
            ["shoes"] = new[] { "shoes:suvarna", "shoes:ruby", "shoes:turquoise", "shoes:white", "shoes:lotus", "shoes:rose" },
            ["earrings"] = new[] { "earrings:jhumka", "earrings:mayur", "earrings:lotus", "earrings:ruby", "earrings:jasmine", "earrings:rose" },
            ["scene"] = new[] { "scene:mandir", "scene:vrindavan", "scene:himalayas", "scene:sharad-purnima", "scene:waterfall", "scene:diwali", "scene:emerald", "scene:magenta", "scene:pink" },
            ["gadi"] = new[] { "gadi:ruby", "gadi:emerald", "gadi:blue" },
        };

        /// <summary>The slug rule of the keys (lower case, every run of other characters one hyphen): for checks only.</summary>
        public static string Slug(string english)
        {
            var sb = new System.Text.StringBuilder();
            bool hyphen = false;
            foreach (char raw in (english ?? "").ToLowerInvariant())
            {
                bool keep = (raw >= 'a' && raw <= 'z') || (raw >= '0' && raw <= '9');
                if (keep)
                {
                    if (hyphen && sb.Length > 0) sb.Append('-');
                    sb.Append(raw);
                    hyphen = false;
                }
                else hyphen = true;
            }
            return sb.ToString();
        }

        static readonly Dictionary<string, ShangarPart> byKey = new Dictionary<string, ShangarPart>(StringComparer.Ordinal);
        static readonly Dictionary<ShangarPart, string> groupOf = new Dictionary<ShangarPart, string>();

        /// <summary>The server key of a group's item at this index (null for None, retired or unknown).</summary>
        public static string KeyOf(string groupKey, int index) => GetPart(groupKey, index)?.Key;

        /// <summary>The group and index of a server key; false for an unknown key (an item this app version does not have).</summary>
        public static bool TryFind(string key, out string groupKey, out int index)
        {
            groupKey = null;
            index = -1;
            if (key == null || !byKey.TryGetValue(key, out var part)) return false;
            groupKey = groupOf[part];
            index = part.Index;
            return true;
        }

        /// <summary>Every item key in group order (108 today).</summary>
        public static IEnumerable<string> AllKeys()
        {
            foreach (var g in GroupKeys)
                foreach (var p in Groups[g].Parts)
                    if (p.Key != null) yield return p.Key;
        }

        public static IReadOnlyDictionary<string, ShangarGroup> Groups { get; }
        public static IReadOnlyList<ShangarPreset> Presets { get; }
        public static IReadOnlyList<string> AllSheets { get; }

        /// <summary>
        /// Maps each Satsang Spark DressingScreen category key to the thakorji-kids Shangar groups it displays.
        /// Every sub-group retains its own slot in <see cref="ShangarOutfit"/> so players can layer Ghagharo + Churidar,
        /// Mukut + Kalgi, and Haar + Flowers + Hand Staff + Gadi simultaneously.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string[]> AppCategoryGroups = new Dictionary<string, string[]>
        {
            ["upper_wear"] = new[] { "top" },
            ["lower_wear"] = new[] { "skirt", "lengha" },
            ["headwear"] = new[] { "head", "kalgi" },
            ["shoes"] = new[] { "shoes" },
            ["earrings"] = new[] { "earrings" },
            ["bracelets"] = new[] { "jewelry", "khes" },
            ["accessories"] = new[] { "haar", "flowers", "hand", "gadi" },
            ["backgrounds"] = new[] { "scene" },
        };

        /// <summary>Returns the groups shown under a Satsang Spark DressingScreen category key.</summary>
        public static string[] GroupsForAppCategory(string categoryKey) =>
            categoryKey != null && AppCategoryGroups.TryGetValue(categoryKey, out var list) ? list : Array.Empty<string>();

        static AtlasRect R(int x, int y, int w, int h) => new AtlasRect(x, y, w, h);
        static StagePlacement P(float x, float y, float w, float h, float angle = 0f) => new StagePlacement(x, y, w, h, angle);
        static StagePlacement Centered(float width, float y, float height) => new StagePlacement(496f - width / 2f, y, width, height);

        static ThakorjiShangarCatalog()
        {
            var crops = new Dictionary<string, AtlasRect[]>
            {
                ["mukuts"] = new[] { R(10,5,490,485), R(512,4,513,482), R(1027,7,507,483), R(5,549,502,458), R(530,512,468,500), R(1018,518,518,491) },
                ["bandhani-mukuts"] = new[] { R(3,8,506,483), R(510,7,515,481), R(1027,7,506,481), R(1,514,503,489), R(507,512,513,492), R(1024,514,511,489) },
                ["staffs"] = new[] { R(73,9,190,1504), R(295,9,190,1504), R(522,9,190,1504), R(748,9,190,1504) },
                ["tunics"] = new[] { R(3,3,504,360), R(513,3,504,360), R(1023,3,504,360), R(3,369,504,360), R(513,369,504,360), R(1023,369,504,360), R(3,735,504,360), R(513,735,504,360), R(1023,735,504,360) },
                ["mojaris"] = new[] { R(12,10,683,342), R(735,10,676,341), R(18,380,677,335), R(733,380,678,334), R(15,747,684,340), R(732,746,683,341) },
                ["silk"] = new[] { R(25,40,378,351), R(446,44,362,348), R(858,40,375,352), R(34,485,354,263), R(450,485,353,265), R(859,485,367,265), R(14,867,393,323), R(422,867,400,323), R(838,867,403,323) },
                ["churidar"] = new[] { R(138,12,184,389), R(533,12,186,389), R(931,12,187,389), R(137,432,187,387), R(535,433,187,386), R(929,432,189,387), R(137,851,189,387), R(533,851,190,387), R(929,851,190,387) },
                ["festive"] = new[] { R(28,31,369,370), R(437,30,377,365), R(849,28,375,371), R(22,465,381,293), R(438,464,377,300), R(849,464,383,300), R(11,868,399,338), R(425,868,402,337), R(839,869,405,333) },
                ["royal"] = new[] { R(47,13,337,382), R(475,21,323,373), R(900,25,326,368), R(23,456,384,289), R(438,456,380,306), R(853,456,377,291), R(9,870,405,323), R(427,870,398,328), R(839,870,408,315) },
                ["drapes"] = new[] { R(141,10,143,412), R(554,10,145,412), R(965,10,150,412), R(30,547,356,184), R(444,547,363,184), R(865,547,360,184), R(15,965,385,202), R(432,965,387,202), R(851,965,388,202) },
                ["ornaments"] = new[] { R(73,23,282,359), R(456,23,342,332), R(883,23,322,343), R(82,419,260,413), R(489,418,271,414), R(905,418,276,413), R(37,897,345,299), R(453,896,349,300), R(871,896,347,300) },
                ["regalia"] = new[] { R(50,18,326,385), R(464,18,324,384), R(877,18,323,384), R(8,456,405,283), R(425,456,404,284), R(840,456,406,283), R(5,796,410,388), R(420,796,414,388), R(836,795,412,389) },
                ["bandhej"] = new[] { R(50,42,330,322), R(458,41,337,323), R(875,43,336,321), R(35,453,349,329), R(453,453,349,327), R(869,453,351,329), R(4,851,404,364), R(425,853,404,364), R(842,853,409,357) },
                ["extras"] = new[] { R(109,28,208,350), R(557,28,149,373), R(942,29,208,372), R(121,450,196,365), R(449,466,356,332), R(903,483,286,280), R(121,862,185,370), R(518,856,219,376), R(993,850,105,381) },
                ["offerings"] = new[] { R(118,14,236,383), R(494,13,267,375), R(907,20,240,366), R(150,427,163,333), R(534,424,184,336), R(920,420,211,340), R(172,787,137,443), R(548,787,159,444), R(976,787,115,441) },
                ["gems"] = new[] { R(58,62,327,311), R(465,62,326,311), R(868,60,330,313), R(35,492,367,252), R(444,494,367,257), R(850,493,369,258), R(157,854,128,351), R(519,846,214,354), R(941,846,183,363) },
            };

            var lists = new Dictionary<string, List<ShangarPart>>();
            var meta = new (string key, string en, string gu, bool hasNone)[]
            {
                ("head", "Mukut & pagh", "મુગટ અને પાઘ", true),
                ("kalgi", "Kalgi", "કલગી", true),
                ("top", "Tops", "ઉપરનાં વાઘા", true),
                ("skirt", "Ghagharo", "ઘાઘરો", true),
                ("lengha", "Churidar", "ચૂડીદાર", true),
                ("khes", "Khes", "ખેસ", true),
                ("haar", "Haar", "હાર", true),
                ("flowers", "Flowers", "ફૂલમાળા", true),
                ("hand", "In hand", "હાથમાં", true),
                ("jewelry", "Ornaments", "આભૂષણ", true),
                ("shoes", "Mojaris", "મોજડી", true),
                ("earrings", "Earrings", "કુંડળ", true),
                ("scene", "Background", "પૃષ્ઠભૂમિ", false),
                ("gadi", "Gadi", "ગાદી", true),
            };
            foreach (var (key, _, _, hasNone) in meta)
            {
                var list = new List<ShangarPart>();
                if (hasNone) list.Add(new ShangarPart(0, "None", "વગર", null, default, null));
                lists[key] = list;
            }
            // Match thakorji-kids retired slot 1 in jewelry so indices align 1:1 with catalog.js
            lists["jewelry"].Add(new ShangarPart(1, "Retired", "વગર", null, default, null, retired: true));

            void Add(string key, string en, string gu, string sheetKey, int cropIdx, params StagePlacement[] placements)
            {
                var list = lists[key];
                list.Add(new ShangarPart(list.Count, en, gu, "tk-" + sheetKey, crops[sheetKey][cropIdx], placements));
            }

            var designs = new (string en, string gu)[]
            {
                ("Suvarna", "સુવર્ણ"), ("Ruby", "માણેક"), ("Lotus", "કમળ"),
                ("Rose", "ગુલાબી"), ("Sky", "આસમાની"), ("Kesar", "કેસરી"),
                ("White", "સફેદ"), ("Mayur", "મયૂર"), ("Violet", "જાંબલી"),
                ("Red dots", "લાલ બંધેજ"), ("Emerald", "લીલો બંધેજ"), ("Saffron", "કેસરી બંધેજ"),
                ("Kutch", "કચ્છી"), ("Patola", "પટોળું"), ("Pearl", "મોતી"),
            };
            var sheets = new[] { "royal", "festive", "silk", "bandhej", "regalia" };

            // Align each crown arch at the tilak and the outer edges at the ears.
            var headRects = new[]
            {
                P(328,42,350,363), P(315,46,376,356), P(329,89,349,315),
                P(349,93,317,306), P(342,25,324,385), P(340,85,324,315),
                P(348,79,314,335), P(350,91,307,318), P(344,95,315,313),
                P(353,103,300,295), P(349,98,309,307), P(350,106,307,295),
                P(360,29,285,357), P(361,29,285,357), P(361,29,285,357),
            };
            var shortSleeves = new[]
            {
                P(240,523,514,359), P(234,518,521,370), P(239,522,513,358),
                P(232,514,527,368), P(236,516,515,365), P(235,514,523,368),
            };
            var tunic = P(243, 513, 504, 360);
            var skirtWidths = new[] { 794, 752, 752, 748, 748, 748, 736, 736, 736, 744, 744, 744, 754, 754, 754 };
            var skirtHeights = new[] { 466, 452, 448, 470, 473, 464, 461, 461, 461, 468, 468, 468, 465, 465, 465 };

            for (int i = 0; i < designs.Length; i++)
            {
                var (en, gu) = designs[i];
                string sheet = sheets[i / 3];
                int col = i % 3;
                string crownSheet = i < 6 ? "mukuts" : i < 12 ? "bandhani-mukuts" : "regalia";
                Add("head", en, gu, crownSheet, i % 6, headRects[i]);
                if (i < shortSleeves.Length) Add("top", en, gu, sheet, col + 3, shortSleeves[i]);
                else Add("top", en, gu, "tunics", i - shortSleeves.Length, tunic);
                Add("skirt", en, gu, sheet, col + 6, Centered(skirtWidths[i], 813f, skirtHeights[i]));
                if (i < 9) Add("lengha", en, gu, "churidar", i, P(326, 817, 336, 666));
            }

            // Khes (left + right drapes behind murti)
            var khesLabels = new[] { designs[0], designs[1], designs[3] };
            for (int i = 0; i < 3; i++)
                Add("khes", khesLabels[i].en, khesLabels[i].gu, "drapes", i, P(191, 826, 143, 554, 7f), P(666, 826, 143, 554, -7f));

            // Gadi
            var gadiLabels = new (string en, string gu)[] { designs[1], designs[10], ("Blue", "વાદળી") };
            for (int i = 0; i < 3; i++)
                Add("gadi", gadiLabels[i].en, gadiLabels[i].gu, "drapes", 6 + i, P(245, 1502, 500, 190));

            // Jewelry: Hathphool (index 2) + 3 waist belts (indices 3..5)
            Add("jewelry", "Hathphool", "હાથફૂલ", "extras", 5, P(749, 780, 65, 65));
            var beltLabels = new[] { ("Gold belt", "સોનેરી કંદોરો"), ("Turquoise belt", "ફીરોઝી કંદોરો"), ("Pink belt", "ગુલાબી કંદોરો") };
            for (int i = 0; i < 3; i++)
                Add("jewelry", beltLabels[i].Item1, beltLabels[i].Item2, "drapes", 3 + i, P(335, 822, 322, 130));

            // Kalgi
            Add("kalgi", "Peacock", "મોરપીંછ", "extras", 3, P(424, -93, 161, 235));
            Add("kalgi", "Fan", "છોગું", "extras", 4, P(415, -74, 175, 203));

            // Haar
            var haar1 = new[] { ("Sun", "સૂર્ય"), ("Ruby", "માણેક"), ("Turquoise", "ફીરોઝી") };
            for (int i = 0; i < 3; i++) Add("haar", haar1[i].Item1, haar1[i].Item2, "ornaments", i, P(367, 515, 264, 213));
            var haar2 = new[] { ("Pearls", "મોતી"), ("Emerald", "પન્ના"), ("Ruby pearls", "માણેક મોતી") };
            for (int i = 0; i < 3; i++) Add("haar", haar2[i].Item1, haar2[i].Item2, "gems", 3 + i, P(375, 514, 247, 163));

            // Flowers
            var fl1 = new[] { ("Rose & jasmine", "ગુલાબ મોગરો"), ("Marigold", "ગલગોટા"), ("Lotus", "કમળ") };
            for (int i = 0; i < 3; i++) Add("flowers", fl1[i].Item1, fl1[i].Item2, "ornaments", 3 + i, P(335, 525, 325, 507));
            var fl2 = new[] { ("Jasmine", "મોગરો"), ("Rose", "ગુલાબ"), ("Mixed", "મિશ્ર") };
            for (int i = 0; i < 3; i++) Add("flowers", fl2[i].Item1, fl2[i].Item2, "offerings", i, P(332, 525, 328, 484));

            // Mojaris (split into left & right shoe dynamically by the compositor)
            var shoeLabels = new (string en, string gu)[] { designs[0], designs[1], ("Turquoise", "ફીરોઝી"), designs[6], designs[2], designs[3] };
            for (int i = 0; i < shoeLabels.Length; i++)
                Add("shoes", shoeLabels[i].en, shoeLabels[i].gu, "mojaris", i);

            // Earrings (left + right ear)
            var ear1 = new[] { ("Jhumka", "ઝુમખાં"), ("Mayur", "મોર"), ("Lotus", "કમળ") };
            for (int i = 0; i < 3; i++) Add("earrings", ear1[i].Item1, ear1[i].Item2, "extras", i, P(370, 434, 62, 94), P(573, 434, 62, 94));
            var ear2 = new[] { ("Ruby", "માણેક"), ("Jasmine", "મોગરો"), ("Rose", "ગુલાબ") };
            for (int i = 0; i < 3; i++) Add("earrings", ear2[i].Item1, ear2[i].Item2, "gems", 6 + i, P(370, 434, 62, 94), P(573, 434, 62, 94));

            // Hand items (flowers + staffs)
            var stem = P(81, 622, 148, 316, -9f);
            void AddStaff(string en, string gu, int staffIndex)
            {
                var c = crops["staffs"][staffIndex];
                var icon = new AtlasRect(c.X, c.Y, c.W, 340);
                var list = lists["hand"];
                list.Add(new ShangarPart(list.Count, en, gu, "tk-staffs", c, Array.Empty<StagePlacement>(), icon));
            }
            Add("hand", "Rose", "ગુલાબ", "extras", 6, stem);
            Add("hand", "Lotus", "કમળ", "extras", 7, stem);
            AddStaff("Gold staff", "સોનાની છડી", 0);
            var handFlowers = new[] { ("Daisy", "ડેઝી"), ("Sunflower", "સૂરજમુખી"), ("Bouquet", "ગુચ્છો") };
            for (int i = 0; i < 3; i++) Add("hand", handFlowers[i].Item1, handFlowers[i].Item2, "offerings", 3 + i, stem);
            AddStaff("Peacock staff", "મોર છડી", 1);
            AddStaff("Silver staff", "ચાંદીની છડી", 2);
            AddStaff("Ruby staff", "માણેક છડી", 3);

            // Scenes (indices 0..8; -1 = transparent background)
            var sceneNames = new (string en, string gu)[]
            {
                ("Mandir", "મંદિર"), ("Vrindavan", "વૃંદાવન"), ("Himalayas", "હિમાલય"),
                ("Sharad Purnima", "શરદ પૂનમ"), ("Waterfall", "ધોધ"), ("Diwali", "દિવાળી"),
                ("Emerald", "લીલો મખમલ"), ("Magenta", "રાણી મખમલ"), ("Pink", "ગુલાબી મખમલ"),
            };
            var sceneX = new[] { 14, 571, 1128, 13, 571, 1130 };
            var sceneSheets = new[] { "scenes", "darshan", "velvet" };
            for (int i = 0; i < sceneNames.Length; i++)
            {
                string sheet = sceneSheets[i / 3];
                var crop = i >= 6 ? R(14 + 418 * (i % 3), 0, 390, 1254) : R(sceneX[i], 0, 529, 941);
                lists["scene"].Add(new ShangarPart(i, sceneNames[i].en, sceneNames[i].gu, sheet, crop, new[] { P(0, 0, StageWidth, StageHeight) }));
            }

            var groups = new Dictionary<string, ShangarGroup>();
            var sheetSet = new HashSet<string> { MurtiSheet };
            foreach (var (key, en, gu, _) in meta)
            {
                var g = new ShangarGroup(key, en, gu, lists[key]);
                groups[key] = g;
                foreach (var p in g.Parts) if (!string.IsNullOrEmpty(p.Sheet)) sheetSet.Add(p.Sheet);
            }
            Groups = groups;
            foreach (var key in GroupKeys)
            {
                var keys = StableKeys[key];
                int n = 0;
                foreach (var p in groups[key].Parts)
                {
                    if (p.IsNone || p.Retired) continue;
                    if (n >= keys.Length) throw new InvalidOperationException("Thakorji Shangar: a new item in " + key + " needs its stable key");
                    p.Key = keys[n++];
                    byKey[p.Key] = p;
                    groupOf[p] = key;
                }
                if (n != keys.Length) throw new InvalidOperationException("Thakorji Shangar: " + key + " has fewer items than keys");
            }
            AllSheets = sheetSet.OrderBy(s => s, StringComparer.Ordinal).ToList();

            // Curated complete presets
            ShangarPreset Preset(string colEn, string colGu, int id, int lengha, int shoes, int scene, int haar, int earrings,
                int flowers = 0, int hand = 0, int jewelry = 0, int khes = 0, int gadi = 0, int kalgi = 0)
            {
                var top = groups["top"].Parts[id];
                var outfit = new ShangarOutfit
                {
                    Head = id, Top = id, Skirt = id, Lengha = lengha, Shoes = shoes, Scene = scene,
                    Haar = haar, Earrings = earrings, Flowers = flowers, Hand = hand,
                    Jewelry = jewelry, Khes = khes, Gadi = gadi, Kalgi = kalgi,
                };
                return new ShangarPreset(colEn, colGu, top.En, top.Gu, outfit);
            }

            Presets = new List<ShangarPreset>
            {
                // Royal
                Preset("Royal", "રાજસી", 1, 1, 1, 7, 1, 1, flowers: 1, hand: 3, gadi: 1),
                Preset("Royal", "રાજસી", 2, 2, 2, 6, 3, 5, jewelry: 4, hand: 1, gadi: 2),
                Preset("Royal", "રાજસી", 3, 3, 3, 8, 4, 6, hand: 2, khes: 3, jewelry: 5, gadi: 3),
                // Utsav
                Preset("Utsav", "ઉત્સવ", 4, 4, 6, 1, 6, 3),
                Preset("Utsav", "ઉત્સવ", 5, 5, 3, 2, 4, 5),
                Preset("Utsav", "ઉત્સવ", 6, 6, 1, 5, 5, 1),
                // Vastra
                Preset("Vastra", "વસ્ત્ર", 7, 7, 4, 0, 4, 1, jewelry: 3),
                Preset("Vastra", "વસ્ત્ર", 8, 8, 3, 4, 3, 2),
                Preset("Vastra", "વસ્ત્ર", 9, 9, 4, 3, 6, 5),
                // Bandhani
                Preset("Bandhani", "બાંધણી", 10, 2, 2, 5, 5, 4),
                Preset("Bandhani", "બાંધણી", 11, 8, 5, 4, 1, 1),
                Preset("Bandhani", "બાંધણી", 12, 6, 1, 3, 2, 2),
                // Gujarati Crafts
                Preset("Gujarati crafts", "ગુજરાતી કળા", 13, 2, 1, 0, 2, 1),
                Preset("Gujarati crafts", "ગુજરાતી કળા", 14, 4, 6, 1, 4, 3),
                Preset("Gujarati crafts", "ગુજરાતી કળા", 15, 5, 4, 2, 6, 5),
            };
        }

        public static ShangarPart GetPart(string groupKey, int index)
        {
            if (groupKey == null || !Groups.TryGetValue(groupKey, out var g)) return null;
            return index >= 0 && index < g.Parts.Count ? g.Parts[index] : null;
        }
    }
}
