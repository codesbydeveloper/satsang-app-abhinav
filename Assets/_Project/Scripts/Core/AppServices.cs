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
        /// Explore data moving into the new account (an independent sign-up from Explore), kept in memory only until
        /// Profile setup has created the profile. The local Explore profile itself is deleted at sign-in.
        /// </summary>
        public ExploreHandover PendingExploreHandover { get; private set; }

        /// <summary>The profile exists now (or setup was left): the hand-over is done.</summary>
        public void FinishExploreHandover() => PendingExploreHandover = null;

        /// <summary>Daily time of the active child profile (beats queued on the device, sent by AppBootstrap).</summary>
        public ActivityTracker Activity { get; internal set; }

        public AppServices(ApiClient api, AuthService auth, AppShell shell, UserSettings settings, Action restart, string storeUrl)
        {
            Api = api;
            Auth = auth;
            Shell = shell;
            Settings = settings;
            Restart = restart;
            StoreUrl = storeUrl;
            Parent = new ParentService(api, auth);
            auth.PasswordSignIn += () => ParentLock.Unlock(DateTime.UtcNow);   // the first pick after login needs no PIN
            // Login or sign-up on this device: never fall back to an old Explore profile (hand-over kept in memory).
            auth.PasswordSignIn += () => PendingExploreHandover = ExploreHandoverFlow.AfterSignIn(Explore,
                Auth.Current?.account?.accountType == "adult", Settings.NeedsProfileSetup);
            auth.SessionForgotten += () =>
            {
                Activity?.Clear();   // log out / deleted: no queued daily time stays behind
                PendingExploreHandover = null;
                if (Explore != null && Explore.Exists) Explore.Clear();   // a leftover from an older build: Welcome, not Explore Home
            };
        }

        /// <summary>
        /// Who is playing on this device: switches on the server (PIN when needed) and opens that profile's start
        /// (child: Home; null: the parent area) in that profile's language. Daily time of the profile being left is sent first.
        /// </summary>
        public async System.Threading.Tasks.Task SwitchTo(long? profileId, string pin = null)
        {
            if (Activity != null)
            {
                try { await Activity.Flush(DateTime.UtcNow, Settings.ActiveChildId); }
                catch (Exception e) { UnityEngine.Debug.LogException(e); }
            }
            await Parent.Switch(profileId, pin);
            if (profileId == null) ParentLock.Unlock(DateTime.UtcNow);
            else ParentLock.Lock();
            Settings.ApplyLanguageOf(profileId == null ? Auth.Current?.account?.language : Settings.ActiveProfile?.language);
        }

        /// <summary>
        /// After the account was deleted (or found already deleted): nothing of it stays on this device — tokens, the
        /// cached account and profiles, queued daily time and unsent choices. The parent area locks. Call it once the
        /// farewell screen is showing: locking raises ParentLock.Locked, which would otherwise reset an open parent-area
        /// screen to "Who is playing?" for an account that no longer exists.
        /// </summary>
        public void ForgetAccountOnDevice()
        {
            Settings.ForgetAccount();          // needs the profile list: before the session is forgotten
            Activity?.Clear();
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
