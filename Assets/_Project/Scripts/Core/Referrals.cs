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

        /// <summary>What was typed → the form the server stores (upper case, no spaces or dashes).</summary>
        public static string Normalize(string typed) =>
            new string((typed ?? "").ToUpperInvariant().Where(c => c != ' ' && c != '-' && !char.IsWhiteSpace(c)).ToArray());

        /// <summary>6 characters from the code alphabet (checked before anything is sent).</summary>
        public static bool IsWellFormed(string typed)
        {
            var code = Normalize(typed);
            return code.Length == CodeLength && code.All(c => Alphabet.IndexOf(c) >= 0);
        }

        /// <summary>The "Have a referral code?" step after the Sparks reward: only while the account may still apply one.</summary>
        public static bool OfferAfterReward(ReferralView view) => view != null && view.canApply;

        /// <summary>Settings "Enter referral code": only within the window and before a code was used.</summary>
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
