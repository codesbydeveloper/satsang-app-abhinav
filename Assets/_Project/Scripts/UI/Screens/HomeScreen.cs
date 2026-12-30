using System;
using System.Collections.Generic;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// The game-style Home tab (client mockup + client art in Art/home, 2 Dec 2026; Milestone 2 chunk 2.3B logic kept).
    /// The scene (<see cref="HomeRing"/>, fix 2 Dec 2026): home_bg (<see cref="HomeBackground"/>, inside the scroll content,
    /// the only background: no navy gradient) as wide as the screen so the whole gold ring shows, bottom-anchored, its own
    /// sky colours above it on tall phones (phone fit), narrower and centred on tablets and open foldables so the ring fits
    /// the height too and nothing scrolls (30 Dec 2026); the ring icons on its gold ring (same transform, 10 dp inside the
    /// screen, Donate above the Mandir's flag), the gold status pills under their labels, the logo (white "Satsang",
    /// home_logo_dark_bg) on a soft dark glow and the greeting above the ring when there is room (else inside it), and
    /// Featured Today in the ring's centre; the bottom bar (home_bottom_bar) is fixed over the bottom; pill texts never wrap. Top bar: the avatar in the client's
    /// frame, username, age group (from the server) and Music (→ Music &amp; sounds); pills: Sparks (→ My Sparks),
    /// Leaderboard rank (Coming Soon), Streak ("1 Day Streak" → the streak card: day dots, Claim, the gentle note). Logo
    /// + greeting by local time. The ring (<see cref="HomeRing"/>, never overlapping): Daily Spark Spin ("Free Spin
    /// Ready!" or the countdown in server time), Daily Challenge (Coming Soon), Puzzles, Quizzes, News &amp; Updates, Invite
    /// Friends, Donate (only with a donateUrl; a child needs the Parent PIN) around the Featured Today card (Coming Soon
    /// until quizzes exist, M3). Bottom bar: Home, Learn, Play (Coming Soon), Dressup (→ Dress Up), More (Settings,
    /// Feedback, My Sparks, Music, Switch player, Customize Profile Avatar (Coming Soon)). When Home opens and the free
    /// spin is ready, the Daily Spin screen opens by itself once per profile per app session
    /// (<see cref="SpinPopupSession"/>). Opening / returning counts today for the playing profile's streak. Offline: the
    /// saved data, Spin / Claim wait for the internet. A parent in parent mode has no active profile: the top bar and the
    /// spin are hidden. Icons whose picture already shows its (English) label hide our own label
    /// (<see cref="HomeIcons.Icon.TextInImage"/>, one flag per icon).
    /// Explore mode (<see cref="ExploreHomeScreen"/>, 3 Dec 2026) is this same screen with <see cref="IsExplore"/>: the
    /// device's Explore profile (avatar, nickname, "Explore mode" chip), the local Explore Sparks, no Streak pill, the
    /// orange sign-up banner under the greeting, a small lock on what needs an account (Daily Spin, Invite Friends,
    /// Dressup → the sign-up prompt), Donate behind the parental gate, More = Explore Settings (<see cref="ExploreHomeRules"/>).
    /// </summary>
    public class HomeScreen : AppScreen
    {
        /// <summary>Where the pill sits in home_bottom_bar.png (2172 × 724): x 33–2138, y 198–533.</summary>
        public const float BarPillLeft = 33f / 2172f, BarPillTop = 198f / 724f, BarPillWidth = (2138f - 33f) / 2172f,
            BarPillHeight = (533f - 198f) / 724f, BarAspect = 2172f / 724f;

        /// <summary>The bar's height for its width (the pill keeps the client's proportions; never stretched).</summary>
        public static float BarHeightFor(float width) => width / BarPillWidth / BarAspect * BarPillHeight;

        public const string TabHome = "nav-home", TabLearn = "nav-learn", TabPlay = "nav-play", TabDressUp = "nav-dressup", TabMore = "nav-more";

        sealed class RingItem
        {
            public HomeIcons.Icon Icon;
            public Button Button;
            public VisualElement Picture, Glow, Under;
            /// <summary>The gold pill under the label: Daily Spin's status, or "Soon" (Coming Soon icons); else null.</summary>
            public Label Pill;
            public bool Shown = true;
        }

        /// <summary>Root class on short screens (16:9): the compact top bar and bottom bar (HomeHub.uss).</summary>
        public const string CompactClass = "home--compact";

        /// <summary>Root classes on narrow screens (a Galaxy Fold's cover, 360 dp phones): tighter pills; the greeting without its gold lines (also where its row is narrow, HomeGreetingFit.For).</summary>
        public const string NarrowClass = "home--narrow", SlimGreetingClass = "home--slim-greeting";

        /// <summary>Top-bar pill texts at full size (dp; HomeHub.uss .home-pill__text, compact, .home-soon) and the greeting.</summary>
        const float PillTextFont = 15f, PillTextCompactFont = 13f, SoonFont = 11f, GreetingFontAbove = 22f, GreetingFontInside = 18f;
        const string FramedClass = "home-ring__item--framed";
        const string FullClass = "home-pill__full", ShortClass = "home-pill__short", ShortPillClass = "home-pill--short";

        /// <summary>Status pill at full size (dp): height, font and side padding (× HomeRing.StatusScaleFor).</summary>
        const float PillHeight = 22f, PillFont = 11f, PillPadding = 8f;

        sealed class NavItem
        {
            public HomeIcons.Icon Icon;
            public Button Button;
            public VisualElement Picture;
        }

        /// <summary>The bottom-bar tab shown as selected (its picture follows the app language).</summary>
        string selectedTab = TabHome;

        VisualElement profileCard, ring, hubContent, streakPopup, moreSheet, celebrationPopup, celebration, bottomNav, navBar, featuredFrame;
        VisualElement topBlock, homeLogo, logoShade, greetingRow;
        Label featuredTitle, featuredSoon;
        HomeBackground background;
        ScrollView scroll;
        AvatarImage avatar;
        AgeGroupBadge ageBadge;
        Label username, parentMode, greeting, sparksBalance, sparksOffline, streakPill, celebrationTitle, celebrationSparks;
        Label homeOffline, spinStatus, streakDays, streakUnclaimed, streakNext, streakConnect, streakLost, musicStatus;
        Button musicButton, switchButton, sparksChip, claimButton, streakPillButton, featured, signupBanner;
        Label exploreChip, signupBannerText, milestoneTitle, milestoneNext, milestoneLeft;
        VisualElement streakDots, milestoneCard, milestoneTrack, milestoneBar, milestoneBadges;
        readonly List<RingItem> ringItems = new List<RingItem>();
        readonly List<NavItem> navItems = new List<NavItem>();
        IVisualElementScheduledItem ticker;
        IDisposable spinPulse, featuredPulse;
        string greetingKey;
        bool claiming;

        protected override string UxmlPath => "Screens/Home";

        /// <summary>Explore mode (no account, the profile on this device only): <see cref="ExploreHomeScreen"/>.</summary>
        protected virtual bool IsExplore => false;

        public override bool AutoBackArrow => false;   // a root / end screen: no back arrow (client, 16 Nov 2026)

        protected override ScreenLook Look => ScreenLook.Navy;   // a hub, like Explore Home / Language (brand)

        /// <summary>Home has its own client background (HomeBackground), not the setup screens' festive picture.</summary>
        public override bool FestiveBackground => false;

        /// <summary>
        /// No navy gradient: it was inserted before OnCreate and so lay on top of home_bg (the plain navy Home of the first
        /// build, 2 Dec 2026). The picture is the background.
        /// </summary>
        protected override bool NavyGradient => false;

        protected override void OnCreate()
        {
            scroll = Q<ScrollView>("scroll");
            hubContent = Q<VisualElement>("hub-content");
            background = new HomeBackground();
            hubContent.Insert(0, background);   // behind everything; scrolls together with the icons on its ring
            topBlock = Q<VisualElement>("top-block");
            // The ONLY layout trigger from the layout system: the visible size (ignored when it did not really change).
            scroll.contentViewport.RegisterCallback<GeometryChangedEvent>(_ => OnViewportSize());

            // Top bar
            profileCard = Q<VisualElement>("profile-card");
            HomeArt.Show(Q<VisualElement>("avatar-frame"), HomeIcons.AvatarFrame);
            avatar = new AvatarImage { Inset = 0f };   // fills the frame: only the gold ring shows around it
            Q<VisualElement>("avatar-slot").Add(avatar);
            ageBadge = new AgeGroupBadge();
            Q<VisualElement>("badges").Add(ageBadge);
            username = Q<Label>("username");
            musicButton = OnClick("music-button", OpenMusic);
            musicButton.Add(new HomeGlyph(HomeGlyph.Kind.Music));
            sparksChip = OnClick("sparks-chip", OpenMySparks);
            sparksBalance = Q<Label>("sparks-balance");
            sparksOffline = Q<Label>("sparks-offline");
            OnClick("rank-pill", ComingSoon).Insert(0, new HomeGlyph(HomeGlyph.Kind.Trophy));
            streakPillButton = OnClick("streak-pill", OpenStreak);
            streakPillButton.Insert(0, new HomeGlyph(HomeGlyph.Kind.Flame));
            streakPill = Q<Label>("streak-pill-text");
            exploreChip = Q<Label>("explore-chip");
            ageBadge.style.display = IsExplore ? DisplayStyle.None : DisplayStyle.Flex;
            exploreChip.style.display = IsExplore ? DisplayStyle.Flex : DisplayStyle.None;
            // Explore: the streak needs an account, so the row has two pills (Sparks, Rank), each half of it.
            streakPillButton.style.display = ExploreHomeRules.ShowsStreakPill(IsExplore) ? DisplayStyle.Flex : DisplayStyle.None;
            // The pills' texts never wrap: the layout pass shrinks them a little instead (HomePills, FitPills).
            topPills = new[] { sparksChip, Q<Button>("rank-pill"), streakPillButton };

            // Logo (white "Satsang" for the dark background) on a soft dark glow + the greeting between gold lines and sparkles
            homeLogo = Q<VisualElement>("home-logo");
            // Always the copy with the white "Satsang" (the client's original has navy letters that vanish on this background).
            if (!HomeArt.Show(homeLogo, HomeIcons.Logo)) Debug.LogWarning("Home: the logo picture for dark backgrounds is missing (Resources/" + HomeIcons.Logo + ")");
            homeLogo.pickingMode = PickingMode.Ignore;
            logoShade = Q<VisualElement>("logo-shade");
            logoShade.pickingMode = PickingMode.Ignore;
            logoShade.style.backgroundImage = new StyleBackground(HomeArt.LogoShade);
            greetingRow = Q<VisualElement>("greeting-row");
            greetingRow.pickingMode = PickingMode.Ignore;
            Q<VisualElement>("greeting-sparkle-left").Add(new HomeGlyph(HomeGlyph.Kind.Sparkle));
            Q<VisualElement>("greeting-sparkle-right").Add(new HomeGlyph(HomeGlyph.Kind.Sparkle));
            greeting = Q<Label>("greeting");
            // Explore: "Create a free account to save your progress — get 100 Sparks" under the greeting → Sign Up (as before).
            signupBanner = OnClick("signup-banner", OpenSignUp);
            signupBannerText = Q<Label>("signup-banner-text");
            signupBanner.style.display = IsExplore ? DisplayStyle.Flex : DisplayStyle.None;
            parentMode = Q<Label>("parent-mode");
            homeOffline = Q<Label>("home-offline");

            // Ring + Featured Today
            ring = Q<VisualElement>("ring");
            ring.pickingMode = PickingMode.Ignore;   // covers the scene; taps reach the icons and the top bar below it
            featured = OnClick("featured-card", OpenFeatured);
            featuredTitle = Q<Label>("featured-title");
            featuredSoon = Q<Label>("featured-status");
            featuredFrame = Q<VisualElement>("featured-frame");
            HomeArt.Show(featuredFrame, HomeIcons.CardFrame);
            featuredFrame.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(Length.Percent(100), Length.Percent(100)));   // the card's shape (HomeRing.CardMaxAspect)
            var featuredGlow = new VisualElement { pickingMode = PickingMode.Ignore };
            featuredGlow.AddToClassList(BrandArt.GlowClass);
            featuredGlow.AddToClassList("home-ring__glow");
            featured.Insert(0, featuredGlow);
            BrandArt.Apply(featured);
            featuredPulse = Motion.Breathe(featuredGlow, AnimationConfig.HomePulseScale, 0.55f, AnimationConfig.HomePulse);
            foreach (var icon in HomeIcons.Ring) ringItems.Add(BuildRingItem(icon));

            // Bottom bar
            bottomNav = Q<VisualElement>("bottom-nav");
            navBar = Q<VisualElement>("nav-bar");
            HomeArt.Show(navBar, HomeIcons.BottomBar);
            var navRow = Q<VisualElement>("nav-items");
            foreach (var icon in HomeIcons.Nav) navItems.Add(BuildNavItem(icon, navRow));
            // The bar's size comes from the screen width in the layout pass (never from its own geometry).
            SelectTab(TabHome);

            // Streak card (popup)
            streakPopup = Q<VisualElement>("streak-popup");
            CloseOnScrimTap(streakPopup, CloseStreak);
            OnClick("streak-close", CloseStreak);
            streakDays = Q<Label>("streak-days");
            streakDots = Q<VisualElement>("streak-dots");
            BuildDots();
            streakUnclaimed = Q<Label>("streak-unclaimed");
            streakNext = Q<Label>("streak-next");
            streakConnect = Q<Label>("streak-connect");
            streakLost = Q<Label>("streak-lost");
            claimButton = OnClick("streak-claim", Claim);
            milestoneCard = Q<VisualElement>("milestone-card");
            milestoneTitle = Q<Label>("milestone-title");
            milestoneNext = Q<Label>("milestone-next");
            milestoneTrack = Q<VisualElement>("milestone-track");
            milestoneBar = Q<VisualElement>("milestone-bar");
            milestoneLeft = Q<Label>("milestone-left");
            milestoneBadges = Q<VisualElement>("milestone-badges");

            // More (sheet)
            moreSheet = Q<VisualElement>("more-sheet");
            CloseOnScrimTap(moreSheet, CloseMore);
            OnClick("more-close", CloseMore);
            OnClick("settings-button", () => FromMore(() => SettingsScreen.Open(App)));
            OnClick("feedback-button", () => FromMore(() => App.Screens.Push(new FeedbackScreen())));
            OnClick("my-sparks-button", () => FromMore(OpenMySparks));
            OnClick("music-row", () => FromMore(OpenMusic));
            musicStatus = Q<Label>("music-status");
            switchButton = OnClick("switch-button", () => FromMore(() => App.Screens.Push(new ParentHomeScreen(asSwitcher: true))));
            OnClick("avatar-soon", ComingSoon);
            BuildMode.DevOnly(OnClick("preview-button", () => FromMore(() => App.Screens.Push(new UiPreviewScreen()))));   // removed in release builds
            if (App.Audio != null) App.Audio.Prefs.Changed += ShowMusic;
            if (App.Music != null) App.Music.Changed += ShowMusic;

            // One-time student celebration (popup)
            celebrationPopup = Q<VisualElement>("celebration-popup");
            celebration = Q<VisualElement>("student-celebration");
            celebrationTitle = Q<Label>("student-celebration-title");
            celebrationSparks = Q<Label>("student-celebration-sparks");
            OnClick("student-celebration-ok", DismissCelebration);

            PullToRefresh.Attach(scroll, () =>   // pull down: fresh balance, spin, streak and news (Explore: the news)
            {
                if (!IsExplore) _ = App.RefreshSparks();
                RefreshHome();
            });

            App.Settings.ModeChanged += Refresh;
            App.ProfilesRefreshed += OnProfilesRefreshed;   // also after the app returns to the foreground
            if (App.Sparks != null) App.Sparks.Changed += OnSparksChanged;
            if (App.Explore != null) App.Explore.Changed += OnExploreChanged;   // nickname, avatar, Explore Sparks
            if (App.Home != null)
            {
                App.Home.Changed += OnHomeChanged;
                App.Home.NewsChanged += ShowNews;
            }
        }

        /// <summary>Labels, tooltips, the greeting and the news title follow the app language (the central AppScreen hook).</summary>
        protected override void RefreshLanguage() => Refresh();

        protected override void OnDestroy()
        {
            App.Settings.ModeChanged -= Refresh;
            App.ProfilesRefreshed -= OnProfilesRefreshed;
            if (App.Sparks != null) App.Sparks.Changed -= OnSparksChanged;
            if (App.Explore != null) App.Explore.Changed -= OnExploreChanged;
            if (App.Home != null)
            {
                App.Home.Changed -= OnHomeChanged;
                App.Home.NewsChanged -= ShowNews;
            }
            ticker?.Pause();
            spinPulse?.Dispose();
            featuredPulse?.Dispose();
            if (App.Audio != null) App.Audio.Prefs.Changed -= ShowMusic;
            if (App.Music != null) App.Music.Changed -= ShowMusic;
            App.Audio?.SetHomeShowing(false);
        }

        protected override void OnShow()
        {
            App.Audio?.SetHomeShowing(true);   // soft music only when "Music on Home" is switched on (default off)
            SelectTab(TabHome);               // back from Dress Up / More: Home is the tab again
            Refresh();                      // the cached values at once
            if (!IsExplore)
            {
                _ = App.RefreshProfiles();  // then the server's (student status, sparksBalance …)
                _ = App.RefreshSparks();    // and the playing profile's balance (Milestone 2)
            }
            RefreshHome();                  // Explore: the news only (no profile on the server)
            ticker ??= Root.schedule.Execute(Tick).Every(1000);
            ticker.Resume();
            RequestMilestone(AnimationConfig.ScreenOut + AnimationConfig.ScreenIn);   // one that came in on another screen
        }

        protected override void OnHide()
        {
            ticker?.Pause();   // loops pause off screen
            App.Audio?.SetHomeShowing(false);
        }

        /// <summary>Android Back closes an open card or the More sheet first.</summary>
        public override bool OnBack()
        {
            if (IsOpen(moreSheet)) { CloseMore(); return true; }
            if (IsOpen(streakPopup)) { CloseStreak(); return true; }
            return false;
        }

        /// <summary>The music line in More: "Off", "No Music" or the chosen track's title.</summary>
        void ShowMusic()
        {
            if (!IsDestroyed && musicStatus != null) musicStatus.text = MusicScreen.Summary(App.Audio);
        }

        void OpenMusic() => App.Screens.Push(new MusicScreen());

        void ComingSoon() => App.Shell.Toast(Loc.Get("home.coming_soon_toast"));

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
                    _ = home.RefreshStreak(id);
                    await home.RefreshSpin(id);  // never throws; null when offline (the saved wheel stays)
                    if (IsDestroyed) return;
                    MaybeOpenSpin();
                }
                await home.News(1);
            }
            catch (ApiException) { /* offline / server: the saved news stays (ShowNews) */ }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>The server profile playing here; 0 in the parent area and in Explore mode (no account).</summary>
        long PlayingId => IsExplore ? 0 : App.Settings.ActiveProfile?.id ?? 0;

        bool Visible => !IsDestroyed && Root?.panel != null;

        void OnProfilesRefreshed()
        {
            if (Visible) Refresh();
        }

        void OnExploreChanged()
        {
            if (IsExplore && Visible) Refresh();
        }

        void OnSparksChanged(long profileId)
        {
            if (!Visible || IsExplore) return;
            if (App.Settings.ActiveProfile?.id == profileId) ShowSparks(App.Settings.ActiveProfile);
        }

        void OnHomeChanged(long profileId)
        {
            if (!Visible || profileId != PlayingId) return;
            ShowRewards();
            RequestMilestone();
        }

        void Refresh()
        {
            if (IsExplore)
            {
                RefreshExplore();
                return;
            }
            var profile = App.Settings.ActiveProfile;
            bool hasProfile = profile != null;
            var buttons = HomeButtons.For(App.Settings.IsParent, hasProfile);
            profileCard.style.display = hasProfile ? DisplayStyle.Flex : DisplayStyle.None;
            parentMode.style.display = hasProfile ? DisplayStyle.None : DisplayStyle.Flex;
            switchButton.style.display = buttons.Switch ? DisplayStyle.Flex : DisplayStyle.None;
            ShowRingItems(hasProfile, DonateRules.Shows(App.Config?.donateUrl));   // only the playing profile spins
            ShowLabels();
            ShowGreeting(force: true);
            ShowCelebration(profile);
            ShowNews();
            ShowMusic();
            if (!hasProfile)
            {
                homeOffline.style.display = DisplayStyle.None;
                RequestLayout();
                return;
            }

            username.text = profile.username;   // the user's own text, not a translation
            avatar.Set(profile.avatarId);
            ageBadge.SetGroup(profile.ageGroup);
            ShowSparks(profile);
            ShowRewards();
            RequestLayout();   // names, greeting and pill texts may have changed: one pass on the next frame
        }

        /// <summary>The balance pill: the cached / last known balance of this profile ("–" until known) + "offline".</summary>
        void ShowSparks(ProfileView profile)
        {
            if (profile == null) return;
            var known = SparksText.Known(App.Sparks?.Cached(profile.id), profile);
            sparksBalance.text = SparksText.Balance(known);   // a number, no translation
            sparksChip.tooltip = Loc.Get("sparks.chip_label");
            sparksOffline.style.display = App.Sparks != null && App.Sparks.IsOffline(profile.id) ? DisplayStyle.Flex : DisplayStyle.None;
            RequestLayout();   // the balance's length decides the pill's font (FitPills)
        }

        void OpenMySparks()
        {
            if (IsExplore)
            {
                AskSignUp();   // Explore Sparks are kept safe only in an account
                return;
            }
            var profile = App.Settings.ActiveProfile;
            if (profile != null) App.Screens.Push(new MySparksScreen(profile.id));
        }

        /// <summary>The name in the greeting: the profile's username, or the Explore nickname (the user's own text).</summary>
        string PlayerName => IsExplore ? App.Explore?.Current?.nickname : App.Settings.ActiveProfile?.username;

        internal static string ModeNameKey(string mode) => mode == UserSettings.Satsang ? "mode.satsang" : "mode.sanatan";

        // ---- Greeting ----

        void ShowGreeting(bool force)
        {
            var key = HomeGreeting.KeyFor(DateTime.Now);
            if (!force && key == greetingKey) return;
            greetingKey = key;
            var name = PlayerName;
            greetingRow.style.display = string.IsNullOrEmpty(name) ? DisplayStyle.None : DisplayStyle.Flex;   // lines + sparkles too
            if (!string.IsNullOrEmpty(name)) SetText(greeting, key, name);
            RequestLayout();
        }

        void Tick()
        {
            if (!Visible) return;
            ShowGreeting(force: false);   // morning → afternoon → evening while Home stays open
            if (PlayingId <= 0) return;
            var spin = App.Home?.CachedSpin(PlayingId);
            if (spin != null && !spin.available) ShowSpinStatus();
        }

        // ---- The ring ----

        RingItem BuildRingItem(HomeIcons.Icon icon)
        {
            var item = new RingItem { Icon = icon };
            var button = new Button { name = icon.Name, tooltip = Loc.Get(icon.LabelKey) };
            button.AddToClassList("home-tap");
            button.AddToClassList("home-ring__item");
            if (icon.ComingSoon) button.AddToClassList("home-ring__item--soon");
            item.Button = button;

            item.Glow = new VisualElement { pickingMode = PickingMode.Ignore };
            item.Glow.AddToClassList(BrandArt.GlowClass);
            item.Glow.AddToClassList("home-ring__glow");
            item.Glow.style.display = DisplayStyle.None;   // only the ready spin glows
            button.Add(item.Glow);

            item.Picture = new VisualElement { pickingMode = PickingMode.Ignore };
            item.Picture.AddToClassList("home-ring__picture");
            ShowRingPicture(item);   // in the app language; an icon without a picture: the round frame + a drawn symbol
            button.Add(item.Picture);
            if (icon.Picture == null)
            {
                // A text-free fallback like the client's icons: the round frame in the top part, our label under it.
                button.AddToClassList(FramedClass);
                var glyph = new HomeGlyph(HomeGlyph.Kind.News);
                glyph.AddToClassList("home-ring__glyph");
                button.Add(glyph);
            }

            var label = new Label { name = icon.Name + "-label", pickingMode = PickingMode.Ignore };
            label.AddToClassList("home-ring__label");
            label.AddToClassList("text-fit--off");
            button.Add(label);

            // The gold pill directly under the picture's label: "Soon" (Coming Soon) or the Daily Spin status.
            if (icon.ComingSoon || icon.Name == HomeIcons.SpinName)
            {
                item.Under = new VisualElement { pickingMode = PickingMode.Ignore };
                item.Under.AddToClassList("home-ring__under");
                item.Pill = new Label { name = icon.Name + "-pill", pickingMode = PickingMode.Ignore };
                item.Pill.AddToClassList("home-status");
                item.Pill.AddToClassList("text-fit--off");
                if (icon.ComingSoon) SetText(item.Pill, "home.soon_chip");
                else
                {
                    item.Pill.name = "spin-status";
                    spinStatus = item.Pill;
                }
                item.Under.Add(item.Pill);
                button.Add(item.Under);
            }

            if (IsExplore && ExploreHomeRules.NeedsAccount(icon.Name)) AddLock(button, "home-ring__lock");
            BrandArt.Apply(button);
            button.clicked += () =>
            {
                Motion.TapBounce(button);
                OnRingTap(icon);
            };
            ring.Add(button);
            return item;
        }

        void OnRingTap(HomeIcons.Icon icon)
        {
            if (icon.ComingSoon) { ComingSoon(); return; }
            if (IsExplore && ExploreHomeRules.NeedsAccount(icon.Name)) { AskSignUp(); return; }   // Spin, Invite
            switch (icon.Name)
            {
                case HomeIcons.SpinName: OpenSpin(); break;
                case HomeIcons.NewsName: App.Screens.Push(new NewsScreen()); break;
                case HomeIcons.QuizzesName: App.Screens.Push(new QuizzesScreen(guest: IsExplore)); break;
                case HomeIcons.PuzzlesName: App.Screens.Push(new PuzzlesScreen(guest: IsExplore)); break;
                case HomeIcons.DonateName: OpenDonate(); break;
                default: OpenInvite(); break;   // invite-button
            }
        }

        /// <summary>
        /// The client's pictures in the APP language (12 Dec 2026): the Gujarati copies in Gujarati, else English
        /// (<see cref="HomeIcons.Icon.PictureIn"/>; a missing Gujarati copy falls back to English). Called when the
        /// screen is built, on every language change (RefreshLanguage → Refresh → ShowLabels) and when the tab changes.
        /// Only the background image changes: size, place and tap area stay.
        /// </summary>
        void ShowPictures()
        {
            foreach (var item in ringItems) ShowRingPicture(item);
            foreach (var item in navItems) ShowNavPicture(item);
        }

        static string AppLanguage => Loc.Language;   // the menus' language, never the content language

        static bool PictureExists(string resource) => HomeArt.Load(resource) != null;

        /// <summary>An icon's picture in <paramref name="language"/> on its element (no picture at all: the round frame).</summary>
        public static void ShowIconPicture(VisualElement picture, HomeIcons.Icon icon, string language, bool selected)
        {
            HomeArt.Show(picture, icon.PictureIn(language, selected, PictureExists) ?? HomeIcons.AvatarFrame);
            Motion.SetRestScale(picture, icon.ScaleIn(language, selected, PictureExists));   // labels of one size (Gujarati)
        }

        static void ShowRingPicture(RingItem item) => ShowIconPicture(item.Picture, item.Icon, AppLanguage, false);

        void ShowNavPicture(NavItem item) => ShowIconPicture(item.Picture, item.Icon, AppLanguage, item.Icon.Name == selectedTab);

        /// <summary>Our own label only where the picture has none (HomeIcons.TextInImage); always the tooltip.</summary>
        void ShowLabels()
        {
            ShowPictures();
            foreach (var item in ringItems)
            {
                var label = item.Button.Q<Label>(item.Icon.Name + "-label");
                bool own = item.Icon.ShowsOwnLabel;
                label.style.display = own ? DisplayStyle.Flex : DisplayStyle.None;
                if (own) SetText(label, item.Icon.LabelKey);
                item.Button.tooltip = Loc.Get(item.Icon.LabelKey);
            }
            musicButton.tooltip = Loc.Get("music.title");
            foreach (var item in navItems)
            {
                var label = item.Button.Q<Label>(item.Icon.Name + "-label");
                if (label == null) continue;
                bool own = item.Icon.ShowsOwnLabel;
                label.style.display = own ? DisplayStyle.Flex : DisplayStyle.None;
                if (own) SetText(label, item.Icon.LabelKey);
                item.Button.tooltip = Loc.Get(item.Icon.LabelKey);
            }
        }

        void ShowRingItems(bool hasProfile, bool showsDonate)
        {
            var shown = HomeIcons.RingShown(showsDonate);
            bool changed = false;
            foreach (var item in ringItems)
            {
                bool show = shown.Contains(item.Icon) && (hasProfile || item.Icon.Name != HomeIcons.SpinName)
                    && ChildSession.ShowsHomeIcon(item.Icon.Name, App.Settings.IsChildSession);   // no Invite / Donate for a child's own login
                if (show == item.Shown) continue;
                item.Shown = show;
                item.Button.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                changed = true;
            }
            if (changed) RequestLayout();
        }

        static bool Measured(float v) => !float.IsNaN(v) && v > 0;

        // ---- The layout pass (fix 2 Dec 2026: no recursive layout) ----
        //
        // One pass per visible size or content change, scheduled for the next frame (never inside a layout callback). It
        // reads only the visible size and text measurements (which lay nothing out) and never the size of anything it
        // changes: the top bar, pills, greeting and bar sizes are computed (HomeLayout). Everything on the ring is placed
        // absolutely from HomeRing. A guard re-computes the plan one frame later at the same size: if it differs, the
        // layout would keep moving; that is logged once.

        float lastWidth = float.NaN, lastHeight = float.NaN;
        bool layoutQueued, verifyQueued;
        int spinStatusLength = -1;
        List<float> appliedPlan;
        static bool unstableWarned;
        Button[] topPills;

        void OnViewportSize()
        {
            var view = scroll.contentViewport.layout;
            if (!Measured(view.width) || !Measured(view.height)) return;
            if (!HomeLayout.SizeChanged(lastWidth, lastHeight, view.width, view.height)) return;   // same size: nothing to do
            lastWidth = view.width;
            lastHeight = view.height;
            RequestLayout();
        }

        /// <summary>One layout pass on the next frame (several requests in the same frame make one pass).</summary>
        void RequestLayout()
        {
            if (layoutQueued || Root == null || IsDestroyed) return;
            layoutQueued = true;
            Root.schedule.Execute(() =>
            {
                layoutQueued = false;
                LayoutPass(apply: true);
            });
        }

        /// <summary>
        /// Computes the whole Home layout for the current size and texts and (with <paramref name="apply"/>) sets it.
        /// Returns the plan's values (the guard compares two passes), or null when there is nothing to lay out yet.
        /// </summary>
        List<float> LayoutPass(bool apply)
        {
            if (Root?.panel == null || IsDestroyed) return null;
            float w = lastWidth, h = lastHeight;
            if (!Measured(w) || !Measured(h)) return null;
            var plan = new List<float>();
            float column = Mathf.Min(w, HomeRing.Input.DefaultMaxWidth);
            bool compact = HomeRing.CompactTopBar(w, h);
            plan.Add(compact ? 1f : 0f);
            if (apply) Root.EnableInClassList(CompactClass, compact);
            bool slim = HomeLayout.SlimGreeting(w, h);
            if (apply) Root.EnableInClassList(NarrowClass, HomeLayout.Narrow(column));

            // Bottom bar: its height from its width (the client's picture, never stretched).
            float barWidth = Mathf.Min(w - 2f * HomeLayout.SidePadding, HomeRing.Input.DefaultMaxWidth);
            float barHeight = BarHeightFor(barWidth);
            plan.Add(barHeight);
            if (apply) LayoutBar(barWidth, barHeight);

            // Top bar (computed, not read) and its pills.
            float topBottom = TopBlockHeight(column, compact, out float nameSize);
            plan.Add(topBottom);
            plan.Add(nameSize);
            if (apply) username.style.fontSize = nameSize;
            FitPills(column, compact, plan, apply);

            // The greeting: font from the width (two lines at most), height from the font.
            bool hasGreeting = greetingRow.style.display != DisplayStyle.None && !string.IsNullOrEmpty(greeting.text);
            float aboveWidth = column - 2f * HomeRing.SideMargin;
            var greet = GreetingFor(aboveWidth, GreetingFontAbove, hasGreeting, slim);
            float greetHeight = greet.Height;
            // Explore: the sign-up banner right under the greeting; the scene keeps room for both (one block).
            bool hasBanner = signupBanner.style.display != DisplayStyle.None;
            float bannerHeight = BannerHeightFor(aboveWidth, hasBanner);
            var input = new HomeRing.Input
            {
                Width = w, Height = h, BarClear = barHeight, TopBottom = topBottom + HomeRing.LineBlock(w),   // the divider line right below the top bar
                GreetingHeight = HomeLayout.Stack(greetHeight, bannerHeight), StatusHeight = PillHeight,
                EvenlySpaced = App.Settings.IsChildSession,   // no Invite / Donate there: the others share the ring without gaps
            };
            float pillScale = HomeRing.StatusScaleFor(column);
            foreach (var item in ringItems)
            {
                int i = (int)item.Icon.Spot;
                input.Shown[i] = item.Shown;
                bool pill = item.Shown && item.Pill != null && item.Pill.style.display != DisplayStyle.None && !string.IsNullOrEmpty(item.Pill.text);
                input.StatusWidth[i] = pill ? TextWidth(item.Pill.text, PillFont) + 2f * PillPadding : 0f;
            }
            var scene = HomeRing.For(input);
            if (scene.HeroAbove && scene.ContentHeight > h + HomeLayout.SizeTolerance && hasGreeting)
            {
                // It would scroll (a phone in landscape, a long greeting): inside the ring with the smaller font may fit on one screen.
                float above = input.GreetingHeight;
                input.GreetingHeight = HomeLayout.Stack((slim ? HomeLayout.SlimGreetingFont : HomeGreetingFit.MaxLines * GreetingFontInside) * HomeLayout.LineHeight, bannerHeight);
                var inside = HomeRing.For(input);
                if (!inside.HeroAbove && inside.ContentHeight < scene.ContentHeight) scene = inside;
                else input.GreetingHeight = above;
            }
            if (!scene.HeroAbove && (hasGreeting || hasBanner))
            {
                // Inside the ring: the narrower row and the smaller font; planned again with that height until it fits.
                scene = HomeGreetingFit.Settle(input, scene, width => GreetingFor(width, GreetingFontInside, hasGreeting, slim),
                    width => BannerHeightFor(width, hasBanner), out greet, out bannerHeight);
                greetHeight = greet.Height;
            }
            float greetSize = greet.Size;
            if (scene.Image.IsEmpty) return null;
            Add(plan, scene, greetSize);
            plan.Add(greetHeight);
            plan.Add(bannerHeight);
            plan.Add(greet.Decorated ? 1f : 0f);
            plan.Add(greet.TextWidth);
            if (!apply) return plan;
            Root.EnableInClassList(SlimGreetingClass, !greet.Decorated);

            hubContent.style.height = scene.ContentHeight;
            background.Place(scene.Image, HomeRing.HeaderFor(w, topBottom));
            pillScale = scene.StatusScale;
            foreach (var item in ringItems)
            {
                if (!item.Shown) continue;
                Place(item.Button, scene.Icons[(int)item.Icon.Spot]);
                if (item.Icon.Picture == null)   // News: our label under the frame, the size of the client's label text
                    item.Button.Q<Label>(item.Icon.Name + "-label").style.fontSize = Mathf.Clamp(scene.IconSize * 0.11f, 9f, 13f);
                if (item.Pill == null) continue;
                float ph = PillHeight * pillScale;
                item.Pill.style.height = ph;
                item.Pill.style.fontSize = PillFont * pillScale;
                item.Pill.style.paddingLeft = item.Pill.style.paddingRight = PillPadding * pillScale;
                item.Pill.style.borderTopLeftRadius = item.Pill.style.borderTopRightRadius =
                    item.Pill.style.borderBottomLeftRadius = item.Pill.style.borderBottomRightRadius = ph / 2f;
            }
            var card = scene.Card;
            Place(featured, card);
            float fw = card.Width / HomeRing.FrameWidth, fh = card.Height / HomeRing.FrameHeight;   // the picture with its glow margins
            featuredFrame.style.width = fw;
            featuredFrame.style.height = fh;
            featuredFrame.style.left = -HomeRing.FrameLeft * fw;
            featuredFrame.style.top = -HomeRing.FrameTop * fh;
            featuredTitle.style.fontSize = HomeLayout.FeaturedTitleFont(card, TextWidth(featuredTitle.text, 1f));   // one line inside the frame
            featuredSoon.style.fontSize = HomeLayout.FeaturedSoonFontFor(card, TextWidth(featuredSoon.text, 1f));
            var logo = scene.Logo;
            Place(homeLogo, logo);
            // The dark glow reaches a little past the logo (an ellipse, no edge).
            Place(logoShade, new HomeRing.Box(logo.X - logo.Width * 0.12f, logo.Y - logo.Height * 0.18f, logo.Width * 1.24f, logo.Height * 1.36f));
            // Above the ring (tall phones), inside it between the side icons, or beside it (wider than tall); the banner (Explore) right below it.
            var g = scene.Greeting;
            Place(greetingRow, new HomeRing.Box(g.X, g.Y, scene.GreetingWidth, greetHeight));
            greetingRow.style.width = scene.GreetingWidth;   // inside the ring: the room between the side icons
            greeting.style.fontSize = greetSize;
            greeting.style.width = greet.TextWidth;   // planned, never sized by its own text (HomeGreetingFit.Plan.TextWidth)
            if (hasBanner)
            {
                signupBannerText.style.fontSize = HomeLayout.BannerFontFor(TextWidth(signupBannerText.text, HomeLayout.BannerFont), scene.GreetingWidth);
                Place(signupBanner, new HomeRing.Box(g.X, g.Y + (greetHeight > 0 ? greetHeight + HomeRing.HeroGap : 0f), scene.GreetingWidth, bannerHeight));
            }

            appliedPlan = plan;
            VerifyNextFrame();
            return plan;
        }

        static void Add(List<float> plan, HomeRing.Scene scene, float greetSize)
        {
            void Box(HomeRing.Box b) { plan.Add(b.X); plan.Add(b.Y); plan.Add(b.Width); plan.Add(b.Height); }
            plan.Add(scene.ContentHeight);
            plan.Add(scene.IconSize);
            Box(scene.Image);
            foreach (var b in scene.Icons) Box(b);
            foreach (var b in scene.Status) Box(b);
            Box(scene.Card);
            Box(scene.Logo);
            Box(scene.Greeting);
            plan.Add(scene.GreetingWidth);
            plan.Add(greetSize);
        }

        /// <summary>
        /// The guard: one frame after a pass, the same size must give the same plan. A difference means something the
        /// pass reads moved because of what it set (a layout loop in the making): logged once, never re-applied here.
        /// </summary>
        void VerifyNextFrame()
        {
            if (verifyQueued) return;
            verifyQueued = true;
            Root.schedule.Execute(() =>
            {
                verifyQueued = false;
                if (layoutQueued) return;   // a text changed meanwhile: a new pass is coming, nothing to compare
                var again = LayoutPass(apply: false);
                if (again == null || appliedPlan == null || HomeLayout.Same(appliedPlan, again) || unstableWarned) return;
                unstableWarned = true;
                Debug.LogWarning("Home: a second layout pass at the same size would change the layout (not applied)");
            }).ExecuteLater(50);
        }

        /// <summary>A text's width at <paramref name="size"/> (Noto Sans Bold, measured with the always-present Sparks label).</summary>
        float TextWidth(string text, float size)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            float current = sparksBalance.resolvedStyle.fontSize;
            float measured = current > 0 ? sparksBalance.MeasureTextSize(text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x : 0f;
            if (!Measured(measured)) return text.Length * 0.58f * size;   // before the first style pass: an estimate
            return measured * size / current;
        }

        /// <summary>
        /// The top block's height: computed from HomeHub.uss sizes and text measurement (never read back), with the
        /// username's font size (one line). The divider line goes right below it.
        /// </summary>
        float TopBlockHeight(float column, bool compact, out float nameSize)
        {
            float height = compact ? 0f : HomeLayout.TopPadding, below = 0f;
            nameSize = compact ? HomeLayout.NameFontCompact : HomeLayout.NameFont;
            if (parentMode.style.display != DisplayStyle.None) below += LineOf(parentMode, column);
            if (homeOffline.style.display != DisplayStyle.None) below += LineOf(homeOffline, column);
            if (profileCard.style.display != DisplayStyle.None)
            {
                nameSize = HomeLayout.NameSize(compact, TextWidth(username.text, nameSize), HomeLayout.NameWidth(column, compact));
                height = HomeLayout.TopBarHeight(compact, nameSize * HomeLayout.LineHeight);
                if (sparksOffline.style.display != DisplayStyle.None) below += LineOf(sparksOffline, column);
            }
            return height + below;
        }

        /// <summary>A wrapping label's height in the column (text measurement only) + its margins.</summary>
        static float LineOf(Label label, float column)
        {
            if (string.IsNullOrEmpty(label.text)) return 0f;
            var s = label.resolvedStyle;
            float size = s.fontSize > 0 ? s.fontSize : 14f;
            var measured = label.MeasureTextSize(label.text, column - 2f * HomeLayout.SidePadding, VisualElement.MeasureMode.AtMost, 0, VisualElement.MeasureMode.Undefined);
            float height = Measured(measured.y) ? measured.y : size * HomeLayout.LineHeight;
            return height + s.marginTop + s.marginBottom;
        }

        /// <summary>The greeting's font and height in a row <paramref name="rowWidth"/> wide (≤ 2 lines, <see cref="HomeGreetingFit.For"/>).</summary>
        HomeGreetingFit.Plan GreetingFor(float rowWidth, float baseSize, bool shown, bool slim)
        {
            var plan = HomeGreetingFit.For(shown ? greeting.text : null, text => TextWidth(text, 1f), rowWidth, baseSize, slim);
            return HomeGreetingFit.Checked(plan, rowWidth, GreetingLines);
        }

        /// <summary>
        /// The lines the greeting really takes at a font size in a box this wide, measured with its own label (text
        /// measurement only, nothing is laid out). Measured at the label's font of the moment with the width scaled to it, so
        /// the answer does not depend on what the last pass set. 0 before the first style pass.
        /// </summary>
        int GreetingLines(float size, float width)
        {
            float current = greeting.resolvedStyle.fontSize;
            if (!Measured(current) || !Measured(size) || !Measured(width)) return 0;
            float one = greeting.MeasureTextSize(greeting.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).y;
            float all = greeting.MeasureTextSize(greeting.text, width * current / size, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined).y;
            return Measured(one) && Measured(all) ? Mathf.Max(1, Mathf.RoundToInt(all / one)) : 0;
        }

        /// <summary>The Explore banner's height at <paramref name="width"/> (computed from its text, never read back); 0 when hidden.</summary>
        float BannerHeightFor(float width, bool shown) =>
            shown ? HomeLayout.BannerHeight(TextWidth(signupBannerText.text, HomeLayout.BannerFont), width) : 0f;

        /// <summary>
        /// The pills' texts on one line: each pill is a third of the row (HomeLayout.PillWidth); the full form shrunk to
        /// ≥ 75 %, else the short form (the number next to its icon) — HomePills.Choose. Texts measured, nothing read back.
        /// </summary>
        void FitPills(float column, bool compact, List<float> plan, bool apply)
        {
            int shown = 0;
            foreach (var pill in topPills)
                if (pill.style.display != DisplayStyle.None) shown++;
            if (HomeLayout.Narrow(column))
            {
                FitNarrowPills(column, shown, plan, apply);
                return;
            }
            float room = HomeLayout.PillTextRoom(column, compact, shown);   // Explore: two pills, each half of the row
            float textSize = compact ? PillTextCompactFont : PillTextFont;
            foreach (var pill in topPills)
            {
                if (pill.style.display == DisplayStyle.None) continue;
                var labels = PillNeeds(pill, textSize, out float neededFull, out float neededShort);
                // The streak always reads "3 Day Streak" (shrunk to fit), never the number alone.
                float scale;
                bool full = pill == streakPillButton
                    ? HomePills.FitAlwaysFull(room, neededFull, out scale)
                    : HomePills.Choose(room, neededFull, neededShort, out scale);
                plan.Add(full ? 1f : 0f);
                plan.Add(scale);
                if (!apply) continue;
                pill.style.flexGrow = pill.style.flexShrink = StyleKeyword.Null;   // equal thirds (HomeHub.uss)
                pill.style.flexBasis = StyleKeyword.Null;
                ShowPill(pill, labels, full, textSize, scale);
            }
        }

        /// <summary>A pill's texts on one line at <paramref name="textSize"/>: the full form's and the short form's width.</summary>
        List<Label> PillNeeds(Button pill, float textSize, out float neededFull, out float neededShort)
        {
            neededFull = neededShort = 0f;
            var labels = pill.Query<Label>().ToList();
            foreach (var label in labels)
            {
                bool chip = label.ClassListContains("home-soon");
                float size = chip ? SoonFont : textSize;
                float width = TextWidth(label.text, size) + (chip ? 2f * 6f + 2f : 0f) + HomeLayout.PillIconGap;
                if (!label.ClassListContains(ShortClass)) neededFull += width;
                if (!label.ClassListContains(FullClass)) neededShort += width;
            }
            return labels;
        }

        static void ShowPill(Button pill, List<Label> labels, bool full, float textSize, float scale)
        {
            pill.EnableInClassList(ShortPillClass, !full);   // the short form: the number next to its icon (tooltip: full text)
            foreach (var label in labels)
                label.style.fontSize = (label.ClassListContains("home-soon") ? SoonFont : textSize) * scale;
        }

        /// <summary>
        /// Narrow screens (30 Dec 2026): each pill as wide as its texts need, one font size for the row; "Sparks" hides first
        /// (the number stays), the streak always reads "3 Day Streak" (HomePillRow).
        /// </summary>
        void FitNarrowPills(float column, int shown, List<float> plan, bool apply)
        {
            if (shown == 0) return;
            var pills = new List<Button>();
            foreach (var pill in topPills)
                if (pill.style.display != DisplayStyle.None) pills.Add(pill);
            float[] needFull = new float[shown], needShort = new float[shown];
            var full = new bool[shown];
            var labels = new List<Label>[shown];
            for (int i = 0; i < shown; i++)
            {
                labels[i] = PillNeeds(pills[i], HomeLayout.NarrowPillFont, out needFull[i], out needShort[i]);
                if (pills[i] == streakPillButton) needShort[i] = needFull[i];   // no short form
            }
            float room = HomeLayout.NarrowPillsRoom(column, shown), scale = HomePillRow.Share(room, needFull, needShort, full), all = 0f;
            for (int i = 0; i < shown; i++) all += full[i] ? needFull[i] : needShort[i];
            for (int i = 0; i < shown; i++)
            {
                float width = HomePillRow.Width(full[i] ? needFull[i] : needShort[i], scale, room, all, shown);
                plan.Add(full[i] ? 1f : 0f);
                plan.Add(scale);
                plan.Add(width);
                if (!apply) continue;
                pills[i].style.flexGrow = pills[i].style.flexShrink = 0f;
                pills[i].style.flexBasis = width;
                ShowPill(pills[i], labels[i], full[i], HomeLayout.NarrowPillFont, scale);
            }
        }

        static void Place(VisualElement e, HomeRing.Box b)
        {
            e.style.left = b.X;
            e.style.top = b.Y;
            e.style.width = b.Width;
            e.style.height = b.Height;
        }

        /// <summary>Featured Today: Coming Soon until quizzes exist (M3). Ready to open the featured content then.</summary>
        void OpenFeatured()
        {
            Motion.TapBounce(featured);
            ComingSoon();
        }

        // ---- Bottom bar ----

        NavItem BuildNavItem(HomeIcons.Icon icon, VisualElement row)
        {
            var item = new NavItem { Icon = icon };
            var button = new Button { name = icon.Name, tooltip = Loc.Get(icon.LabelKey) };
            button.AddToClassList("home-tap");
            button.AddToClassList("home-nav__item");
            if (icon.Name == TabHome) button.AddToClassList("home-nav__item--home");
            var glow = new VisualElement { pickingMode = PickingMode.Ignore };
            glow.AddToClassList(BrandArt.GlowClass);
            glow.AddToClassList("home-nav__glow");
            button.Add(glow);
            var pill = new VisualElement { pickingMode = PickingMode.Ignore };
            pill.AddToClassList(BrandArt.OrangeFillClass);
            pill.AddToClassList("home-nav__pill");
            button.Add(pill);
            item.Picture = new VisualElement { pickingMode = PickingMode.Ignore };
            item.Picture.AddToClassList("home-nav__icon");
            ShowNavPicture(item);
            button.Add(item.Picture);
            var label = new Label { name = icon.Name + "-label", pickingMode = PickingMode.Ignore };
            label.AddToClassList("home-nav__label");
            label.AddToClassList("text-fit--off");
            button.Add(label);
            if (icon.ComingSoon)
            {
                var soon = new Label { pickingMode = PickingMode.Ignore };
                soon.AddToClassList("home-soon");
                soon.AddToClassList("home-nav__soon");
                SetText(soon, "home.soon_chip");
                button.Add(soon);
            }
            if (IsExplore && ExploreHomeRules.NeedsAccount(icon.Name)) AddLock(button, "home-nav__lock");
            BrandArt.Apply(button);
            button.clicked += () =>
            {
                Motion.TapBounce(item.Picture, item.Icon.ScaleIn(AppLanguage, item.Icon.Name == selectedTab, PictureExists));
                OnTab(icon);
            };
            row.Add(button);
            item.Button = button;
            return item;
        }

        void OnTab(HomeIcons.Icon icon)
        {
            if (icon.Name == TabLearn || icon.Name == TabPlay)   // their own page (Play: Coming Soon for now); the selection stays on Home
            {
                if (App.Screens.Current != this) return;   // a double tap opens one
                App.Screens.Push(icon.Name == TabLearn ? new LearnScreen() : (AppScreen)new PlayScreen());
                return;
            }
            if (icon.ComingSoon) { ComingSoon(); return; }
            if (IsExplore && ExploreHomeRules.NeedsAccount(icon.Name)) { AskSignUp(); return; }   // Dressup needs an account
            if (IsExplore && icon.Name == TabMore) { App.Screens.Push(new ExploreSettingsScreen()); return; }   // More = Explore Settings
            switch (icon.Name)
            {
                case TabHome:
                    CloseMore();
                    scroll.scrollOffset = Vector2.zero;
                    break;
                case TabDressUp:
                    OpenDressUp();
                    break;
                case TabMore:
                    OpenMore();
                    break;
            }
        }

        /// <summary>The selected tab: Home = the client's orange button; any other = its white icon on the orange pill.</summary>
        void SelectTab(string name)
        {
            selectedTab = name;
            foreach (var item in navItems)
            {
                item.Button.EnableInClassList("home-nav__item--selected", item.Icon.Name == name);
                ShowNavPicture(item);   // the selected look in the app language
            }
        }

        /// <summary>The bar from its width (the layout pass): the client's pill fills it, its glow margins reach outside.</summary>
        void LayoutBar(float width, float height)
        {
            bottomNav.style.width = width;
            bottomNav.style.height = height;
            float imageWidth = width / BarPillWidth, imageHeight = imageWidth / BarAspect;
            navBar.style.width = imageWidth;
            navBar.style.height = imageHeight;
            navBar.style.left = -BarPillLeft * imageWidth;
            navBar.style.top = -BarPillTop * imageHeight;
        }

        // ---- Overlays ----

        static bool IsOpen(VisualElement overlay) => overlay != null && overlay.style.display == DisplayStyle.Flex;

        static void CloseOnScrimTap(VisualElement overlay, Action close) =>
            overlay.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.target == overlay) close();   // a tap on the dim area, not on the card
            });

        static void ShowOverlay(VisualElement overlay, VisualElement card)
        {
            overlay.style.display = DisplayStyle.Flex;
            Motion.FadeIn(overlay);
            Motion.PopIn(card);
        }

        void OpenStreak()
        {
            ShowRewards();
            ShowOverlay(streakPopup, Q<VisualElement>("streak-card"));
        }

        void CloseStreak() => streakPopup.style.display = DisplayStyle.None;

        void OpenMore()
        {
            SelectTab(TabMore);
            ShowMusic();
            ShowOverlay(moreSheet, Q<VisualElement>("more-card"));
        }

        void CloseMore()
        {
            if (moreSheet == null) return;
            moreSheet.style.display = DisplayStyle.None;
            SelectTab(TabHome);
            RequestMilestone();   // it waited for the sheet
        }

        void FromMore(Action open)
        {
            CloseMore();
            open();
        }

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
            if (current > 0)
            {
                SetText(streakDays, "home.streak_days", SparksText.Number(current));
                SetText(streakPill, "home.streak_pill", SparksText.Number(current));
            }
            else
            {
                SetText(streakDays, "home.streak_none");
                SetText(streakPill, "home.streak_pill_none");
            }
            streakPillButton.tooltip = streakPill.text;
            RequestLayout();   // the streak text decides the pill's font (FitPills)
            int lit = StreakRules.LitDots(current);
            for (int i = 0; i < streakDots.childCount; i++) streakDots[i].EnableInClassList("home-streak__dot--lit", i < lit);

            bool hasBonus = s != null && s.unclaimed > 0;
            streakPillButton.EnableInClassList("home-pill--bonus", hasBonus);   // a bonus is waiting: the pill glows orange
            streakUnclaimed.style.display = hasBonus ? DisplayStyle.Flex : DisplayStyle.None;
            if (hasBonus) SetText(streakUnclaimed, Plural.Key("home.streak_unclaimed", s.unclaimed), SparksText.Number(s.unclaimed));
            bool hasNext = s != null && s.nextDayBonus > 0;
            streakNext.style.display = hasNext ? DisplayStyle.Flex : DisplayStyle.None;
            if (hasNext) SetText(streakNext, Plural.Key(s.checkedInToday ? "home.streak_next_tomorrow" : "home.streak_next_today", s.nextDayBonus), SparksText.Number(s.nextDayBonus));

            claimButton.style.display = hasBonus ? DisplayStyle.Flex : DisplayStyle.None;
            claimButton.SetEnabled(StreakRules.CanClaim(s, Offline, false));   // offline: "Connect to the internet" below
            streakConnect.style.display = hasBonus && Offline ? DisplayStyle.Flex : DisplayStyle.None;
            bool lost = StreakRules.ShowsLost(s);
            streakLost.style.display = lost ? DisplayStyle.Flex : DisplayStyle.None;
            if (lost) SetText(streakLost, Plural.Key("home.streak_lost", s.lostUnclaimed), SparksText.Number(s.lostUnclaimed));
            ShowMilestones(s);
        }

        // ---- Streak milestones (client, Dec 2026; the server pays them, the app only shows them) ----

        /// <summary>The "Next milestone" card in the streak card: what is next, the progress bar, the days left and the badges.</summary>
        void ShowMilestones(StreakView s)
        {
            bool shows = StreakRules.ShowsMilestones(s);
            milestoneCard.style.display = shows ? DisplayStyle.Flex : DisplayStyle.None;
            if (!shows) return;
            var next = s.nextMilestone;
            var forNext = next != null ? DisplayStyle.Flex : DisplayStyle.None;
            milestoneTitle.style.display = forNext;
            milestoneTrack.style.display = forNext;
            milestoneLeft.style.display = forNext;
            // None next, but one added later below the streak was never paid: only the badges.
            milestoneNext.style.display = next != null || StreakRules.AllMilestonesReached(s) ? DisplayStyle.Flex : DisplayStyle.None;
            if (next == null) SetText(milestoneNext, "streak.milestone_all");
            else
            {
                if (next.sparks > 0) SetText(milestoneNext, Plural.Key("streak.milestone_next", next.sparks), SparksText.Number(next.day), SparksText.Number(next.sparks));
                else SetText(milestoneNext, "streak.milestone_next_plain", SparksText.Number(next.day));
                milestoneBar.style.width = Length.Percent(100f * StreakRules.MilestoneProgress(s.currentStreak, next.day));
                SetText(milestoneLeft, StreakRules.DaysLeftKey(next.daysLeft), SparksText.Number(next.daysLeft));
            }
            milestoneBadges.Clear();
            foreach (var (day, sparks, state) in StreakRules.MilestoneBadges(s)) milestoneBadges.Add(MilestoneBadge(day, sparks, state));
        }

        /// <summary>One milestone: the day in a pill (reached = gold + tick, next = orange, later = dimmed), its Sparks under it.</summary>
        static VisualElement MilestoneBadge(int day, int sparks, MilestoneState state)
        {
            var item = new VisualElement { pickingMode = PickingMode.Ignore };
            item.AddToClassList("home-milestone__item");
            item.EnableInClassList("home-milestone__item--reached", state == MilestoneState.Reached);
            item.EnableInClassList("home-milestone__item--next", state == MilestoneState.Next);
            item.EnableInClassList("home-milestone__item--later", state == MilestoneState.Later);
            var badge = new VisualElement { pickingMode = PickingMode.Ignore };
            badge.AddToClassList("home-milestone__badge");
            var number = new Label(SparksText.Number(day)) { pickingMode = PickingMode.Ignore };
            number.AddToClassList("home-milestone__badge-text");
            number.AddToClassList(TextFit.OptOutClass);
            badge.Add(number);
            if (state == MilestoneState.Reached) badge.Add(new ArtElement("check", 14f) { pickingMode = PickingMode.Ignore });
            item.Add(badge);
            if (sparks > 0)
            {
                var reward = new Label(Loc.Count("congrats.sparks", sparks, SparksText.Number(sparks))) { pickingMode = PickingMode.Ignore };
                reward.AddToClassList("home-milestone__sparks");
                reward.AddToClassList(TextFit.OptOutClass);
                item.Add(reward);
            }
            return item;
        }

        /// <summary>Looks for a milestone to celebrate on a later frame: never while screens are still being switched.</summary>
        void RequestMilestone(int delayMs = 0)
        {
            if (!IsExplore) Root.schedule.Execute(MaybeCelebrateMilestone).ExecuteLater(delayMs);
        }

        /// <summary>
        /// A paid milestone waits for its celebration and Home is on top (a game or quiz is never interrupted): the
        /// full-screen celebration, once per milestone and app session (<see cref="MilestoneCelebrations"/>).
        /// </summary>
        void MaybeCelebrateMilestone()
        {
            if (!Visible || App.Home == null || App.Screens.Current != this || claiming || IsOpen(moreSheet)) return;
            var id = PlayingId;
            var milestone = App.Home.Milestones.Take(id);
            if (milestone != null) App.Screens.Push(new StreakMilestoneScreen(id, milestone));
        }

        void ShowSpinStatus()
        {
            var id = PlayingId;
            var spin = id > 0 ? App.Home?.CachedSpin(id) : null;
            bool ready = false;
            bool wasShown = spinStatus.style.display != DisplayStyle.None;
            if (spin == null) spinStatus.style.display = DisplayStyle.None;
            else
            {
                spinStatus.style.display = DisplayStyle.Flex;
                if (spin.available)
                {
                    ready = !Offline;
                    SetText(spinStatus, Offline ? "home.connect" : "home.spin_free");
                }
                else
                {
                    var left = SpinRules.Remaining(spin.nextAvailableAt, App.Home.ServerNow);
                    if (left <= TimeSpan.Zero)
                    {
                        ready = true;
                        SetText(spinStatus, "home.spin_free");
                        if (!Offline) _ = App.Home.RefreshSpin(id);   // the server decides that it is available again
                    }
                    else SetText(spinStatus, "home.spin_next", SpinRules.Countdown(left));
                }
            }
            spinStatus.EnableInClassList("home-status--wait", !ready);
            SetSpinGlow(ready);
            // The card makes room for the pill: re-plan when it appears / disappears or its text gets longer or shorter.
            int length = spinStatus.style.display == DisplayStyle.None ? 0 : spinStatus.text?.Length ?? 0;
            if (wasShown != (spinStatus.style.display != DisplayStyle.None) || length != spinStatusLength) RequestLayout();
            spinStatusLength = length;
        }

        /// <summary>The ready spin glows and breathes gently (still with reduce motion: Motion.Breathe).</summary>
        void SetSpinGlow(bool ready)
        {
            var item = ringItems.Find(i => i.Icon.Name == HomeIcons.SpinName);
            if (item == null) return;
            item.Glow.style.display = ready ? DisplayStyle.Flex : DisplayStyle.None;
            if (ready && spinPulse == null) spinPulse = Motion.Breathe(item.Glow, AnimationConfig.HomePulseScale, 0.55f, AnimationConfig.HomePulse);
            else if (!ready && spinPulse != null)
            {
                spinPulse.Dispose();
                spinPulse = null;
            }
        }

        /// <summary>
        /// The Daily Spin popup: Home is on top, a profile is playing (never the parent area), the server says the free
        /// spin is ready → the wheel opens by itself, once per profile per app session (SpinPopupSession).
        /// </summary>
        void MaybeOpenSpin()
        {
            var id = PlayingId;
            if (!Visible || App.Screens.Current != this || IsOpen(moreSheet) || IsOpen(streakPopup)) return;
            if (App.Home != null && App.Home.Milestones.IsWaiting(id)) return;   // the celebration first; the wheel when Home is back
            if (SpinPopupSession.Current.TryClaim(id, App.Home?.CachedSpin(id), Offline)) App.Screens.Push(new DailySpinScreen(id));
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

        /// <summary>Dress Up (chunk 2.5B, bottom bar): only for the profile playing here.</summary>
        void OpenDressUp()
        {
            if (PlayingId <= 0) return;
            SelectTab(TabDressUp);
            App.Screens.Push(new DressUpScreen());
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
                App.Shell.Toast(Loc.Count(SparksText.AddedKey, r?.claimed ?? 0, SparksText.Number(r?.claimed ?? 0)));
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
                if (!IsDestroyed)
                {
                    ShowRewards();
                    RequestMilestone();   // a milestone this claim reached
                }
            }
        }

        // ---- News ----

        string NewsLanguage => Loc.Language;   // news follows the app (menu) language, not the content language

        /// <summary>The News icon's tooltip: the newest title (pinned first) in the app language.</summary>
        void ShowNews()
        {
            if (IsDestroyed) return;
            var item = ringItems.Find(i => i.Icon.Name == HomeIcons.NewsName);
            if (item == null) return;
            var items = NewsRules.Ordered(App.Home?.Cache.News?.items);
            item.Button.tooltip = items.Count > 0 ? NewsRules.Text(items[0].title, NewsLanguage) : Loc.Get("home.section_news");
        }

        // ---- Explore mode (3 Dec 2026) ----

        /// <summary>
        /// Explore: the device's Explore profile (nothing from the server): avatar, nickname, the "Explore mode" chip, the
        /// local Explore Sparks; every ring icon is shown (Spin and Invite with a lock), no spin status, no student card.
        /// </summary>
        void RefreshExplore()
        {
            ShowLabels();
            ShowNews();
            ShowMusic();
            var profile = App.Explore?.Current;
            if (profile == null) return;   // left Explore mode: Settings has already moved on to Welcome
            profileCard.style.display = DisplayStyle.Flex;
            parentMode.style.display = DisplayStyle.None;
            homeOffline.style.display = DisplayStyle.None;
            sparksOffline.style.display = DisplayStyle.None;
            ShowRingItems(hasProfile: true, DonateRules.Shows(App.Config?.donateUrl));
            ShowSpinStatus();   // no server profile: no status pill, no glow
            username.text = profile.nickname;   // the user's own text, not a translation
            avatar.Set(profile.avatarId);
            sparksBalance.text = SparksText.Number(ExploreHomeRules.Sparks(profile));   // earned − spent on this device
            sparksChip.tooltip = Loc.Get("sparks.chip_label");
            ShowGreeting(force: true);
            RequestLayout();
        }

        /// <summary>Sign Up from Explore (the existing flow: About You, then the Explore data is carried over).</summary>
        void OpenSignUp() => App.Screens.Push(new AboutYouScreen());

        /// <summary>Explore: something that needs an account was tapped → "Create a free account" (Sign Up / Not now).</summary>
        async void AskSignUp()
        {
            bool signUp = await App.Shell.Confirm(Loc.Get("explore.locked_title"), Loc.Get("explore.locked_message"),
                Loc.Get("explore.locked_signup"), Loc.Get("explore.locked_later"));
            if (signUp && !IsDestroyed) OpenSignUp();
        }

        /// <summary>The small lock on an icon that needs an account in Explore mode (a navy disc with the gold edge).</summary>
        static void AddLock(VisualElement button, string placeClass)
        {
            var badge = new VisualElement { pickingMode = PickingMode.Ignore };
            badge.AddToClassList("home-lock");
            badge.AddToClassList(placeClass);
            var art = new ArtElement("lock", 0) { pickingMode = PickingMode.Ignore };
            art.AddToClassList("home-lock__art");
            badge.Add(art);
            button.Add(badge);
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
            // Explore: no account and no known age → the parental gate, like the web links in Explore Settings.
            if (IsExplore) App.Screens.Push(new ParentalGateScreen(Open));
            else if (!DonateRules.NeedsPin(App.Settings.IsParent, App.Settings.ActiveProfile)) Open();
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
            celebrationPopup.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;
            SetText(celebrationTitle, StudentCelebration.TitleKey(profile.studentStatus));
            int sparks = StudentCelebration.SparksFor(profile.studentStatus, StudentRewards.From(App.Config));
            SetText(celebrationSparks, Plural.Key(SparksText.AddedKey, sparks), SparksText.Number(sparks));
            if (wasShown) return;
            Motion.Celebrate(celebration);   // glow + petals once, when it appears
            App.PlaySound(SoundEffect.Reward);
            _ = App.RefreshSparks();          // a reward: the balance changed on the server
        }

        void DismissCelebration()
        {
            App.StudentCelebration?.Dismiss(App.Settings.ActiveProfile);
            celebration.style.display = DisplayStyle.None;
            celebrationPopup.style.display = DisplayStyle.None;
        }
    }
}
