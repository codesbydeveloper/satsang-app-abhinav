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

        /// <summary>Optional client picture on an idol's card (Art/dressup/card_thakorji.png …). Missing: the idol's base.</summary>
        public static string CardImage(string idolKey) => ArtFolder + "card_" + (idolKey ?? "");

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

        /// <summary>Not in Version 1: shown at the end of the column with a lock (a tap says "Coming soon!").</summary>
        public static readonly string[] LockedRail = { "backgrounds", "effects" };

        /// <summary>
        /// The label key of a locked entry: full literal keys only (LocalizationTests checks every key in code exists in
        /// en + gu). The server's categories show the server's name, so only the locked entries need keys.
        /// </summary>
        public static string LockedLabelKey(string key)
        {
            switch (key)
            {
                case "backgrounds": return "dressup.rail_backgrounds";
                case "effects": return "dressup.rail_effects";
                default: return "home.coming_soon_chip";   // a future entry without its own text yet
            }
        }

        /// <summary>The idol's categories in the mockup's order, then the locked future entries.</summary>
        public static List<RailEntry> Rail(DressUpIdol idol)
        {
            var list = DressUpRules.Categories(idol)
                .Select((c, i) => (c, i))
                .OrderBy(x => Rank(x.c.key))
                .ThenBy(x => x.i)   // same rank (not in RailOrder): the server's layer order
                .Select(x => new RailEntry { Key = x.c.key, Category = x.c })
                .ToList();
            foreach (var key in LockedRail) list.Add(new RailEntry { Key = key, Locked = true, LabelKey = LockedLabelKey(key) });
            return list;
        }

        static int Rank(string key)
        {
            int i = Array.IndexOf(RailOrder, key);
            return i >= 0 ? i : RailOrder.Length;
        }

        /// <summary>The first category of the column (opened when the screen opens).</summary>
        public static string FirstCategory(DressUpIdol idol)
        {
            foreach (var e in Rail(idol)) if (!e.Locked) return e.Key;
            return null;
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
}
