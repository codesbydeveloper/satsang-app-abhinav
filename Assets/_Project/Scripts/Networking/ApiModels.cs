using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace SatsangSpark.Networking
{
    // Field names are camelCase to match the backend (see /api-docs.json).
    public class AccountView
    {
        public long id;
        public string email;
        // "adult" | "parent" | "child" (a child logged in with its own login, 28 Dec 2026: ChildSession in Core/ChildLogin.cs).
        // In a child session the account holds only accountType + language: no id (0), email, names or anything of the parent.
        public string accountType;
        public string phone;
        public string language;           // "en" | "gu" (the backend field is "language", not "preferredLanguage")
        public bool emailVerified;
        public bool parentPinSet;
        // GET /me only (the owner's own view; never in login / refresh responses). Private: never shown to others, never logged.
        public string firstName;
        public string lastName;
        public string gender;
        public SignupBonusView signupBonus;   // null before the email is verified (and for older accounts)
    }

    /// <summary>"Receive 100 Sparks" for signing up: reserved at email verification, credited in Milestone 2.</summary>
    public class SignupBonusView
    {
        public int sparks;
        public string status;             // "pending" | "credited"
    }

    /// <summary>GET /me.</summary>
    public class MeResponse
    {
        public AccountView account;
        public List<ProfileView> profiles;
        public long? activeProfileId;
    }

    /// <summary>PATCH /profiles/{id}. Null fields are not sent. The PIN is only needed when a parent edits a child from parent mode.</summary>
    /// <summary>POST /auth/login: <see cref="identifier"/> = the email or the username (the server decides by "@").</summary>
    public class LoginRequest
    {
        public string identifier;
        public string password;
    }

    public class ProfilePatch
    {
        public int? avatarId;
        public string language;           // "en" | "gu": the app language (menus, buttons, settings)
        public string contentLanguage;    // "en" | "gu": questions, games, PDFs, learning content (client, 3 Nov 2026)
        public string mode;               // "sanatan" | "satsang"
        public string country;            // ISO 3166-1 alpha-2 ("IN"); private
        public string pin;
    }

    /// <summary>PATCH /me. Null fields are not sent.</summary>
    public class AccountPatch
    {
        public string language;           // "en" | "gu"
    }

    public class ProfileResponse { public ProfileView profile; }
    public class AccountResponse { public AccountView account; }

    public class ProfileView
    {
        public long id;
        public string username;
        public int avatarId;
        public string ageGroup;
        public bool isChild;
        public string language;           // app language (menus, buttons, settings)
        public string contentLanguage;    // content language (questions, games, PDFs, learning content); older servers: null
        public string mode;               // "sanatan" | "satsang" | null
        // Country / region (ISO 3166-1 alpha-2, null for older profiles). Private: the server sends it only to the
        // owning account; the app shows it only in Settings / Edit child and never logs it.
        public string country;
        // Loyadham Online Classes (21 Nov 2026): not_asked | pending_verification | verified | interested |
        // interest_confirmed | not_enrolled (StudentStatus). Older servers: null (= not asked).
        public string studentStatus;
        // Sparks this profile received for its student status (verified 10 / interest confirmed 5), reserved until the
        // Milestone 2 Sparks ledger credits them (backend 21 Nov 2026). Older servers: 0.
        public int studentSparksReserved;
        // Milestone 2 (backend chunk 2.1): this profile's current spendable Sparks (own account only; never pooled across a
        // parent account). Older servers: null (unknown). Details: GET /profiles/{id}/sparks (Core/Sparks.cs).
        public int? sparksBalance;
        // Parent sessions, child profiles only (28 Dec 2026): the child's own login. Null in a child session and on older servers.
        public ChildLoginInfo childLogin;
        // The server also sends "dob" to the owning account (never in a child's own session). It is deliberately not read:
        // the app never keeps, shows or logs a date of birth (the age group comes from the server).
    }

    /// <summary>ProfileView.childLogin: whether the child may log in by itself, and whether it has a password.</summary>
    public class ChildLoginInfo
    {
        public bool enabled;
        public bool passwordSet;
    }

    /// <summary>GET /profiles/{id}/login, and the answer to every change of it (parent area only).</summary>
    public class ChildLoginStatus
    {
        public long profileId;
        public string username;
        public bool loginEnabled;
        public bool passwordSet;
        public string consentVersion;     // the privacy-policy version the parent agreed to, null before the first time
        public string consentAt;          // when (server time, UTC), null before the first time
        public int activeDevices;         // devices where the child is logged in by itself now
    }

    /// <summary>PUT /profiles/{id}/login: turning it on needs parentalConsent true (the server records it).</summary>
    public class ChildLoginRequest
    {
        public bool enabled;
        public bool? parentalConsent;     // only sent when turning it on
    }

    /// <summary>PUT /profiles/{id}/login/password: sent once, never stored or logged.</summary>
    public class ChildPasswordRequest
    {
        public string password;
        public override string ToString() => "ChildPasswordRequest";   // never the password
    }

    public class AuthResponse
    {
        public string accessToken;
        public string refreshToken;
        public AccountView account;
        public List<ProfileView> profiles;
        public long? activeProfileId;
    }

    public class RegisterResponse
    {
        public bool needsEmailVerification;
        public string email;
    }

    public class ProfileInput
    {
        public string username;
        public int avatarId;
        public string dob;                // YYYY-MM-DD
        public string mode;               // optional
    }

    public class RegisterRequest
    {
        public string email;
        public string password;
        public string accountType;        // "adult" | "parent"
        public string language = "en";
        public bool acceptPrivacyPolicy;
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public bool? confirmAdult;   // required for parents ("I am 18 or older")
        // Both account types ("Your details"): private, never shown to others, never logged.
        public string firstName;
        public string lastName;
        public string gender;             // "male" | "female" | "prefer_not_to_say"
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public string phone;         // optional, account support only (never a login)
        // Independent ("adult") accounts only: date of birth YYYY-MM-DD (neutral age gate). Never sent for parents, never logged.
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public string dob;
        // Older one-step form (username + avatar + dob together). The app sends dob here and the profile later (POST /me/profile).
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public ProfileInput profile;
    }

    /// <summary>POST /me/profile (independent accounts, once): username, avatar and mode in one request.</summary>
    public class CreateProfileRequest
    {
        public string username;
        public int avatarId;
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public string mode;   // "sanatan" | "satsang"
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public string country;   // always sent by Profile setup; private
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public string contentLanguage;   // "en" | "gu"; server default: the app language
    }

    /// <summary>201 from POST /me/profile: a new access token for the new active profile (the refresh token stays).</summary>
    public class CreateProfileResponse
    {
        public string accessToken;
        public long activeProfileId;
        public ProfileView profile;
    }

    /// <summary>POST /profiles: a child profile (parent accounts). The DOB goes only here; it is never shown again.</summary>
    public class AddChildRequest
    {
        public string username;
        public int avatarId;
        public string dob;                // YYYY-MM-DD
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public string mode;
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public string language;
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public string contentLanguage;
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public string country;   // always sent by Add child; private
        public bool parentalConsent;
    }

    /// <summary>PATCH /profiles/{id} from the parent area (Edit child). Null fields are not sent.</summary>
    public class EditChildRequest
    {
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public string username;
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public int? avatarId;
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public string mode;
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public string language;
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public string contentLanguage;
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public string country;
    }

    /// <summary>POST /me/active-profile: profileId null = the parent area.</summary>
    public class ActiveProfileRequest
    {
        [JsonProperty(NullValueHandling = NullValueHandling.Include)] public long? profileId;
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public string pin;
    }

    public class ActiveProfileResponse
    {
        public string accessToken;
        public long? activeProfileId;
        public ProfileView profile;
    }

    /// <summary>POST /me/password: this device keeps its session with a new access token; other devices are logged out.</summary>
    public class ChangePasswordResponse
    {
        public string accessToken;
        public long? activeProfileId;
        public int otherSessionsEnded;
    }

    /// <summary>DELETE /me: the account and every profile are gone; every session has ended.</summary>
    public class DeleteAccountResponse
    {
        public bool deleted;
        public int profilesDeleted;
    }

    /// <summary>DELETE /profiles/{id}: one child profile and its data are gone.</summary>
    public class DeleteChildResponse
    {
        public bool deleted;
        public long profileId;
        public int sessionsEnded;
    }

    /// <summary>One queued daily-time beat (POST /me/activity/heartbeat).</summary>
    public class HeartbeatBeat
    {
        public string at;                 // ISO 8601 UTC
        public int seconds;               // 1–60
    }

    public class HeartbeatRequest { public List<HeartbeatBeat> beats; }
    public class HeartbeatResponse { public int counted; public int ignored; }

    /// <summary>GET /me/children/{id}/activity: days oldest first, today last.</summary>
    public class ChildActivity
    {
        public long profileId;
        public string today;
        public int todaySeconds;
        public int todayMinutes;
        public List<ActivityDay> days;
    }

    public class ActivityDay
    {
        public string day;
        public int seconds;
        public int minutes;
        // 29 Dec 2026 (parent report); older servers: 0. gamesPlayed = completed puzzles for now.
        public int learnItemsDone, quizzesCompleted, gamesPlayed, sparksEarned;
    }

    public class AppConfig
    {
        public string minAppVersion;
        public string privacyPolicyVersion;
        public int parentalConsentAge;
        // The shortest password of a child's own login (28 Dec 2026: 6). Older servers: 0 (ChildLoginRules.MinLength).
        public int childPasswordMinLength;
        public string gameDay;
        public string gameTimeZone;
        public string serverTimeUtc;
        // Loyadham Online Classes (21 Nov 2026): the interest form (empty: the app hides its button) and the Sparks the
        // badges show (verified 10, interest confirmed 5). Older servers: null.
        public string studentInterestFormUrl;
        public StudentSparks studentSparks;
        // Home tab (Milestone 2, chunk 2.3A): the Donate button ("" = hidden) and the features shown as "Coming Soon".
        public string donateUrl;
        public HomeFeatures features;
        // Opening jingle (Milestone 2, chunk 2.4A): null = none uploaded (the app plays no opening sound). The version
        // changes with the file (first 16 hex of its SHA-256): the app caches the file by it.
        public string jingleUrl;
        public string jingleVersion;
        // Onboarding loop (Welcome / Sign up / profile setup) and congrats sound (the Congratulations page), backend
        // 30 Nov 2026: same rules as the jingle; null = not uploaded (nothing plays).
        public string onboardingUrl;
        public string onboardingVersion;
        public string congratsUrl;
        public string congratsVersion;
    }

    /// <summary>/meta/config features: "coming_soon" in V1 (Leaderboards, Customize Profile Avatar).</summary>
    public class HomeFeatures
    {
        public string leaderboards;
        public string customizeAvatar;
    }

    public class AvatarView
    {
        public int id;
        public string key;
        public string kind;               // "animal" | "human"
        public string label;
        public string assetUrl;
    }

    /// <summary>/meta/config studentSparks: the Sparks a verified student / a confirmed interest receives.</summary>
    public class StudentSparks
    {
        public int verified;
        public int interestConfirmed;
    }

    /// <summary>
    /// PUT /profiles/{id}/student-status (21 Nov 2026). "interested" only after enrolled = false (null is not sent). The
    /// PIN only when a parent answers for a child from a child's session (the app answers from the parent area: none).
    /// </summary>
    public class StudentStatusRequest
    {
        public bool enrolled;
        public bool? interested;
        public string pin;
        public override string ToString() => "StudentStatusRequest";   // never the PIN
    }

    public class AvatarList { public List<AvatarView> avatars; }
    public class UsernameCheck { public bool available; public string reason; }

    /// <summary>
    /// Server timestamps (backend 19 Nov 2026: ISO 8601 UTC with "Z", e.g. "2026-11-19T12:02:37.000Z"; older servers:
    /// "2026-11-19 12:02:37", also UTC). The models keep them as strings; read them only through here, so both forms
    /// give the same UTC instant. Show them with <see cref="ToLocal"/> (the device's time zone). Calendar dates (dob,
    /// activity days, game day: "YYYY-MM-DD") are not instants: <see cref="TryParseDate"/>, never converted.
    /// </summary>
    public static class ApiTime
    {
        static readonly string[] Formats =
        {
            "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK",
            "yyyy-MM-dd'T'HH:mm:ssK",
            "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF",
            "yyyy-MM-dd'T'HH:mm:ss",
            "yyyy-MM-dd HH:mm:ss.FFFFFFF",
            "yyyy-MM-dd HH:mm:ss",
        };

        /// <summary>A server timestamp → UTC (<see cref="DateTimeKind.Utc"/>). No zone given = UTC; an offset is honoured.</summary>
        public static bool TryParseUtc(string value, out DateTime utc)
        {
            utc = default;
            if (string.IsNullOrWhiteSpace(value)) return false;
            if (!DateTime.TryParseExact(value.Trim(), Formats, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out utc))
                return false;
            utc = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
            return true;
        }

        public static DateTime? ParseUtc(string value) => TryParseUtc(value, out var utc) ? utc : (DateTime?)null;

        /// <summary>A server timestamp in the device's local time (for display only), or null.</summary>
        public static DateTime? ToLocal(string value) => TryParseUtc(value, out var utc) ? utc.ToLocalTime() : (DateTime?)null;

        /// <summary>The app's own form for timestamps it sends or queues: "yyyy-MM-ddTHH:mm:ssZ".</summary>
        public static string Format(DateTime time) =>
            (time.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(time, DateTimeKind.Utc) : time.ToUniversalTime())
                .ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>A calendar date "YYYY-MM-DD" (no time, no zone; never shifted to local time).</summary>
        public static bool TryParseDate(string value, out DateTime date) =>
            DateTime.TryParseExact(value ?? "", "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out date);
    }
}
