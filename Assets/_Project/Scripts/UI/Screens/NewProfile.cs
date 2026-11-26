using System;
using System.Threading.Tasks;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// An independent account's own profile: POST /me/profile and what follows — the Explore import (signed up from
    /// Explore), "Congratulations, {first name}!" once per profile, then Home. Used by the Path screen after Profile
    /// setup, and by Profile setup's last step when signed up from Explore (no Avatar step, no Path screen).
    /// </summary>
    public sealed class NewProfile
    {
        const int CelebrateMs = 900;

        readonly AppServices app;
        readonly ProfileSetupScreen setup;
        readonly AppScreen owner;

        public NewProfile(AppServices app, ProfileSetupScreen setup, AppScreen owner)
        {
            this.app = app;
            this.setup = setup;
            this.owner = owner;
        }

        /// <summary>Creates the profile from Profile setup's answers and <paramref name="mode"/>; then imports Explore.</summary>
        public async Task<ProfileView> Create(string mode)
        {
            var profile = await app.Auth.CreateOwnProfile(setup.Username, setup.AvatarId, mode, setup.Country, setup.ContentLanguage);
            await AfterCreated();
            return profile;
        }

        /// <summary>
        /// The profile exists: from Explore, the Explore record goes into it (POST /me/explore-import). The record is
        /// deleted only after that succeeded; otherwise it stays and is retried on the next launch. Never throws.
        /// </summary>
        async Task AfterCreated()
        {
            if (setup.Handover == null) return;
            app.FinishExploreHandover();
            try { await app.ImportExplore(null); }
            catch (Exception e) { Debug.LogException(e); }
            _ = app.RefreshSparks();   // Explore Sparks were credited to the new profile
        }

        /// <summary>
        /// After the short celebration: "Congratulations, {first name}!" (once per profile), then Home. GET /me (the first
        /// name and the reserved sign-up bonus, shown as "+100 Sparks") runs meanwhile; without an answer in time, the
        /// username and no Sparks line.
        /// </summary>
        public async void Congratulate(ProfileView profile)
        {
            var me = Me();
            await Wait(AnimationConfig.ReduceMotion ? 200 : CelebrateMs);
            if (owner.IsDestroyed) return;
            if (profile == null || !app.Congratulations.TryClaim(profile.id))
            {
                app.ShowSignedInStart();
                return;
            }
            await Task.WhenAny(me, Task.Delay(Congratulations.FirstNameWaitMs));
            var known = me.IsCompleted ? me.Result : null;
            var name = Congratulations.NameFor(known?.account?.firstName, profile.username ?? setup.Username);
            app.Screens.ResetTo(new CongratulationsScreen(name, app.ShowSignedInStart, sparks: Congratulations.SparksForOwnProfile(known?.account?.signupBonus)));
        }

        async Task<MeResponse> Me()
        {
            try { return await app.Auth.GetMe(); }
            catch (Exception) { return null; }   // offline / server: the username is shown instead, no Sparks line
        }

        Task Wait(int ms)
        {
            var elapsed = new TaskCompletionSource<bool>();
            owner.Root.schedule.Execute(() => elapsed.TrySetResult(true)).ExecuteLater(ms);
            return elapsed.Task;
        }

        /// <summary>POST /me/profile failed. <paramref name="leaveOwner"/> closes the owner screen when the username step
        /// has to be shown again (the Path screen; null when the owner is Profile setup itself).</summary>
        public async void Failed(ApiException e, Action leaveOwner)
        {
            switch (ProfileCreateErrors.Classify(e))
            {
                case ProfileCreateOutcome.Username:
                    // Taken a moment ago, blocked word …: back to the username step with the message.
                    setup.ShowUsernameError(ProfileCreateErrors.UsernameStateOf(e) ?? UsernameState.Invalid, ProfileCreateErrors.UsernameKey(e));
                    leaveOwner?.Invoke();
                    break;
                case ProfileCreateOutcome.ProfileExists:
                    // Created already (another device, or an earlier try whose answer was lost): load it and go on.
                    AuthResponse session;
                    try
                    {
                        using (app.Shell.Loading()) session = await app.Auth.TryResume();
                    }
                    catch (ApiException)
                    {
                        app.Shell.Toast(Loc.Get("profile_setup.offline"));   // network / server: try again
                        break;
                    }
                    if (session != null)
                    {
                        await AfterCreated();
                        app.ShowSignedInStart();
                    }
                    else
                    {
                        app.Screens.ResetTo(new WelcomeScreen());   // the session had ended
                        app.Shell.Toast(Loc.Get("session.expired"));
                    }
                    break;
                case ProfileCreateOutcome.ParentRequired:
                    // The server's age check (e.g. the consent age changed): same friendly screen as at sign-up.
                    try { await app.Auth.Logout(); } catch (Exception ex) { Debug.LogException(ex); }
                    app.AgeGateBlocked = true;
                    app.Screens.ResetTo(new AgeGateScreen());
                    break;
                case ProfileCreateOutcome.Network:
                    app.Shell.Toast(Loc.Get("profile_setup.offline"));   // choices are kept: tap Continue again
                    break;
                default:
                    app.Shell.Toast(Loc.Get(AuthErrors.MessageKey(e)));
                    break;
            }
        }
    }
}
