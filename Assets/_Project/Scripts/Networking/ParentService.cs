using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SatsangSpark.Networking
{
    /// <summary>
    /// Part 7 calls: Parent PIN, child profiles, who is playing, daily time. Screens call this, never ApiClient.
    /// Every call that changes the session (switch, add, edit) keeps <see cref="AuthService.Current"/> in step.
    /// PINs and dates of birth are sent, never stored or logged.
    /// </summary>
    public class ParentService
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

        /// <summary>The account's child profiles, in creation order.</summary>
        public static List<ProfileView> Children(AuthResponse session) =>
            session?.profiles?.Where(p => p.isChild).OrderBy(p => p.id).ToList() ?? new List<ProfileView>();
    }
}
