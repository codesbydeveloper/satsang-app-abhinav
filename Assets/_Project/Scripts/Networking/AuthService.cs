using System;
using System.Threading.Tasks;

namespace SatsangSpark.Networking
{
    /// <summary>The account calls UserSettings needs (a fake implements it in tests).</summary>
    public interface IAccountApi
    {
        /// <summary>The current session (account, profiles, active profile), or null when logged out.</summary>
        AuthResponse Current { get; }
        Task<ProfileView> UpdateProfile(long profileId, ProfilePatch patch);
        Task<AccountView> UpdateAccount(AccountPatch patch);
    }

    /// <summary>Milestone 1 account calls. Screens call this, never ApiClient directly.</summary>
    public class AuthService : IAccountApi
    {
        readonly ApiClient api;
        public AuthResponse Current { get; private set; }
        public AuthService(ApiClient api) { this.api = api; api.TokensRenewed += r => Current = r; }

        public Task<AppConfig> GetConfig() => api.Get<AppConfig>("/meta/config", false);
        public async Task<AvatarList> GetAvatars() => await api.Get<AvatarList>("/avatars", false);
        public Task<UsernameCheck> CheckUsername(string name) => api.Get<UsernameCheck>("/usernames/check?username=" + Uri.EscapeDataString(name), false);

        public Task<RegisterResponse> Register(RegisterRequest r) => api.Post<RegisterResponse>("/auth/register", r, false);
        public Task<AuthResponse> VerifyEmail(string email, string code) => Store(api.Post<AuthResponse>("/auth/verify-email", new { email, code }, false));
        public Task ResendCode(string email) => api.Post<object>("/auth/resend-code", new { email }, false);
        public Task<AuthResponse> Login(string email, string password) => Store(api.Post<AuthResponse>("/auth/login", new { email, password }, false));
        public Task ForgotPassword(string email) => api.Post<object>("/auth/forgot-password", new { email }, false);
        public Task ResetPassword(string email, string code, string newPassword) => api.Post<object>("/auth/reset-password", new { email, code, newPassword }, false);

        /// <summary>
        /// Resume from the stored refresh token at app start. Returns null if there is none or the server rejected it
        /// (4xx). Network errors and server errors (5xx) are rethrown and keep the token, so an outage does not log the user out.
        /// </summary>
        public async Task<AuthResponse> TryResume()
        {
            if (string.IsNullOrEmpty(api.Tokens.RefreshToken)) return null;
            try { return await Store(api.Post<AuthResponse>("/auth/refresh", new { refreshToken = api.Tokens.RefreshToken }, false)); }
            catch (ApiException e) when (e.Status >= 400 && e.Status < 500) { api.Tokens.Clear(); return null; }
        }

        /// <summary>PATCH /profiles/{id} (avatar, language, mode). Keeps <see cref="Current"/> in step with the server.</summary>
        public async Task<ProfileView> UpdateProfile(long profileId, ProfilePatch patch)
        {
            var updated = (await api.Patch<ProfileResponse>($"/profiles/{profileId}", patch))?.profile;
            var list = Current?.profiles;
            if (updated != null && list != null)
            {
                int i = list.FindIndex(p => p.id == updated.id);
                if (i >= 0) list[i] = updated;
            }
            return updated;
        }

        /// <summary>PATCH /me (account language). Keeps <see cref="Current"/> in step with the server.</summary>
        public async Task<AccountView> UpdateAccount(AccountPatch patch)
        {
            var updated = (await api.Patch<AccountResponse>("/me", patch))?.account;
            if (updated != null && Current != null) Current.account = updated;
            return updated;
        }

        public async Task Logout()
        {
            try { await api.Post<object>("/auth/logout"); } catch (ApiException) { /* already expired */ }
            api.Tokens.Clear(); Current = null;
        }

        async Task<AuthResponse> Store(Task<AuthResponse> call)
        {
            var r = await call;
            api.Tokens.AccessToken = r.accessToken;
            api.Tokens.RefreshToken = r.refreshToken;
            Current = r;
            return r;
        }

        /// <summary>True if this app build is older than the server's minimum (show a "please update" screen).</summary>
        public static bool IsUpdateRequired(string installed, string minimum)
        {
            return Compare(installed, minimum) < 0;
        }

        public static int Compare(string a, string b)
        {
            var pa = (a ?? "0").Split('.'); var pb = (b ?? "0").Split('.');
            for (int i = 0; i < Math.Max(pa.Length, pb.Length); i++)
            {
                int x = i < pa.Length && int.TryParse(pa[i], out var xi) ? xi : 0;
                int y = i < pb.Length && int.TryParse(pb[i], out var yi) ? yi : 0;
                if (x != y) return x < y ? -1 : 1;
            }
            return 0;
        }
    }
}
