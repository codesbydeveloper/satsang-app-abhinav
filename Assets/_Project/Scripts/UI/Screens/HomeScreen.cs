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
    /// sky colours above it on tall phones (phone fit); the ring icons on its gold ring (same transform, 10 dp inside the
    /// screen, Donate above the Mandir's flag), the gold status pills under their labels, the logo (white "Satsang",
    /// home_logo_dark_bg) on a soft dark glow and the greeting above the ring when there is room (else inside it), and
    /// Featured Today in the ring's centre; the bottom bar (home_bottom_bar) is fixed over the bottom; pill texts never wrap. Top bar: the avatar in the client's
    /// frame, username, age group (from the server) and Music (→ Music &amp; sounds); pills: Sparks (→ My Sparks),
    /// Leaderboard rank (Coming Soon), Streak ("1 Day Streak" → the streak card: day dots, Claim, the gentle note). Logo
    /// + greeting by local time. The ring (<see cref="HomeRing"/>, never overlapping): Daily Spark Spin ("Free Spin
    /// Ready!" or the countdown in server time), Daily Challenge, Quizzes, Puzzles (Coming Soon), News &amp; Updates, Invite
    /// Friends, Donate (only with a donateUrl; a child needs the Parent PIN) around the Featured Today card (Coming Soon
    /// until quizzes exist, M3). Bottom bar: Home, Learn / Play (Coming Soon), Dressup (→ Dress Up), More (Settings,
    /// Feedback, My Sparks, Music, Switch player, Customize Profile Avatar (Coming Soon)). When Home opens and the free
    /// spin is ready, the Daily Spin screen opens by itself once per profile per app session
    /// (<see cref="SpinPopupSession"/>). Opening / returning counts today for the playing profile's streak. Offline: the
    /// saved data, Spin / Claim wait for the internet. A parent in parent mode has no active profile: the top bar and the
    /// spin are hidden. Icons whose picture already shows its (English) label hide our own label
    /// (<see cref="HomeIcons.Icon.TextInImage"/>, one flag per icon).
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

        /// <summary>Top-bar pill texts at full size (dp; HomeHub.uss .home-pill__text, compact, .home-soon) and the greeting.</summary>
        const float PillTextFont = 15f, PillTextCompactFont = 13f, SoonFont = 11f, GreetingFontAbove = 22f, GreetingFontInside = 18f;
        const string FullClass = "home-pill__full", ShortClass = "home-pill__short", ShortPillClass = "home-pill--short";
        float greetingBase = GreetingFontAbove;

        /// <summary>Status pill at full size (dp): height, font and side padding (× HomeRing.StatusScaleFor).</summary>
        const float PillHeight = 22f, PillFont = 11f, PillPadding = 8f;

        sealed class NavItem
        {
            public HomeIcons.Icon Icon;
            public Button Button;
            public VisualElement Picture;
        }

        VisualElement profileCard, ring, hubContent, streakPopup, moreSheet, celebrationPopup, celebration, bottomNav, navBar, featuredFrame;
        VisualElement topBlock, homeLogo, logoShade, greetingRow;
        Label featuredTitle;
        HomeBackground background;
        float pillScale = 1f;
        ScrollView scroll;
        AvatarImage avatar;
        AgeGroupBadge ageBadge;
        Label username, parentMode, greeting, sparksBalance, sparksOffline, streakPill, celebrationTitle, celebrationSparks;
        Label streakNumber, homeOffline, spinStatus, streakDays, streakUnclaimed, streakNext, streakConnect, streakLost, musicStatus;
        Button switchButton, sparksChip, claimButton, streakPillButton, featured;
        VisualElement streakDots;
        readonly List<RingItem> ringItems = new List<RingItem>();
        readonly List<NavItem> navItems = new List<NavItem>();
        IVisualElementScheduledItem ticker;
        IDisposable spinPulse, featuredPulse;
        string greetingKey;
        bool claiming;

        protected override string UxmlPath => "Screens/Home";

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
            scroll.contentViewport.RegisterCallback<GeometryChangedEvent>(_ => LayoutScene());
            topBlock.RegisterCallback<GeometryChangedEvent>(_ => LayoutScene());

            // Top bar
            profileCard = Q<VisualElement>("profile-card");
            HomeArt.Show(Q<VisualElement>("avatar-frame"), HomeIcons.AvatarFrame);
            avatar = new AvatarImage();
            Q<VisualElement>("avatar-slot").Add(avatar);
            ageBadge = new AgeGroupBadge();
            Q<VisualElement>("badges").Add(ageBadge);
            username = Q<Label>("username");
            var musicButton = OnClick("music-button", OpenMusic);
            musicButton.Add(new HomeGlyph(HomeGlyph.Kind.Music));
            musicButton.tooltip = Loc.Get("music.title");
            sparksChip = OnClick("sparks-chip", OpenMySparks);
            sparksBalance = Q<Label>("sparks-balance");
            sparksOffline = Q<Label>("sparks-offline");
            OnClick("rank-pill", ComingSoon).Insert(0, new HomeGlyph(HomeGlyph.Kind.Trophy));
            streakPillButton = OnClick("streak-pill", OpenStreak);
            streakPillButton.Insert(0, new HomeGlyph(HomeGlyph.Kind.Flame));
            streakPill = Q<Label>("streak-pill-text");
            streakNumber = Q<Label>("streak-pill-number");
            // The pills' texts never wrap: they shrink a little instead (re-fitted when the pill or a text changes).
            foreach (var pill in new VisualElement[] { sparksChip, Q<VisualElement>("rank-pill"), streakPillButton })
            {
                var p = pill;
                p.RegisterCallback<GeometryChangedEvent>(_ => FitPill(p));
                foreach (var text in p.Query<Label>().ToList()) text.RegisterCallback<GeometryChangedEvent>(_ => FitPill(p));
            }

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
            greetingRow.RegisterCallback<GeometryChangedEvent>(_ => LayoutScene());
            greeting = Q<Label>("greeting");
            greeting.RegisterCallback<GeometryChangedEvent>(_ => FitGreeting());   // at most 2 lines
            parentMode = Q<Label>("parent-mode");
            homeOffline = Q<Label>("home-offline");

            // Ring + Featured Today
            ring = Q<VisualElement>("ring");
            ring.pickingMode = PickingMode.Ignore;   // covers the scene; taps reach the icons and the top bar below it
            featured = OnClick("featured-card", OpenFeatured);
            featuredTitle = Q<Label>("featured-title");
            featuredFrame = Q<VisualElement>("featured-frame");
            HomeArt.Show(featuredFrame, HomeIcons.CardFrame);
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
            bottomNav.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                LayoutBar();
                LayoutScene();   // the Mandir's base sits on the bar's top edge
            });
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

            PullToRefresh.Attach(scroll, () =>   // pull down: fresh balance, spin, streak and news
            {
                _ = App.RefreshSparks();
                RefreshHome();
            });

            Loc.LanguageChanged += Refresh;          // labels, greeting and the news title follow the app language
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
            _ = App.RefreshProfiles();      // then the server's (student status, sparksBalance …)
            _ = App.RefreshSparks();        // and the playing profile's balance (Milestone 2)
            RefreshHome();
            ticker ??= Root.schedule.Execute(Tick).Every(1000);
            ticker.Resume();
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
            ShowRingItems(hasProfile, DonateRules.Shows(App.Config?.donateUrl));   // only the playing profile spins
            ShowLabels();
            ShowGreeting(force: true);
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
            ShowSparks(profile);
            ShowRewards();
        }

        /// <summary>The balance pill: the cached / last known balance of this profile ("–" until known) + "offline".</summary>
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

        // ---- Greeting ----

        void ShowGreeting(bool force)
        {
            var key = HomeGreeting.KeyFor(DateTime.Now);
            if (!force && key == greetingKey) return;
            greetingKey = key;
            var name = App.Settings.ActiveProfile?.username;
            greetingRow.style.display = string.IsNullOrEmpty(name) ? DisplayStyle.None : DisplayStyle.Flex;   // lines + sparkles too
            if (!string.IsNullOrEmpty(name)) SetText(greeting, key, name);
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
            HomeArt.Show(item.Picture, icon.Picture ?? HomeIcons.AvatarFrame);   // News: the round frame + a drawn symbol
            button.Add(item.Picture);
            if (icon.Picture == null)
            {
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
                item.Pill.RegisterCallback<GeometryChangedEvent>(_ => LayoutScene());   // its width keeps the card clear
                item.Under.Add(item.Pill);
                button.Add(item.Under);
            }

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
            switch (icon.Name)
            {
                case HomeIcons.SpinName: OpenSpin(); break;
                case HomeIcons.NewsName: App.Screens.Push(new NewsScreen()); break;
                case HomeIcons.DonateName: OpenDonate(); break;
                default: OpenInvite(); break;   // invite-button
            }
        }

        /// <summary>Our own label only where the picture has none (HomeIcons.TextInImage); always the tooltip.</summary>
        void ShowLabels()
        {
            foreach (var item in ringItems)
            {
                var label = item.Button.Q<Label>(item.Icon.Name + "-label");
                bool own = item.Icon.ShowsOwnLabel;
                label.style.display = own ? DisplayStyle.Flex : DisplayStyle.None;
                if (own) SetText(label, item.Icon.LabelKey);
                item.Button.tooltip = Loc.Get(item.Icon.LabelKey);
            }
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
                bool show = shown.Contains(item.Icon) && (hasProfile || item.Icon.Name != HomeIcons.SpinName);
                if (show == item.Shown) continue;
                item.Shown = show;
                item.Button.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                changed = true;
            }
            if (changed) LayoutScene();
        }

        static bool Measured(float v) => !float.IsNaN(v) && v > 0;

        static bool Shows(VisualElement e) => e != null && e.resolvedStyle.display != DisplayStyle.None && e.style.display != DisplayStyle.None;

        /// <summary>
        /// Places the whole scene (HomeRing): home_bg as wide as the screen (bottom-anchored, sky above it), each icon
        /// on its spot of the gold ring (the same transform), the gold pills under their labels, the logo and the
        /// greeting above the ring when there is room (else inside it) and Featured Today in the ring's centre. Runs whenever a measured size changes (screen, top bar, greeting, a
        /// pill's text, the bar). Short screens (16:9) get the compact top bar (HomeRing.CompactTopBar).
        /// </summary>
        void LayoutScene()
        {
            if (Root?.panel == null || IsDestroyed) return;
            var view = scroll.contentViewport.layout;
            if (!Measured(view.width) || !Measured(view.height)) return;
            Root.EnableInClassList(CompactClass, HomeRing.CompactTopBar(view.width, view.height));   // re-measured on the next pass
            var viewBounds = scroll.contentViewport.worldBound;
            var barBounds = bottomNav.worldBound;
            float topBottom = topBlock.layout.yMax;
            var input = new HomeRing.Input
            {
                Width = view.width,
                Height = view.height,
                BarClear = Measured(barBounds.height) ? Mathf.Max(0f, viewBounds.yMax - barBounds.y) : 0f,
                TopBottom = float.IsNaN(topBottom) ? 0f : topBottom,
                GreetingHeight = Shows(greetingRow) && Measured(greetingRow.layout.height) ? greetingRow.layout.height : 0f,
                StatusHeight = PillHeight,
            };
            foreach (var item in ringItems)
            {
                int i = (int)item.Icon.Spot;
                input.Shown[i] = item.Shown;
                bool pill = item.Shown && item.Pill != null && Shows(item.Pill);
                // Full-size width of the pill (measured at the current pill scale); a first guess until it is measured.
                input.StatusWidth[i] = !pill ? 0f : Measured(item.Pill.layout.width) ? item.Pill.layout.width / pillScale : 4f * PillHeight;
            }

            var scene = HomeRing.For(input);
            if (scene.Image.IsEmpty) return;
            hubContent.style.height = scene.ContentHeight;
            background.Place(scene.Image);

            pillScale = scene.StatusScale;
            foreach (var item in ringItems)
            {
                if (!item.Shown) continue;
                Place(item.Button, scene.Icons[(int)item.Icon.Spot]);
                if (item.Pill == null) continue;
                float h = PillHeight * pillScale;
                item.Pill.style.height = h;
                item.Pill.style.fontSize = PillFont * pillScale;
                item.Pill.style.paddingLeft = item.Pill.style.paddingRight = PillPadding * pillScale;
                item.Pill.style.borderTopLeftRadius = item.Pill.style.borderTopRightRadius =
                    item.Pill.style.borderBottomLeftRadius = item.Pill.style.borderBottomRightRadius = h / 2f;
            }

            var card = scene.Card;
            Place(featured, card);
            float fw = card.Width / HomeRing.FrameWidth, fh = card.Height / HomeRing.FrameHeight;   // the picture with its glow margins
            featuredFrame.style.width = fw;
            featuredFrame.style.height = fh;
            featuredFrame.style.left = -HomeRing.FrameLeft * fw;
            featuredFrame.style.top = -HomeRing.FrameTop * fh;
            featuredTitle.style.fontSize = Mathf.Clamp(card.Width * 0.12f, 12f, 20f);   // grows and shrinks with the card

            var logo = scene.Logo;
            Place(homeLogo, logo);
            // The dark glow reaches a little past the logo (an ellipse, no edge).
            Place(logoShade, new HomeRing.Box(logo.X - logo.Width * 0.12f, logo.Y - logo.Height * 0.18f, logo.Width * 1.24f, logo.Height * 1.36f));
            greetingRow.style.left = scene.Greeting.X;   // above the ring (tall phones) or inside it, between the side icons
            greetingRow.style.width = scene.GreetingWidth;
            greetingRow.style.top = scene.Greeting.Y;
            greetingBase = scene.HeroAbove ? GreetingFontAbove : GreetingFontInside;
            FitGreeting();
        }

        /// <summary>
        /// A top-bar pill's texts on one line (phone test, 2 Dec 2026): measured at their full size, shrunk together by
        /// HomePills.FitScale when they do not fit next to the icon; never wrapped, never below 60 %.
        /// </summary>
        void FitPill(VisualElement pill)
        {
            if (pill?.panel == null || IsDestroyed) return;
            float inner = pill.contentRect.width;
            if (!Measured(inner)) return;
            bool compact = Root.ClassListContains(CompactClass);
            float fixedWidth = 0f, neededFull = 0f, neededShort = 0f;
            var texts = new List<KeyValuePair<Label, float>>();
            foreach (var child in pill.Children())
            {
                var s = child.resolvedStyle;
                if (s.position == Position.Absolute) continue;
                float margins = s.marginLeft + s.marginRight;
                if (child is Label label)
                {
                    float current = s.fontSize;
                    if (current <= 0 || string.IsNullOrEmpty(label.text)) continue;
                    float fullSize = label.ClassListContains("home-soon") ? SoonFont : compact ? PillTextCompactFont : PillTextFont;
                    float width = label.MeasureTextSize(label.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x * fullSize / current
                        + s.paddingLeft + s.paddingRight + s.borderLeftWidth + s.borderRightWidth + margins;
                    if (!label.ClassListContains(ShortClass)) neededFull += width;
                    if (!label.ClassListContains(FullClass)) neededShort += width;
                    texts.Add(new KeyValuePair<Label, float>(label, fullSize));
                }
                else if (s.display != DisplayStyle.None && Measured(child.layout.width)) fixedWidth += child.layout.width + margins;
            }
            bool full = HomePills.Choose(inner - fixedWidth, neededFull, neededShort, out float scale);
            pill.EnableInClassList(ShortPillClass, !full);   // the short form: the number next to its icon (tooltip: full text)
            foreach (var t in texts)
            {
                float size = t.Value * scale;
                if (Math.Abs(t.Key.resolvedStyle.fontSize - size) > 0.25f) t.Key.style.fontSize = size;
            }
        }
        /// <summary>The greeting in at most two lines: a long name makes the font a little smaller (HomeGreetingFit).</summary>
        void FitGreeting()
        {
            if (greeting?.panel == null || IsDestroyed || string.IsNullOrEmpty(greeting.text)) return;
            float row = greetingRow.contentRect.width, current = greeting.resolvedStyle.fontSize;
            if (!Measured(row) || current <= 0) return;
            float decoration = 0f;
            foreach (var child in greetingRow.Children())
                if (child != greeting && Measured(child.layout.width)) decoration += child.layout.width + child.resolvedStyle.marginLeft + child.resolvedStyle.marginRight;
            float available = row - decoration - greeting.resolvedStyle.marginLeft - greeting.resolvedStyle.marginRight;
            float oneLine = greeting.MeasureTextSize(greeting.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x * greetingBase / current;
            float size = HomeGreetingFit.SizeFor(greetingBase, oneLine, available);
            if (Math.Abs(current - size) > 0.25f) greeting.style.fontSize = size;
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
            HomeArt.Show(item.Picture, icon.Picture);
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
            BrandArt.Apply(button);
            button.clicked += () =>
            {
                Motion.TapBounce(item.Picture);
                OnTab(icon);
            };
            row.Add(button);
            item.Button = button;
            return item;
        }

        void OnTab(HomeIcons.Icon icon)
        {
            if (icon.ComingSoon) { ComingSoon(); return; }   // Learn, Play: the selection stays on Home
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
            foreach (var item in navItems)
            {
                bool selected = item.Icon.Name == name;
                item.Button.EnableInClassList("home-nav__item--selected", selected);
                var picture = selected && item.Icon.SelectedPicture != null ? item.Icon.SelectedPicture : item.Icon.Picture;
                HomeArt.Show(item.Picture, picture);
            }
        }

        void LayoutBar()
        {
            var r = bottomNav.contentRect;
            if (float.IsNaN(r.width) || r.width <= 0) return;
            float h = BarHeightFor(r.width);
            if (Math.Abs(bottomNav.resolvedStyle.height - h) > 0.5f) bottomNav.style.height = h;
            float imageWidth = r.width / BarPillWidth, imageHeight = imageWidth / BarAspect;   // the pill fills the bar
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
            streakNumber.text = SparksText.Number(current);   // the short form on a very narrow screen: a number, no translation
            streakPillButton.tooltip = streakPill.text;
            int lit = StreakRules.LitDots(current);
            for (int i = 0; i < streakDots.childCount; i++) streakDots[i].EnableInClassList("home-streak__dot--lit", i < lit);

            bool hasBonus = s != null && s.unclaimed > 0;
            streakPillButton.EnableInClassList("home-pill--bonus", hasBonus);   // a bonus is waiting: the pill glows orange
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
            if (wasShown != (spinStatus.style.display != DisplayStyle.None)) LayoutScene();   // the card may grow / shrink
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

        /// <summary>The News icon's tooltip: the newest title (pinned first) in the app language.</summary>
        void ShowNews()
        {
            if (IsDestroyed) return;
            var item = ringItems.Find(i => i.Icon.Name == HomeIcons.NewsName);
            if (item == null) return;
            var items = NewsRules.Ordered(App.Home?.Cache.News?.items);
            item.Button.tooltip = items.Count > 0 ? NewsRules.Text(items[0].title, NewsLanguage) : Loc.Get("home.section_news");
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
            celebrationPopup.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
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
            celebrationPopup.style.display = DisplayStyle.None;
        }
    }
}
