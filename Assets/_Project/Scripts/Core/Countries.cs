using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace SatsangSpark.Core
{
    /// <summary>
    /// Country / region of a profile (Profile setup, Add child, Edit child, Settings): an assigned ISO 3166-1 alpha-2
    /// code, the same 249 codes the backend accepts (src/utils/countries.js). Private: sent only with the profile
    /// (POST /me/profile, POST /profiles, PATCH /profiles/{id}), never shown to others, never logged.
    /// Names are localized texts "country.XX" (en.json / gu.json).
    /// </summary>
    public static class Countries
    {
        public static readonly IReadOnlyList<string> Codes = (
            "AD AE AF AG AI AL AM AO AQ AR AS AT AU AW AX AZ " +
            "BA BB BD BE BF BG BH BI BJ BL BM BN BO BQ BR BS BT BV BW BY BZ " +
            "CA CC CD CF CG CH CI CK CL CM CN CO CR CU CV CW CX CY CZ " +
            "DE DJ DK DM DO DZ " +
            "EC EE EG EH ER ES ET " +
            "FI FJ FK FM FO FR " +
            "GA GB GD GE GF GG GH GI GL GM GN GP GQ GR GS GT GU GW GY " +
            "HK HM HN HR HT HU " +
            "ID IE IL IM IN IO IQ IR IS IT " +
            "JE JM JO JP " +
            "KE KG KH KI KM KN KP KR KW KY KZ " +
            "LA LB LC LI LK LR LS LT LU LV LY " +
            "MA MC MD ME MF MG MH MK ML MM MN MO MP MQ MR MS MT MU MV MW MX MY MZ " +
            "NA NC NE NF NG NI NL NO NP NR NU NZ " +
            "OM " +
            "PA PE PF PG PH PK PL PM PN PR PS PT PW PY " +
            "QA " +
            "RE RO RS RU RW " +
            "SA SB SC SD SE SG SH SI SJ SK SL SM SN SO SR SS ST SV SX SY SZ " +
            "TC TD TF TG TH TJ TK TL TM TN TO TR TT TV TW TZ " +
            "UA UG UM US UY UZ " +
            "VA VC VE VG VI VN VU " +
            "WF WS " +
            "YE YT " +
            "ZA ZM ZW").Split(' ');

        /// <summary>Always at the top of the list (client, Oct 2026): India, USA, UK, Canada, Australia.</summary>
        public static readonly IReadOnlyList<string> Pinned = new[] { "IN", "US", "GB", "CA", "AU" };

        static readonly HashSet<string> CodeSet = new HashSet<string>(Codes);

        /// <summary>Extra search words (not shown): common short names people type.</summary>
        static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>
        {
            ["US"] = "usa america united states of america",
            ["GB"] = "uk britain great britain england scotland wales northern ireland",
            ["AE"] = "uae emirates dubai abu dhabi",
            ["NZ"] = "aotearoa",
            ["NL"] = "holland",
            ["CZ"] = "czech republic",
            ["TR"] = "turkey",
            ["CI"] = "ivory coast",
            ["MM"] = "burma",
            ["SZ"] = "swaziland",
            ["KR"] = "korea",
            ["CD"] = "drc",
        };

        public static string NameKey(string code) => "country." + code;

        public static bool IsValid(string code) => code != null && CodeSet.Contains(code);

        /// <summary>
        /// The pre-selected country from the device region ("in", "IN", "en-IN", "en_GB"); null when unknown (the
        /// user then picks one). "UK" is the United Kingdom (GB).
        /// </summary>
        public static string FromRegion(string region)
        {
            if (string.IsNullOrWhiteSpace(region)) return null;
            var r = region.Trim().Replace('_', '-');
            int dash = r.LastIndexOf('-');
            if (dash >= 0) r = r.Substring(dash + 1);
            r = r.ToUpperInvariant();
            if (r == "UK") r = "GB";
            return IsValid(r) ? r : null;
        }

        /// <summary>
        /// The country of a culture name ("gu-IN", "en_GB"); null without a region part. A bare "gu" or "it" is a
        /// language, not a country (it would read as Guam or Italy).
        /// </summary>
        public static string FromCulture(string cultureName)
        {
            if (string.IsNullOrWhiteSpace(cultureName) || cultureName.IndexOfAny(new[] { '-', '_' }) < 0) return null;
            return FromRegion(cultureName);
        }

        /// <summary>The first group of the list: the pre-selected country (when it is not pinned) and the pinned ones.</summary>
        public static List<string> TopGroup(string preselected)
        {
            var top = new List<string>();
            if (IsValid(preselected) && !Pinned.Contains(preselected)) top.Add(preselected);
            top.AddRange(Pinned);
            return top;
        }

        /// <summary>All codes ordered by their name in the shown language (ordinal: Gujarati script is in alphabet order).</summary>
        public static List<string> Sorted(Func<string, string> nameOf) =>
            Codes.OrderBy(c => Fold(nameOf(c)), StringComparer.Ordinal).ToList();

        /// <summary>
        /// True when <paramref name="query"/> is found in the shown name, the English name, the code or a common short
        /// name ("usa", "uk"), ignoring case and Latin accents ("cote" finds Côte d'Ivoire). Empty query: everything.
        /// </summary>
        public static bool Matches(string code, string query, string shownName, string englishName)
        {
            var q = Fold(query);
            if (q.Length == 0) return true;
            if (Fold(shownName).Contains(q) || Fold(englishName).Contains(q)) return true;
            if (q.Length == 2 && q == code.ToLowerInvariant()) return true;
            return Aliases.TryGetValue(code, out var alias) && alias.Contains(q);
        }

        /// <summary>Lower case, trimmed, Latin accents removed (Gujarati vowel signs are kept: they are letters there).</summary>
        public static string Fold(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var d = s.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(d.Length);
            char last = '\0';
            foreach (var ch in d)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark && last < 'ɐ') continue;
                sb.Append(ch);
                last = ch;
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }
    }
}
