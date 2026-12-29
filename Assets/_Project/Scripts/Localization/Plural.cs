using System;
using System.Collections.Generic;

namespace SatsangSpark.Localization
{
    /// <summary>
    /// Singular / plural of a count text, the same rule in English and Gujarati (24 Dec 2026): 1 → the key's
    /// <c>_one</c> form ("1 question" / "1 પ્રશ્ન"), 0 and 2+ → the key itself ("2 questions" / "2 પ્રશ્નો"). Only the
    /// keys in <see cref="Keys"/> have a <c>_one</c> form (in en.json AND gu.json); any other key is returned unchanged,
    /// so <see cref="Key"/> is safe for every key. A new count text: add its <c>_one</c> form to both files and its key here.
    /// </summary>
    public static class Plural
    {
        public const string OneSuffix = "_one";

        /// <summary>The count texts with a singular form ("{key}_one" in both languages).</summary>
        static readonly HashSet<string> WithOne = new HashSet<string>(StringComparer.Ordinal)
        {
            // Questions, pages, minutes, days
            "quiz.questions", "missed.removed", "learn.pages", "learn.sabha_parts", "pin.locked", "pin.wrong_left", "streak.milestone_left",
            // Sparks
            "sparks.count", "sparks.added_plus", "quiz.sparks_earned", "quiz.sparks_number", "quiz.reason_full",
            "quiz.reason_repeat", "puzzle.sparks_earned", "congrats.sparks", "home.streak_unclaimed",
            "home.streak_next_today", "home.streak_next_tomorrow", "home.streak_lost", "streak.milestone_next",
            "dressup.buy_message", "dressup.not_enough", "referral.success", "referral.success_added",
            "student.sparks_badge", "student.self.verify_note", "student.child.verify_note",
            // A child's own login
            "child_login.devices",
            // A child's progress (parent area)
            "child_progress.days", "child_progress.puzzles_done",
        };

        /// <summary>The count texts with a singular form (read only).</summary>
        public static IReadOnlyCollection<string> Keys => WithOne;

        /// <summary>True when the count takes the singular (exactly 1, in both languages).</summary>
        public static bool IsOne(long count) => count == 1;

        /// <summary>The key to show for <paramref name="count"/>: its <c>_one</c> form for 1 (when it has one), else the key.</summary>
        public static string Key(string key, long count) =>
            key != null && IsOne(count) && WithOne.Contains(key) ? key + OneSuffix : key;
    }
}
