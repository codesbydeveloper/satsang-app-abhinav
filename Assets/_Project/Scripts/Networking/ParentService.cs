using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using SatsangSpark.Core;

namespace SatsangSpark.Networking
{
    /// <summary>
    /// Part 7 calls: Parent PIN, child profiles, who is playing, daily time. Screens call this, never ApiClient.
    /// Every call that changes the session (switch, add, edit) keeps <see cref="AuthService.Current"/> in step.
    /// PINs and dates of birth are sent, never stored or logged.
    /// </summary>
    public class ParentService : IChildProgressApi
    {
        readonly ApiClient api;
        readonly AuthService auth;

        public ParentService(ApiClient api, AuthService auth)
        {
            this.api = api;
            this.auth = auth;
        }

        // ---- Parent PIN ----

        public async Task SetPin(string pin)
        {
            await api.Post<object>("/parent/pin", new { pin });
            MarkPinSet();
        }

        public Task VerifyPin(string pin) => api.Post<object>("/parent/pin/verify", new { pin });
        public Task ChangePin(string currentPin, string newPin) => api.Post<object>("/parent/pin/change", new { currentPin, newPin });

        public async Task ResetPin(string password, string newPin)
        {
            await api.Post<object>("/parent/pin/reset", new { password, newPin });
            MarkPinSet();
        }

        void MarkPinSet()
        {
            if (auth.Current?.account != null) auth.Current.account.parentPinSet = true;
        }

        // ---- Child profiles ----

        public async Task<ProfileView> AddChild(AddChildRequest request)
        {
            var created = (await api.Post<ProfileResponse>("/profiles", request))?.profile;
            AddOrReplace(auth.Current, created);
            return created;
        }

        public async Task<ProfileView> EditChild(long profileId, EditChildRequest request)
        {
            var updated = (await api.Patch<ProfileResponse>($"/profiles/{profileId}", request))?.profile;
            AddOrReplace(auth.Current, updated);
            return updated;
        }

        /// <summary>
        /// DELETE /profiles/{id} with the Parent PIN (parent area): the child profile and all its data are deleted; the
        /// parent and the other children are untouched. Also removed from <see cref="AuthService.Current"/>.
        /// </summary>
        public async Task DeleteChild(long profileId, string pin)
        {
            await api.Delete<DeleteChildResponse>($"/profiles/{profileId}", new { pin, confirm = true });
            RemoveProfile(auth.Current, profileId);
        }

        /// <summary>Drops a deleted profile from the session (and makes nobody active if it was the active one).</summary>
        public static void RemoveProfile(AuthResponse session, long profileId)
        {
            if (session?.profiles == null) return;
            session.profiles.RemoveAll(p => p.id == profileId);
            if (session.activeProfileId == profileId) session.activeProfileId = null;
        }

        public Task<ChildActivity> GetActivity(long profileId, int days = 7) =>
            api.Get<ChildActivity>($"/me/children/{profileId}/activity?days={days}");

        // ---- A child's progress (29 Dec 2026; backend docs/postman-parent-report.md): parent area only, read only ----

        public Task<ChildSummary> GetChildSummary(long profileId) => api.Get<ChildSummary>($"/parent/children/{profileId}/summary");

        public Task<ChildQuizPage> GetChildQuizzes(long profileId, int page, int pageSize) =>
            api.Get<ChildQuizPage>($"/parent/children/{profileId}/quizzes?page={page}&pageSize={pageSize}");

        public Task<ChildLearnPage> GetChildLearn(long profileId, int page, int pageSize) =>
            api.Get<ChildLearnPage>($"/parent/children/{profileId}/learn?page={page}&pageSize={pageSize}");

        public Task<ChildPuzzles> GetChildPuzzles(long profileId) => api.Get<ChildPuzzles>($"/parent/children/{profileId}/puzzles");

        // ---- A child's own login (28 Dec 2026; backend docs/postman-child-login.md): parent area only ----

        /// <summary>GET /profiles/{id}/login: on / off, password set or not, devices logged in now.</summary>
        public async Task<ChildLoginStatus> GetChildLogin(long profileId) =>
            Remember(await api.Get<ChildLoginStatus>($"/profiles/{profileId}/login"));

        /// <summary>
        /// PUT /profiles/{id}/login. On: <paramref name="parentalConsent"/> must be true (recorded by the server) and the
        /// child needs a password first (409 CHILD_PASSWORD_NOT_SET). Off: the child's own sessions end, the password stays.
        /// </summary>
        public async Task<ChildLoginStatus> SetChildLogin(long profileId, bool enabled, bool parentalConsent = false) =>
            Remember(await api.Put<ChildLoginStatus>($"/profiles/{profileId}/login", LoginBody(enabled, parentalConsent)));

        /// <summary>The body of PUT /profiles/{id}/login: the consent goes along only when turning it on.</summary>
        public static ChildLoginRequest LoginBody(bool enabled, bool parentalConsent) =>
            new ChildLoginRequest { enabled = enabled, parentalConsent = enabled ? parentalConsent : (bool?)null };

        /// <summary>PUT /profiles/{id}/login/password: a new password; the child is logged out on its own devices.</summary>
        public async Task<ChildLoginStatus> SetChildPassword(long profileId, string password) =>
            Remember(await api.Put<ChildLoginStatus>($"/profiles/{profileId}/login/password", new ChildPasswordRequest { password = password }));

        /// <summary>POST /profiles/{id}/login/logout-all: ends every session the child started with its own login.</summary>
        public async Task<ChildLoginStatus> LogoutChildDevices(long profileId) =>
            Remember(await api.Post<ChildLoginStatus>($"/profiles/{profileId}/login/logout-all"));

        ChildLoginStatus Remember(ChildLoginStatus status)
        {
            ApplyChildLogin(auth.Current, status);
            return status;
        }

        /// <summary>The cached child shows the new state at once (the chip in the parent area).</summary>
        public static void ApplyChildLogin(AuthResponse session, ChildLoginStatus status)
        {
            var child = status == null ? null : session?.profiles?.Find(p => p.id == status.profileId);
            if (child != null) child.childLogin = new ChildLoginInfo { enabled = status.loginEnabled, passwordSet = status.passwordSet };
        }

        // ---- Who is playing ----

        /// <summary>POST /me/active-profile. profileId null = the parent area. Stores the new access token.</summary>
        public async Task<ActiveProfileResponse> Switch(long? profileId, string pin = null)
        {
            var r = await api.Post<ActiveProfileResponse>("/me/active-profile", new ActiveProfileRequest { profileId = profileId, pin = pin });
            if (!string.IsNullOrEmpty(r?.accessToken)) api.Tokens.AccessToken = r.accessToken;
            ApplySwitch(auth.Current, r);
            return r;
        }

        public Task<HeartbeatResponse> SendBeats(List<HeartbeatBeat> beats) =>
            api.Post<HeartbeatResponse>("/me/activity/heartbeat", new HeartbeatRequest { beats = beats });

        /// <summary>The session after a switch: new token, new active profile (null = parent area).</summary>
        public static void ApplySwitch(AuthResponse session, ActiveProfileResponse r)
        {
            if (session == null || r == null) return;
            session.activeProfileId = r.activeProfileId;
            if (!string.IsNullOrEmpty(r.accessToken)) session.accessToken = r.accessToken;
            AddOrReplace(session, r.profile);
        }

        public static void AddOrReplace(AuthResponse session, ProfileView profile)
        {
            if (session == null || profile == null) return;
            session.profiles ??= new List<ProfileView>();
            int i = session.profiles.FindIndex(p => p.id == profile.id);
            if (i >= 0) session.profiles[i] = profile;
            else session.profiles.Add(profile);
        }

        /// <summary>
        /// After PATCH /profiles/{id} {contentLanguage} for a child (Settings while that child was playing, phone test
        /// 5 Nov 2026): true when the server kept <paramref name="requested"/>. The cached child in the session then has it
        /// too, so "Who is playing?" and the parent area's "Content: …" chip show it at once (they rebuild on show). A
        /// response without the field (an older server) counts as saved and the cache is set from the request; a
        /// different value means it was not saved (no "saved" toast).
        /// </summary>
        public static bool ApplyChildContentLanguage(AuthResponse session, long childId, ProfileView updated, string requested)
        {
            if (updated != null && updated.id == childId && !string.IsNullOrEmpty(updated.contentLanguage)
                && updated.contentLanguage != requested) return false;
            var cached = session?.profiles?.Find(p => p.id == childId);
            if (cached == null) return updated != null;
            cached.contentLanguage = requested;
            return true;
        }

        /// <summary>The account's child profiles, in creation order.</summary>
        public static List<ProfileView> Children(AuthResponse session) =>
            session?.profiles?.Where(p => p.isChild).OrderBy(p => p.id).ToList() ?? new List<ProfileView>();
    }
}
