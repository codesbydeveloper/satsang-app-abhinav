using SatsangSpark.Networking;

namespace SatsangSpark.Core
{
    /// <summary>
    /// Login "Remember me" on this device (21 Nov 2026). The session itself is kept or not by
    /// <see cref="ITokenStore.Persist"/> (refresh token in secure storage only while on); this remembers the rest:
    /// <list type="bullet">
    /// <item>the switch itself (plain device choice, default on), restored on the Login screen;</item>
    /// <item>the email of the last sign-in with Remember me on, pre-filled on Login. An email is personal data, so it
    ///   lives in secure storage (<see cref="SecureKeyValueStore"/>), never in plain PlayerPrefs;</item>
    /// <item>"the last sign-in was with Remember me off": the next app start then clears any tokens and opens Login
    ///   (not Welcome). Cleared by a sign-in with it on and by log out (log out → Welcome as before).</item>
    /// </list>
    /// The password is never stored. Account deletion forgets the email too.
    /// </summary>
    public sealed class LoginMemory
    {
        public const string RememberKey = "ss_remember_me";        // plain: "1" / "0"
        public const string LoginAtStartKey = "ss_login_at_start";  // plain: "1" while the last sign-in had Remember me off
        public const string EmailKey = "ss_login_email";            // secure storage (SecureStorage.Keys)
        public const bool RememberByDefault = true;

        readonly IKeyValueStore plain;
        readonly IKeyValueStore secure;

        public LoginMemory(IKeyValueStore plain, IKeyValueStore secure)
        {
            this.plain = plain;
            this.secure = secure;
        }

        /// <summary>The switch as the user last left it (on until they turn it off).</summary>
        public bool RememberMe => plain.Get(RememberKey) is string v ? v != "0" : RememberByDefault;

        /// <summary>Saves the switch as soon as it changes. Off also forgets the remembered email at once.</summary>
        public void SetRememberMe(bool on)
        {
            plain.Set(RememberKey, on ? "1" : "0");
            if (!on) secure.Delete(EmailKey);
        }

        /// <summary>The email to pre-fill on Login: only while Remember me is on.</summary>
        public string Email => RememberMe ? secure.Get(EmailKey) : null;

        /// <summary>True when the last sign-in had Remember me off: the app starts on Login.</summary>
        public bool OpensLoginAtStart => plain.Get(LoginAtStartKey) == "1";

        /// <summary>
        /// At app start, before the stored session is resumed: after a sign-in with Remember me off nothing of that
        /// session may come back (the refresh token was never written; this also removes one left by a crash).
        /// </summary>
        public void ApplyAtStart(ITokenStore tokens)
        {
            if (OpensLoginAtStart) tokens.Clear();
        }

        /// <summary>
        /// After every sign-in with the password (login, email verification): <paramref name="remembered"/> is
        /// <see cref="ITokenStore.Persist"/> for this session (sign-up verification always remembers).
        /// </summary>
        public void SignedIn(string email, bool remembered)
        {
            if (remembered)
            {
                plain.Delete(LoginAtStartKey);
                if (!string.IsNullOrWhiteSpace(email) && RememberMe) secure.Set(EmailKey, email.Trim());
            }
            else
            {
                plain.Set(LoginAtStartKey, "1");
                secure.Delete(EmailKey);
            }
        }

        /// <summary>Log out: the next start opens Welcome; the switch and a remembered email stay for the next login.</summary>
        public void SignedOut() => plain.Delete(LoginAtStartKey);

        /// <summary>Account deleted: nothing of it stays (the switch is a device choice and stays).</summary>
        public void ForgetAccount()
        {
            plain.Delete(LoginAtStartKey);
            secure.Delete(EmailKey);
        }
    }
}
