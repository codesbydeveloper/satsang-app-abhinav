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
    /// Edit child (parent area): username (live check; the current name counts as available), avatar and path.
    /// Saves only what changed with PATCH /profiles/{id}. The birthday is not editable and never shown.
    /// </summary>
    public class EditChildScreen : AppScreen, IParentAreaScreen
    {
        readonly long profileId;
        ProfileView child;
        UsernameField username;
        AvatarPicker avatars;
        AvatarImage preview;
        readonly ChoiceGroup path = new ChoiceGroup();
        Button save;
        Label saveError;

        public EditChildScreen(long profileId) { this.profileId = profileId; }

        public bool ClosesWhenLocked => true;

        protected override string UxmlPath => "Screens/EditChild";

        protected override void OnCreate()
        {
            child = ParentService.Children(App.Auth.Current).FirstOrDefault(p => p.id == profileId);
            username = new UsernameField(Root, "username", App.Auth.CheckUsername, child?.username);
            username.Field.SetValueWithoutNotify(child?.username ?? "");
            username.Changed += UpdateState;
            preview = new AvatarImage();
            preview.Set(child?.avatarId ?? 0);
            Q<VisualElement>("preview-slot").Add(preview);
            avatars = new AvatarPicker(Q<VisualElement>("avatar-grid"));
            avatars.Changed += id =>
            {
                preview.Set(id, avatars.KindOf(id));
                Motion.Bloom(preview);
                UpdateState();
            };
            path.Add(UserSettings.Sanatan, Q<Button>("choice-sanatan"));
            path.Add(UserSettings.Satsang, Q<Button>("choice-satsang"));
            if (child?.mode != null) path.Select(child.mode, notify: false);
            path.Changed += _ => UpdateState();
            saveError = Q<Label>("save-error");
            save = OnClick("save-button", Save);
            OnClick("cancel", () => App.Screens.PopWithoutAsking(this));
            KeyboardAvoider.Attach(Q<ScrollView>("scroll"));
            LoadAvatars();
            Run(() => username.Checker.Update(child?.username));   // shows "Current name"
            UpdateState();
        }

        async void LoadAvatars()
        {
            var loading = Q<VisualElement>("avatar-loading");
            try
            {
                var list = await App.Auth.GetAvatars();
                if (IsDestroyed) return;
                avatars.SetAvatars(list?.avatars ?? new List<AvatarView>());
                if (child != null) avatars.Select(child.avatarId, notify: false);
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"EditChildScreen: avatars failed ({e.Status} {e.Code})");
            }
            finally
            {
                if (!IsDestroyed) loading.style.display = DisplayStyle.None;
            }
        }

        EditChildRequest Changes()
        {
            if (child == null) return null;
            var r = new EditChildRequest();
            if (username.Value != child.username) r.username = username.Value;
            if (avatars.Selected.HasValue && avatars.Selected != child.avatarId) r.avatarId = avatars.Selected;
            if (path.Selected != null && path.Selected != child.mode) r.mode = path.Selected;
            return r.username == null && r.avatarId == null && r.mode == null ? null : r;
        }

        void UpdateState() => save.SetEnabled(username.CanContinue && Changes() != null);

        void Save()
        {
            var changes = Changes();
            if (changes == null) return;
            saveError.style.display = DisplayStyle.None;
            Submit(save, async () =>
            {
                await App.Parent.EditChild(profileId, changes);
                App.Shell.Toast(Loc.Get("edit_child.saved"));
                App.Screens.PopWithoutAsking(this);
            }, e =>
            {
                var nameState = ProfileCreateErrors.UsernameStateOf(e);
                if (nameState != null)
                {
                    username.ShowServerError(nameState.Value, ProfileCreateErrors.UsernameKey(e));
                    return;
                }
                SetText(saveError, e.IsNetwork ? "profile_setup.offline" : AuthErrors.MessageKey(e));
                saveError.style.display = DisplayStyle.Flex;
                Motion.GentleShake(saveError);
            });
        }
    }
}
