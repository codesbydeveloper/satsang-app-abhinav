using System.Linq;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// "Loyadham Online Classes" answered later or changed (client, 21 Nov 2026): from Settings (an independent account's
    /// own profile) and from Parent area → Edit child (that child; runs in the parent area and closes when it locks). The
    /// same question as in Sign Up / Add child (<see cref="StudentQuestionView"/>), pre-selected from the saved status;
    /// "Save" is enabled only for a complete answer that differs from it. Verified / Interested – confirmed: read-only
    /// (the cards cannot be changed, no Save; the callers do not even open it then, but a status that changed on the
    /// server meanwhile ends here too). Errors: <see cref="StudentStatusSaver"/> (retry; 409 → refreshed and shown).
    /// </summary>
    public class StudentStatusScreen : AppScreen, IParentAreaScreen
    {
        readonly long profileId;
        readonly StudentAudience audience;
        StudentQuestionView question;
        Label chip;
        Button save;
        VisualElement lockedNote;

        public StudentStatusScreen(long profileId, StudentAudience audience)
        {
            this.profileId = profileId;
            this.audience = audience;
        }

        public long ProfileId => profileId;

        public bool ClosesWhenLocked => audience == StudentAudience.Child;

        protected override string UxmlPath => "Screens/StudentStatus";

        string Status => StudentStatusSaver.StatusOf(App.Auth.Current, profileId);

        public bool IsReadOnly => StudentStatus.IsLocked(Status);

        protected override void OnCreate()
        {
            chip = Q<Label>("student-status-chip");
            lockedNote = Q<VisualElement>("student-locked");
            question = new StudentQuestionView(Root, audience, StudentRewards.From(App.Config),
                () => StudentStatus.FormUrl(App.Config), SetText, StudentAnswer.FromStatus(Status));
            question.Changed += UpdateState;
            save = OnClick("student-save", Save);
            var child = audience == StudentAudience.Child
                ? App.Auth.Current?.profiles?.FirstOrDefault(p => p.id == profileId) : null;
            var forChild = Q<Label>("student-for");
            forChild.style.display = child != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (child != null) SetText(forChild, "student.for_child", child.username);   // the child's own name
            UpdateState();
        }

        void UpdateState()
        {
            var status = Status;
            bool locked = StudentStatus.IsLocked(status);
            StudentChip.Apply(chip, SetText, status);
            question.SetReadOnly(locked);
            lockedNote.style.display = locked ? DisplayStyle.Flex : DisplayStyle.None;
            if (locked) Q<VisualElement>("student-verify-note").style.display = DisplayStyle.None;   // already verified: no "will verify"
            save.style.display = locked ? DisplayStyle.None : DisplayStyle.Flex;
            save.SetEnabled(CanSave(question.Answer, status));
        }

        /// <summary>Save: a complete answer, different from the saved status, while not locked.</summary>
        public static bool CanSave(StudentAnswer answer, string status) =>
            !StudentStatus.IsLocked(status) && answer != null && answer.IsComplete && !answer.Matches(status);

        void Save()
        {
            if (!CanSave(question.Answer, Status)) return;
            Submit(save, async () =>
            {
                var result = await StudentStatusSaver.Save(App, profileId, question.Answer);
                if (IsDestroyed) return;
                if (result == StudentStatusSaver.Result.Saved)
                {
                    App.Shell.Toast(Loc.Get("student.saved"));
                    App.Screens.PopWithoutAsking(this);   // Settings / Edit child show the new chip (OnShow)
                    return;
                }
                UpdateState();   // locked meanwhile: read-only with the server's status; not saved: the answer stays
            }, null);
        }
    }
}
