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

    /// <summary>
    /// The eight age groups (contract 3.3 as changed by Loyadham in writing, 12 Dec 2026; server keys as in backend
    /// src/utils/ageGroup.js, 507a0b8) → Loc key. "Kishors/Kishoris" (13–25) replaced "Kishors/Kishoris A" / "B"; the
    /// Yuvak groups kept their keys (A 26–39, B 40–55). The two old Kishor keys may still arrive (an older server): they
    /// show the Kishor label and play as Kishor, never a hidden badge.
    /// </summary>
    public static class AgeGroups
    {
        public const string Kishor = "Kishors/Kishoris";

        public static readonly string[] ServerKeys =
        {
            "Shishu", "Bals/Balikas A", "Bals/Balikas B", "Bals/Balikas C", Kishor,
            "Yuvak/Yuvatis A", "Yuvaks/Yuvatis B", "Vadil",
        };

        static readonly string[] LocKeys =
        {
            "age_group.shishu", "age_group.bals_a", "age_group.bals_b", "age_group.bals_c", "age_group.kishor",
            "age_group.yuvak_a", "age_group.yuvak_b", "age_group.vadil",
        };

        /// <summary>Keys the server used before 12 Dec 2026 (backend RETIRED_AGE_GROUPS); both became <see cref="Kishor"/>.</summary>
        public static readonly string[] RetiredKishorKeys = { "Kishors/Kishoris A", "Kishors/Kishoris B" };

        /// <summary>The current key for a server key: a retired Kishor key → <see cref="Kishor"/>, anything else unchanged.</summary>
        public static string Normalize(string serverKey) =>
            Array.IndexOf(RetiredKishorKeys, serverKey) >= 0 ? Kishor : serverKey;

        /// <summary>Null for an unknown or missing group (the badge is then hidden). Never computed on the phone.</summary>
        public static string LocKey(string serverKey)
        {
            int i = Array.IndexOf(ServerKeys, Normalize(serverKey));
            return i < 0 ? null : LocKeys[i];
        }
    }

    /// <summary>
    /// Sign Up steps after the email is verified, on Profile setup (client, 3 Nov 2026): 3 Preferences, 4 Loyadham Online
    /// Classes (21 Nov 2026; Just me only, a parent skips it), 5 Avatar &amp; Finish. The value is the step number in the
    /// Just me flow (the UXML label "step-label-N").
    /// </summary>
    public enum SetupStep { Preferences = 3, Student = 4, Finish = 5 }

    /// <summary>
    /// Sign Up steps 3–4 (client, 3 Nov 2026; steps 1–2 are About You and Create Your Account):
    ///   3 Your Preferences — Just me: path (Sanatan / Satsang; from Explore the Explore path, not asked), Content
    ///     Language, Country / region; a parent: the app language (no profile of their own).
    ///   4 Avatar &amp; Finish — Just me: the avatar (from Explore the Explore one, not asked), the username only when it
    ///     is not known yet (a restart after verification) or the server refused it; an optional referral code; Finish
    ///     creates the profile (POST /me/profile). A parent: the referral code and Finish.
    /// Then Congratulations (+100 Sparks) → Home, or for a parent → "Add your first child".
    /// </summary>
    public static class ProfileSetupFlow
    {
        /// <summary>Every step of the screen (Just me); a parent has no Loyadham Online Classes step (<see cref="StepsFor"/>).</summary>
        public static readonly IReadOnlyList<SetupStep> Order = new[] { SetupStep.Preferences, SetupStep.Student, SetupStep.Finish };

        static readonly IReadOnlyList<SetupStep> ParentOrder = new[] { SetupStep.Preferences, SetupStep.Finish };

        public static int Count => Order.Count;

        /// <summary>The steps shown: Just me 3 (Preferences, Online Classes, Finish); a parent 2 (no profile of their own).</summary>
        public static IReadOnlyList<SetupStep> StepsFor(bool parent) => parent ? ParentOrder : Order;

        /// <summary>The next step, or null after the last one (Finish).</summary>
        public static SetupStep? Next(SetupStep step, bool parent = false)
        {
            var steps = StepsFor(parent);
            int i = IndexOf(steps, step);
            return i >= 0 && i + 1 < steps.Count ? steps[i + 1] : (SetupStep?)null;
        }

        /// <summary>The step before, or null on the first one (Back then asks to log out; a parent goes to the parent area).</summary>
        public static SetupStep? Previous(SetupStep step, bool parent = false)
        {
            var steps = StepsFor(parent);
            int i = IndexOf(steps, step);
            return i > 0 ? steps[i - 1] : (SetupStep?)null;
        }

        static int IndexOf(IReadOnlyList<SetupStep> steps, SetupStep step)
        {
            for (int i = 0; i < steps.Count; i++) if (steps[i] == step) return i;
            return -1;
        }

        /// <summary>The step in the Sign Up flow ("Step 4 of 5"; a parent: "Step 4 of 4" for Finish).</summary>
        public static SignupStep ToSignupStep(SetupStep step) =>
            step == SetupStep.Preferences ? SignupStep.Preferences : step == SetupStep.Student ? SignupStep.Student : SignupStep.Finish;

        /// <summary>
        /// Step 3 is complete: a parent always (the app language is always set); Just me: content language, country and
        /// the path (from Explore the Explore path is the answer).
        /// </summary>
        public static bool PreferencesDone(bool parent, string mode, string contentLanguage, string country) =>
            parent || (UserSettings.IsValidMode(mode) && UserSettings.IsValidLanguage(contentLanguage) && Countries.IsValid(country));

        /// <summary>
        /// The username counts as answered when the live check allows it, or while the name accepted earlier is being
        /// checked again (never disables Finish while it re-checks). A refusal or a different name does not count.
        /// </summary>
        public static bool UsernameAnswered(bool liveOk, UsernameState state, string accepted, string current) =>
            liveOk || (accepted != null && accepted == current && (state == UsernameState.Waiting || state == UsernameState.Checking));

        /// <summary>Everything POST /me/profile needs (the country is always sent; the API keeps it optional).</summary>
        public static bool ReadyToCreate(bool usernameOk, string country, int? avatarId, string contentLanguage, string mode) =>
            usernameOk && avatarId.HasValue && PreferencesDone(false, mode, contentLanguage, country);
    }

    /// <summary>
    /// Profile setup's answers, stored when they are given (never read back from the UI): the username from Create Your
    /// Account (or typed on Finish), the path, the content language, the country and the avatar. A language switch
    /// re-localizes every text on the screen, so Continue / Finish depend only on this state. A ticked card always
    /// counts as an answer.
    /// </summary>
    public sealed class SetupAnswers
    {
        public string Username { get; private set; }
        public string Country { get; private set; }
        public int? AvatarId { get; private set; }
        /// <summary>The Content Language (questions, games, PDFs, learning content).</summary>
        public string Language { get; private set; }
        public string Mode { get; private set; }

        /// <summary>The Loyadham Online Classes answer (Just me; saved after the profile is created).</summary>
        public StudentAnswer Student { get; } = new StudentAnswer();

        /// <summary>Signed up from Explore: the Explore path and avatar are the answers (not asked again).</summary>
        public bool FromExplore { get; set; }

        /// <summary>A parent account: no profile of their own (steps 3–4 are the app language and the referral code).</summary>
        public bool Parent { get; set; }

        /// <summary>A name the live check allowed (Create Your Account, or the Finish step's field).</summary>
        public void AcceptUsername(string name) => Username = string.IsNullOrEmpty(name) ? null : name;

        /// <summary>The server refused the name when the profile was created: Finish shows the field again.</summary>
        public void RejectUsername() => Username = null;

        public void SetCountry(string code) => Country = Countries.IsValid(code) ? code : null;

        public void SetAvatar(int? id) => AvatarId = id;

        /// <summary>True when the path changed; tapping the already-selected card changes nothing.</summary>
        public bool SetMode(string mode)
        {
            if (!UserSettings.IsValidMode(mode) || mode == Mode) return false;
            Mode = mode;
            return true;
        }

        /// <summary>True when the content language changed; tapping the already-selected card changes nothing.</summary>
        public bool SetLanguage(string language)
        {
            if (!UserSettings.IsValidLanguage(language) || language == Language) return false;
            Language = language;
            return true;
        }

        public bool PreferencesDone => ProfileSetupFlow.PreferencesDone(Parent, Mode, Language, Country);

        /// <summary>
        /// Continue on step 3 / Finish on step 4. Finish needs a username: the accepted one, or the Finish field's
        /// live check (<paramref name="usernameLiveOk"/>) when it is shown. A parent: always.
        /// </summary>
        public bool CanContinue(SetupStep step, bool usernameLiveOk = false)
        {
            if (Parent) return true;
            if (!PreferencesDone) return false;
            if (step == SetupStep.Student) return Student.IsComplete;   // Yes, or No + the follow-up
            return step == SetupStep.Preferences || (AvatarId.HasValue && (Username != null || usernameLiveOk));
        }

        public bool ReadyToCreate => !Parent && ProfileSetupFlow.ReadyToCreate(Username != null, Country, AvatarId, Language, Mode);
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
