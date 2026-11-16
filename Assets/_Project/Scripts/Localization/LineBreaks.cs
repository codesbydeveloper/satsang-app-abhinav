namespace SatsangSpark.Localization
{
    /// <summary>
    /// Clean line breaks for short centred texts (English and Gujarati; the "advanced" text generator follows the
    /// Unicode line-break rules): a short last word never stands alone on the last line, and a long email address
    /// may break after "@" and before a "." instead of running out of its label (16 Nov 2026, Verify email).
    /// </summary>
    public static class LineBreaks
    {
        public const char NoBreakSpace = ' ';
        public const char BreakOpportunity = '​';   // zero-width space: invisible, a line may break here
        public const int MaxGluedWord = 12;              // a longer last word may go alone (gluing it would push too much)

        /// <summary>
        /// Joins the last two words with a no-break space when the text has 3+ words and the last one is short, so it
        /// never sits alone on the last line ("અમે … કોડ મોકલ્યો છે": "મોકલ્યો છે" stay together).
        /// </summary>
        public static string NoWidow(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            string trimmed = text.TrimEnd();
            int last = trimmed.LastIndexOf(' ');
            if (last <= 0) return text;
            if (trimmed.Length - last - 1 > MaxGluedWord) return text;
            if (trimmed.LastIndexOf(' ', last - 1) < 0) return text;   // two words: nothing to glue
            return trimmed.Substring(0, last) + NoBreakSpace + trimmed.Substring(last + 1) + text.Substring(trimmed.Length);
        }

        /// <summary>
        /// An email address that may wrap: a break opportunity after "@" and before each "." / "_" / "-" / "+"
        /// (never in the middle of a name part). The text looks the same.
        /// </summary>
        public static string Email(string email)
        {
            if (string.IsNullOrEmpty(email)) return email;
            var sb = new System.Text.StringBuilder(email.Length + 8);
            for (int i = 0; i < email.Length; i++)
            {
                char c = email[i];
                if (i > 0 && (c == '.' || c == '_' || c == '-' || c == '+')) sb.Append(BreakOpportunity);
                sb.Append(c);
                if (c == '@') sb.Append(BreakOpportunity);
            }
            return sb.ToString();
        }
    }
}
