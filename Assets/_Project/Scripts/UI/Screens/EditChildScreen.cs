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
    /// Edit child (parent area, behind the PIN): username (live check; the current name counts as available), avatar,
    /// path, the child's app language, Content Language (client, 3 Nov 2026) and country / region (searchable list, private). "Save changes" stays at the bottom, enabled only once something changed; it
    /// saves only what changed with PATCH /profiles/{id}, shows "Saved" and returns to the parent area (which shows
    /// the new values). Back or Cancel with unsaved changes asks "Discard changes?". The birthday is not editable and
    /// never shown.
    /// </summary>
    public class EditChildScreen : AppScreen, IParentAreaScreen
    {
        readonly long profileId;
        ProfileView child;
        UsernameField username;
        AvatarPicker avatars;
        AvatarImage preview;
        readonly ChoiceGroup path = new ChoiceGroup();
        readonly ChoiceGroup language = new ChoiceGroup();
        readonly ChoiceGroup contentLanguage = new ChoiceGroup();
        CountryField country;
        Button save;
        Label saveError, studentChip;
        bool asking;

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
            language.Add(Loc.English, Q<Button>("choice-en"));
            language.Add(Loc.Gujarati, Q<Button>("choice-gu"));
            if (Loc.HasLanguage(child?.language)) language.Select(child.language, notify: false);
            language.Changed += _ => UpdateState();
            contentLanguage.Add(Loc.English, Q<Button>("content-en"));
            contentLanguage.Add(Loc.Gujarati, Q<Button>("content-gu"));
            if (child != null) contentLanguage.Select(UserSettings.ContentLanguageOf(child), notify: false);
            contentLanguage.Changed += _ => UpdateState();
            country = new CountryField(Root, "country-field", child?.country);
            country.Open = () => App.Screens.Push(new CountryPickerScreen(country.Value, code =>
            {
                country.Set(code);
                return System.Threading.Tasks.Task.CompletedTask;
            }, inParentArea: true));
            country.Changed += _ => UpdateState();
            saveError = Q<Label>("save-error");
            save = OnClick("save-button", Save);
            OnClick("cancel", Leave);
            OnClick("delete-profile", () =>
            {
                if (child != null && !IsSubmitting) DeleteChildScreen.Start(App, child);   // unsaved edits are simply not kept
            });
            // Loyadham Online Classes (21 Nov 2026): this child's status; tap → the question (saved on its own screen).
            studentChip = Q<Label>("student-chip");
            OnClick("student-row", OpenStudentStatus);
            App.ProfilesRefreshed += OnProfilesRefreshed;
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

        protected override void OnDestroy()
        {
            country?.Dispose();
            App.ProfilesRefreshed -= OnProfilesRefreshed;
        }

        protected override void OnShow()
        {
            RefreshStudent();               // the cached status at once (also back from StudentStatusScreen)
            _ = App.RefreshProfiles();      // then the server's: an admin may have verified the child meanwhile
        }

        void OnProfilesRefreshed()
        {
            if (!IsDestroyed && Root?.panel != null) RefreshStudent();
        }

        string StudentStatusNow => StudentStatusSaver.StatusOf(App.Auth.Current, profileId);

        void RefreshStudent()
        {
            var status = StudentStatusNow;
            StudentChip.Apply(studentChip, SetText, status);
            Q<VisualElement>("student-chevron").style.display = StudentStatus.IsLocked(status) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        /// <summary>Not answered / change the answer; verified / confirmed: read-only (nothing opens). Unsaved edits stay.</summary>
        void OpenStudentStatus()
        {
            if (child == null || IsSubmitting) return;
            if (StudentStatus.IsLocked(StudentStatusNow))
            {
                App.Shell.Toast(Loc.Get("student.locked_note"));
                return;
            }
            App.Screens.Push(new StudentStatusScreen(profileId, StudentAudience.Child));
        }

        EditChildRequest Changes() => child == null ? null : ChildEdits.Diff(child,
            username.Value, avatars.Selected, path.Selected, language.Selected, country.Value, contentLanguage.Selected);

        void UpdateState() => save.SetEnabled(ChildEdits.CanSave(Changes(), username.Value != child?.username, username.CanContinue));

        /// <summary>Back: unsaved changes ask first.</summary>
        public override bool OnBack()
        {
            Leave();
            return true;
        }

        async void Leave()
        {
            if (asking || IsSubmitting) return;
            if (Changes() != null)
            {
                asking = true;
                bool discard;
                try
                {
                    discard = await App.Shell.Confirm(Loc.Get("edit_child.discard_title"), Loc.Get("edit_child.discard_message"),
                        Loc.Get("edit_child.discard"), Loc.Get("edit_child.keep_editing"));
                }
                finally { asking = false; }
                if (!discard) return;
            }
            App.Screens.PopWithoutAsking(this);
        }

        void Save()
        {
            var changes = Changes();
            if (changes == null) return;
            saveError.style.display = DisplayStyle.None;
            Submit(save, async () =>
            {
                await App.Parent.EditChild(profileId, changes);
                if (changes.language != null) App.Settings.ForgetPendingLanguage(profileId);   // the parent's newest choice
                App.Shell.Toast(Loc.Get("edit_child.saved"));
                App.Screens.PopWithoutAsking(this);   // the parent area rebuilds with the new values (OnShow)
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
