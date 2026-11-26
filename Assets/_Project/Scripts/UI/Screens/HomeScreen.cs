using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Placeholder for the Home tab (Milestone 2). The top bar (contract 6.7) shows the active profile (avatar, username,
    /// age group from the server, chosen path) and its Sparks balance chip (tap → My Sparks), plus the Settings gear
    /// (Part 8; a parent's child gets the Parent PIN first). A parent's child also gets "Switch player". Everything else
    /// is "coming soon". A parent in parent mode has no active profile: the header is hidden.
    /// </summary>
    public class HomeScreen : AppScreen
    {
        VisualElement profileCard;
        AvatarImage avatar;
        AgeGroupBadge ageBadge;
        Label username, modePill, parentMode, sparksBalance, sparksOffline, celebrationTitle, celebrationSparks;
        VisualElement celebration;
        Button switchButton, sparksChip;

        protected override string UxmlPath => "Screens/Home";

        public override bool AutoBackArrow => false;   // a root / end screen: no back arrow (client, 16 Nov 2026)

        protected override ScreenLook Look => ScreenLook.Navy;   // a hub, like Explore Home / Language (brand)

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

            OnClick("settings-button", () => SettingsScreen.Open(App));
            switchButton = OnClick("switch-button", () => App.Screens.Push(new ParentHomeScreen(asSwitcher: true)));
            BuildMode.DevOnly(OnClick("preview-button", () => App.Screens.Push(new UiPreviewScreen())));   // removed in release builds

            Loc.LanguageChanged += Refresh;          // the mode name is an argument: re-translate it
            App.Settings.ModeChanged += Refresh;
            App.ProfilesRefreshed += OnProfilesRefreshed;   // also after the app returns to the foreground
            if (App.Sparks != null) App.Sparks.Changed += OnSparksChanged;
        }

        protected override void OnDestroy()
        {
            Loc.LanguageChanged -= Refresh;
            App.Settings.ModeChanged -= Refresh;
            App.ProfilesRefreshed -= OnProfilesRefreshed;
            if (App.Sparks != null) App.Sparks.Changed -= OnSparksChanged;
        }

        protected override void OnShow()
        {
            Refresh();                      // the cached values at once
            _ = App.RefreshProfiles();      // then the server's (student status, sparksBalance …)
            _ = App.RefreshSparks();        // and the playing profile's balance (Milestone 2)
        }

        void OnProfilesRefreshed()
        {
            if (!IsDestroyed && Root?.panel != null) Refresh();
        }

        void OnSparksChanged(long profileId)
        {
            if (IsDestroyed || Root?.panel == null) return;
            if (App.Settings.ActiveProfile?.id == profileId) ShowSparks(App.Settings.ActiveProfile);
        }

        void Refresh()
        {
            var profile = App.Settings.ActiveProfile;
            bool hasProfile = profile != null;
            var buttons = HomeButtons.For(App.Settings.IsParent, hasProfile);
            profileCard.style.display = hasProfile ? DisplayStyle.Flex : DisplayStyle.None;
            parentMode.style.display = hasProfile ? DisplayStyle.None : DisplayStyle.Flex;
            switchButton.style.display = buttons.Switch ? DisplayStyle.Flex : DisplayStyle.None;
            ShowCelebration(profile);
            if (!hasProfile) return;

            username.text = profile.username;   // the user's own text, not a translation
            avatar.Set(profile.avatarId);
            ageBadge.SetGroup(profile.ageGroup);
            var mode = App.Settings.Mode;
            if (mode == null) SetText(modePill, "home.mode_none");
            else SetText(modePill, "home.mode_info", Loc.Get(ModeNameKey(mode)));
            ShowSparks(profile);
        }

        /// <summary>The balance chip: the cached / last known balance of this profile ("–" until known) + "offline".</summary>
        void ShowSparks(SatsangSpark.Networking.ProfileView profile)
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

        /// <summary>
        /// The one-time card when the playing profile became Verified student / Interested – confirmed: "You're a
        /// verified Loyadham student!" + "+10 Sparks added" (credited to the profile's ledger), until OK (remembered per
        /// profile and result).
        /// </summary>
        void ShowCelebration(SatsangSpark.Networking.ProfileView profile)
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
            _ = App.RefreshSparks();          // a reward: the balance changed on the server
        }

        void DismissCelebration()
        {
            App.StudentCelebration?.Dismiss(App.Settings.ActiveProfile);
            celebration.style.display = DisplayStyle.None;
        }

    }
}
