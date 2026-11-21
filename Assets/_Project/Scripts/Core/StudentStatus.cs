using System;
using SatsangSpark.Networking;

namespace SatsangSpark.Core
{
    /// <summary>
    /// "Are you currently enrolled in Loyadham Online Classes?" (client, 21 Nov 2026; backend migration 016,
    /// PUT /profiles/{id}/student-status). Asked for each playable profile: an independent account's own profile in
    /// Sign Up (step 4 of 5) and each child in Add child (step 3 of 4). Answered later or changed in Settings
    /// (independent) and Parent area → Edit child. A Full Admin verifies (+<see cref="StudentRewards.Verified"/> Sparks)
    /// or confirms an interest (+<see cref="StudentRewards.InterestConfirmed"/>); after that it is locked (read-only).
    /// The server is authoritative: the app only sends the answer and shows what the server says.
    /// </summary>
    public static class StudentStatus
    {
        public const string NotAsked = "not_asked";
        public const string PendingVerification = "pending_verification";
        public const string Verified = "verified";
        public const string Interested = "interested";
        public const string InterestConfirmed = "interest_confirmed";
        public const string NotEnrolled = "not_enrolled";

        /// <summary>409 from PUT /profiles/{id}/student-status: verified / confirmed, no longer changeable.</summary>
        public const string LockedCode = "STUDENT_STATUS_LOCKED";

        public static readonly string[] All = { NotAsked, PendingVerification, Verified, Interested, InterestConfirmed, NotEnrolled };

        /// <summary>A known status; anything else (null from an older server, an unknown value) counts as not asked.</summary>
        public static string Normalize(string status) => Array.IndexOf(All, status) >= 0 ? status : NotAsked;

        /// <summary>Verified / interest confirmed: shown read-only, never sent again (the server answers 409).</summary>
        public static bool IsLocked(string status)
        {
            var s = Normalize(status);
            return s == Verified || s == InterestConfirmed;
        }

        /// <summary>The chip text: Not answered / Pending verification / Verified student / Interested / Interested – confirmed / Not enrolled.</summary>
        public static string ChipKey(string status) => "student.status." + Normalize(status);

        /// <summary>The chip's look: done (green-gold), waiting (orange) or neutral.</summary>
        public static string ChipModifier(string status)
        {
            switch (Normalize(status))
            {
                case Verified:
                case InterestConfirmed: return "student-chip--done";
                case PendingVerification:
                case Interested: return "student-chip--waiting";
                default: return "student-chip--neutral";
            }
        }

        /// <summary>
        /// The interest form's address from /meta/config (studentInterestFormUrl), or null when there is none: empty, or
        /// not a web address (the form button is then hidden). Only https (http only for a local development server).
        /// </summary>
        public static string FormUrl(AppConfig config)
        {
            var url = config?.studentInterestFormUrl?.Trim();
            if (string.IsNullOrEmpty(url)) return null;
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return null;
            return uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp ? uri.AbsoluteUri : null;
        }
    }

    /// <summary>
    /// What the profile lists show (name, avatar, age group, path, languages, student status and Sparks) as one string:
    /// a refresh rebuilds a list only when this changed (no flicker or second entrance animation for nothing).
    /// </summary>
    public static class ProfileListSignature
    {
        public static string Of(System.Collections.Generic.IEnumerable<ProfileView> profiles)
        {
            var sb = new System.Text.StringBuilder();
            if (profiles != null)
                foreach (var p in profiles)
                    sb.Append(p.id).Append('|').Append(p.username).Append('|').Append(p.avatarId).Append('|').Append(p.ageGroup)
                      .Append('|').Append(p.mode).Append('|').Append(p.language).Append('|').Append(p.contentLanguage)
                      .Append('|').Append(StudentStatus.Normalize(p.studentStatus)).Append('|').Append(p.studentSparksReserved).Append(';');
            return sb.ToString();
        }
    }

    /// <summary>The Sparks shown on the badges (/meta/config studentSparks; the backend defaults until the config is known).</summary>
    public readonly struct StudentRewards
    {
        public const int DefaultVerified = 10, DefaultInterestConfirmed = 5;

        public readonly int Verified, InterestConfirmed;

        public StudentRewards(int verified, int interestConfirmed)
        {
            Verified = verified;
            InterestConfirmed = interestConfirmed;
        }

        public static StudentRewards From(AppConfig config)
        {
            var s = config?.studentSparks;
            return new StudentRewards(s != null && s.verified > 0 ? s.verified : DefaultVerified,
                s != null && s.interestConfirmed > 0 ? s.interestConfirmed : DefaultInterestConfirmed);
        }
    }

    /// <summary>Who the question is about: the user (independent account) or a child (asked of the parent).</summary>
    public enum StudentAudience { Self, Child }

    /// <summary>
    /// The answer as it is being given (stored on every tap, never read back from the cards): Yes (a current student) →
    /// complete; No → the follow-up "Interested in joining our online classes?" → Yes, I'm interested / Not right now →
    /// complete. Going back to Yes keeps the follow-up answer for a later No.
    /// </summary>
    public sealed class StudentAnswer
    {
        public bool? Enrolled { get; private set; }
        public bool? Interested { get; private set; }

        public event Action Changed;

        /// <summary>True when the value changed (a tap on the selected card changes nothing).</summary>
        public bool SetEnrolled(bool enrolled)
        {
            if (Enrolled == enrolled) return false;
            Enrolled = enrolled;
            Changed?.Invoke();
            return true;
        }

        public bool SetInterested(bool interested)
        {
            if (Interested == interested) return false;
            Interested = interested;
            Changed?.Invoke();
            return true;
        }

        /// <summary>The follow-up shows only after "No".</summary>
        public bool ShowsFollowUp => Enrolled == false;

        /// <summary>The note "An admin will verify you…" shows only after "Yes".</summary>
        public bool ShowsVerifyNote => Enrolled == true;

        /// <summary>The interest form button: after "No" + "Yes, I'm interested", and only when there is a form address.</summary>
        public bool ShowsFormButton(string formUrl) => Enrolled == false && Interested == true && !string.IsNullOrEmpty(formUrl);

        /// <summary>Next / Save is enabled only for a complete answer.</summary>
        public bool IsComplete => Enrolled == true || (Enrolled == false && Interested.HasValue);

        /// <summary>The status the server will set for this answer (null while incomplete).</summary>
        public string ResultStatus =>
            !IsComplete ? null
            : Enrolled == true ? StudentStatus.PendingVerification
            : Interested == true ? StudentStatus.Interested : StudentStatus.NotEnrolled;

        /// <summary>The body of PUT /profiles/{id}/student-status (null while incomplete). "interested" only after No.</summary>
        public StudentStatusRequest ToRequest(string pin = null) =>
            !IsComplete ? null : new StudentStatusRequest { enrolled = Enrolled.Value, interested = Enrolled == false ? Interested : null, pin = pin };

        /// <summary>Pre-selects the cards from a saved status (changing it later); nothing for not asked.</summary>
        public static StudentAnswer FromStatus(string status)
        {
            var a = new StudentAnswer();
            switch (StudentStatus.Normalize(status))
            {
                case StudentStatus.PendingVerification:
                case StudentStatus.Verified:
                    a.Enrolled = true;
                    break;
                case StudentStatus.Interested:
                case StudentStatus.InterestConfirmed:
                    a.Enrolled = false;
                    a.Interested = true;
                    break;
                case StudentStatus.NotEnrolled:
                    a.Enrolled = false;
                    a.Interested = false;
                    break;
            }
            return a;
        }

        /// <summary>The same answer as a saved status (nothing to send again).</summary>
        public bool Matches(string status) => IsComplete && ResultStatus == StudentStatus.Normalize(status);
    }

    /// <summary>
    /// The Sparks shown as reserved (client, 21 Nov 2026; credited in Milestone 2): Home = the account's pending sign-up
    /// bonus (only for the account owner, not while a child plays: <see cref="SignupBonus.ShowReservedChip"/>) + the
    /// profile's own student Sparks (e.g. 100 + 10 = "110 Sparks reserved"); a parent-area child card = that child's
    /// student Sparks ("+5 Sparks reserved").
    /// </summary>
    public static class ReservedSparks
    {
        public static int Student(ProfileView profile) => profile == null ? 0 : Math.Max(0, profile.studentSparksReserved);

        public static int Home(SignupBonusView bonus, ProfileView profile)
        {
            bool childPlaying = profile != null && profile.isChild;
            int signup = SignupBonus.ShowReservedChip(bonus, childPlaying) ? bonus.sparks : 0;
            return signup + Student(profile);
        }
    }

    /// <summary>
    /// The one-time card on Home when the playing profile became Verified student / Interested – confirmed (client,
    /// 21 Nov 2026): shown until OK, remembered per profile and per status on this device (plain device storage: a
    /// profile id and a status only, nothing personal). A later different result (e.g. after an admin reset) shows again.
    /// </summary>
    public sealed class StudentCelebration
    {
        public const string KeyPrefix = "ss_student_celebrated_";

        readonly IKeyValueStore store;

        public StudentCelebration(IKeyValueStore store) { this.store = store; }

        /// <summary>The results worth celebrating: confirmed by Loyadham.</summary>
        public static bool Celebrates(string status) => StudentStatus.IsLocked(status);

        public static string Key(long profileId) => KeyPrefix + profileId.ToString(System.Globalization.CultureInfo.InvariantCulture);

        public bool ShouldShow(ProfileView profile) =>
            profile != null && Celebrates(profile.studentStatus) && store?.Get(Key(profile.id)) != StudentStatus.Normalize(profile.studentStatus);

        /// <summary>OK: never shown again for this profile and this result.</summary>
        public void Dismiss(ProfileView profile)
        {
            if (profile != null) store?.Set(Key(profile.id), StudentStatus.Normalize(profile.studentStatus));
        }

        public static string TitleKey(string status) =>
            StudentStatus.Normalize(status) == StudentStatus.Verified ? "student.celebrate_verified" : "student.celebrate_interest";

        /// <summary>The Sparks on the card: the reward of this result (config amounts).</summary>
        public static int SparksFor(string status, StudentRewards rewards) =>
            StudentStatus.Normalize(status) == StudentStatus.Verified ? rewards.Verified : rewards.InterestConfirmed;
    }

    /// <summary>The question's texts for the user or for a child (Loc keys; en + gu).</summary>
    public static class StudentQuestionText
    {
        public static string Title(StudentAudience a) => a == StudentAudience.Child ? "student.child.title" : "student.self.title";
        public const string Subtitle = "student.subtitle";
        public static string Yes(StudentAudience a) => a == StudentAudience.Child ? "student.child.yes" : "student.self.yes";
        public const string No = "student.no";
        public static string VerifyNote(StudentAudience a) => a == StudentAudience.Child ? "student.child.verify_note" : "student.self.verify_note";
        public static string FollowUp(StudentAudience a) => a == StudentAudience.Child ? "student.child.follow_up" : "student.self.follow_up";
        public const string Interested = "student.interested";
        public const string NotNow = "student.not_now";
        public const string OpenForm = "student.open_form";
        public const string SparksBadge = "student.sparks_badge";
    }
}
