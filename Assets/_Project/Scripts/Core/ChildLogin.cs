using SatsangSpark.Networking;

namespace SatsangSpark.Core
{
    /// <summary>
    /// A child logged in with its own username + password (28 Dec 2026; backend docs/postman-child-login.md). The session
    /// holds exactly one profile (no date of birth, nothing of the parent or the siblings) and always opens Home. The
    /// server refuses everything else with 403 CHILD_SESSION_FORBIDDEN, also with the right Parent PIN; the app hides it.
    /// A child playing on the parent's device is a parent session, not this.
    /// </summary>
    public static class ChildSession
    {
        public const string AccountType = "child";

        /// <summary>"This is not available here. Please ask your parent."</summary>
        public const string ForbiddenKey = "child_session.forbidden";

        public static bool Is(AuthResponse session) => session?.account?.accountType == AccountType;

        /// <summary>
        /// Settings.uxml elements a child's own session never shows: languages, path, country (the parent sets them in Edit
        /// child), Loyadham Online Satsang Classes, change password, referrals and account deletion. Sound, About (behind the
        /// parental gate) and Log out stay.
        /// </summary>
        public static readonly string[] HiddenSettings =
        {
            "preferences-label", "preferences-group", "child-language-note", "student-group", "account-label", "account-group",
            "referrals-label", "referrals-group", "delete-account",
        };

        /// <summary>
        /// Home's ring: Invite Friends (the account's referral code) and Donate (for a child behind the Parent PIN, which does
        /// not exist here) are left out in a child's own session.
        /// </summary>
        public static bool ShowsHomeIcon(string icon, bool childSession) =>
            !childSession || (icon != HomeIcons.InviteName && icon != HomeIcons.DonateName);
    }

    /// <summary>What the parent sees of a child's own login.</summary>
    public enum ChildLoginState { NoPassword, Off, On }

    /// <summary>The rules of "Child's own login" (parent area) and of the optional offer after Add child.</summary>
    public static class ChildLoginRules
    {
        /// <summary>Used until /meta/config childPasswordMinLength is known. No letters-and-numbers rule for children.</summary>
        public const int DefaultMinLength = 6;

        public static int MinLength(AppConfig config) =>
            config != null && config.childPasswordMinLength > 0 ? config.childPasswordMinLength : DefaultMinLength;

        /// <summary>Null when the password is long enough (and at most 72 characters), else a Loc key.</summary>
        public static string Password(string password, int minLength)
        {
            int length = (password ?? "").Length;
            if (length < minLength) return "child_login.password_short";
            return length > AuthValidation.PasswordMax ? "child_login.password_long" : null;
        }

        public static bool PasswordFormValid(string password, string confirm, int minLength) =>
            Password(password, minLength) == null && AuthValidation.PasswordsMatch(password, confirm) == null;

        /// <summary>The offer after Add child: password, the same again, and the parent's consent.</summary>
        public static bool OfferValid(string password, string confirm, bool consent, int minLength) =>
            consent && PasswordFormValid(password, confirm, minLength);

        /// <summary>The consent is asked whenever the login is being turned on (the server needs it every time).</summary>
        public static bool AsksConsent(ChildLoginStatus status, bool switchOn) => status != null && switchOn && !status.loginEnabled;

        public static bool CanTurnOn(ChildLoginStatus status, bool consent) => status != null && status.passwordSet && consent;

        public static ChildLoginState StateOf(bool enabled, bool passwordSet) =>
            enabled ? ChildLoginState.On : passwordSet ? ChildLoginState.Off : ChildLoginState.NoPassword;

        /// <summary>The parent area's chip (ProfileView.childLogin; null on older servers: no password yet).</summary>
        public static ChildLoginState StateOf(ChildLoginInfo info) => StateOf(info?.enabled == true, info?.passwordSet == true);

        public static ChildLoginState StateOf(ChildLoginStatus status) => StateOf(status?.loginEnabled == true, status?.passwordSet == true);

        public static string StateKey(ChildLoginState state) => state switch
        {
            ChildLoginState.On => "child_login.state_on",
            ChildLoginState.Off => "child_login.state_off",
            _ => "child_login.state_no_password",
        };

        /// <summary>Errors of the /profiles/{id}/login calls → the message.</summary>
        public static string ErrorKey(ApiException e)
        {
            if (e.IsNetwork) return "auth.error.network";
            switch (e.Code)
            {
                case "CHILD_PASSWORD_NOT_SET": return "child_login.password_first";
                case "PARENT_MODE_REQUIRED": return "child_login.parent_area_needed";
                case "PROFILE_NOT_FOUND": return "delete.already_deleted";
                case "VALIDATION_ERROR": return AuthErrors.FieldOf(e) == "password" ? "child_login.password_short" : "common.error";
                default: return AuthErrors.MessageKey(e);
            }
        }
    }
}
