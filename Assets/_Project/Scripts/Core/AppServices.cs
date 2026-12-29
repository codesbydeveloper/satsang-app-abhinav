using System;
using SatsangSpark.Networking;
using SatsangSpark.UI;
using SatsangSpark.UI.Screens;

namespace SatsangSpark.Core
{
    /// <summary>The app-wide services, created once by AppBootstrap and handed to every screen.</summary>
    public sealed class AppServices
    {
        public ApiClient Api { get; }
        public AuthService Auth { get; }
        public AppShell Shell { get; }
        public ScreenManager Screens { get; internal set; }

        /// <summary>Language and mode (Sanatan / Satsang): read and change them only through this.</summary>
        public UserSettings Settings { get; }

        /// <summary>/meta/config from start-up (minimum version, consent age …); null if the server was not reached.</summary>
        public AppConfig Config { get; internal set; }

        /// <summary>The regional consent age for independent accounts (server setting; 13 if unknown).</summary>
        public int ConsentAge => Config != null && Config.parentalConsentAge > 0 ? Config.parentalConsentAge : AgeGate.DefaultConsentAge;

        /// <summary>
        /// Set when the age gate sent someone to a parent account. Lasts until the app is closed (memory only, nothing
        /// stored): "Independent" then leads straight back to the "ask a parent" screen, so the date cannot be changed.
        /// </summary>
        public bool AgeGateBlocked { get; set; }

        /// <summary>Runs the start-up flow again (config, version check, resume) from the splash screen.</summary>
        public Action Restart { get; }

        /// <summary>Store page for the "Please update" button; null when not known yet (iOS before App Store Connect).</summary>
        public string StoreUrl { get; }

        /// <summary>Parent PIN, child profiles, who is playing, daily time (Part 7).</summary>
        public ParentService Parent { get; }

        /// <summary>The parent area's lock: open after a password login or the PIN; 5 min idle / background locks it.</summary>
        public ParentAreaLock ParentLock { get; } = new ParentAreaLock();

        /// <summary>"Congratulations" once per new profile (after Profile setup, or a parent's first child).</summary>
        public Congratulations Congratulations { get; } = new Congratulations();

        /// <summary>The Explore profile (startup flow): someone trying the app without an account, on this device only.</summary>
        public ExploreStore Explore { get; internal set; }

        /// <summary>
        /// Explore data moving into the new account (an independent sign-up from Explore) while Profile setup runs.
        /// The local Explore record stays until POST /me/explore-import succeeded (<see cref="ImportExplore"/>).
        /// </summary>
        public ExploreHandover PendingExploreHandover { get; private set; }

        /// <summary>
        /// The username chosen on Sign Up step 2 (Create Your Account; live-checked there), used when step 4 creates the
        /// profile. Memory only: after a restart, step 4 asks for it again. Cleared once the profile exists, at log out,
        /// and when a different account signs in (it belongs to the email it was registered with).
        /// </summary>
        public string PendingUsername { get; set; }

        string pendingUsernameEmail;

        /// <summary>Step 2 registered <paramref name="email"/>: keep its username until that account creates its profile.</summary>
        public void RememberSignupUsername(string email, string username)
        {
            pendingUsernameEmail = email;
            PendingUsername = username;
        }

        /// <summary>A sign-in: the pending username stays only for the account it was chosen for.</summary>
        public static bool KeepsPendingUsername(string pendingEmail, string signedInEmail) =>
            !string.IsNullOrEmpty(pendingEmail) && string.Equals(pendingEmail.Trim(), signedInEmail?.Trim(), StringComparison.OrdinalIgnoreCase);

        /// <summary>The profile exists now (or setup was left): the hand-over in memory is done.</summary>
        public void FinishExploreHandover() => PendingExploreHandover = null;

        /// <summary>
        /// Profile setup opened again after a restart (the hand-over in memory was lost): take it from the Explore record
        /// that is still on the device (independent accounts without a profile only).
        /// </summary>
        public ExploreHandover ExploreHandoverForSetup()
        {
            if (PendingExploreHandover == null && Explore != null && Explore.Exists
                && Auth.Current?.account?.accountType == "adult" && Settings.NeedsProfileSetup)
                PendingExploreHandover = Explore.Prepare();
            return PendingExploreHandover;
        }

        /// <summary>
        /// Uploads the Explore record into the new profile: <paramref name="childProfileId"/> for a parent's child, null for
        /// an independent account's own profile. The target is stored first; the record is deleted only after the
        /// server took everything, otherwise it is retried on the next launch (<see cref="RetryExploreImport"/>).
        /// </summary>
        public async System.Threading.Tasks.Task<ExploreImportResult> ImportExplore(long? childProfileId)
        {
            var accountId = Auth.Current?.account?.id;
            if (Explore == null || !Explore.Exists || accountId == null) return ExploreImportResult.Retry;
            Explore.MarkImport(accountId.Value, childProfileId);
            return await ExploreImporter.Run(Auth, Explore);
        }

        /// <summary>At start-up (signed in): an Explore import that failed earlier for this account is sent again.</summary>
        public async void RetryExploreImport()
        {
            var p = Explore?.Current;
            if (!ExploreImporter.IsPendingFor(p, Auth.Current?.account?.id)) return;
            if (p.importProfileId == null && Settings.NeedsProfileSetup) return;   // the profile is not created yet
            try { await ExploreImporter.Run(Auth, Explore); }
            catch (Exception e) { UnityEngine.Debug.LogException(e); }
        }

        /// <summary>This installation's random id (secure storage), sent only with a referral code (Core/Referrals.cs).</summary>
        public string InstallId { get; internal set; }

        /// <summary>Daily time of the active child profile (beats queued on the device, sent by AppBootstrap).</summary>
        public ActivityTracker Activity { get; internal set; }

        /// <summary>Login "Remember me": the switch, the remembered email and "open Login at the next start".</summary>
        public LoginMemory LoginMemory { get; internal set; }

        /// <summary>The one-time "verified student / interest confirmed" card on Home (per profile, this device).</summary>
        public StudentCelebration StudentCelebration { get; internal set; }

        // ---- Sparks (Milestone 2, chunk 2.2A) ----

        /// <summary>Balance and history of the playable profiles (cached on the device, the server is authoritative).</summary>
        public SparksService Sparks { get; internal set; }

        /// <summary>
        /// Fresh balance of the playing profile: when Home opens, when the app returns to the foreground and after any
        /// reward (referral, Explore import, a student result). Never throws; nothing while no profile plays.
        /// </summary>
        public System.Threading.Tasks.Task<SparksBalance> RefreshSparks()
        {
            var id = Settings.ActiveProfile?.id ?? 0;
            if (Sparks == null || Auth?.Current == null || id <= 0) return System.Threading.Tasks.Task.FromResult<SparksBalance>(null);
            return Sparks.Refresh(id);
        }

        // ---- Home tab (Milestone 2, chunk 2.3B) ----

        /// <summary>Daily Spin, Streak Bonus, News and Feedback (cached on the device, the server decides).</summary>
        public HomeService Home { get; internal set; }

        /// <summary>
        /// The app is open for the playing profile: counts today for its Streak Bonus (Home shown, app back in the
        /// foreground with <paramref name="force"/>). Nothing in the parent area, logged out or in Explore. Never throws.
        /// </summary>
        public System.Threading.Tasks.Task<StreakView> CheckInStreak(bool force = false)
        {
            var id = Settings.ActiveProfile?.id ?? 0;
            if (Home == null || Auth?.Current == null || id <= 0) return System.Threading.Tasks.Task.FromResult<StreakView>(null);
            return Home.CheckIn(id, force);
        }

        // ---- Audio & background music (Milestone 2, chunk 2.4B) ----

        /// <summary>The music + sound-effects player (switches and track per device). Null only before start-up finished.</summary>
        public AudioManager Audio { get; internal set; }

        /// <summary>GET /music, saved on the device for offline (the player and the Music screen read it).</summary>
        public MusicService Music { get; internal set; }

        /// <summary>A short sound (button tap, spin, reward); nothing when sound effects are off or the phone is on silent.</summary>
        public void PlaySound(SoundEffect effect) => Audio?.PlayEffect(effect);

        // ---- Dress Up (Milestone 2, chunk 2.5B) ----

        /// <summary>The catalogue (public, saved on the device), owned items and saved Shangars per profile, buying and saving.</summary>
        public DressUpService DressUp { get; internal set; }

        /// <summary>Thakorji Shangar on the server (part 3): catalogue with prices / owned / locks, buying, saved looks.</summary>
        public ThakorjiShangarService ThakorjiShangar { get; internal set; }

        /// <summary>The Dress Up pictures cached on this device by id + version (offline), and their textures while open.</summary>
        public DressUpImages DressUpImages { get; internal set; }

        // ---- Quizzes (Milestone 3) ----

        /// <summary>The quiz list, start and submit (the server picks the questions, grades and pays the Sparks).</summary>
        public QuizService Quizzes { get; internal set; }

        /// <summary>The questions' pictures (the device's temporary cache; textures only while a quiz is open).</summary>
        public DressUpImages QuizImages { get; internal set; }

        /// <summary>The Puzzles hub, start and complete (Word Search; the server checks the finish and pays the Sparks).</summary>
        public PuzzleService Puzzles { get; internal set; }

        // ---- Learn tab (Milestone 3, part 1: Sanatan PDFs) ----

        /// <summary>GET /learn/sanatan-pdfs, the downloaded PDFs (cached by id + version) and the last page read per PDF.</summary>
        public LearnService Learn { get; internal set; }

        /// <summary>The PDFs' cover pictures (persistent cache, by id + version).</summary>
        public DressUpImages LearnCovers { get; internal set; }

        /// <summary>
        /// The Sabhas (Learn part 2): from the server (<see cref="ServerSabhaSource"/>), the last list and opened Sabhas saved
        /// on the device; opened / finished per profile on this device. The pictures use <see cref="LearnCovers"/>.
        /// </summary>
        public SabhaService Sabhas { get; internal set; }

        /// <summary>Reading progress on the server (Learn part 3): reports, the offline queue, the cards' states.</summary>
        public LearnProgressService LearnProgress { get; internal set; }

        // ---- Fresh profile data (client, 21 Nov 2026: an admin's student result must never look stale) ----

        /// <summary>Raised after GET /me refreshed the cached profiles (student status, reserved Sparks …).</summary>
        public event Action ProfilesRefreshed;

        /// <summary>The last GET /me answer (account incl. the sign-up bonus); null until the first refresh.</summary>
        public MeResponse LastMe { get; private set; }

        System.Threading.Tasks.Task<MeResponse> refreshing;

        /// <summary>
        /// GET /me → the cached profiles take the server's values, then <see cref="ProfilesRefreshed"/>. Called when Home,
        /// Who is playing?, the parent area, Settings and Edit child are shown, and when the app returns to the foreground.
        /// Calls made while one runs share it. Offline / errors: null, the cached values stay (nothing is thrown).
        /// </summary>
        public System.Threading.Tasks.Task<MeResponse> RefreshProfiles()
        {
            if (Auth?.Current == null) return System.Threading.Tasks.Task.FromResult<MeResponse>(null);
            if (refreshing != null) return refreshing;
            var run = DoRefreshProfiles();
            if (!run.IsCompleted) refreshing = run;   // a run that finished at once is never kept as "running"
            return run;
        }

        async System.Threading.Tasks.Task<MeResponse> DoRefreshProfiles()
        {
            try
            {
                var me = await Auth.RefreshProfiles();
                LastMe = me ?? LastMe;
                Sparks?.TakeFrom(me?.profiles);   // profile responses carry sparksBalance (Milestone 2)
                ProfilesRefreshed?.Invoke();
                return me;
            }
            catch (ApiException) { return null; }   // offline / expired: the cached values stay
            catch (Exception e)
            {
                UnityEngine.Debug.LogException(e);
                return null;
            }
            finally { refreshing = null; }
        }

        public AppServices(ApiClient api, AuthService auth, AppShell shell, UserSettings settings, Action restart, string storeUrl)
        {
            Api = api;
            Auth = auth;
            Shell = shell;
            Settings = settings;
            Restart = restart;
            StoreUrl = storeUrl;
            Parent = new ParentService(api, auth);
            auth.PasswordSignIn += () =>
            {
                if (Settings.IsChildSession)
                {
                    ParentLock.Lock();                // a child's own login never opens anything of the parent
                    Settings.ApplyActiveLanguage();   // the child's app language, as after "Who is playing?"
                }
                else ParentLock.Unlock(DateTime.UtcNow);   // the first pick after login needs no PIN
            };
            auth.PasswordSignIn += () =>
            {
                if (!KeepsPendingUsername(pendingUsernameEmail, Auth.Current?.account?.email)) PendingUsername = null;
            };
            // Login or sign-up on this device: the Explore record is kept only when it goes into the new profile
            // (or is waiting to be imported); a login to an existing account deletes it (ExploreHandoverFlow.AfterSignIn).
            auth.PasswordSignIn += () => PendingExploreHandover = ExploreHandoverFlow.AfterSignIn(Explore,
                Auth.Current?.account?.id, Auth.Current?.account?.accountType == "adult", Settings.NeedsProfileSetup,
                ParentService.Children(Auth.Current).Count == 0);
            // "Remember me" of this sign-in is the token store's Persist (set before PasswordSignIn is raised).
            auth.PasswordSignIn += () => LoginMemory?.SignedIn(Auth.Current?.account?.email, Api.Tokens.Persist);
            auth.SessionForgotten += () =>
            {
                LoginMemory?.SignedOut();   // log out: the next start opens Welcome (tokens are cleared by ForgetSession)
                LastMe = null;              // the old account's GET /me never shows for the next one
                Sparks?.Clear();            // no cached balance of the old account stays on the device
                Home?.Clear();              // nor its spin, streak or pending reward ids
                DressUp?.Clear();           // nor its owned items, saved looks or the looks being dressed
                ThakorjiShangar?.Clear();   // nor its Thakorji Shangar catalogue or saved looks
                LearnProgress?.Clear();     // nor its reading progress or reports not sent yet
                PendingUsername = null;   // log out / deleted: a sign-up's username never moves to another account
                Activity?.Clear();   // log out / deleted: no queued daily time stays behind
                PendingExploreHandover = null;   // a kept Explore record stays (import retried at the next sign-in)
            };
        }

        /// <summary>
        /// Who is playing on this device: switches on the server (PIN when needed) and opens that profile's start
        /// (child: Home; null: the parent area) in that profile's app language (the parent area keeps the last one used). Daily time of the profile being left is sent first.
        /// </summary>
        public async System.Threading.Tasks.Task SwitchTo(long? profileId, string pin = null)
        {
            if (Activity != null)
            {
                try { await Activity.Flush(DateTime.UtcNow, Settings.ActiveChildId); }
                catch (Exception e) { UnityEngine.Debug.LogException(e); }
            }
            if (LearnProgress != null) await LearnProgress.BeginSwitch();   // its reading progress too, then nothing until the switch is done
            try { await Parent.Switch(profileId, pin); }
            finally { LearnProgress?.EndSwitch(); }
            if (profileId == null) ParentLock.Unlock(DateTime.UtcNow);
            else ParentLock.Lock();
            Settings.ApplyActiveLanguage();   // a profile: its own app language; the parent area: the last one used
            if (profileId == null) _ = Settings.SyncLanguage();   // languages chosen for a child while it played can be sent now
        }

        /// <summary>
        /// The server answered CHILD_SESSION_FORBIDDEN (28 Dec 2026): a friendly message, and back from
        /// <paramref name="screen"/> (the one that was open when the answer came). Home, the root, stays; a screen the user
        /// already left is not popped again.
        /// </summary>
        public void LeaveForbidden(AppScreen screen)
        {
            Shell?.Toast(SatsangSpark.Localization.Loc.Get(ChildSession.ForbiddenKey));
            Screens.PopWithoutAsking(screen);   // nothing on the root or when another screen is on top
        }

        /// <summary>
        /// After the account was deleted (or found already deleted): nothing of it stays on this device — tokens, the
        /// cached account and profiles, queued daily time and unsent choices. The parent area locks. Call it once the
        /// farewell screen is showing: locking raises ParentLock.Locked, which would otherwise reset an open parent-area
        /// screen to "Who is playing?" for an account that no longer exists.
        /// </summary>
        public void ForgetAccountOnDevice()
        {
            if (ExploreImporter.IsPendingFor(Explore?.Current, Auth.Current?.account?.id)) Explore.Clear();   // it was this account's
            Settings.ForgetAccount();          // needs the profile list: before the session is forgotten
            Activity?.Clear();
            LoginMemory?.ForgetAccount();      // the remembered email of a deleted account
            Auth.ForgetSession();
            ParentLock.Lock();
        }

        /// <summary>Opens the first screen for a start route as the new root (no Back to the splash).</summary>
        public void ShowStart(StartScreen start, BootResult boot = default)
        {
            AppScreen screen;
            switch (start)
            {
                case StartScreen.UpdateRequired: screen = new UpdateRequiredScreen(UnityEngine.Application.version, boot.Config?.minAppVersion); break;
                case StartScreen.Language: screen = new LanguageScreen(firstLaunch: true); break;
                case StartScreen.Welcome: screen = new WelcomeScreen(); break;
                case StartScreen.Login:   // the last sign-in had "Remember me" off: Login, with Welcome behind it (Back)
                    Screens.ResetTo(new WelcomeScreen());
                    Screens.Push(new LoginScreen());
                    return;
                case StartScreen.ProfileSetup: screen = new ProfileSetupScreen(); break;
                case StartScreen.ParentHome: screen = new ParentHomeScreen(); break;
                case StartScreen.Mode: screen = new ModeScreen(onboarding: true); break;
                case StartScreen.Home: screen = new HomeScreen(); break;
                case StartScreen.ExploreHome: screen = new ExploreHomeScreen(); break;
                default: screen = new OfflineScreen(); break;
            }
            Screens.ResetTo(screen);
        }

        /// <summary>After login, email verification or registration: Profile setup → Mode → Home (see StartRoute).</summary>
        public void ShowSignedInStart() => ShowStart(StartRoute.SignedIn(Settings.NeedsProfileSetup, Settings.NeedsMode, Settings.IsInParentArea));
    }
}
