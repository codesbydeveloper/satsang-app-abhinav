using System;
using SatsangSpark.Networking;

namespace SatsangSpark.Core
{
    public enum SettingsEntry { Open, ParentPin }

    /// <summary>
    /// Part 8 Settings (gear on Home; "Settings" in the parent area). Independent accounts open it directly. A parent
    /// account's settings (language, password, deletion) belong to the parent area (the server refuses them from a
    /// child's session), so while a child plays, or while the parent area is locked, the Parent PIN comes first.
    /// </summary>
    public static class SettingsAccess
    {
        public static SettingsEntry For(bool isParent, long? activeProfileId, bool parentAreaUnlocked) =>
            !isParent || (activeProfileId == null && parentAreaUnlocked) ? SettingsEntry.Open : SettingsEntry.ParentPin;

        /// <summary>The path row: only for an independent account (a parent sets each child's path in Edit child).</summary>
        public static bool ShowsPath(bool isParent) => !isParent;

        /// <summary>
        /// The country / region row: only for an independent account (its own profile). A parent account has no
        /// profile of its own; a child's country is changed in Edit child, in the parent area (PIN).
        /// </summary>
        public static bool ShowsCountry(bool isParent) => !isParent;

        /// <summary>
        /// "Loyadham Online Classes" (21 Nov 2026): independent accounts only (their own profile); a parent answers for
        /// each child in Parent area → Edit child.
        /// </summary>
        public static bool ShowsStudentStatus(bool isParent) => !isParent;

        /// <summary>
        /// The Content language row (client, 3 Nov 2026): an independent account's own; for a parent only when Settings was
        /// opened while a child was playing (after the PIN), and then it is that child's (PATCH /profiles/{id}).
        /// </summary>
        public static bool ShowsContentLanguage(bool isParent, long? playingChildId) => !isParent || playingChildId.HasValue;

        /// <summary>A parent: "Each child's content language is set in Parent area → Edit child" with a link to it.</summary>
        public static bool ShowsChildLanguageNote(bool isParent) => isParent;

        /// <summary>The child whose session Settings was opened from (a parent account), or null.</summary>
        public static long? PlayingChild(bool isParent, long? activeProfileId) => isParent ? activeProfileId : null;
    }

    /// <summary>
    /// The parental gate in front of external pages (Privacy Policy, Terms): "Ask a grown-up: what is 7 × 8?". Both
    /// numbers are 6–9, so the answer always has two digits and cannot be guessed by a young child.
    /// </summary>
    public sealed class GateQuestion
    {
        public const int Min = 6, Max = 9;

        public int A { get; }
        public int B { get; }
        public int Answer => A * B;

        public GateQuestion(int a, int b)
        {
            if (a < Min || a > Max || b < Min || b > Max) throw new ArgumentOutOfRangeException(nameof(a), "Use 6–9.");
            A = a;
            B = b;
        }

        public static GateQuestion Next(Random random) => new GateQuestion(random.Next(Min, Max + 1), random.Next(Min, Max + 1));

        /// <summary>Digits only; spaces around them are ignored.</summary>
        public bool IsCorrect(string typed) => int.TryParse((typed ?? "").Trim(), out int n) && n == Answer;
    }

    /// <summary>What the deletion screens say and check (contract 3.4).</summary>
    public static class DeleteRules
    {
        /// <summary>The parent's extra warning: "All 3 child profiles will also be deleted" (null without children).</summary>
        public static string ChildrenWarningKey(int children) =>
            children <= 0 ? null : children == 1 ? "delete_account.children_one" : "delete_account.children_many";

        /// <summary>Delete child: the parent types the child's username to confirm (case and outer spaces ignored).</summary>
        public static bool UsernameMatches(string typed, string username) =>
            !string.IsNullOrWhiteSpace(username) &&
            string.Equals((typed ?? "").Trim().Normalize(), username.Trim().Normalize(), StringComparison.OrdinalIgnoreCase);
    }

    public enum DeleteProblem { WrongPassword, Offline, AlreadyDeleted, WrongPin, PinLocked, Other }

    /// <summary>Errors of DELETE /me and DELETE /profiles/{id}, mapped to what the screen shows.</summary>
    public static class DeleteErrors
    {
        public static DeleteProblem Of(ApiException e)
        {
            if (e.IsNetwork) return DeleteProblem.Offline;
            switch (e.Code)
            {
                case "INVALID_CREDENTIALS": return DeleteProblem.WrongPassword;
                // Already gone: the account (deleted on another device or by an admin; AppBootstrap shows the farewell)
                // or the child profile. A plain "logged out" (TOKEN_REVOKED / SESSION_ENDED) is NOT a deletion.
                case "ACCOUNT_DELETED":
                case "PROFILE_NOT_FOUND": return DeleteProblem.AlreadyDeleted;
                case "PIN_INCORRECT": return DeleteProblem.WrongPin;
                case "PIN_LOCKED": return DeleteProblem.PinLocked;
                default: return DeleteProblem.Other;
            }
        }

        /// <summary>The message for a problem. PIN problems use <see cref="PinFeedback.From"/> (tries left, minutes).</summary>
        public static string MessageKey(DeleteProblem problem) => problem switch
        {
            DeleteProblem.WrongPassword => "delete_account.password_wrong",
            DeleteProblem.Offline => "delete.offline",
            DeleteProblem.AlreadyDeleted => "delete.already_deleted",
            _ => "common.error",
        };
    }

    /// <summary>Change password: the same rules as Register (AuthValidation), plus "different from the current one".</summary>
    public static class ChangePasswordRules
    {
        public static string Current(string current) => string.IsNullOrEmpty(current) ? "validation.password_required" : null;

        public static string New(string current, string next) =>
            AuthValidation.Password(next) ?? (!string.IsNullOrEmpty(current) && next == current ? "change_password.same" : null);

        public static bool FormValid(string current, string next, string confirm) =>
            Current(current) == null && New(current, next) == null && AuthValidation.PasswordsMatch(next, confirm) == null;
    }
}
