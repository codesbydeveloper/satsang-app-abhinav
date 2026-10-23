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

        /// <summary>8–72 characters, at least one letter and one number (backend rule).</summary>
        public static string Password(string password)
        {
            password ??= "";
            if (password.Length < PasswordMin || password.Length > PasswordMax) return "validation.password_length";
            if (!password.Any(char.IsLetter)) return "validation.password_letter";
            if (!password.Any(char.IsDigit)) return "validation.password_number";
            return null;
        }

        public static string PasswordsMatch(string password, string confirm) =>
            (password ?? "") == (confirm ?? "") ? null : "validation.password_match";

        /// <summary>Optional: empty is fine.</summary>
        public static string Phone(string phone)
        {
            phone = phone?.Trim() ?? "";
            return phone.Length == 0 || PhonePattern.IsMatch(phone) ? null : "validation.phone";
        }

        public static string Code(string code) => CodePattern.IsMatch(code ?? "") ? null : "validation.code";

        /// <summary>Only digits, at most 6 (the code boxes accept typing and pasting "123 456" or "Code: 123456").</summary>
        public static string CleanCode(string text) =>
            new string((text ?? "").Where(char.IsDigit).Take(CodeLength).ToArray());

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
            }
            return e.IsRateLimited ? "auth.error.rate_limited" : "common.error";
        }

        /// <summary>The form field the error belongs to ("email", "password", "phone", "code"), or null for a form-level message.</summary>
        public static string FieldOf(ApiException e)
        {
            switch (e.Code)
            {
                case "EMAIL_TAKEN": return "email";
                case "CODE_INVALID":
                case "CODE_LOCKED": return "code";
                case "VALIDATION_ERROR":
                    var field = e.Details.FirstOrDefault()?.field;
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
            }
            return null;
        }
    }
}
