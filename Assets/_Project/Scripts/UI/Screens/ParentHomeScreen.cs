using System;
using System.Collections.Generic;
using System.Linq;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// The parent's start screen. No children → "Add your first child". Children but no PIN yet → "Set your Parent
    /// PIN". Otherwise "Who is playing?": a big card per child (avatar, username, age group) and a "Parent area"
    /// button. Also opened by "Switch" while a child plays: picking another child or the parent area then needs the
    /// PIN (SwitchRules); the first pick after a password login needs none. "Log out" needs the PIN while a child
    /// profile is active (LogOutRules).
    /// </summary>
    public class ParentHomeScreen : AppScreen
    {
        public const float WideMinWidth = 440f;
        const float Gap = 12f;

        readonly bool asSwitcher;
        VisualElement empty, needsPin, grid;
        Button parentArea;
        Label title, subtitle;
        readonly List<Button> cards = new List<Button>();

        /// <param name="asSwitcher">Opened with "Switch" from a child's Home (Back returns there).</param>
        public ParentHomeScreen(bool asSwitcher = false) { this.asSwitcher = asSwitcher; }

        protected override string UxmlPath => "Screens/ParentHome";

        public override bool AutoBackArrow => false;   // a root / end screen: no back arrow (client, 16 Nov 2026)

        protected override ScreenLook Look => ScreenLook.Navy;   // a hub, like Explore Home / Language (brand)

        public static int Columns(float width) => width >= WideMinWidth ? 3 : 2;

        protected override void OnCreate()
        {
            title = Q<Label>("title");
            subtitle = Q<Label>("subtitle");
            empty = Q<VisualElement>("empty");
            needsPin = Q<VisualElement>("needs-pin");
            grid = Q<VisualElement>("profiles");
            grid.RegisterCallback<GeometryChangedEvent>(_ => LayoutCards());
            OnClick("add-first", AddFirstChild);
            OnClick("set-pin", SetPin);
            parentArea = OnClick("parent-area", OpenParentArea);
            OnClick("logout", LogOut);   // asks for the PIN while a child profile is active (LogOutRules)
            App.ProfilesRefreshed += OnProfilesRefreshed;
        }

        protected override void OnDestroy() => App.ProfilesRefreshed -= OnProfilesRefreshed;

        /// <summary>The cards and titles in the new app language (AppScreen hook).</summary>
        protected override void RefreshLanguage() => Refresh();

        string shown;   // ProfileListSignature of the cards on screen

        protected override void OnShow()
        {
            Refresh();
            _ = App.RefreshProfiles();   // fresh profile data from the server (21 Nov 2026)
        }

        /// <summary>After GET /me: rebuilt only when a card would look different.</summary>
        void OnProfilesRefreshed()
        {
            if (IsDestroyed || Root?.panel == null) return;
            if (ProfileListSignature.Of(ParentService.Children(App.Auth.Current)) != shown) Refresh();
        }

        long? Active => App.Auth.Current?.activeProfileId;

        void Refresh()
        {
            var children = ParentService.Children(App.Auth.Current);
            bool pinSet = App.Auth.Current?.account?.parentPinSet == true;
            var state = ParentHome.For(children.Count, pinSet);
            empty.style.display = state == ParentHomeState.NoChildren ? DisplayStyle.Flex : DisplayStyle.None;
            needsPin.style.display = state == ParentHomeState.NeedsPin ? DisplayStyle.Flex : DisplayStyle.None;
            bool choose = state == ParentHomeState.ChooseProfile;
            grid.style.display = choose ? DisplayStyle.Flex : DisplayStyle.None;
            parentArea.style.display = choose ? DisplayStyle.Flex : DisplayStyle.None;
            SetText(title, state == ParentHomeState.ChooseProfile ? "parent_home.who" : "parent_home.welcome");
            SetText(subtitle, state switch
            {
                ParentHomeState.NoChildren => "parent_home.empty_subtitle",
                ParentHomeState.NeedsPin => "parent_home.needs_pin_subtitle",
                _ => "parent_home.who_subtitle",
            });
            shown = ProfileListSignature.Of(children);
            BuildCards(choose ? children : new List<ProfileView>());
        }

        void BuildCards(List<ProfileView> children)
        {
            grid.Clear();
            cards.Clear();
            foreach (var child in children)
            {
                var id = child.id;
                var card = new Button { focusable = true };
                card.AddToClassList("profile-card");
                if (id == Active) card.AddToClassList("profile-card--current");
                ShadowLayer.Attach(card);
                var avatar = new AvatarImage();
                avatar.AddToClassList("profile-card__avatar");
                avatar.Set(child.avatarId);
                var name = new Label { pickingMode = PickingMode.Ignore };
                name.AddToClassList("profile-card__name");
                name.text = child.username;   // the child's own name, not a translation
                var badge = new AgeGroupBadge();
                badge.AddToClassList("profile-card__badge");
                badge.SetGroup(child.ageGroup);
                card.Add(avatar);
                card.Add(name);
                card.Add(badge);
                if (id == Active)
                {
                    var now = new Label { pickingMode = PickingMode.Ignore };
                    now.AddToClassList("chip");
                    now.AddToClassList("chip--mode");
                    now.AddToClassList("profile-card__now");
                    SetText(now, "parent_home.playing_now");
                    card.Add(now);
                }
                card.clicked += () => Pick(child);
                TextFit.Attach(name);
                cards.Add(card);
                grid.Add(card);
            }
            Motion.Stagger(cards);
            LayoutCards();
        }

        void LayoutCards()
        {
            float width = grid.contentRect.width;
            if (float.IsNaN(width) || width <= 0) return;
            int columns = Columns(width);
            float size = Mathf.Floor((width - Gap * (columns - 1)) / columns);
            for (int i = 0; i < cards.Count; i++)
            {
                cards[i].style.width = size;
                cards[i].style.marginRight = i % columns == columns - 1 ? 0 : Gap;
                cards[i].style.marginBottom = Gap;
            }
        }

        bool NeedsPin(long? target) =>
            SwitchRules.AppNeedsPin(isParent: true, Active, target, App.ParentLock.IsUnlocked);

        void Pick(ProfileView child)
        {
            if (child.id == Active)
            {
                if (asSwitcher) App.Screens.Back();   // still the same child: just go back
                else App.ShowSignedInStart();
                return;
            }
            if (NeedsPin(child.id))
            {
                App.Screens.Push(ParentPinScreen.Ask("pin.title_switch", pin => App.SwitchTo(child.id, pin), App.ShowSignedInStart, child.username));
                return;
            }
            Run(async () =>
            {
                using (App.Shell.Loading()) await App.SwitchTo(child.id);
                App.ShowSignedInStart();
            });
        }

        void OpenParentArea()
        {
            if (!NeedsPin(null))
            {
                if (Active == null) App.Screens.Push(new ParentAreaScreen());
                else Run(async () =>
                {
                    using (App.Shell.Loading()) await App.SwitchTo(null);
                    ShowParentArea();
                });
                return;
            }
            App.Screens.Push(ParentPinScreen.Ask("pin.title_parent_area", async pin =>
            {
                if (Active == null)
                {
                    await App.Parent.VerifyPin(pin);
                    App.ParentLock.Unlock(DateTime.UtcNow);
                }
                else await App.SwitchTo(null, pin);
            }, ShowParentArea));
        }

        /// <summary>"Who is playing?" as the new root with the parent area on top (Back returns to "Who is playing?").</summary>
        void ShowParentArea()
        {
            App.Screens.ResetTo(new ParentHomeScreen());
            App.Screens.Push(new ParentAreaScreen());
        }

        /// <summary>
        /// Signed up from Explore (client, 30 Oct 2026): "Use your Explore progress for your first child?" Yes → Add child
        /// pre-filled with the nickname, avatar and path, and the Explore record goes into that child. No → it stays on
        /// this device until they leave Explore (not asked again).
        /// </summary>
        async void AddFirstChild()
        {
            var accountId = App.Auth.Current?.account?.id;
            var explore = App.Explore?.Current;
            if (!ExploreHandoverFlow.OfferToParent(explore, accountId, ParentService.Children(App.Auth.Current).Count))
            {
                App.Screens.Push(new AddChildScreen());
                return;
            }
            bool use = await App.Shell.Confirm(Loc.Get("explore_import.parent_title"),
                Loc.Get("explore_import.parent_message", explore.nickname), Loc.Get("explore_import.parent_yes"), Loc.Get("explore_import.parent_no"));
            if (IsDestroyed) return;
            if (!use) App.Explore.DeclineFor(accountId.Value);
            App.Screens.Push(new AddChildScreen(use ? App.Explore.Prepare() : null));
        }

        void SetPin()
        {
            App.Screens.Push(ParentPinScreen.Create(pin => App.Parent.SetPin(pin), () =>
            {
                App.ParentLock.Unlock(DateTime.UtcNow);
                App.Screens.ResetTo(new ParentHomeScreen());
            }));
        }

        void LogOut()
        {
            if (!LogOutRules.NeedsPin(isParent: true, Active))
            {
                ConfirmLogOut();
                return;
            }
            // A child is playing: the PIN proves it is the parent, then the logout runs (no second question).
            App.Screens.Push(ParentPinScreen.Ask("pin.title_log_out", pin => App.Parent.VerifyPin(pin), DoLogOut));
        }

        async void ConfirmLogOut()
        {
            if (!await App.Shell.Confirm(Loc.Get("home.log_out_title"), Loc.Get("home.log_out_message"), Loc.Get("home.log_out"))) return;
            DoLogOut();
        }

        async void DoLogOut()
        {
            var shell = App.Shell;
            try
            {
                using (shell.Loading()) await App.Auth.Logout();
            }
            catch (Exception e) { Debug.LogException(e); }
            App.ParentLock.Lock();
            App.Screens.ResetTo(new WelcomeScreen());
        }
    }
}
