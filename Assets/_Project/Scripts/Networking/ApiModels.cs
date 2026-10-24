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
        public string accountType;        // "adult" | "parent"
        public string phone;
        public string language;           // "en" | "gu" (the backend field is "language", not "preferredLanguage")
        public bool emailVerified;
        public bool parentPinSet;
    }

    /// <summary>PATCH /profiles/{id}. Null fields are not sent. The PIN is only needed when a parent edits a child from parent mode.</summary>
    public class ProfilePatch
    {
        public int? avatarId;
        public string language;           // "en" | "gu"
        public string mode;               // "sanatan" | "satsang"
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
        public string language;
        public string mode;               // "sanatan" | "satsang" | null
        // The server also sends "dob" to the owning account. It is deliberately not read: the app never keeps, shows
        // or logs a date of birth (the age group comes from the server).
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
    }

    /// <summary>201 from POST /me/profile: a new access token for the new active profile (the refresh token stays).</summary>
    public class CreateProfileResponse
    {
        public string accessToken;
        public long activeProfileId;
        public ProfileView profile;
    }

    public class AppConfig
    {
        public string minAppVersion;
        public string privacyPolicyVersion;
        public int parentalConsentAge;
        public string gameDay;
        public string gameTimeZone;
        public string serverTimeUtc;
    }

    public class AvatarView
    {
        public int id;
        public string key;
        public string kind;               // "animal" | "human"
        public string label;
        public string assetUrl;
    }

    public class AvatarList { public List<AvatarView> avatars; }
    public class UsernameCheck { public bool available; public string reason; }
}
