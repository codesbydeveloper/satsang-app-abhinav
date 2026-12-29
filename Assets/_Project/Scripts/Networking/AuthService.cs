using System;
using System.Collections.Generic;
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
    public class AuthService : IAccountApi, SatsangSpark.Core.IExploreImportApi, SatsangSpark.Core.IReferralApi,
        SatsangSpark.Core.ISparksApi, SatsangSpark.Core.IHomeApi, SatsangSpark.Core.IDressUpApi, SatsangSpark.Core.IThakorjiShangarApi,
        SatsangSpark.Core.IQuizApi, SatsangSpark.Core.IPuzzleApi, SatsangSpark.Core.ILearnProgressApi
    {
        readonly ApiClient api;
        public AuthResponse Current { get; private set; }
        public AuthService(ApiClient api) { this.api = api; api.TokensRenewed += r => Current = r; }

        public Task<AppConfig> GetConfig() => api.Get<AppConfig>("/meta/config", false);
        public async Task<AvatarList> GetAvatars() => await api.Get<AvatarList>("/avatars", false);
        public Task<UsernameCheck> CheckUsername(string name) => api.Get<UsernameCheck>("/usernames/check?username=" + Uri.EscapeDataString(name), false);

        /// <summary>GET /me: the account (with the owner's private details and the reserved sign-up bonus) and its profiles.</summary>
        public Task<MeResponse> GetMe() => api.Get<MeResponse>("/me");

        public Task<RegisterResponse> Register(RegisterRequest r) => api.Post<RegisterResponse>("/auth/register", r, false);
        /// <summary>
        /// POST /auth/verify-email. After sign-up the session is always remembered; after a login that needed verification
        /// (EMAIL_NOT_VERIFIED) <paramref name="remember"/> is that login's "Remember me".
        /// </summary>
        public Task<AuthResponse> VerifyEmail(string email, string code, bool remember = true) =>
            SignedIn(Store(api.Post<AuthResponse>("/auth/verify-email", new { email, code }, false), remember));
        public Task ResendCode(string email) => api.Post<object>("/auth/resend-code", new { email }, false);

        /// <summary>
        /// POST /auth/login. <paramref name="remember"/> = Login "Remember me": on, the session survives an app restart
        /// (refresh token in secure storage); off, it lasts only while the app runs (see <see cref="ITokenStore.Persist"/>).
        /// The password is sent once and never stored.
        /// </summary>
        public Task<AuthResponse> Login(string identifier, string password, bool remember = true) =>
            SignedIn(Store(api.Post<AuthResponse>("/auth/login", LoginBody(identifier, password), false), remember));

        /// <summary>The body of POST /auth/login: the email or username, trimmed, and the password exactly as typed.</summary>
        public static LoginRequest LoginBody(string identifier, string password) =>
            new LoginRequest { identifier = identifier?.Trim() ?? "", password = password };

        /// <summary>
        /// A fresh sign-in with the password (login, or verifying the email after registering): a parent may open the
        /// parent area once without the PIN. Not raised when a stored session is resumed.
        /// </summary>
        public event Action PasswordSignIn;

        async Task<AuthResponse> SignedIn(Task<AuthResponse> call)
        {
            var r = await call;
            if (!string.IsNullOrEmpty(r?.accessToken)) PasswordSignIn?.Invoke();
            return r;
        }
        public Task ForgotPassword(string email) => api.Post<object>("/auth/forgot-password", new { email }, false);
        public Task ResetPassword(string email, string code, string newPassword) => api.Post<object>("/auth/reset-password", new { email, code, newPassword }, false);

        /// <summary>
        /// Resume from the stored refresh token at app start. Returns null if there is none or the server rejected it
        /// (4xx). Network errors and server errors (5xx) are rethrown and keep the token, so an outage does not log the user out.
        /// </summary>
        public async Task<AuthResponse> TryResume()
        {
            if (string.IsNullOrEmpty(api.Tokens.RefreshToken)) return null;
            try { return await Store(api.Post<AuthResponse>("/auth/refresh", new { refreshToken = api.Tokens.RefreshToken }, false), api.Tokens.Persist); }
            catch (ApiException e) when (e.Status >= 400 && e.Status < 500) { api.Tokens.Clear(); return null; }
        }

        /// <summary>
        /// POST /me/profile: an independent account creates its own playable profile (username, avatar, mode, country and
        /// content language in one request). Stores the returned access token and makes the new profile the active one in <see cref="Current"/>.
        /// </summary>
        public async Task<ProfileView> CreateOwnProfile(string username, int avatarId, string mode, string country, string contentLanguage = null)
        {
            var r = await api.Post<CreateProfileResponse>("/me/profile",
                new CreateProfileRequest { username = username, avatarId = avatarId, mode = mode, country = country, contentLanguage = contentLanguage });
            if (!string.IsNullOrEmpty(r?.accessToken)) api.Tokens.AccessToken = r.accessToken;
            ApplyNewProfile(Current, r);
            return r?.profile;
        }

        /// <summary>Adds the created profile to the session and makes it active (the refresh token is unchanged).</summary>
        public static void ApplyNewProfile(AuthResponse session, CreateProfileResponse created)
        {
            if (session == null || created?.profile == null) return;
            session.profiles ??= new List<ProfileView>();
            session.profiles.RemoveAll(p => p.id == created.profile.id);
            session.profiles.Add(created.profile);
            session.activeProfileId = created.activeProfileId > 0 ? created.activeProfileId : created.profile.id;
            if (!string.IsNullOrEmpty(created.accessToken)) session.accessToken = created.accessToken;
        }

        /// <summary>POST /me/explore-import: one batch of the Explore record (see Core/ExploreImport.cs).</summary>
        public Task<SatsangSpark.Core.ExploreImportResponse> ImportExplore(SatsangSpark.Core.ExploreImportRequest request) =>
            api.Post<SatsangSpark.Core.ExploreImportResponse>("/me/explore-import", request);

        /// <summary>GET /me/referral: the account's own code, counts and the code it used (Core/Referrals.cs).</summary>
        public Task<SatsangSpark.Core.ReferralView> GetReferral() => api.Get<SatsangSpark.Core.ReferralView>("/me/referral");

        /// <summary>POST /me/referral/apply. The code is sent, never logged; deviceId is the random install id.</summary>
        public Task<SatsangSpark.Core.ReferralApplyResponse> ApplyReferral(string code, string deviceId) =>
            api.Post<SatsangSpark.Core.ReferralApplyResponse>("/me/referral/apply", new { code, deviceId });

        /// <summary>GET /profiles/{id}/sparks: balance, lifetime earned / spent, pending (Milestone 2).</summary>
        public Task<SatsangSpark.Core.SparksBalance> GetSparks(long profileId) =>
            api.Get<SatsangSpark.Core.SparksBalance>($"/profiles/{profileId}/sparks");

        /// <summary>GET /profiles/{id}/sparks/history, newest first (paged).</summary>
        public Task<SatsangSpark.Core.SparksHistoryPage> GetSparksHistory(long profileId, int page, int pageSize) =>
            api.Get<SatsangSpark.Core.SparksHistoryPage>($"/profiles/{profileId}/sparks/history?page={page}&pageSize={pageSize}");

        // ---- Home tab (Milestone 2, chunk 2.3B; backend docs/postman-home.md) ----

        /// <summary>GET /profiles/{id}/spin: available, nextAvailableAt (server time), the wheel segments.</summary>
        public Task<SatsangSpark.Core.SpinStatus> GetSpin(long profileId) =>
            api.Get<SatsangSpark.Core.SpinStatus>($"/profiles/{profileId}/spin");

        /// <summary>POST /profiles/{id}/spin { transactionId }: the server picks the segment and credits the Sparks.</summary>
        public Task<SatsangSpark.Core.SpinResult> Spin(long profileId, string transactionId) =>
            api.Post<SatsangSpark.Core.SpinResult>($"/profiles/{profileId}/spin", new { transactionId });

        public Task<SatsangSpark.Core.StreakView> GetStreak(long profileId) =>
            api.Get<SatsangSpark.Core.StreakView>($"/profiles/{profileId}/streak");

        /// <summary>POST /profiles/{id}/streak/check-in: the app is open for the playing profile (once per game day).</summary>
        public Task<SatsangSpark.Core.StreakView> CheckInStreak(long profileId) =>
            api.Post<SatsangSpark.Core.StreakView>($"/profiles/{profileId}/streak/check-in");

        public Task<SatsangSpark.Core.StreakView> ClaimStreak(long profileId, string transactionId) =>
            api.Post<SatsangSpark.Core.StreakView>($"/profiles/{profileId}/streak/claim", new { transactionId });

        /// <summary>POST /profiles/{id}/streak/milestones/{day}/seen: the celebration was shown; the answer has the next pending one.</summary>
        public Task<SatsangSpark.Core.StreakView> StreakMilestoneSeen(long profileId, int day) =>
            api.Post<SatsangSpark.Core.StreakView>($"/profiles/{profileId}/streak/milestones/{day}/seen");

        /// <summary>GET /news (public: Explore mode too).</summary>
        public Task<SatsangSpark.Core.NewsPage> GetNews(int page, int pageSize) =>
            api.Get<SatsangSpark.Core.NewsPage>($"/news?page={page}&pageSize={pageSize}", false);

        /// <summary>GET /spin/winners/today (public: usernames only, cached 60 s by the server).</summary>
        public Task<SatsangSpark.Core.SpinWinners> GetSpinWinners() =>
            api.Get<SatsangSpark.Core.SpinWinners>("/spin/winners/today", false);

        /// <summary>GET /music (public: Explore mode too): the up to 3 featured background-music tracks (chunk 2.4A).</summary>
        public Task<SatsangSpark.Core.MusicList> GetMusic() => api.Get<SatsangSpark.Core.MusicList>("/music", false);

        /// <summary>GET /learn/sanatan-pdfs (public: Explore mode too): the published Sanatan PDFs in display order.</summary>
        public Task<SatsangSpark.Core.SanatanPdfList> GetSanatanPdfs() =>
            api.Get<SatsangSpark.Core.SanatanPdfList>("/learn/sanatan-pdfs", false);

        // Sabhas (28 Dec 2026): the server filters them by the playing profile's age group and sends quizLocked for it, but
        // only when the request has the session's token (a parent session playing as a child, or a child's own login).
        // Never send these without it: the server would answer with the Explore list. Explore mode has no session, so no
        // token is sent (ApiClient.AuthorizationHeader).

        /// <summary>GET /learn/sabhas: the Sabhas for the playing profile (Explore, parent area: all), without their blocks.</summary>
        public Task<SatsangSpark.Core.SabhaListJson> GetSabhas() =>
            api.Get<SatsangSpark.Core.SabhaListJson>("/learn/sabhas");

        /// <summary>GET /learn/sabhas/{id}: one Sabha with its blocks; 404 SABHA_NOT_FOUND when it is not published or not for this age group.</summary>
        public Task<SatsangSpark.Core.SabhaDetailJson> GetSabha(long id) =>
            api.Get<SatsangSpark.Core.SabhaDetailJson>("/learn/sabhas/" + id.ToString(System.Globalization.CultureInfo.InvariantCulture));

        /// <summary>
        /// POST /learn/sabhas/{id}/progress { blockIndex }: the 0-based block now shown (null = the Sabha was only opened).
        /// Only for a session with a playing profile (never in Explore or the parent area).
        /// </summary>
        public Task<SatsangSpark.Core.SabhaProgressAnswer> ReportSabhaProgress(long id, int? blockIndex = null) =>
            api.Post<SatsangSpark.Core.SabhaProgressAnswer>("/learn/sabhas/" + id.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/progress", new { blockIndex });

        /// <summary>
        /// POST /learn/sanatan-pdfs/{id}/progress { language, page }: the page (from 1) now shown in that language's file.
        /// Only for a session with a playing profile.
        /// </summary>
        public Task<SatsangSpark.Core.PdfProgressAnswer> ReportPdfProgress(long id, string language, int page) =>
            api.Post<SatsangSpark.Core.PdfProgressAnswer>("/learn/sanatan-pdfs/" + id.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/progress", new { language, page });

        /// <summary>GET /me/learn-progress: what the playing profile opened and finished (never in Explore or the parent area).</summary>
        public Task<SatsangSpark.Core.LearnProgressAnswer> GetLearnProgress() =>
            api.Get<SatsangSpark.Core.LearnProgressAnswer>("/me/learn-progress");

        /// <summary>
        /// Whose Sabhas the server sends now: the playing profile's id, or 0 without a token (Explore) and in the parent
        /// area (all Sabhas). The copies saved on the device are kept apart by it.
        /// </summary>
        public long SabhaViewer => SabhaViewerOf(Current, api.Tokens.AccessToken);

        public static long SabhaViewerOf(AuthResponse session, string accessToken) =>
            string.IsNullOrEmpty(accessToken) ? 0 : session?.activeProfileId ?? 0;

        // ---- Dress Up (Milestone 2, chunk 2.5B; backend docs/postman-dressup.md) ----

        /// <summary>GET /dressup/idols (public: the catalogue is not personal).</summary>
        public Task<SatsangSpark.Core.DressUpCatalog> GetDressUpCatalog() =>
            api.Get<SatsangSpark.Core.DressUpCatalog>("/dressup/idols", false);

        /// <summary>GET /profiles/{id}/dressup: owned items (free ones included), saved Shangars, the balance.</summary>
        public Task<SatsangSpark.Core.DressUpState> GetDressUp(long profileId) =>
            api.Get<SatsangSpark.Core.DressUpState>($"/profiles/{profileId}/dressup");

        /// <summary>POST /profiles/{id}/dressup/items/{itemId}/buy { transactionId }: idempotent on the id.</summary>
        public Task<SatsangSpark.Core.DressUpBuyResult> BuyDressUpItem(long profileId, long itemId, string transactionId) =>
            api.Post<SatsangSpark.Core.DressUpBuyResult>($"/profiles/{profileId}/dressup/items/{itemId}/buy", new { transactionId });

        public Task<SatsangSpark.Core.ShangarResponse> SaveShangar(long profileId, SatsangSpark.Core.ShangarRequest request) =>
            api.Post<SatsangSpark.Core.ShangarResponse>($"/profiles/{profileId}/dressup/shangars", request);

        public Task<SatsangSpark.Core.ShangarDeleted> DeleteShangar(long profileId, long shangarId) =>
            api.Delete<SatsangSpark.Core.ShangarDeleted>($"/profiles/{profileId}/dressup/shangars/{shangarId}");

        // ---- Thakorji Shangar on the server (part 3; backend docs/postman-shangar.md): items by catalog key only ----

        /// <summary>GET /profiles/{id}/dressup/thakorji-shangar: categories (locks), items with price, active, owned.</summary>
        public Task<SatsangSpark.Core.ThakorjiShangarState> GetThakorjiShangar(long profileId) =>
            api.Get<SatsangSpark.Core.ThakorjiShangarState>($"/profiles/{profileId}/dressup/thakorji-shangar");

        /// <summary>POST …/thakorji-shangar/buy { catalogKey, transactionId } (only the profile playing here).</summary>
        public Task<SatsangSpark.Core.ThakorjiShangarBuyResult> BuyThakorjiShangarItem(long profileId, string catalogKey, string transactionId) =>
            api.Post<SatsangSpark.Core.ThakorjiShangarBuyResult>($"/profiles/{profileId}/dressup/thakorji-shangar/buy", new { catalogKey, transactionId });

        /// <summary>GET …/thakorji-shangar/looks (newest first).</summary>
        public Task<SatsangSpark.Core.ThakorjiLookList> GetThakorjiLooks(long profileId) =>
            api.Get<SatsangSpark.Core.ThakorjiLookList>($"/profiles/{profileId}/dressup/thakorji-shangar/looks");

        /// <summary>POST …/thakorji-shangar/looks { name, catalogKeys }.</summary>
        public Task<SatsangSpark.Core.ThakorjiLookResponse> SaveThakorjiLook(long profileId, SatsangSpark.Core.ThakorjiLookRequest request) =>
            api.Post<SatsangSpark.Core.ThakorjiLookResponse>($"/profiles/{profileId}/dressup/thakorji-shangar/looks", request);

        /// <summary>DELETE …/thakorji-shangar/looks/{lookId}.</summary>
        public Task<SatsangSpark.Core.ThakorjiLookDeleted> DeleteThakorjiLook(long profileId, long lookId) =>
            api.Delete<SatsangSpark.Core.ThakorjiLookDeleted>($"/profiles/{profileId}/dressup/thakorji-shangar/looks/{lookId}");

        // ---- Quizzes (Milestone 3, backend chunk 3.2): always for the session's active profile ----

        /// <summary>GET /quizzes[?mode=]. Explore mode (<paramref name="signedIn"/> false) sends no token.</summary>
        public Task<SatsangSpark.Core.QuizList> GetQuizzes(string mode, bool signedIn) =>
            api.Get<SatsangSpark.Core.QuizList>(string.IsNullOrEmpty(mode) ? "/quizzes" : "/quizzes?mode=" + Uri.EscapeDataString(mode), signedIn);

        /// <summary>POST /quizzes/{groupId}/start: the questions without answers; valid for 30 minutes.</summary>
        public Task<SatsangSpark.Core.QuizSession> StartQuiz(long groupId) =>
            api.Post<SatsangSpark.Core.QuizSession>($"/quizzes/{groupId}/start");

        /// <summary>POST /quiz-sessions/{id}/submit: graded by the server, once per session.</summary>
        public Task<SatsangSpark.Core.QuizResult> SubmitQuiz(string sessionId, SatsangSpark.Core.QuizSubmitRequest request) =>
            api.Post<SatsangSpark.Core.QuizResult>("/quiz-sessions/" + Uri.EscapeDataString(sessionId) + "/submit", request);

        /// <summary>GET /me/missed-questions: the playing profile's missed questions (total = how many).</summary>
        public Task<SatsangSpark.Core.MissedQuestionList> GetMissedQuestions(int page, int pageSize) =>
            api.Get<SatsangSpark.Core.MissedQuestionList>($"/me/missed-questions?page={page}&pageSize={pageSize}");

        /// <summary>POST /me/missed-questions/practice/start: missed questions WITHOUT answers, submitted like a quiz (no Sparks).</summary>
        public Task<SatsangSpark.Core.QuizSession> StartPractice() =>
            api.Post<SatsangSpark.Core.QuizSession>("/me/missed-questions/practice/start");

        // ---- Puzzles (Milestone 3, contract 6.6): always for the session's active profile ----

        /// <summary>GET /puzzles: the playing profile's age group, grouped by type, and today's Featured puzzle.</summary>
        public Task<SatsangSpark.Core.PuzzleHub> GetPuzzles() => api.Get<SatsangSpark.Core.PuzzleHub>("/puzzles");

        /// <summary>POST /puzzles/{id}/start (no body): a new 30-minute session with the words in the content language.</summary>
        public Task<SatsangSpark.Core.PuzzleSession> StartPuzzle(long puzzleId) =>
            api.Post<SatsangSpark.Core.PuzzleSession>($"/puzzles/{puzzleId}/start");

        /// <summary>POST /puzzle-sessions/{id}/complete: checked and paid by the server, once per session.</summary>
        public Task<SatsangSpark.Core.PuzzleResult> CompletePuzzle(string sessionId, SatsangSpark.Core.PuzzleCompleteRequest request) =>
            api.Post<SatsangSpark.Core.PuzzleResult>("/puzzle-sessions/" + Uri.EscapeDataString(sessionId) + "/complete", request);

        /// <summary>POST /puzzle-sessions/{id}/tap { x, y }: Guess the Difference, checked by the server (it knows where).</summary>
        public Task<SatsangSpark.Core.DifferenceTapResult> TapDifference(string sessionId, SatsangSpark.Core.DifferenceTapRequest request) =>
            api.Post<SatsangSpark.Core.DifferenceTapResult>("/puzzle-sessions/" + Uri.EscapeDataString(sessionId) + "/tap", request);

        /// <summary>POST /puzzle-sessions/{id}/hint (no body): the area of one difference not found yet.</summary>
        public Task<SatsangSpark.Core.DifferenceHint> HintDifference(string sessionId) =>
            api.Post<SatsangSpark.Core.DifferenceHint>("/puzzle-sessions/" + Uri.EscapeDataString(sessionId) + "/hint");

        public Task<SatsangSpark.Core.FeedbackResponse> SendFeedback(SatsangSpark.Core.FeedbackRequest request) =>
            api.Post<SatsangSpark.Core.FeedbackResponse>("/feedback", request);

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

        /// <summary>
        /// PUT /profiles/{id}/student-status (Loyadham Online Classes, 21 Nov 2026): the profile's answer → its new
        /// status. Keeps <see cref="Current"/> in step. 409 STUDENT_STATUS_LOCKED once verified / confirmed.
        /// </summary>
        public async Task<ProfileView> SetStudentStatus(long profileId, StudentStatusRequest request)
        {
            var updated = (await api.Put<ProfileResponse>($"/profiles/{profileId}/student-status", request))?.profile;
            Replace(updated);
            return updated;
        }

        /// <summary>GET /me again (e.g. after 409 STUDENT_STATUS_LOCKED): the cached profiles take the server's values.</summary>
        public async Task<MeResponse> RefreshProfiles()
        {
            var me = await GetMe();
            if (me?.profiles != null) foreach (var p in me.profiles) Replace(p);
            return me;
        }

        void Replace(ProfileView updated)
        {
            var list = Current?.profiles;
            if (updated == null || list == null) return;
            int i = list.FindIndex(p => p.id == updated.id);
            if (i >= 0) list[i] = updated;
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
            ForgetSession();
        }

        /// <summary>
        /// POST /me/password (contract 3.5): every other device is logged out; this one stays logged in with the new
        /// access token (its refresh token stays valid). Passwords are sent, never kept or logged.
        /// </summary>
        public async Task ChangePassword(string currentPassword, string newPassword)
        {
            var r = await api.Post<ChangePasswordResponse>("/me/password", new { currentPassword, newPassword });
            if (string.IsNullOrEmpty(r?.accessToken)) return;
            api.Tokens.AccessToken = r.accessToken;
            if (Current != null) Current.accessToken = r.accessToken;
        }

        /// <summary>
        /// DELETE /me (contract 3.4): deletes the account at once, with every profile and all their data, and ends every
        /// session. The caller then clears this device (AppServices.ForgetAccountOnDevice).
        /// </summary>
        public Task<DeleteAccountResponse> DeleteAccount(string password) =>
            api.Delete<DeleteAccountResponse>("/me", new { password, confirm = true });

        /// <summary>Raised when the session is forgotten (log out, account deleted): other device data of it is cleared too.</summary>
        public event Action SessionForgotten;

        /// <summary>Forgets the session on this device: tokens (secure storage) and the cached account (no server call).</summary>
        public void ForgetSession()
        {
            api.Tokens.Clear();
            api.Tokens.Persist = true;   // the next sign-in chooses again
            Current = null;
            SessionForgotten?.Invoke();
        }

        async Task<AuthResponse> Store(Task<AuthResponse> call, bool remember)
        {
            var r = await call;
            api.Tokens.Persist = remember;   // before the token is set: "Remember me" off never writes it to storage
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
