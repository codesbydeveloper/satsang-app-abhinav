using System;
using System.Linq;
using SatsangSpark.Networking;

namespace SatsangSpark.Core
{
    /// <summary>The 4 digits typed on the PIN keypad (memory only: never stored, logged or shown).</summary>
    public sealed class PinDraft
    {
        public const int Length = 4;
        string digits = "";

        public int Count => digits.Length;
        public bool IsComplete => digits.Length == Length;
        public string Value => digits;

        /// <summary>Adds a digit; true when this completes the PIN.</summary>
        public bool Add(char digit)
        {
            if (digit < '0' || digit > '9' || IsComplete) return false;
            digits += digit;
            return IsComplete;
        }

        public void Backspace()
        {
            if (digits.Length > 0) digits = digits.Substring(0, digits.Length - 1);
        }

        public void Clear() => digits = "";

        public static bool IsValid(string pin) => pin != null && pin.Length == Length && pin.All(c => c >= '0' && c <= '9');
    }

    public enum PinStage { Current, New, Confirm }

    public enum PinStep { Next, Mismatch, Done }

    /// <summary>
    /// The PIN screen's stages. Create (set / reset): New → Confirm. Change: Current → New → Confirm. Ask (unlock,
    /// switch): Current only. A confirm that differs from the new PIN goes back to New (gentle shake).
    /// </summary>
    public sealed class PinFlow
    {
        readonly bool create, change;
        string current, chosen;

        public PinStage Stage { get; private set; }

        PinFlow(bool create, bool change)
        {
            this.create = create;
            this.change = change;
            Stage = create && !change ? PinStage.New : PinStage.Current;
        }

        public static PinFlow Create() => new PinFlow(create: true, change: false);
        public static PinFlow Change() => new PinFlow(create: true, change: true);
        public static PinFlow Ask() => new PinFlow(create: false, change: false);

        public string CurrentPin => current;
        public string NewPin => chosen;

        /// <summary>A full PIN was entered for the current stage.</summary>
        public PinStep Submit(string pin)
        {
            if (!PinDraft.IsValid(pin)) throw new ArgumentException("A PIN has 4 digits.", nameof(pin));
            switch (Stage)
            {
                case PinStage.Current:
                    current = pin;
                    if (!create) return PinStep.Done;
                    Stage = PinStage.New;
                    return PinStep.Next;
                case PinStage.New:
                    chosen = pin;
                    Stage = PinStage.Confirm;
                    return PinStep.Next;
                default:
                    if (pin != chosen)
                    {
                        chosen = null;
                        Stage = PinStage.New;
                        return PinStep.Mismatch;
                    }
                    return PinStep.Done;
            }
        }

        /// <summary>The server refused the current PIN (Change): ask for it again.</summary>
        public void RestartAtCurrent()
        {
            current = chosen = null;
            Stage = change ? PinStage.Current : (create ? PinStage.New : PinStage.Current);
        }

        /// <summary>
        /// "Forgot PIN?" belongs to asking for the existing PIN only: never while choosing a new one ("Choose a Parent
        /// PIN" / "Enter the PIN again"), so it disappears once Change accepted the current PIN.
        /// </summary>
        public bool ShowsForgotPin => Stage == PinStage.Current;

        /// <summary>Change: the current PIN is checked with the server before a new one is chosen.</summary>
        public bool ChecksCurrentFirst => change;

        /// <summary>Title key for the stage.</summary>
        public string TitleKey(string askTitleKey) => Stage switch
        {
            PinStage.Current => change ? "pin.title_current" : askTitleKey,
            PinStage.New => "pin.title_new",
            _ => "pin.title_confirm",
        };
    }

    public enum PinProblem { None, Incorrect, Locked, NotSet, Network, Other }

    /// <summary>What a PIN error means for the keypad: message key + argument (tries left / minutes).</summary>
    public readonly struct PinFeedback
    {
        public readonly PinProblem Problem;
        public readonly string MessageKey;
        public readonly int Number;

        public PinFeedback(PinProblem problem, string key, int number = 0)
        {
            Problem = problem;
            MessageKey = key;
            Number = number;
        }

        public static PinFeedback From(ApiException e)
        {
            if (e.IsNetwork) return new PinFeedback(PinProblem.Network, "auth.error.network");
            switch (e.Code)
            {
                case "PIN_INCORRECT":
                case "PIN_REQUIRED":
                    int left = e.AttemptsLeft ?? 0;
                    return left > 0
                        ? new PinFeedback(PinProblem.Incorrect, SatsangSpark.Localization.Plural.Key("pin.wrong_left", left), left)
                        : new PinFeedback(PinProblem.Incorrect, "pin.wrong");
                case "PIN_LOCKED":
                    return Locked(LockSeconds(e.RetryAfterSeconds));
                case "PIN_NOT_SET":
                    return new PinFeedback(PinProblem.NotSet, "pin.not_set");
            }
            return new PinFeedback(PinProblem.Other, AuthErrors.MessageKey(e));
        }

        /// <summary>Whole minutes to wait, rounded up (5 when the server did not say).</summary>
        public static int LockMinutes(int? retryAfterSeconds) =>
            retryAfterSeconds is int s && s > 0 ? (s + 59) / 60 : 5;

        /// <summary>Seconds to wait (5 minutes when the server did not say).</summary>
        public static int LockSeconds(int? retryAfterSeconds) =>
            retryAfterSeconds is int s && s > 0 ? s : 5 * 60;

        /// <summary>The lock message for the seconds still to wait ("Try again in 5 minutes" / "in 1 minute").</summary>
        public static PinFeedback Locked(int secondsLeft)
        {
            int minutes = LockMinutes(secondsLeft);
            return new PinFeedback(PinProblem.Locked, SatsangSpark.Localization.Plural.Key("pin.locked", minutes), minutes);
        }

        /// <summary>The countdown under the lock message: "4:05". Digits only, the same in every language.</summary>
        public static string Countdown(int secondsLeft)
        {
            int s = Math.Max(0, secondsLeft);
            return $"{s / 60}:{s % 60:00}";
        }
    }

    /// <summary>When switching the active profile needs the Parent PIN (mirrors POST /me/active-profile).</summary>
    public static class SwitchRules
    {
        /// <param name="current">The active profile now (null = the parent area).</param>
        /// <param name="target">The profile to switch to (null = the parent area).</param>
        public static bool ServerNeedsPin(bool isParent, long? current, long? target) =>
            isParent && current.HasValue && current != target;

        /// <summary>
        /// The app asks for the PIN when the server does, and also to open the parent area while it is locked (after
        /// idle, background, or once the parent left it). The first pick after a password login needs none.
        /// </summary>
        public static bool AppNeedsPin(bool isParent, long? current, long? target, bool parentAreaUnlocked) =>
            ServerNeedsPin(isParent, current, target) || (isParent && target == null && !parentAreaUnlocked);
    }

    /// <summary>
    /// The parent area unlocks after a password login or the PIN, and locks again after 5 minutes without a tap,
    /// when the app goes to the background, or when the parent leaves it.
    /// </summary>
    public sealed class ParentAreaLock
    {
        public static readonly TimeSpan IdleLimit = TimeSpan.FromMinutes(5);

        DateTime lastTouch;
        public bool IsUnlocked { get; private set; }
        public event Action Locked;

        public void Unlock(DateTime now)
        {
            IsUnlocked = true;
            lastTouch = now;
        }

        public void Touch(DateTime now)
        {
            if (IsUnlocked) lastTouch = now;
        }

        /// <summary>Locks (and raises Locked) once idle too long. Call regularly.</summary>
        public void Check(DateTime now)
        {
            if (IsUnlocked && now - lastTouch >= IdleLimit) Lock();
        }

        public void Lock()
        {
            if (!IsUnlocked) return;
            IsUnlocked = false;
            Locked?.Invoke();
        }
    }

    /// <summary>
    /// Which buttons Home shows (contract 3.3: a child's sensitive settings need the Parent PIN). Path, Language and
    /// Log out live in Settings (the gear, Part 8): an independent account opens it directly; a parent's child gets
    /// the PIN first (SettingsAccess). A parent's child also gets "Switch player".
    /// </summary>
    public readonly struct HomeButtons
    {
        public readonly bool Settings, Switch;

        HomeButtons(bool settings, bool @switch)
        {
            Settings = settings;
            Switch = @switch;
        }

        public static HomeButtons For(bool isParent, bool hasProfile) => new HomeButtons(settings: true, @switch: isParent && hasProfile);
    }

    /// <summary>Edit child: what changed (null = nothing) and when "Save changes" is enabled.</summary>
    public static class ChildEdits
    {
        public static EditChildRequest Diff(ProfileView child, string username, int? avatarId, string mode, string language, string country = null,
            string contentLanguage = null)
        {
            if (child == null) return null;
            var r = new EditChildRequest();
            if (username != child.username) r.username = username;
            if (avatarId.HasValue && avatarId != child.avatarId) r.avatarId = avatarId;
            if (mode != null && mode != child.mode) r.mode = mode;
            if (language != null && language != child.language) r.language = language;
            if (Countries.IsValid(country) && country != child.country) r.country = country;
            if (contentLanguage != null && contentLanguage != UserSettings.ContentLanguageOf(child)) r.contentLanguage = contentLanguage;
            return r.username == null && r.avatarId == null && r.mode == null && r.language == null && r.country == null
                && r.contentLanguage == null ? null : r;
        }

        /// <summary>Something changed, and a changed username has passed its check.</summary>
        public static bool CanSave(EditChildRequest changes, bool usernameChanged, bool usernameOk) =>
            changes != null && (!usernameChanged || usernameOk);
    }

    public static class LogOutRules
    {
        /// <summary>Logging out of a parent account while a child profile is active needs the Parent PIN.</summary>
        public static bool NeedsPin(bool isParent, long? activeProfileId) => isParent && activeProfileId.HasValue;
    }

    public enum ParentHomeState { NoChildren, NeedsPin, ChooseProfile }

    /// <summary>What the parent's start screen ("Who is playing?") shows.</summary>
    public static class ParentHome
    {
        public static ParentHomeState For(int children, bool pinSet) =>
            children == 0 ? ParentHomeState.NoChildren : !pinSet ? ParentHomeState.NeedsPin : ParentHomeState.ChooseProfile;
    }
}
