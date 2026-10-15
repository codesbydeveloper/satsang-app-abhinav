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
        public string preferredLanguage;  // "en" | "gu"
        public bool emailVerified;
    }

    public class ProfileView
    {
        public long id;
        public string username;
        public int avatarId;
        public string ageGroup;
        public bool isChild;
        public string language;
        public string mode;               // "sanatan" | "satsang" | null
        public string dob;                // only returned to the owning account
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
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public bool? confirmAdult;   // parents: true
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public ProfileInput profile; // adults only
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
