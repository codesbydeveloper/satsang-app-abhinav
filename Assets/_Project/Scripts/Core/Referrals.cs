using System;
using System.Linq;
using SatsangSpark.Networking;

namespace SatsangSpark.Core
{
    // ---- GET /me/referral, POST /me/referral/apply (backend utils/referrals.js) ----

    public sealed class ReferralCounts
    {
        public int total, waitingForFirstQuiz, qualified, sparksPending;
    }

    public sealed class ReferralUsed
    {
        public string code;
        public int sparks;
        public string status;   // "reserved" | "credited"
    }

    /// <summary>The account's own referral code (account level, never per profile) and what it has used.</summary>
    public sealed class ReferralView
    {
        public string code;
        public int newUserSparks, referrerSparks, windowHours;
        public ReferralCounts counts;
        public ReferralUsed applied;
        public bool canApply;
        public string applyUntil;
    }

    public sealed class ReferralApplied
    {
        public long id;
        public int sparks;
        public string status;
    }

    public sealed class ReferralApplyResponse
    {
        public ReferralApplied applied;
        public ReferralView referral;
    }

    /// <summary>The server calls (AuthService implements them; a fake in tests).</summary>
    public interface IReferralApi
    {
        System.Threading.Tasks.Task<ReferralView> GetReferral();
        System.Threading.Tasks.Task<ReferralApplyResponse> ApplyReferral(string code, string deviceId);
    }

    /// <summary>
    /// Referral rules in the app (client, 30 Oct 2026; the server decides): after "You've earned 100 Sparks" a new
    /// account may enter a friend's code (+25 Sparks reserved for them; the friend gets +50 after their first full quiz);
    /// later only from Settings and only within the window (48 h). Codes are 6 characters without 0 / O / 1 / I, belong
    /// to the account, and are never logged.
    /// </summary>
    public static class ReferralRules
    {
        public const string Alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
        public const int CodeLength = 6;

        /// <summary>
        /// The applied message (Milestone 2): "credited" = in the profile's ledger now → "+25 Sparks added"; "reserved" =
        /// the account has no profile yet (Sign Up step 4 applies the code before the profile exists) → "+25 Sparks reserved".
        /// </summary>
        public static string SuccessKey(string status) => status == "credited" ? "referral.success_added" : "referral.success";

        /// <summary>What was typed → the form the server stores (upper case, no spaces or dashes).</summary>
        public static string Normalize(string typed) =>
            new string((typed ?? "").ToUpperInvariant().Where(c => c != ' ' && c != '-' && !char.IsWhiteSpace(c)).ToArray());

        /// <summary>Most characters the Sign Up field takes (phone test 5 Nov 2026; real codes have 6).</summary>
        public const int FieldMaxLength = 8;

        /// <summary>
        /// The Sign Up field as it is typed: upper case, ASCII letters and digits only, at most
        /// <see cref="FieldMaxLength"/>. <paramref name="caret"/> is moved by the characters removed before it.
        /// </summary>
        public static string CleanTyped(string typed, int caret, out int newCaret)
        {
            var text = typed ?? "";
            var sb = new System.Text.StringBuilder(FieldMaxLength);
            newCaret = 0;
            for (int i = 0; i < text.Length && sb.Length < FieldMaxLength; i++)
            {
                char c = char.ToUpperInvariant(text[i]);
                if (!((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))) continue;
                sb.Append(c);
                if (i < caret) newCaret = sb.Length;
            }
            if (caret >= text.Length) newCaret = sb.Length;
            return sb.ToString();
        }

        /// <summary>The optional Sign Up field: empty is fine (Finish never needs it); anything typed must be a code.</summary>
        public static string OptionalFieldError(string typed) =>
            string.IsNullOrEmpty(Normalize(typed)) || IsWellFormed(typed) ? null : "referral.error.format";

        /// <summary>6 characters from the code alphabet (checked before anything is sent).</summary>
        public static bool IsWellFormed(string typed)
        {
            var code = Normalize(typed);
            return code.Length == CodeLength && code.All(c => Alphabet.IndexOf(c) >= 0);
        }

        /// <summary>
        /// "Have a referral code?" on Sign Up step 4 (Avatar &amp; Finish) and Settings "Enter referral code": only within
        /// the window and before a code was used.
        /// </summary>
        public static bool ShowsEnterRow(ReferralView view) => view != null && view.canApply;

        /// <summary>
        /// Share opens other apps (messages, mail): behind the parental gate whenever children may be using the app.
        /// A parent account's Settings already run in the PIN-protected parent area, but the gate is kept for its code
        /// too (safest); an independent account (13+) shares directly.
        /// </summary>
        public static bool ShareNeedsGate(bool isParentAccount, bool childProfileActive) => isParentAccount || childProfileActive;

        /// <summary>A server refusal → the friendly message key.</summary>
        public static string ErrorKey(ApiException e)
        {
            if (e == null) return "common.error";
            if (e.IsNetwork) return "referral.error.offline";
            switch (e.Code)
            {
                case "INVALID_CODE": return "referral.error.invalid";
                case "SELF_REFERRAL": return "referral.error.self";
                case "ALREADY_APPLIED": return "referral.error.already";
                case "WINDOW_EXPIRED": return "referral.error.expired";
                case "REFERRER_LIMIT": return "referral.error.limit";
                case "PARENT_MODE_REQUIRED": return "referral.error.parent_area";
                case "VALIDATION_ERROR": return "referral.error.format";
                default: return e.Status == 429 ? "auth.error.rate_limited" : "common.error";
            }
        }

        /// <summary>The window is over or a code was used: nothing more to enter (the step / row closes).</summary>
        public static bool ClosesTheOffer(ApiException e) => e != null && (e.Code == "ALREADY_APPLIED" || e.Code == "WINDOW_EXPIRED");
    }

    /// <summary>
    /// A random id for this installation (not a hardware id, nothing personal), kept in secure storage. Sent only with
    /// POST /me/referral/apply, where the server stores an HMAC of it to refuse a second referral from the same phone.
    /// A reinstall makes a new one.
    /// </summary>
    public static class InstallId
    {
        public const string Key = "ss_install_id";

        public static string Get(IKeyValueStore store)
        {
            if (store == null) return null;
            var id = store.Get(Key);
            if (!string.IsNullOrEmpty(id)) return id;
            id = Guid.NewGuid().ToString("N");
            store.Set(Key, id);
            return id;
        }
    }
}
