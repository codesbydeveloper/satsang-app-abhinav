using System;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// The parent area (opened with the PIN, or once right after a password login). For each child: avatar, username,
    /// age group, path, "App: English" + "Content: ગુજરાતી" chips, "Today: 25 min" and a 7-day chart of minutes (America/New_York days, from the server), plus
    /// "Progress" (→ ChildProgressScreen), "Child's own login" (state + Manage, behind the PIN) and Edit. Also Add child, Change PIN, "Who is playing?" and Log out. It locks after 5 minutes without a tap, when the
    /// app goes to the background, and when the parent leaves it (Back → "Who is playing?").
    /// </summary>
    public class ParentAreaScreen : AppScreen, IParentAreaScreen
    {
        VisualElement list;

        public bool ClosesWhenLocked => true;

        protected override string UxmlPath => "Screens/ParentArea";

        protected override void OnCreate()
        {
            list = Q<VisualElement>("children");
            OnClick("add-child", () => App.Screens.Push(new AddChildScreen()));
            OnClick("change-pin", () => App.Screens.Push(ParentPinScreen.Change(() => App.Screens.Back())));
            OnClick("settings", () => SettingsScreen.Open(App));
            OnClick("who", Leave);
            OnClick("logout", LogOut);
            App.ProfilesRefreshed += OnProfilesRefreshed;
        }

        protected override void OnDestroy() => App.ProfilesRefreshed -= OnProfilesRefreshed;

        /// <summary>The child cards in the new app language (AppScreen hook); hidden: rebuilt when shown again.</summary>
        protected override void RefreshLanguage()
        {
            if (Root?.panel != null) Build();
        }

        string shown;   // ProfileListSignature of the cards on screen

        protected override void OnShow()
        {
            Build();
            _ = App.RefreshProfiles();   // an admin may have verified a child meanwhile (21 Nov 2026)
        }

        /// <summary>After GET /me: the cards are rebuilt only when one would look different (status chip, Sparks …).</summary>
        void OnProfilesRefreshed()
        {
            if (IsDestroyed || Root?.panel == null) return;
            if (ProfileListSignature.Of(ParentService.Children(App.Auth.Current)) != shown) Build();
        }

        /// <summary>Back: lock and return to "Who is playing?" (the lock guard in AppBootstrap opens it).</summary>
        public override bool OnBack()
        {
            Leave();
            return true;
        }

        void Leave()
        {
            App.ParentLock.Lock();
            if (!IsDestroyed && App.Screens.Current == this) App.Screens.ResetTo(new ParentHomeScreen());
        }

        void Build()
        {
            list.Clear();
            var children = ParentService.Children(App.Auth.Current);
            shown = ProfileListSignature.Of(children);
            foreach (var child in children) list.Add(ChildCard(child));
        }

        public static string LanguageNameKey(string language) => language == Loc.Gujarati ? "language.name_gu" : "language.name_en";

        Label LanguageChip(string key, string language)
        {
            var chip = new Label();
            chip.AddToClassList("chip");
            chip.AddToClassList("chip--mode");
            SetText(chip, key, Loc.Get(LanguageNameKey(language)));
            return chip;
        }

        /// <summary>"120 Sparks" (the child's own balance) with the Spark icon (Theme.uss .chip--sparks); the art slot is filled here (made in C#).</summary>
        VisualElement SparksChip(SparksBalance sparks)
        {
            var chip = new VisualElement { pickingMode = PickingMode.Ignore };
            chip.AddToClassList("chip");
            chip.AddToClassList("chip--sparks");
            var icon = new VisualElement();
            icon.AddToClassList("art");
            icon.AddToClassList("art--spark");
            icon.AddToClassList("chip__icon");
            var text = new Label();
            text.AddToClassList("chip__text");
            SetText(text, Plural.Key(SparksText.CountKey, sparks?.balance ?? 0), SparksText.Balance(sparks));
            chip.Add(icon);
            chip.Add(text);
            Decorations.Apply(chip);   // the Spark picture in the .art slot
            return chip;
        }

        VisualElement ChildCard(ProfileView child)
        {
            var card = new VisualElement();
            card.AddToClassList("card");
            ShadowLayer.Attach(card);

            var header = new VisualElement();
            header.AddToClassList("child-card__header");
            var avatar = new AvatarImage();
            avatar.AddToClassList("child-card__avatar");
            avatar.Set(child.avatarId);
            var text = new VisualElement();
            text.AddToClassList("child-card__text");
            var name = new Label();
            name.AddToClassList("heading");
            name.AddToClassList("child-card__name");
            name.text = child.username;   // the child's own name
            var badges = new VisualElement();
            badges.AddToClassList("child-card__badges");
            var age = new AgeGroupBadge();
            age.SetGroup(child.ageGroup);
            var path = new Label();
            path.AddToClassList("chip");
            path.AddToClassList("chip--mode");
            if (child.mode == null) SetText(path, "home.mode_none");
            else SetText(path, "home.mode_info", Loc.Get(HomeScreen.ModeNameKey(child.mode)));
            badges.Add(age);
            badges.Add(path);
            // "App: English" (when known) and "Content: ગુજરાતી" (client, 3 Nov 2026; falls back to the app language).
            if (Loc.HasLanguage(child.language)) badges.Add(LanguageChip("parent_area.app_chip", child.language));
            badges.Add(LanguageChip("parent_area.content_chip", UserSettings.ContentLanguageOf(child)));
            badges.Add(StudentChip.Create(SetText, child.studentStatus));   // Loyadham Online Classes (21 Nov 2026)
            var sparks = SparksText.Known(App.Sparks?.Cached(child.id), child);
            if (sparks != null) badges.Add(SparksChip(sparks));   // "120 Sparks": this child's own balance (never pooled)
            text.Add(name);
            text.Add(badges);
            header.Add(avatar);
            header.Add(text);
            card.Add(header);

            var today = new Label();
            today.AddToClassList("body");
            today.AddToClassList("child-card__today");
            SetText(today, "parent_area.today_loading");
            card.Add(today);
            var chart = new ActivityChart();
            card.Add(chart);

            var progress = ChildProgressScreen.OpenButton(App, child, SetText);   // null outside the parent area
            if (progress != null) card.Add(progress);
            card.Add(OwnLogin(child));

            var edit = new Button(() => App.Screens.Push(new EditChildScreen(child.id)));
            edit.AddToClassList("btn");
            edit.AddToClassList("btn--text");
            edit.AddToClassList("child-card__edit");
            SetText(edit, "parent_area.edit");
            card.Add(edit);
            foreach (var t in new TextElement[] { name, today, edit }) TextFit.Attach(t);

            LoadActivity(child.id, today, chart);
            return card;
        }

        /// <summary>
        /// "Child's own login" (28 Dec 2026): On / Off / No password yet and "Manage" → the Parent PIN, then
        /// <see cref="ChildLoginScreen"/> (switch, password, log out all the child's devices).
        /// </summary>
        VisualElement OwnLogin(ProfileView child)
        {
            var row = new VisualElement();
            row.AddToClassList("child-card__login");
            var text = new VisualElement();
            text.AddToClassList("child-card__login-text");
            var title = new Label();
            title.AddToClassList("body");
            SetText(title, "child_login.title");
            var state = new Label { name = "child-login-state", pickingMode = PickingMode.Ignore };
            state.AddToClassList("chip");
            ChildLoginScreen.ShowState(state, SetText, ChildLoginRules.StateOf(child.childLogin));
            text.Add(title);
            text.Add(state);
            var manage = new Button(() => ChildLoginScreen.Start(App, child)) { name = "child-login-manage" };
            manage.AddToClassList("btn");
            manage.AddToClassList("btn--text");
            manage.AddToClassList("child-card__manage");
            SetText(manage, "child_login.manage");
            row.Add(text);
            row.Add(manage);
            foreach (var t in new TextElement[] { title, manage }) TextFit.Attach(t);
            return row;
        }

        async void LoadActivity(long id, Label today, ActivityChart chart)
        {
            try
            {
                var activity = await App.Parent.GetActivity(id, 7);
                if (IsDestroyed || activity == null) return;
                SetText(today, "parent_area.today", activity.todayMinutes);
                chart.SetDays(activity.days);
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"ParentAreaScreen: activity failed ({e.Status} {e.Code})");
                if (!IsDestroyed) SetText(today, "parent_area.today_unavailable");
            }
        }

        async void LogOut()
        {
            var shell = App.Shell;
            if (!await shell.Confirm(Loc.Get("home.log_out_title"), Loc.Get("home.log_out_message"), Loc.Get("home.log_out"))) return;
            try
            {
                using (shell.Loading()) await App.Auth.Logout();
            }
            catch (Exception e) { Debug.LogException(e); }
            App.Screens.ResetTo(new WelcomeScreen());
            App.ParentLock.Lock();
        }
    }
}
