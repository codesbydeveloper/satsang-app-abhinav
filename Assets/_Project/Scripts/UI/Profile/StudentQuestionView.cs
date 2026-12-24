using System;
using System.Globalization;
using SatsangSpark.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>Sets a localized text that follows language changes (AppScreen.SetText).</summary>
    public delegate void TextSetter(TextElement element, string key, params object[] args);

    /// <summary>
    /// The "Loyadham Online Classes" question (client, 21 Nov 2026) on Sign Up step 4 (Just me), Add child step 3 and
    /// <c>StudentStatusScreen</c> (answer later / change). The same markup on every screen (see ProfileSetup.uxml):
    /// <list type="bullet">
    /// <item>student-title (header), student-subtitle;</item>
    /// <item>student-yes / student-no option cards (<c>choice-card choice-card--orange</c>: orange border, glow and tick
    ///   like the path cards); student-yes-text;</item>
    /// <item>student-verify-note (after Yes): "+10 Sparks once verified.", badge student-verify-sparks;</item>
    /// <item>student-follow-up (after No only): student-follow-up-text, badge student-interest-sparks,
    ///   student-interested / student-not-now cards, student-form (only after "Yes, I'm interested" and only when the
    ///   config has a form address; opens it in the browser).</item>
    /// </list>
    /// Every tap is stored in <see cref="Answer"/> (never read back from the cards), so Back, a language switch or a
    /// failed save never loses it. The screen saves the answer (Next / Finish / Save); this view never calls the server.
    /// </summary>
    public sealed class StudentQuestionView
    {
        public const string Yes = "yes", No = "no";

        readonly VisualElement scope;
        readonly ChoiceGroup enrolled = new ChoiceGroup();
        readonly ChoiceGroup interest = new ChoiceGroup();
        readonly Func<string> formUrl;
        readonly VisualElement note, followUp;
        readonly Button form;

        /// <summary>The answer so far (also when the cards are re-localized or the step is left and shown again).</summary>
        public StudentAnswer Answer { get; }

        public StudentAudience Audience { get; }

        /// <summary>Raised after every change of the answer (the screen enables Next / Save).</summary>
        public event Action Changed;

        /// <summary>Opens a web address (tests replace it).</summary>
        public static Action<string> OpenUrl = Application.OpenURL;

        /// <param name="scope">The step / screen holding the elements (header title included).</param>
        /// <param name="formUrl">The current interest form address (<see cref="StudentStatus.FormUrl"/>; null hides the button).</param>
        /// <param name="answer">An answer given earlier (Back) or the saved status (<see cref="StudentAnswer.FromStatus"/>).</param>
        public StudentQuestionView(VisualElement scope, StudentAudience audience, StudentRewards rewards, Func<string> formUrl,
            TextSetter setText, StudentAnswer answer = null)
        {
            this.scope = scope;
            this.formUrl = formUrl ?? (() => null);
            Audience = audience;
            Answer = answer ?? new StudentAnswer();

            setText(Need<Label>("student-title"), StudentQuestionText.Title(audience));
            setText(Need<Label>("student-subtitle"), StudentQuestionText.Subtitle);
            setText(Need<Label>("student-yes-text"), StudentQuestionText.Yes(audience));
            setText(Need<Label>("student-verify-text"), SatsangSpark.Localization.Plural.Key(StudentQuestionText.VerifyNote(audience), rewards.Verified),
                rewards.Verified.ToString(CultureInfo.InvariantCulture));
            setText(Need<Label>("student-verify-sparks"), SatsangSpark.Localization.Plural.Key(StudentQuestionText.SparksBadge, rewards.Verified), rewards.Verified.ToString(CultureInfo.InvariantCulture));
            setText(Need<Label>("student-follow-up-text"), StudentQuestionText.FollowUp(audience));
            setText(Need<Label>("student-interest-sparks"), SatsangSpark.Localization.Plural.Key(StudentQuestionText.SparksBadge, rewards.InterestConfirmed), rewards.InterestConfirmed.ToString(CultureInfo.InvariantCulture));

            note = Need<VisualElement>("student-verify-note");
            followUp = Need<VisualElement>("student-follow-up");
            form = Need<Button>("student-form");
            form.clicked += OpenForm;

            enrolled.Add(Yes, Need<Button>("student-yes"));
            enrolled.Add(No, Need<Button>("student-no"));
            interest.Add(Yes, Need<Button>("student-interested"));
            interest.Add(No, Need<Button>("student-not-now"));
            enrolled.Changed += v => Answer.SetEnrolled(v == Yes);
            interest.Changed += v => Answer.SetInterested(v == Yes);
            Answer.Changed += OnAnswerChanged;
            Refresh();
        }

        T Need<T>(string name) where T : VisualElement =>
            scope.Q<T>(name) ?? throw new InvalidOperationException($"StudentQuestionView: element '{name}' not found.");

        void OnAnswerChanged()
        {
            bool followUpWasHidden = followUp.style.display == DisplayStyle.None;
            Refresh();
            if (followUpWasHidden && Answer.ShowsFollowUp) Motion.FadeIn(followUp);
            Changed?.Invoke();
        }

        /// <summary>Shows the stored answer: selected cards, the note after Yes, the follow-up only after No, the form button.</summary>
        public void Refresh()
        {
            if (Answer.Enrolled.HasValue) enrolled.Select(Answer.Enrolled.Value ? Yes : No, notify: false);
            if (Answer.Interested.HasValue) interest.Select(Answer.Interested.Value ? Yes : No, notify: false);
            Show(note, Answer.ShowsVerifyNote);
            Show(followUp, Answer.ShowsFollowUp);
            Show(form, Answer.ShowsFormButton(formUrl()));
        }

        static void Show(VisualElement e, bool show) => e.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>Verified / confirmed: the cards stay visible but cannot be changed (the form button stays usable).</summary>
        public void SetReadOnly(bool readOnly)
        {
            foreach (var name in new[] { "student-yes", "student-no", "student-interested", "student-not-now" })
                Need<Button>(name).SetEnabled(!readOnly);
        }

        /// <summary>The interest form in the browser (the address comes from the server; never anything personal in it).</summary>
        void OpenForm()
        {
            var url = formUrl();
            if (!string.IsNullOrEmpty(url)) OpenUrl(url);
        }
    }
}
