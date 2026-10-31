using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using SatsangSpark.Networking;

namespace SatsangSpark.Core
{
    /// <summary>
    /// Username rules. They mirror the backend exactly (src/utils/schemas.js `username` + src/utils/usernameFilter.js
    /// USERNAME_RE): trimmed, NFC, 3–20 characters, letters (any script, so Gujarati too) with their marks, digits,
    /// "_" and "." only. Case-insensitive on the server ("Asha" and "asha" are the same name). Each method returns a
    /// Loc key, or null when the value is fine. Blocked words and taken names are only known to the server.
    /// </summary>
    public static class UsernameRules
    {
        public const int Min = 3, Max = 20;

        static readonly Regex Allowed = new Regex(@"^[\p{L}\p{M}\p{N}_.]+$");

        /// <summary>What is sent to the server: trimmed and NFC-normalised (as the server stores it).</summary>
        public static string Clean(string raw)
        {
            var s = (raw ?? "").Trim();
            try { return s.Normalize(NormalizationForm.FormC); }
            catch (ArgumentException) { return s; }   // invalid UTF-16 (lone surrogate): the format check rejects it
        }

        /// <summary>The key used to compare names (the server compares lower case).</summary>
        public static string CompareKey(string raw) => Clean(raw).ToLowerInvariant();

        public static string Validate(string raw)
        {
            var s = Clean(raw);
            if (s.Length == 0) return "username.error.required";
            if (s.Any(char.IsWhiteSpace)) return "username.error.spaces";
            if (!Allowed.IsMatch(s)) return "username.error.characters";
            if (s.Length < Min) return "username.error.too_short";
            if (s.Length > Max) return "username.error.too_long";
            return null;
        }

        /// <summary>The `reason` of GET /usernames/check (INVALID_FORMAT | BLOCKED_WORD | RESERVED | TAKEN) → message.</summary>
        public static string ReasonKey(string reason)
        {
            switch (reason)
            {
                case "TAKEN": return "username.taken";
                case "INVALID_FORMAT": return "username.error.characters";
                default: return "username.not_allowed";   // BLOCKED_WORD, RESERVED (never says which word)
            }
        }

        public static UsernameState ReasonState(string reason) =>
            reason == "TAKEN" ? UsernameState.Taken : reason == "INVALID_FORMAT" ? UsernameState.Invalid : UsernameState.NotAllowed;
    }

    public enum UsernameState
    {
        Empty,
        Waiting,     // typing: the check runs once the user pauses
        Invalid,     // format (length, characters, spaces)
        Checking,    // asking the server
        Available,
        Taken,
        NotAllowed,  // blocked word or reserved name
        Unchecked,   // could not ask the server (offline, rate limit): allowed, the server checks again on create
    }

    /// <summary>
    /// Live username check: waits until the user stops typing (~500 ms), checks the format on the device, then asks
    /// the server (GET /usernames/check). Older answers are ignored once the text has changed. Answers are kept per
    /// name (case-insensitive) so going back to an earlier name is instant. Shared by Profile setup and Add child.
    /// </summary>
    public sealed class UsernameChecker
    {
        public const int DebounceMs = 500;

        readonly Func<string, Task<UsernameCheck>> check;
        readonly Func<int, Task> delay;
        readonly Dictionary<string, (UsernameState state, string key)> answers = new Dictionary<string, (UsernameState, string)>();
        int version;

        public UsernameState State { get; private set; } = UsernameState.Empty;

        /// <summary>Edit child: the profile's current name, which is "available" to itself (the server would say TAKEN).</summary>
        public string OwnName { get; set; }

        /// <summary>Loc key of the message under the field (null: nothing to say).</summary>
        public string MessageKey { get; private set; }

        /// <summary>The cleaned name the state belongs to.</summary>
        public string Name { get; private set; } = "";

        public event Action Changed;

        /// <param name="check">GET /usernames/check (AuthService.CheckUsername).</param>
        /// <param name="delay">Waits the debounce time (UI: the element scheduler; tests: completes at once).</param>
        public UsernameChecker(Func<string, Task<UsernameCheck>> check, Func<int, Task> delay)
        {
            this.check = check;
            this.delay = delay;
        }

        /// <summary>Available, or not checkable right now (the server checks again when the profile is created).</summary>
        public bool CanContinue => State == UsernameState.Available || State == UsernameState.Unchecked;

        public bool IsError => State == UsernameState.Invalid || State == UsernameState.Taken || State == UsernameState.NotAllowed;

        /// <summary>Call on every change of the text.</summary>
        public Task Update(string raw) => Update(raw, debounce: true);

        /// <summary>
        /// A name filled in by the app (the Explore nickname, client 31 Oct 2026): checked at once, without waiting for
        /// typing to stop, so "Checking…" shows immediately and Continue is enabled as soon as it is available. A typing
        /// check of the same name still waiting for its debounce is replaced.
        /// </summary>
        public Task CheckNow(string raw) => Update(raw, debounce: false);

        async Task Update(string raw, bool debounce)
        {
            var clean = UsernameRules.Clean(raw);
            // The same name again (a phone keyboard re-sending its text after it closed, a trailing space): keep the
            // answer or the check already running. Restarting it would disable Continue on every step for nothing.
            if (clean.Length > 0 && clean == Name && State != UsernameState.Empty && (debounce || State != UsernameState.Waiting)) return;
            int mine = ++version;
            Name = clean;
            if (Name.Length == 0)
            {
                Set(UsernameState.Empty, null);
                return;
            }
            if (debounce)
            {
                Set(UsernameState.Waiting, null);
                await delay(DebounceMs);
                if (mine != version) return;   // typed again meanwhile
            }

            var formatKey = UsernameRules.Validate(Name);
            if (formatKey != null)
            {
                Set(UsernameState.Invalid, formatKey);
                return;
            }
            var compare = UsernameRules.CompareKey(Name);
            if (OwnName != null && compare == UsernameRules.CompareKey(OwnName))
            {
                Set(UsernameState.Available, "username.current");   // the profile already has this name (Edit child)
                return;
            }
            if (answers.TryGetValue(compare, out var known))
            {
                Set(known.state, known.key);
                return;
            }

            Set(UsernameState.Checking, "username.checking");
            try
            {
                var result = await check(Name);
                if (mine != version) return;
                var answer = result != null && result.available
                    ? (UsernameState.Available, "username.available")
                    : (UsernameRules.ReasonState(result?.reason), UsernameRules.ReasonKey(result?.reason));
                answers[compare] = answer;
                Set(answer.Item1, answer.Item2);
            }
            catch (ApiException e)
            {
                if (mine != version) return;
                Set(UsernameState.Unchecked, e.IsRateLimited ? "username.check_later" : "username.check_offline");
            }
        }

        /// <summary>The server refused the name when the profile was created (e.g. taken a moment ago).</summary>
        public void Reject(string name, UsernameState state, string key)
        {
            var clean = UsernameRules.Clean(name);
            if (state != UsernameState.Invalid) answers[UsernameRules.CompareKey(clean)] = (state, key);
            version++;   // a pending check must not overwrite this
            Name = clean;
            Set(state, key);
        }

        void Set(UsernameState state, string key)
        {
            State = state;
            MessageKey = key;
            Changed?.Invoke();
        }
    }

    /// <summary>The nine age groups of contract section 3.3 (server keys as in backend src/utils/ageGroup.js) → Loc key.</summary>
    public static class AgeGroups
    {
        public static readonly string[] ServerKeys =
        {
            "Shishu", "Bals/Balikas A", "Bals/Balikas B", "Bals/Balikas C", "Kishors/Kishoris A", "Kishors/Kishoris B",
            "Yuvak/Yuvatis A", "Yuvaks/Yuvatis B", "Vadil",
        };

        static readonly string[] LocKeys =
        {
            "age_group.shishu", "age_group.bals_a", "age_group.bals_b", "age_group.bals_c", "age_group.kishors_a",
            "age_group.kishors_b", "age_group.yuvak_a", "age_group.yuvak_b", "age_group.vadil",
        };

        /// <summary>Null for an unknown or missing group (the badge is then hidden). Never computed on the phone.</summary>
        public static string LocKey(string serverKey)
        {
            int i = Array.IndexOf(ServerKeys, serverKey);
            return i < 0 ? null : LocKeys[i];
        }
    }

    public enum SetupStep { Username = 1, Country, Avatar, Language }

    /// <summary>
    /// Profile setup order (client, Oct 2026): Username → Country / region → Avatar → Language preference, then the
    /// Path screen (which creates the profile) → Home. Signed up from Explore (client, 30 Oct 2026): Username (the
    /// nickname, pre-filled) → Country → Language, then the profile is created with the Explore avatar and path (no
    /// Avatar step, no Path screen; both can be changed later in Settings). Add child: Username → Birthday → Country →
    /// Avatar → Language → Path + consent.
    /// </summary>
    public static class ProfileSetupFlow
    {
        public static readonly IReadOnlyList<SetupStep> Order = new[] { SetupStep.Username, SetupStep.Country, SetupStep.Avatar, SetupStep.Language };

        /// <summary>From Explore: the avatar (and the path) are already chosen.</summary>
        public static readonly IReadOnlyList<SetupStep> ExploreOrder = new[] { SetupStep.Username, SetupStep.Country, SetupStep.Language };

        public static IReadOnlyList<SetupStep> OrderFor(bool fromExplore) => fromExplore ? ExploreOrder : Order;

        public static int Count => Order.Count;

        public static int CountFor(bool fromExplore) => OrderFor(fromExplore).Count;

        /// <summary>The next step, or null after the last one (then the Path screen, or from Explore the profile is created).</summary>
        public static SetupStep? Next(SetupStep step, bool fromExplore = false)
        {
            var order = OrderFor(fromExplore);
            int i = IndexOf(order, step);
            return i + 1 < order.Count ? order[i + 1] : (SetupStep?)null;
        }

        /// <summary>The step before, or null on the first one (Back then asks to log out).</summary>
        public static SetupStep? Previous(SetupStep step, bool fromExplore = false)
        {
            var order = OrderFor(fromExplore);
            int i = IndexOf(order, step);
            return i > 0 ? order[i - 1] : (SetupStep?)null;
        }

        /// <summary>1-based number of the step in its flow.</summary>
        public static int Number(SetupStep step, bool fromExplore = false) => IndexOf(OrderFor(fromExplore), step) + 1;

        static int IndexOf(IReadOnlyList<SetupStep> order, SetupStep step)
        {
            for (int i = 0; i < order.Count; i++) if (order[i] == step) return i;
            throw new ArgumentOutOfRangeException(nameof(step));
        }

        /// <summary>Continue is allowed on a step once its answer is there (the language always has one).</summary>
        public static bool CanContinue(SetupStep step, bool usernameOk, string country, int? avatarId, string language) => step switch
        {
            SetupStep.Username => usernameOk,
            SetupStep.Country => Countries.IsValid(country),
            SetupStep.Avatar => avatarId.HasValue,
            SetupStep.Language => language == "en" || language == "gu",
            _ => false,
        };

        /// <summary>
        /// Whether a step's Continue is enabled: its own answer and every earlier one (the username can be refused while
        /// the user is further on). The screen recomputes it whenever a step is shown (forward and back), an answer
        /// changes and after a language switch.
        /// </summary>
        public static bool CanContinueThrough(SetupStep step, bool usernameOk, string country, int? avatarId, string language,
            bool fromExplore = false)
        {
            foreach (var s in OrderFor(fromExplore))
            {
                if (!CanContinue(s, usernameOk, country, avatarId, language)) return false;
                if (s == step) return true;
            }
            return false;
        }

        /// <summary>
        /// The username counts as answered when the live check allows it, or while the name accepted on step 1 is being
        /// checked again (never disables the later steps). A refusal or a different name does not count.
        /// </summary>
        public static bool UsernameAnswered(bool liveOk, UsernameState state, string accepted, string current) =>
            liveOk || (accepted != null && accepted == current && (state == UsernameState.Waiting || state == UsernameState.Checking));


        /// <summary>Everything POST /me/profile needs (the country is always sent; the API keeps it optional).</summary>
        public static bool ReadyToCreate(bool usernameOk, string country, int? avatarId, string language) =>
            usernameOk && Countries.IsValid(country) && avatarId.HasValue && (language == "en" || language == "gu");
    }

    /// <summary>
    /// Profile setup's answers, stored when they are given (never read back from the UI): the username accepted when
    /// step 1 is left, the country, the avatar and the language. A language switch re-localizes every text on the
    /// screen and a hidden username field may re-check itself, so Continue on steps 2–4 depends only on this state.
    /// Step 1 alone uses the live username check. A ticked language card always means Continue is enabled.
    /// </summary>
    public sealed class SetupAnswers
    {
        public string Username { get; private set; }
        public string Country { get; private set; }
        public int? AvatarId { get; private set; }
        public string Language { get; private set; }

        /// <summary>Signed up from Explore: no Avatar step (the Explore avatar is the answer), see <see cref="ProfileSetupFlow.ExploreOrder"/>.</summary>
        public bool FromExplore { get; set; }

        /// <summary>Step 1 left with this name (its live check allowed it).</summary>
        public void AcceptUsername(string name) => Username = string.IsNullOrEmpty(name) ? null : name;

        /// <summary>The server refused the name when the profile was created: back to step 1.</summary>
        public void RejectUsername() => Username = null;

        public void SetCountry(string code) => Country = Countries.IsValid(code) ? code : null;

        public void SetAvatar(int? id) => AvatarId = id;

        /// <summary>True when the language changed; tapping the already-selected card changes nothing.</summary>
        public bool SetLanguage(string language)
        {
            if (!IsLanguage(language) || language == Language) return false;
            Language = language;
            return true;
        }

        /// <summary>Continue on <paramref name="step"/>: step 1 by the live check, later steps by the stored answers.</summary>
        public bool CanContinue(SetupStep step, bool usernameLiveOk) => step == SetupStep.Username
            ? usernameLiveOk
            : ProfileSetupFlow.CanContinueThrough(step, Username != null, Country, AvatarId, Language, FromExplore);

        public bool ReadyToCreate => ProfileSetupFlow.ReadyToCreate(Username != null, Country, AvatarId, Language);

        static bool IsLanguage(string language) => language == "en" || language == "gu";
    }

    public enum ProfileCreateOutcome { ProfileExists, Username, ParentRequired, Network, Other }

    /// <summary>Errors of POST /me/profile → what the app does next (see ModeScreen).</summary>
    public static class ProfileCreateErrors
    {
        public static ProfileCreateOutcome Classify(ApiException e)
        {
            if (e.IsNetwork) return ProfileCreateOutcome.Network;
            if (e.Code == "PROFILE_EXISTS") return ProfileCreateOutcome.ProfileExists;
            if (e.Code == "PARENT_ACCOUNT_REQUIRED") return ProfileCreateOutcome.ParentRequired;
            if (UsernameStateOf(e) != null) return ProfileCreateOutcome.Username;
            return ProfileCreateOutcome.Other;
        }

        /// <summary>USERNAME_TAKEN / _BLOCKED_WORD / _RESERVED / _INVALID_FORMAT, 409 DUPLICATE (two people took the
        /// same name at the same moment) or a VALIDATION_ERROR on "username" → the state for the field; else null.</summary>
        public static UsernameState? UsernameStateOf(ApiException e)
        {
            if (e.Code == "DUPLICATE") return UsernameState.Taken;
            if (e.Code != null && e.Code.StartsWith("USERNAME_", StringComparison.Ordinal))
                return UsernameRules.ReasonState(e.Code.Substring("USERNAME_".Length));
            if (e.Code == "VALIDATION_ERROR" && e.Details.Any(d => d.field == "username")) return UsernameState.Invalid;
            return null;
        }

        public static string UsernameKey(ApiException e)
        {
            if (e.Code == "DUPLICATE") return "username.taken";
            if (e.Code != null && e.Code.StartsWith("USERNAME_", StringComparison.Ordinal))
                return UsernameRules.ReasonKey(e.Code.Substring("USERNAME_".Length));
            return "username.error.characters";
        }
    }
}
