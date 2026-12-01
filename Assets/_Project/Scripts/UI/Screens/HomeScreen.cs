using System;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// The Home tab (Milestone 2, chunk 2.3B; contract 6.7) on the client's festive background. The top bar shows the
    /// active profile (avatar, username, age group from the server, chosen path) and its Sparks balance chip (tap → My
    /// Sparks), plus the Settings gear (a parent's child gets the Parent PIN first) and, for a parent's child, "Switch
    /// player". Sections: Daily Spark Spin (→ the wheel; ready or a countdown in server time), Streak Bonus (day dots,
    /// the unclaimed bonus with Claim), News &amp; Updates, Invite Friends, Feedback, Donate (only with a donateUrl; a
    /// child needs the Parent PIN), Music (chunk 2.4B: the current choice → Music &amp; sounds; soft music plays here only
    /// when "Music on Home" is on) and the Coming Soon cards (Leaderboards, Customize Profile Avatar). Opening /
    /// returning counts today for the playing profile's streak. Offline: the saved data, Spin / Claim wait for the
    /// internet. A parent in parent mode has no active profile: the header and the rewards are hidden.
    /// </summary>
    public class HomeScreen : AppScreen
    {
        VisualElement profileCard, rewards, streakDots, newsList, celebration, donateCard;
        AvatarImage avatar;
        AgeGroupBadge ageBadge;
        Label username, modePill, parentMode, sparksBalance, sparksOffline, celebrationTitle, celebrationSparks;
        Label homeOffline, spinStatus, streakDays, streakUnclaimed, streakNext, streakConnect, streakLost, newsEmpty, musicStatus;
        Button switchButton, sparksChip, claimButton;
        IVisualElementScheduledItem ticker;
        bool claiming;

        protected override string UxmlPath => "Screens/Home";

        public override bool AutoBackArrow => false;   // a root / end screen: no back arrow (client, 16 Nov 2026)

        protected override ScreenLook Look => ScreenLook.Navy;   // a hub, like Explore Home / Language (brand)

        public override bool FestiveBackground => true;   // the client asked for the festive picture on Home (chunk 2.3B)

        protected override void OnCreate()
        {
            profileCard = Q<VisualElement>("profile-card");
            username = Q<Label>("username");
            modePill = Q<Label>("mode-pill");
            parentMode = Q<Label>("parent-mode");
            sparksChip = OnClick("sparks-chip", OpenMySparks);
            sparksBalance = Q<Label>("sparks-balance");
            sparksOffline = Q<Label>("sparks-offline");
            celebration = Q<VisualElement>("student-celebration");
            celebrationTitle = Q<Label>("student-celebration-title");
            celebrationSparks = Q<Label>("student-celebration-sparks");
            OnClick("student-celebration-ok", DismissCelebration);
            avatar = new AvatarImage();
            Q<VisualElement>("avatar-slot").Add(avatar);
            ageBadge = new AgeGroupBadge();
            Q<VisualElement>("badges").Insert(0, ageBadge);

            homeOffline = Q<Label>("home-offline");
            rewards = Q<VisualElement>("rewards");
            spinStatus = Q<Label>("spin-status");
            OnClick("spin-card", OpenSpin);
            OnClick("dressup-card", OpenDressUp);
            streakDays = Q<Label>("streak-days");
            streakDots = Q<VisualElement>("streak-dots");
            BuildDots();
            streakUnclaimed = Q<Label>("streak-unclaimed");
            streakNext = Q<Label>("streak-next");
            streakConnect = Q<Label>("streak-connect");
            streakLost = Q<Label>("streak-lost");
            claimButton = OnClick("streak-claim", Claim);
            newsList = Q<VisualElement>("news-list");
            newsEmpty = Q<Label>("news-empty");
            OnClick("news-all", () => App.Screens.Push(new NewsScreen()));
            OnClick("invite-card", OpenInvite);
            OnClick("feedback-card", () => App.Screens.Push(new FeedbackScreen()));
            donateCard = OnClick("donate-card", OpenDonate);
            foreach (var soon in new[] { "leaderboards-card", "avatar-card" })
                OnClick(soon, () => App.Shell.Toast(Loc.Get("home.coming_soon_toast")));
            musicStatus = Q<Label>("music-status");
            OnClick("music-card", () => App.Screens.Push(new MusicScreen()));
            if (App.Audio != null) App.Audio.Prefs.Changed += ShowMusic;
            if (App.Music != null) App.Music.Changed += ShowMusic;

            PullToRefresh.Attach(Q<ScrollView>("scroll"), () =>   // pull down: fresh balance, spin, streak and news
            {
                _ = App.RefreshSparks();
                RefreshHome();
            });

            OnClick("settings-button", () => SettingsScreen.Open(App));
            switchButton = OnClick("switch-button", () => App.Screens.Push(new ParentHomeScreen(asSwitcher: true)));
            BuildMode.DevOnly(OnClick("preview-button", () => App.Screens.Push(new UiPreviewScreen())));   // removed in release builds

            Loc.LanguageChanged += Refresh;          // the mode name is an argument: re-translate it
            App.Settings.ModeChanged += Refresh;
            App.ProfilesRefreshed += OnProfilesRefreshed;   // also after the app returns to the foreground
            if (App.Sparks != null) App.Sparks.Changed += OnSparksChanged;
            if (App.Home != null)
            {
                App.Home.Changed += OnHomeChanged;
                App.Home.NewsChanged += ShowNews;
            }
        }

        protected override void OnDestroy()
        {
            Loc.LanguageChanged -= Refresh;
            App.Settings.ModeChanged -= Refresh;
            App.ProfilesRefreshed -= OnProfilesRefreshed;
            if (App.Sparks != null) App.Sparks.Changed -= OnSparksChanged;
            if (App.Home != null)
            {
                App.Home.Changed -= OnHomeChanged;
                App.Home.NewsChanged -= ShowNews;
            }
            ticker?.Pause();
            if (App.Audio != null) App.Audio.Prefs.Changed -= ShowMusic;
            if (App.Music != null) App.Music.Changed -= ShowMusic;
            App.Audio?.SetHomeShowing(false);
        }

        protected override void OnShow()
        {
            App.Audio?.SetHomeShowing(true);   // soft music only when "Music on Home" is switched on (default off)
            Refresh();                      // the cached values at once
            _ = App.RefreshProfiles();      // then the server's (student status, sparksBalance …)
            _ = App.RefreshSparks();        // and the playing profile's balance (Milestone 2)
            RefreshHome();
            ticker ??= Root.schedule.Execute(TickCountdown).Every(1000);
            ticker.Resume();
        }

        protected override void OnHide()
        {
            ticker?.Pause();   // loops pause off screen
            App.Audio?.SetHomeShowing(false);
        }

        /// <summary>The Music card's line: "Off", "No Music" or the chosen track's title.</summary>
        void ShowMusic()
        {
            if (!IsDestroyed && musicStatus != null) musicStatus.text = MusicScreen.Summary(App.Audio);
        }

        /// <summary>The app is open for this profile: count today, then fresh spin / streak / news.</summary>
        async void RefreshHome()
        {
            var home = App.Home;
            if (home == null) return;
            var id = PlayingId;
            try
            {
                if (id > 0)
                {
                    await App.CheckInStreak();   // counts today (once per game day on the server)
                    if (IsDestroyed) return;
                    _ = home.RefreshSpin(id);
                    _ = home.RefreshStreak(id);
                }
                await home.News(1);
            }
            catch (ApiException) { /* offline / server: the saved news stays (ShowNews) */ }
            catch (Exception e) { Debug.LogException(e); }
        }

        long PlayingId => App.Settings.ActiveProfile?.id ?? 0;

        bool Visible => !IsDestroyed && Root?.panel != null;

        void OnProfilesRefreshed()
        {
            if (Visible) Refresh();
        }

        void OnSparksChanged(long profileId)
        {
            if (!Visible) return;
            if (App.Settings.ActiveProfile?.id == profileId) ShowSparks(App.Settings.ActiveProfile);
        }

        void OnHomeChanged(long profileId)
        {
            if (Visible && profileId == PlayingId) ShowRewards();
        }

        void Refresh()
        {
            var profile = App.Settings.ActiveProfile;
            bool hasProfile = profile != null;
            var buttons = HomeButtons.For(App.Settings.IsParent, hasProfile);
            profileCard.style.display = hasProfile ? DisplayStyle.Flex : DisplayStyle.None;
            parentMode.style.display = hasProfile ? DisplayStyle.None : DisplayStyle.Flex;
            switchButton.style.display = buttons.Switch ? DisplayStyle.Flex : DisplayStyle.None;
            rewards.style.display = hasProfile ? DisplayStyle.Flex : DisplayStyle.None;   // only the playing profile spins / claims
            donateCard.style.display = DonateRules.Shows(App.Config?.donateUrl) ? DisplayStyle.Flex : DisplayStyle.None;
            ShowCelebration(profile);
            ShowNews();
            ShowMusic();
            if (!hasProfile)
            {
                homeOffline.style.display = DisplayStyle.None;
                return;
            }

            username.text = profile.username;   // the user's own text, not a translation
            avatar.Set(profile.avatarId);
            ageBadge.SetGroup(profile.ageGroup);
            var mode = App.Settings.Mode;
            if (mode == null) SetText(modePill, "home.mode_none");
            else SetText(modePill, "home.mode_info", Loc.Get(ModeNameKey(mode)));
            ShowSparks(profile);
            ShowRewards();
        }

        /// <summary>The balance chip: the cached / last known balance of this profile ("–" until known) + "offline".</summary>
        void ShowSparks(ProfileView profile)
        {
            if (profile == null) return;
            var known = SparksText.Known(App.Sparks?.Cached(profile.id), profile);
            sparksBalance.text = SparksText.Balance(known);   // a number, no translation
            sparksChip.tooltip = Loc.Get("sparks.chip_label");
            sparksOffline.style.display = App.Sparks != null && App.Sparks.IsOffline(profile.id) ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void OpenMySparks()
        {
            var profile = App.Settings.ActiveProfile;
            if (profile != null) App.Screens.Push(new MySparksScreen(profile.id));
        }

        internal static string ModeNameKey(string mode) => mode == UserSettings.Satsang ? "mode.satsang" : "mode.sanatan";

        // ---- Daily Spin + Streak ----

        bool Offline => App.Home != null && App.Home.IsOffline(PlayingId);

        void ShowRewards()
        {
            var id = PlayingId;
            if (id <= 0 || App.Home == null) return;
            homeOffline.style.display = Offline ? DisplayStyle.Flex : DisplayStyle.None;
            ShowSpinStatus();

            var s = App.Home.CachedStreak(id);
            int current = s?.currentStreak ?? 0;
            if (current > 0) SetText(streakDays, "home.streak_days", SparksText.Number(current));
            else SetText(streakDays, "home.streak_none");
            int lit = StreakRules.LitDots(current);
            for (int i = 0; i < streakDots.childCount; i++) streakDots[i].EnableInClassList("home-streak__dot--lit", i < lit);

            bool hasBonus = s != null && s.unclaimed > 0;
            streakUnclaimed.style.display = hasBonus ? DisplayStyle.Flex : DisplayStyle.None;
            if (hasBonus) SetText(streakUnclaimed, "home.streak_unclaimed", SparksText.Number(s.unclaimed));
            bool hasNext = s != null && s.nextDayBonus > 0;
            streakNext.style.display = hasNext ? DisplayStyle.Flex : DisplayStyle.None;
            if (hasNext) SetText(streakNext, s.checkedInToday ? "home.streak_next_tomorrow" : "home.streak_next_today", SparksText.Number(s.nextDayBonus));

            claimButton.style.display = hasBonus ? DisplayStyle.Flex : DisplayStyle.None;
            claimButton.SetEnabled(StreakRules.CanClaim(s, Offline, false));   // offline: "Connect to the internet" below
            streakConnect.style.display = hasBonus && Offline ? DisplayStyle.Flex : DisplayStyle.None;
            bool lost = StreakRules.ShowsLost(s);
            streakLost.style.display = lost ? DisplayStyle.Flex : DisplayStyle.None;
            if (lost) SetText(streakLost, "home.streak_lost", SparksText.Number(s.lostUnclaimed));
        }

        void ShowSpinStatus()
        {
            var id = PlayingId;
            var spin = id > 0 ? App.Home?.CachedSpin(id) : null;
            if (spin == null) { spinStatus.text = string.Empty; return; }
            if (spin.available)
            {
                SetText(spinStatus, Offline ? "home.connect" : "home.spin_ready");
                return;
            }
            var left = SpinRules.Remaining(spin.nextAvailableAt, App.Home.ServerNow);
            if (left <= TimeSpan.Zero)
            {
                SetText(spinStatus, "home.spin_ready");
                if (!Offline) _ = App.Home.RefreshSpin(id);   // the server decides that it is available again
                return;
            }
            SetText(spinStatus, "home.spin_next", SpinRules.Countdown(left));
        }

        void TickCountdown()
        {
            if (!Visible || PlayingId <= 0) return;
            var spin = App.Home?.CachedSpin(PlayingId);
            if (spin != null && !spin.available) ShowSpinStatus();
        }

        void BuildDots()
        {
            streakDots.Clear();
            for (int i = 0; i < StreakRules.Dots; i++)
            {
                var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                dot.AddToClassList("home-streak__dot");
                var day = new Label(SparksText.Number(i + 1)) { pickingMode = PickingMode.Ignore };
                day.AddToClassList("home-streak__dot-label");
                day.AddToClassList("text-fit--off");
                dot.Add(day);
                streakDots.Add(dot);
            }
        }

        void OpenSpin()
        {
            var id = PlayingId;
            if (id > 0) App.Screens.Push(new DailySpinScreen(id));
        }

        /// <summary>Dress Up (chunk 2.5B): only for the profile playing here (the card sits with the rewards).</summary>
        void OpenDressUp()
        {
            if (PlayingId > 0) App.Screens.Push(new DressUpScreen());
        }

        async void Claim()
        {
            var id = PlayingId;
            if (claiming || id <= 0 || App.Home == null) return;
            if (Offline)
            {
                App.Shell.Toast(Loc.Get("home.connect"));
                return;
            }
            claiming = true;
            var busy = BusyButton.Show(claimButton);
            try
            {
                var r = await App.Home.Claim(id);   // the same transactionId again after a network error
                if (IsDestroyed) return;
                App.Shell.Toast(Loc.Get(SparksText.AddedKey, SparksText.Number(r?.claimed ?? 0)));
                App.PlaySound(SoundEffect.Reward);
                Motion.Celebrate(Q<VisualElement>("streak-card"));
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"Home: streak claim refused ({e.Status} {e.Code})");
                if (e.Code == "PROFILE_NOT_ACTIVE") _ = App.RefreshProfiles();   // who is playing changed elsewhere
                App.Shell.Toast(Loc.Get(HomeErrors.KeyFor(e)));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                App.Shell.Toast(Loc.Get("common.error"));
            }
            finally
            {
                busy.Dispose();
                claiming = false;
                if (!IsDestroyed) ShowRewards();
            }
        }

        // ---- News ----

        string NewsLanguage => Loc.Language;   // news follows the app (menu) language, not the content language

        void ShowNews()
        {
            if (IsDestroyed || newsList == null) return;
            newsList.Clear();
            var items = NewsRules.Ordered(App.Home?.Cache.News?.items);
            int shown = 0;
            foreach (var item in items)
            {
                if (shown == 2) break;   // the newest two (pinned first); "See all" for the rest
                var row = NewsRow.Build(item, NewsLanguage, compact: true);
                var captured = item;
                row.clicked += () => App.Screens.Push(new NewsDetailScreen(captured));
                newsList.Add(row);
                shown++;
            }
            newsEmpty.style.display = shown == 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // ---- Invite, Donate ----

        /// <summary>Invite Friends (the account's referral): a child playing shares the parent's code only after the PIN.</summary>
        void OpenInvite()
        {
            if (!DonateRules.NeedsPin(App.Settings.IsParent, App.Settings.ActiveProfile))
            {
                App.Screens.Push(new MyReferralScreen());
                return;
            }
            AskPin("pin.title_invite", () => App.Screens.Push(new MyReferralScreen()));
        }

        /// <summary>Donate: Loyadham's page in the browser; a child playing needs the Parent PIN first.</summary>
        void OpenDonate()
        {
            var url = App.Config?.donateUrl;
            if (!DonateRules.Shows(url)) return;
            void Open()
            {
                if (!AppLinks.Open(url)) App.Shell.Toast(Loc.Get("legal.unavailable"));
            }
            if (!DonateRules.NeedsPin(App.Settings.IsParent, App.Settings.ActiveProfile)) Open();
            else AskPin("pin.title_donate", Open);
        }

        /// <summary>The Parent PIN (verified on the server); the child keeps playing afterwards (no switch).</summary>
        void AskPin(string titleKey, Action then)
        {
            ParentPinScreen pin = null;
            pin = ParentPinScreen.Ask(titleKey, p => App.Parent.VerifyPin(p), () =>
            {
                App.Screens.PopWithoutAsking(pin);
                then();
            });
            App.Screens.Push(pin);
        }

        /// <summary>
        /// The one-time card when the playing profile became Verified student / Interested – confirmed: "You're a
        /// verified Loyadham student!" + "+10 Sparks added" (credited to the profile's ledger), until OK (remembered per
        /// profile and result).
        /// </summary>
        void ShowCelebration(ProfileView profile)
        {
            bool show = App.StudentCelebration != null && App.StudentCelebration.ShouldShow(profile);
            bool wasShown = celebration.style.display == DisplayStyle.Flex;
            celebration.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;
            SetText(celebrationTitle, StudentCelebration.TitleKey(profile.studentStatus));
            int sparks = StudentCelebration.SparksFor(profile.studentStatus, StudentRewards.From(App.Config));
            SetText(celebrationSparks, SparksText.AddedKey, SparksText.Number(sparks));
            if (wasShown) return;
            Motion.Celebrate(celebration);   // glow + petals once, when it appears
            App.PlaySound(SoundEffect.Reward);
            _ = App.RefreshSparks();          // a reward: the balance changed on the server
        }

        void DismissCelebration()
        {
            App.StudentCelebration?.Dismiss(App.Settings.ActiveProfile);
            celebration.style.display = DisplayStyle.None;
        }
    }
}
