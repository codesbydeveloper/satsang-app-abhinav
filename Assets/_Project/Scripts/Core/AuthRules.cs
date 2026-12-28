using System;
using System.Linq;
using System.Text.RegularExpressions;
using SatsangSpark.Networking;

namespace SatsangSpark.Core
{
    /// <summary>
    /// Form rules for Register / Login / Forgot password. They mirror the backend exactly
    /// (satsang-backend src/utils/schemas.js), so a form the app accepts is never rejected for its format.
    /// Each method returns a Loc key for the message, or null when the value is fine.
    /// </summary>
    public static class AuthValidation
    {
        public const int PasswordMin = 8, PasswordMax = 72, CodeLength = 6;

        // Simple, permissive check (the server does the full RFC check): something@something.tld, no spaces.
        static readonly Regex EmailPattern = new Regex(@"^[^\s@]+@[^\s@]+\.[^\s@]{2,}$");
        static readonly Regex PhonePattern = new Regex(@"^\+?[0-9 ()\-]{7,20}$");   // same as the backend
        static readonly Regex CodePattern = new Regex(@"^\d{6}$");

        public static string Email(string email)
        {
            email = email?.Trim() ?? "";
            return email.Length > 0 && email.Length <= 254 && EmailPattern.IsMatch(email) ? null : "validation.email";
        }

        /// <summary>
        /// Forgot password (28 Dec 2026): an email, or a username, which the server answers with ASK_PARENT (a child has no
        /// email: its parent sets a new password). Anything else: "enter a valid email".
        /// </summary>
        public static string ForgotEmail(string typed) =>
            !LooksLikeEmail(typed) && UsernameRules.Validate(typed) == null ? null : Email(typed);

        /// <summary>8–72 characters, at least one letter and one number (backend rule).</summary>
        public static string Password(string password)
        {
            password ??= "";
            if (password.Length < PasswordMin || password.Length > PasswordMax) return "validation.password_length";
            if (!password.Any(char.IsLetter)) return "validation.password_letter";
            if (!password.Any(char.IsDigit)) return "validation.password_number";
            return null;
        }

        /// <summary>The login's "Email or username" (backend: trimmed, 1–254 characters; any format, the server decides).</summary>
        public const int IdentifierMax = 254;

        public static string Identifier(string identifier)
        {
            identifier = identifier?.Trim() ?? "";
            return identifier.Length > 0 && identifier.Length <= IdentifierMax ? null : "validation.identifier";
        }

        /// <summary>Whether the login's identifier is an email (contains "@", like the backend), e.g. to pre-fill Forgot password.</summary>
        public static bool LooksLikeEmail(string identifier) => (identifier ?? "").Contains("@");

        public static string PasswordsMatch(string password, string confirm) =>
            (password ?? "") == (confirm ?? "") ? null : "validation.password_match";

        /// <summary>Optional: empty is fine.</summary>
        public static string Phone(string phone)
        {
            phone = phone?.Trim() ?? "";
            return phone.Length == 0 || PhonePattern.IsMatch(phone) ? null : "validation.phone";
        }

        public static string Code(string code) => CodePattern.IsMatch(code ?? "") ? null : "validation.code";

        public const int NameMax = 50;
        // Letters of any script with their marks (Gujarati vowel signs are marks), spaces, '-' and apostrophes (backend NAME_RE).
        static readonly Regex NamePattern = new Regex(@"^[\p{L}\p{M}' -]+$");
        static readonly Regex HasLetter = new Regex(@"\p{L}");

        /// <summary>What the server stores: NFC, typographic apostrophes (iOS keyboards) as ', trimmed.</summary>
        public static string CleanName(string name)
        {
            name ??= "";
            try { name = name.Normalize(System.Text.NormalizationForm.FormC); }
            catch (Exception) { /* no normalization data on this device: the server normalizes */ }
            return name.Replace('‘', '\'').Replace('’', '\'').Replace('ʼ', '\'').Trim();
        }

        /// <summary>First / last name: 1–50 characters after trimming, letters, spaces, - and ' only (one message).</summary>
        public static string Name(string name)
        {
            name = CleanName(name);
            if (name.Length == 0) return "validation.name_required";
            if (name.Length > NameMax) return "validation.name_length";
            if (!NamePattern.IsMatch(name)) return "validation.name_chars";
            if (!HasLetter.IsMatch(name)) return "validation.name_letter";
            return null;
        }

        public static readonly string[] Genders = { "male", "female", "prefer_not_to_say" };

        public static string Gender(string gender) => Array.IndexOf(Genders, gender) >= 0 ? null : "validation.gender";

        public static bool DetailsValid(SignupDetails d) =>
            d != null && Name(d.FirstName) == null && Name(d.LastName) == null && Gender(d.Gender) == null;

        /// <summary>Only digits, at most 6 (the code boxes accept typing and pasting "123 456" or "Code: 123456").</summary>
        public static string CleanCode(string text) =>
            new string(Digits(text).Take(CodeLength).ToArray());

        /// <summary>The digits of <paramref name="text"/> as 0–9 (Gujarati ૦–૯ and other scripts' digits too); the rest is ignored.</summary>
        static System.Collections.Generic.IEnumerable<char> Digits(string text) =>
            (text ?? "").Where(char.IsDigit).Select(c => (char)('0' + (int)char.GetNumericValue(c)));

        static readonly Regex SixDigitRun = new Regex(@"(?<!\d)\d{6}(?!\d)");

        /// <summary>
        /// The code in pasted text (16 Nov 2026), e.g. "Your code is 573049" → "573049": a run of exactly 6 digits
        /// wins (so "On 12/11 your code is 573049" is not read as "121157"); otherwise its digits, at most 6, which
        /// fill the boxes from the first one. Non-digits are ignored.
        /// </summary>
        public static string ExtractCode(string pasted)
        {
            var ascii = new string((pasted ?? "").Select(c => char.IsDigit(c) ? (char)('0' + (int)char.GetNumericValue(c)) : c).ToArray());
            var run = SixDigitRun.Match(ascii);
            return run.Success ? run.Value : CleanCode(ascii);
        }

        /// <summary>
        /// What one edit put into the field: the text between the part both values start with and the part they end
        /// with ("12" → "12Your code is 573049" gives "Your code is 573049"). One typed digit gives one character.
        /// </summary>
        public static string InsertedText(string before, string after)
        {
            before ??= "";
            after ??= "";
            int prefix = 0;
            while (prefix < before.Length && prefix < after.Length && before[prefix] == after[prefix]) prefix++;
            int suffix = 0;
            while (suffix < before.Length - prefix && suffix < after.Length - prefix &&
                   before[before.Length - 1 - suffix] == after[after.Length - 1 - suffix]) suffix++;
            return after.Substring(prefix, after.Length - prefix - suffix);
        }

        /// <summary>
        /// The six boxes after an edit. A paste (the long-press Paste, the keyboard's clipboard suggestion, an SMS/mail
        /// code suggestion: more than one character at once with a full code or any non-digit) replaces the boxes with
        /// the pasted code from the first box; typing (one digit, or a few digits at once) just adds digits.
        /// </summary>
        public static string CodeAfterEdit(string before, string after)
        {
            var inserted = InsertedText(before, after);
            if (inserted.Length > 1 && inserted.Any(char.IsDigit) &&
                (!inserted.All(char.IsDigit) || inserted.Count(char.IsDigit) >= CodeLength))
                return ExtractCode(inserted);
            return CleanCode(after);
        }

        /// <summary>
        /// Parent: "I am 18 or older" required. Independent ("adult" in the API): no 18+ switch, but the date of birth
        /// from the birthday step is required (the age gate already ran).
        /// </summary>
        public static bool RegisterFormValid(string email, string password, string confirm, string phone,
            string accountType, bool confirmAdult, bool acceptPolicy, bool hasDob)
        {
            bool common = Email(email) == null && Password(password) == null && PasswordsMatch(password, confirm) == null &&
                          Phone(phone) == null && acceptPolicy;
            if (accountType == "parent") return common && confirmAdult;
            if (accountType == "adult") return common && hasDob;
            return false;
        }
    }

    /// <summary>
    /// "Receive 100 Sparks" for signing up (client change, Oct 2026). The server reserves it when the email is verified
    /// (GET /me signupBonus, status "pending") and credits it to the Sparks ledger in Milestone 2.
    /// </summary>
    public static class SignupBonus
    {
        /// <summary>What the Sign Up and reward screens promise (the server's SIGNUP_BONUS_SPARKS).</summary>
        public const int Sparks = 100;

        /// <summary>Home's "100 Sparks reserved" chip: a pending bonus, and not while a parent's child plays (the bonus
        /// belongs to the account owner).</summary>
        public static bool ShowReservedChip(SignupBonusView bonus, bool childPlaying) =>
            bonus != null && bonus.status == "pending" && bonus.sparks > 0 && !childPlaying;
    }

    /// <summary>
    /// "Your details" from Sign Up (both account types): the account owner's first name, last name and gender.
    /// Private like the date of birth (only the username is public): sent only with POST /auth/register, returned
    /// only by GET /me, never shown to others and never logged. <see cref="ToString"/> hides the values.
    /// </summary>
    public sealed class SignupDetails
    {
        public string FirstName, LastName, Gender;   // gender: "male" | "female" | "prefer_not_to_say"

        public override string ToString() => "SignupDetails(private)";
    }

    /// <summary>
    /// Neutral age gate for independent accounts (contract 4.1): the birthday is asked before any personal detail,
    /// and someone under the regional consent age (server: PARENTAL_CONSENT_AGE in /meta/config) is sent to a parent
    /// account without entering an email. The server checks again at registration. The DOB is never shown or logged.
    /// </summary>
    public static class AgeGate
    {
        public const int DefaultConsentAge = 13;   // used only if /meta/config did not load

        public static int AgeOn(DateTime dob, DateTime today)
        {
            int age = today.Year - dob.Year;
            if (today.Month < dob.Month || (today.Month == dob.Month && today.Day < dob.Day)) age--;
            return age;
        }

        public static bool NeedsParentAccount(DateTime dob, DateTime today, int consentAge) =>
            AgeOn(dob, today) < (consentAge > 0 ? consentAge : DefaultConsentAge);

        /// <summary>Today's date for the check, close to the server's Eastern-time "today" (the server decides at the edges).</summary>
        public static DateTime Today() => DateTime.UtcNow.AddHours(-5).Date;

        public const int MinYear = 1900;   // same lower bound as the server

        /// <summary>Null when day/month/year form a real date that is not in the future; otherwise a Loc key.</summary>
        public static string Birthday(int? day, int? month, int? year, DateTime today, out DateTime dob)
        {
            dob = default;
            if (day == null || month == null || year == null) return "birthday.incomplete";
            if (year < MinYear || month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth(year.Value, month.Value))
                return "birthday.invalid";
            dob = new DateTime(year.Value, month.Value, day.Value);
            return dob > today ? "birthday.invalid" : null;
        }

        /// <summary>The API format (YYYY-MM-DD).</summary>
        public static string ToIso(DateTime dob) => dob.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Server / network errors → the message (Loc key) and, if it belongs to one field, which field.</summary>
    public static class AuthErrors
    {
        public static string MessageKey(ApiException e)
        {
            if (e.IsNetwork) return "auth.error.network";
            if (e.IsServerError) return "auth.error.server";
            switch (e.Code)
            {
                case "INVALID_CREDENTIALS": return "auth.error.invalid_credentials";   // never says which one was wrong
                case "EMAIL_NOT_VERIFIED": return "auth.error.not_verified";
                case "EMAIL_TAKEN": return "auth.error.email_taken";
                case "CODE_INVALID": return "auth.error.code_invalid";
                case "CODE_LOCKED": return "auth.error.code_locked";
                case "RATE_LIMITED": return "auth.error.rate_limited";
                case "VALIDATION_ERROR": return FieldMessageKey(e) ?? "auth.error.validation";
                case "PARENT_ACCOUNT_REQUIRED": return "age_gate.message";
                case "ASK_PARENT": return "forgot.ask_parent";   // a username in Forgot password (every username, known or not)
                case "CHILD_SESSION_FORBIDDEN": return ChildSession.ForbiddenKey;
            }
            return e.IsRateLimited ? "auth.error.rate_limited" : "common.error";
        }

        /// <summary>
        /// POST /auth/login (email or username): a wrong identifier or password → one message that never says which
        /// (401); too many failed logins for this identifier or this device → "wait a few minutes" (429, Retry-After).
        /// Everything else as <see cref="MessageKey"/>.
        /// </summary>
        public static string LoginMessageKey(ApiException e)
        {
            if (e.Status == 401 || e.Code == "INVALID_CREDENTIALS") return "login.error.invalid";
            if (e.IsRateLimited) return "login.error.too_many";
            return MessageKey(e);
        }

        /// <summary>The fields of the "Your details" step (Sign Up), as the server names them.</summary>
        public static readonly string[] DetailFields = { "firstName", "lastName", "gender" };

        /// <summary>The form field the error belongs to ("email", "password", "phone", "code", "firstName", "lastName",
        /// "gender"), or null for a form-level message. A details field comes first: that step is shown again.</summary>
        public static string FieldOf(ApiException e)
        {
            switch (e.Code)
            {
                case "EMAIL_TAKEN": return "email";
                case "CODE_INVALID":
                case "CODE_LOCKED": return "code";
                case "VALIDATION_ERROR":
                    var fields = e.Details.Select(d => d?.field).ToList();
                    var detail = DetailFields.FirstOrDefault(fields.Contains);
                    if (detail != null) return detail;
                    var field = fields.FirstOrDefault();
                    return field == "newPassword" ? "password" : field is "email" or "password" or "phone" or "code" ? field : null;
            }
            return null;
        }

        static string FieldMessageKey(ApiException e)
        {
            switch (FieldOf(e))
            {
                case "email": return "validation.email";
                case "phone": return "validation.phone";
                case "code": return "validation.code";
                case "password": return "auth.password_hint";
                case "firstName":
                case "lastName": return "validation.name_chars";   // the app checks the rest before sending
                case "gender": return "validation.gender";
            }
            return null;
        }
    }
}
