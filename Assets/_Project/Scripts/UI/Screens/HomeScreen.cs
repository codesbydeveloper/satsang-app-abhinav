using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Placeholder for the Home tab (Milestone 2). Shows the active profile (avatar, username, age group from the
    /// server, chosen path) and the Settings gear (Part 8: Language, Path, Change password, Log out, Delete account …;
    /// a parent's child gets the Parent PIN first). A parent's child also gets "Switch player". Everything else is
    /// "coming soon". A parent in parent mode has no active profile: the header is hidden.
    /// </summary>
    public class HomeScreen : AppScreen
    {
        VisualElement profileCard;
        AvatarImage avatar;
        AgeGroupBadge ageBadge;
        Label username, modePill, parentMode, sparksText, celebrationTitle, celebrationSparks;
        VisualElement sparksChip, celebration;
        Button switchButton;

        /// <summary>The account's sign-up bonus from the last GET /me (null until known: offline, only student Sparks count).</summary>
        SatsangSpark.Networking.SignupBonusView Bonus => App.LastMe?.account?.signupBonus;

        protected override string UxmlPath => "Screens/Home";

        public override bool AutoBackArrow => false;   // a root / end screen: no back arrow (client, 16 Nov 2026)

        protected override ScreenLook Look => ScreenLook.Navy;   // a hub, like Explore Home / Language (brand)

        protected override void OnCreate()
        {
            profileCard = Q<VisualElement>("profile-card");
            username = Q<Label>("username");
            modePill = Q<Label>("mode-pill");
            parentMode = Q<Label>("parent-mode");
            sparksChip = Q<VisualElement>("sparks-reserved");
            sparksText = Q<Label>("sparks-reserved-text");
            sparksChip.style.display = DisplayStyle.None;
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
        }

        protected override void OnDestroy()
        {
            Loc.LanguageChanged -= Refresh;
            App.Settings.ModeChanged -= Refresh;
            App.ProfilesRefreshed -= OnProfilesRefreshed;
        }

        protected override void OnShow()
        {
            Refresh();                      // the cached values at once
            _ = App.RefreshProfiles();      // then the server's (student status, reserved Sparks, sign-up bonus)
        }

        void OnProfilesRefreshed()
        {
            if (!IsDestroyed && Root?.panel != null) Refresh();
        }

        void Refresh()
        {
            var profile = App.Settings.ActiveProfile;
            bool hasProfile = profile != null;
            var buttons = HomeButtons.For(App.Settings.IsParent, hasProfile);
            profileCard.style.display = hasProfile ? DisplayStyle.Flex : DisplayStyle.None;
            parentMode.style.display = hasProfile ? DisplayStyle.None : DisplayStyle.Flex;
            switchButton.style.display = buttons.Switch ? DisplayStyle.Flex : DisplayStyle.None;
            // Sign-up bonus (account owner) + this profile's student Sparks: "110 Sparks reserved" (client, 21 Nov 2026).
            int reserved = ReservedSparks.Home(Bonus, profile);
            sparksChip.style.display = reserved > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (reserved > 0) SetText(sparksText, "home.sparks_reserved", reserved.ToString(System.Globalization.CultureInfo.InvariantCulture));
            ShowCelebration(profile);
            if (!hasProfile) return;

            username.text = profile.username;   // the user's own text, not a translation
            avatar.Set(profile.avatarId);
            ageBadge.SetGroup(profile.ageGroup);
            var mode = App.Settings.Mode;
            if (mode == null) SetText(modePill, "home.mode_none");
            else SetText(modePill, "home.mode_info", Loc.Get(ModeNameKey(mode)));
        }

        internal static string ModeNameKey(string mode) => mode == UserSettings.Satsang ? "mode.satsang" : "mode.sanatan";

        /// <summary>
        /// The one-time card when the playing profile became Verified student / Interested – confirmed: "You're a
        /// verified Loyadham student!" + "+10 Sparks reserved", until OK (remembered per profile and result).
        /// </summary>
        void ShowCelebration(SatsangSpark.Networking.ProfileView profile)
        {
            bool show = App.StudentCelebration != null && App.StudentCelebration.ShouldShow(profile);
            bool wasShown = celebration.style.display == DisplayStyle.Flex;
            celebration.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;
            SetText(celebrationTitle, StudentCelebration.TitleKey(profile.studentStatus));
            int sparks = StudentCelebration.SparksFor(profile.studentStatus, StudentRewards.From(App.Config));
            SetText(celebrationSparks, "student.sparks_reserved_plus", sparks.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (!wasShown) Motion.Celebrate(celebration);   // glow + petals once, when it appears
        }

        void DismissCelebration()
        {
            App.StudentCelebration?.Dismiss(App.Settings.ActiveProfile);
            celebration.style.display = DisplayStyle.None;
        }

    }
}
