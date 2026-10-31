using System;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// "When is your birthday?" — the neutral age gate for independent accounts, asked before any personal detail
    /// (contract 4.1). One field ("5 May 2001" / "Select your birthday") opens the date picker sheet; nothing hints at
    /// the cut-off age (the wheels start at a neutral middle year). Under the regional consent age → "ask a parent"
    /// (nothing sent or stored, the date cannot be changed again this session). Otherwise → Your details → email / password.
    /// The date of birth is never shown elsewhere or logged; it only travels to the register call.
    /// </summary>
    public class BirthdayScreen : AppScreen
    {
        public const int YearsBack = 100;

        Button field, next;
        Label valueLabel, error;
        DateTime? chosen;

        protected override string UxmlPath => "Screens/Birthday";

        protected override ScreenLook Look => ScreenLook.Light;   // navy header card, light form (startup brand)

        public override bool ShowsBackArrow => true;   // the same as Android Back (client, 30 Oct 2026)

        protected override void OnCreate()
        {
            AddProgress(SignupFlowFor("adult"), SignupStep.Birthday);   // only independent accounts are asked
            field = OnClick("birthday-field", Pick);
            valueLabel = Q<Label>("birthday-value");
            error = Q<Label>("birthday-error");
            next = OnClick("continue-button", Continue);
            Loc.LanguageChanged += ShowValue;   // month names follow the language
            ShowValue();
            UpdateState();
        }

        protected override void OnDestroy() => Loc.LanguageChanged -= ShowValue;

        /// <summary>The year wheel covers the last 100 years and starts in the middle: no hint of any age limit.</summary>
        public static DatePickerOptions BirthdayOptions(DateTime today, DateTime? value) => new DatePickerOptions
        {
            TitleKey = "birthday.label",
            Value = value,
            FirstYear = today.Year - YearsBack,
            LastYear = today.Year,
            NeutralStart = new DateTime(today.Year - YearsBack / 2, 1, 1),
        };

        async void Pick()
        {
            var picked = await App.Shell.PickDate(BirthdayOptions(AgeGate.Today(), chosen));
            if (picked == null) return;   // cancelled: keep the previous choice
            chosen = picked;
            ShowValue();
            UpdateState();
        }

        void ShowValue()
        {
            bool has = chosen.HasValue;
            if (has) valueLabel.text = DatePicker.Format(chosen.Value);
            else SetText(valueLabel, "birthday.placeholder");
            field.EnableInClassList("date-field--empty", !has);
        }

        void UpdateState()
        {
            string problem = chosen.HasValue
                ? AgeGate.Birthday(chosen.Value.Day, chosen.Value.Month, chosen.Value.Year, AgeGate.Today(), out _)
                : "birthday.incomplete";
            bool show = chosen.HasValue && problem != null;   // e.g. a date later this year
            error.text = show ? Loc.Get(problem) : "";
            error.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            field.EnableInClassList("date-field--error", show);
            next.SetEnabled(problem == null);
        }

        void Continue()
        {
            if (!chosen.HasValue || AgeGate.Birthday(chosen.Value.Day, chosen.Value.Month, chosen.Value.Year, AgeGate.Today(), out var dob) != null)
                return;
            var next = RegisterFlow.AfterBirthday(dob, AgeGate.Today(), App.ConsentAge);
            if (next is AgeGateScreen)
            {
                chosen = null;
                App.AgeGateBlocked = true;
                App.Screens.ResetTo(next);   // no way back to this date in this session
                return;
            }
            App.Screens.Push(next);
        }
    }
}
