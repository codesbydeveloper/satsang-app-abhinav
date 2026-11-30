using System;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Sign Up step 1 of 4, "About You" (client, 3 Nov 2026: fewer screens). One screen that grows as it is answered:
    /// the account type ("Just me" / "Parent"), then
    ///   Just me: "When is your birthday?" first (neutral wording, the wheels start at a middle year). Only a birthday at
    ///     or over the regional consent age reveals the first / last name and gender. Under it → "Please ask a parent"
    ///     (<see cref="AgeGateScreen"/>): nothing is sent or stored, and the birthday stays closed until the app is closed
    ///     (<see cref="AppServices.AgeGateBlocked"/>), contract 4.1.
    ///   Parent: first / last name, gender and "I am 18 or older" (required).
    /// Continue → step 2 (<see cref="RegisterScreen"/>). Everything here is private (only the username is public): it
    /// travels only with POST /auth/register and is never shown to others or logged. A server error for one of these
    /// fields brings the user back here (<see cref="ShowServerError"/>).
    /// </summary>
    public class AboutYouScreen : AppScreen
    {
        public const int YearsBack = 100;

        readonly ChoiceGroup type = new ChoiceGroup();
        readonly ChoiceGroup gender = ChoiceGroup.Chips();
        VisualElement birthdaySection, detailsSection;
        Button birthdayField, next;
        Label birthdayValue, birthdayError, genderError;
        FormField firstName, lastName;
        SwitchControl adult;
        DateTime? chosen;   // the picked birthday (Just me); never shown elsewhere or logged
        bool genderTouched;

        protected override string UxmlPath => "Screens/AboutYou";

        protected override ScreenLook Look => ScreenLook.Light;   // navy header card, light form (startup brand)
        public override bool FestiveBackground => true;   // startup screens: the client's festive picture with the Mandir (client, 19 Nov 2026)
        public override OnboardingSound Onboarding => OnboardingSound.On;   // the onboarding loop plays softly (30 Nov 2026)

        public override bool ShowsBackArrow => true;   // the same as Android Back (client, 30 Oct 2026)

        /// <summary>"adult" (Just me; the API's name for independent accounts), "parent", or null before the choice.</summary>
        public string AccountType => type.Selected;

        bool IsParent => AccountType == "parent";

        Label progress;

        /// <summary>The year wheel covers the last 100 years and starts in the middle: no hint of any age limit.</summary>
        public static DatePickerOptions BirthdayOptions(DateTime today, DateTime? value) => new DatePickerOptions
        {
            TitleKey = "birthday.label",
            Value = value,
            FirstYear = today.Year - YearsBack,
            LastYear = today.Year,
            NeutralStart = new DateTime(today.Year - YearsBack / 2, 1, 1),
        };

        /// <summary>The details as entered, cleaned the way the server stores them.</summary>
        public SignupDetails Details => new SignupDetails
        {
            FirstName = AuthValidation.CleanName(firstName.Value),
            LastName = AuthValidation.CleanName(lastName.Value),
            Gender = gender.Selected,
        };

        protected override void OnCreate()
        {
            // Step 1 of 5 (Just me, with the Online Classes question since 21 Nov 2026) or of 4 (Parent): the total follows
            // the account type as soon as it is picked.
            progress = AddProgress(SignupFlowFor(null), SignupStep.AboutYou);
            type.Changed += t => ShowProgress(progress, 1, SignupProgress.Count(SignupFlowFor(t)));
            birthdaySection = Q<VisualElement>("birthday-section");
            detailsSection = Q<VisualElement>("details-section");

            type.Add("adult", Q<Button>("type-independent"));
            type.Add("parent", Q<Button>("type-parent"));
            type.Changed += OnTypeChanged;

            birthdayField = OnClick("birthday-field", PickBirthday);
            birthdayValue = Q<Label>("birthday-value");
            birthdayError = Q<Label>("birthday-error");

            firstName = new FormField(Root, "first-name", FieldKind.Text, AuthValidation.Name);
            lastName = new FormField(Root, "last-name", FieldKind.Text, AuthValidation.Name);
            foreach (var f in new[] { firstName, lastName })
            {
                f.Field.textEdition.maxLength = AuthValidation.NameMax + 10;   // room for spaces the trim removes
                f.Field.textEdition.autoCorrection = false;                    // names are not dictionary words
                f.Changed += UpdateState;
            }
            firstName.Next = lastName;
            lastName.Submit = () => SoftKeyboard.Dismiss(Root);
            genderError = Q<Label>("gender-error");
            foreach (var value in AuthValidation.Genders) gender.Add(value, Q<Button>("gender-" + value));
            gender.Changed += _ => { genderTouched = true; UpdateState(); };
            adult = new SwitchControl(Root, "confirm-adult");
            adult.Changed += _ => UpdateState();

            next = OnClick("continue-button", Continue);
            OnClick("login-link", () => RegisterFlow.GoToLogin(App, null));
            KeyboardAvoider.Attach(Q<ScrollView>("scroll"));
            Loc.LanguageChanged += ShowBirthday;   // month names follow the language
            ShowBirthday();
            UpdateState();
        }

        protected override void OnDestroy()
        {
            Loc.LanguageChanged -= ShowBirthday;
            chosen = null;
        }

        void OnTypeChanged(string accountType)
        {
            if (accountType == "adult" && App.AgeGateBlocked)
            {
                App.Screens.ResetTo(new AgeGateScreen());   // stopped once this session: not again
                return;
            }
            if (accountType == "parent") chosen = null;   // a parent gives no birthday
            ShowBirthday();
            UpdateSections();
            UpdateState();
        }

        /// <summary>Which parts are open: Just me → the birthday, then (once it is fine) the details; Parent → the details + 18+.</summary>
        void UpdateSections()
        {
            bool justMe = AccountType == "adult";
            Reveal(birthdaySection, justMe);
            Reveal(detailsSection, IsParent || (justMe && BirthdayOk));
            adult.Button.style.display = IsParent ? DisplayStyle.Flex : DisplayStyle.None;
        }

        static void Reveal(VisualElement section, bool show)
        {
            bool shown = section.style.display != DisplayStyle.None;
            section.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (show && !shown) Motion.SlideUp(section);
        }

        /// <summary>A complete, possible birthday at or over the consent age (the age gate already ran on it).</summary>
        bool BirthdayOk => RegisterFlow.BirthdayProblem(chosen) == null
            && !AgeGate.NeedsParentAccount(chosen.Value, AgeGate.Today(), App.ConsentAge);

        async void PickBirthday()
        {
            var picked = await App.Shell.PickDate(BirthdayOptions(AgeGate.Today(), chosen));
            if (picked == null || IsDestroyed) return;   // cancelled: keep the previous choice
            chosen = picked;
            ShowBirthday();
            if (RegisterFlow.BirthdayProblem(chosen) == null && AgeGate.NeedsParentAccount(chosen.Value, AgeGate.Today(), App.ConsentAge))
            {
                // Under the consent age: nothing personal is asked, nothing is stored, no way back to this date.
                chosen = null;
                App.AgeGateBlocked = true;
                App.Screens.ResetTo(new AgeGateScreen());
                return;
            }
            UpdateSections();
            UpdateState();
        }

        void ShowBirthday()
        {
            bool has = chosen.HasValue;
            if (has) birthdayValue.text = DatePicker.Format(chosen.Value);
            else SetText(birthdayValue, "birthday.placeholder");
            birthdayField.EnableInClassList("date-field--empty", !has);
            var problem = has ? RegisterFlow.BirthdayProblem(chosen) : null;   // e.g. a date later this year
            birthdayError.text = problem == null ? "" : Loc.Get(problem);
            birthdayError.style.display = problem == null ? DisplayStyle.None : DisplayStyle.Flex;
            birthdayField.EnableInClassList("date-field--error", problem != null);
        }

        void UpdateState()
        {
            ShowGenderError(genderTouched ? AuthValidation.Gender(gender.Selected) : null);
            next.SetEnabled(RegisterFlow.AboutYouDone(AccountType, BirthdayOkOrParent, Details, adult.Value));
        }

        bool BirthdayOkOrParent => IsParent || (AccountType == "adult" && BirthdayOk);

        void ShowGenderError(string key)
        {
            genderError.text = key == null ? "" : Loc.Get(key);
            genderError.style.display = key == null ? DisplayStyle.None : DisplayStyle.Flex;
            Q<VisualElement>("gender").EnableInClassList("chip-list--error", key != null);
        }

        void Continue()
        {
            firstName.Touch();
            lastName.Touch();
            genderTouched = true;
            UpdateState();
            var details = Details;
            if (!RegisterFlow.AboutYouDone(AccountType, BirthdayOkOrParent, details, adult.Value)) return;
            SoftKeyboard.Dismiss(Root);
            var dob = IsParent ? (DateTime?)null : chosen.Value.Date;
            App.Screens.Push(new RegisterScreen(AccountType, dob, details, ShowServerError));
        }

        /// <summary>The server refused one of these fields (Create Your Account went Back to here first).</summary>
        public void ShowServerError(string field, string key)
        {
            switch (field)
            {
                case "firstName":
                    firstName.ShowServerError(AuthValidation.Name(firstName.Value) ?? key);
                    break;
                case "lastName":
                    lastName.ShowServerError(AuthValidation.Name(lastName.Value) ?? key);
                    break;
                case "gender":
                    genderTouched = true;
                    ShowGenderError(key);
                    break;
            }
            next.SetEnabled(false);
        }
    }

    /// <summary>Helpers shared by the sign-up steps (pure rules: SignupTests, ClientChanges3NovTests).</summary>
    public static class RegisterFlow
    {
        /// <summary>Null for a complete, possible birthday (not in the future); else the message key.</summary>
        public static string BirthdayProblem(DateTime? birthday) => birthday.HasValue
            ? AgeGate.Birthday(birthday.Value.Day, birthday.Value.Month, birthday.Value.Year, AgeGate.Today(), out _)
            : "birthday.incomplete";

        /// <summary>
        /// Whether the details may be shown (Just me: only after a birthday at or over the consent age; a parent: at once).
        /// Null type: nothing yet.
        /// </summary>
        public static bool ShowsDetails(string accountType, DateTime? birthday, DateTime today, int consentAge) =>
            accountType == "parent" || (accountType == "adult" && birthday.HasValue
                && AgeGate.Birthday(birthday.Value.Day, birthday.Value.Month, birthday.Value.Year, today, out var dob) == null
                && !AgeGate.NeedsParentAccount(dob, today, consentAge));

        /// <summary>Step 1 is complete: a type, the birthday passed (Just me), valid names + gender, and 18+ for a parent.</summary>
        public static bool AboutYouDone(string accountType, bool birthdayPassedOrParent, SignupDetails details, bool confirmAdult) =>
            (accountType == "adult" || accountType == "parent") && birthdayPassedOrParent && AuthValidation.DetailsValid(details)
            && (accountType != "parent" || confirmAdult);

        public static bool IsStep(AppScreen s) => s is AboutYouScreen || s is RegisterScreen;

        /// <summary>Leaves the sign-up steps for Login (Back from Login then returns to Welcome, not into the steps).</summary>
        public static void GoToLogin(AppServices app, string email) => app.Screens.ReplaceWhile(IsStep, new LoginScreen(email));
    }
}
