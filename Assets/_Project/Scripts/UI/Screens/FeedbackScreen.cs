using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Feedback (Milestone 2, chunk 2.3B; Home): category (Bug / Idea / Other chips), message (1–1000 characters with a
    /// counter), Send → POST /feedback for the playing profile with the app version and the device model. A child
    /// playing sees "Please don't write your name, phone number, address or school." above the box. The server's rate
    /// limit (429 FEEDBACK_RATE_LIMITED) gets its own friendly message. The message is never logged.
    /// </summary>
    public sealed class FeedbackScreen : AppScreen
    {
        readonly ChoiceGroup category = ChoiceGroup.Chips();
        TextField message;
        Label counter, formError;
        Button send;
        VisualElement form, sent;

        protected override string UxmlPath => "Screens/Feedback";

        protected override ScreenLook Look => ScreenLook.Light;   // navy header card, light form (like Sign Up)

        public override bool FestiveBackground => true;

        protected override void OnCreate()
        {
            form = Q<VisualElement>("form");
            sent = Q<VisualElement>("sent");
            foreach (var c in FeedbackRules.Categories) category.Add(c, Q<Button>("category-" + c));
            category.Changed += _ => ApplyButton();   // every answer is kept here, never read back from the UI
            message = Q<TextField>("message");
            message.maxLength = FeedbackRules.MaxLength;
            message.RegisterValueChangedCallback(_ => ApplyButton());
            counter = Q<Label>("counter");
            formError = Q<Label>("form-error");
            send = OnClick("send-button", Send);
            OnClick("done-button", () => App.Screens.Back());
            Q<VisualElement>("child-warning").style.display =
                FeedbackRules.ShowsChildWarning(App.Settings.ActiveProfile) ? DisplayStyle.Flex : DisplayStyle.None;
            KeyboardAvoider.Attach(Q<ScrollView>("scroll"));
            ApplyButton();
        }

        protected override void OnShow() => ApplyButton();

        void ApplyButton()
        {
            counter.text = FeedbackRules.Counter(message.value);   // numbers only, the same in both languages
            send.SetEnabled(FeedbackRules.CanSend(category.Selected, message.value, IsSubmitting) && App.Settings.ActiveProfile != null);
            formError.text = string.Empty;
        }

        void Send()
        {
            var profile = App.Settings.ActiveProfile;
            if (profile == null || !FeedbackRules.CanSend(category.Selected, message.value, false)) return;
            var request = new FeedbackRequest
            {
                profileId = profile.id,
                category = category.Selected,
                message = message.value.Trim(),
                appVersion = Application.version,
                device = FeedbackRules.Device(SystemInfo.deviceModel, SystemInfo.operatingSystem),
            };
            Submit(send, async () =>
            {
                await App.Home.SendFeedback(request);
                if (IsDestroyed) return;
                message.value = "";
                form.style.display = DisplayStyle.None;
                send.style.display = DisplayStyle.None;
                sent.style.display = DisplayStyle.Flex;
                Motion.Celebrate(sent);
            }, e =>
            {
                SetText(formError, FeedbackRules.ErrorKey(e));
                if (e.IsRateLimited) App.Shell.Toast(Loc.Get("feedback.rate_limited"));
            });
        }
    }
}
