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
        Label username, modePill, parentMode, sparksText;
        VisualElement sparksChip;
        SatsangSpark.Networking.SignupBonusView bonus;   // GET /me, once per Home; null until known (offline: hidden)
        bool bonusLoading;
        Button switchButton;

        protected override string UxmlPath => "Screens/Home";

        public override bool AutoBackArrow => false;   // a root / end screen: no back arrow (client, 16 Nov 2026)
        public override bool FestiveBackground => true;   // the client's festive picture with the Mandir (Part 5b, 18 Nov 2026)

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
            avatar = new AvatarImage();
            Q<VisualElement>("avatar-slot").Add(avatar);
            ageBadge = new AgeGroupBadge();
            Q<VisualElement>("badges").Insert(0, ageBadge);

            OnClick("settings-button", () => SettingsScreen.Open(App));
            switchButton = OnClick("switch-button", () => App.Screens.Push(new ParentHomeScreen(asSwitcher: true)));
            BuildMode.DevOnly(OnClick("preview-button", () => App.Screens.Push(new UiPreviewScreen())));   // removed in release builds

            Loc.LanguageChanged += Refresh;          // the mode name is an argument: re-translate it
            App.Settings.ModeChanged += Refresh;
        }

        protected override void OnDestroy()
        {
            Loc.LanguageChanged -= Refresh;
            App.Settings.ModeChanged -= Refresh;
        }

        protected override void OnShow()
        {
            Refresh();
            LoadBonus();
        }

        /// <summary>The reserved sign-up bonus from GET /me (once; a failure, e.g. offline, just keeps the chip hidden).</summary>
        async void LoadBonus()
        {
            if (bonus != null || bonusLoading) return;
            bonusLoading = true;
            try { bonus = (await App.Auth.GetMe())?.account?.signupBonus; }
            catch (System.Exception) { bonus = null; }
            finally { bonusLoading = false; }
            if (Root?.panel != null) Refresh();
        }

        void Refresh()
        {
            var profile = App.Settings.ActiveProfile;
            bool hasProfile = profile != null;
            var buttons = HomeButtons.For(App.Settings.IsParent, hasProfile);
            profileCard.style.display = hasProfile ? DisplayStyle.Flex : DisplayStyle.None;
            parentMode.style.display = hasProfile ? DisplayStyle.None : DisplayStyle.Flex;
            switchButton.style.display = buttons.Switch ? DisplayStyle.Flex : DisplayStyle.None;
            bool showBonus = SignupBonus.ShowReservedChip(bonus, profile != null && profile.isChild);
            sparksChip.style.display = showBonus ? DisplayStyle.Flex : DisplayStyle.None;
            if (showBonus) SetText(sparksText, "home.sparks_reserved", bonus.sparks.ToString());
            if (!hasProfile) return;

            username.text = profile.username;   // the user's own text, not a translation
            avatar.Set(profile.avatarId);
            ageBadge.SetGroup(profile.ageGroup);
            var mode = App.Settings.Mode;
            if (mode == null) SetText(modePill, "home.mode_none");
            else SetText(modePill, "home.mode_info", Loc.Get(ModeNameKey(mode)));
        }

        internal static string ModeNameKey(string mode) => mode == UserSettings.Satsang ? "mode.satsang" : "mode.sanatan";

    }
}
