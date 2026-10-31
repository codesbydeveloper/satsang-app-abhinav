using System;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Sign Up, "Your details" (client change, Oct 2026), for both account types: first name, last name and gender
    /// (three chips). Independent accounts come here after the birthday step (the age gate already ran, so nothing
    /// personal is asked before it); parents straight after choosing the account type. Continue → email / password.
    /// The details are private (only the username is public): they travel only with POST /auth/register and are never
    /// shown to others or logged. A server error for one of these fields brings the user back here (<see cref="ShowServerError"/>).
    /// </summary>
    public class DetailsScreen : AppScreen
    {
        readonly string accountType;   // "adult" (independent) | "parent"
        DateTime? dob;                 // independent only, from the birthday step; never shown or logged
        FormField firstName, lastName;
        readonly ChoiceGroup gender = ChoiceGroup.Chips();
        Label genderError;
        bool genderTouched;
        Button next;

        public DetailsScreen(string accountType, DateTime? dob)
        {
            this.accountType = accountType;
            this.dob = dob;
        }

        bool IsParent => accountType == "parent";

        public string AccountType => accountType;

        /// <summary>True when the birthday step came first (independent accounts).</summary>
        public bool HasBirthday => dob.HasValue;

        protected override string UxmlPath => "Screens/Details";

        protected override ScreenLook Look => ScreenLook.Light;   // navy header card, light form (startup brand)

        public override bool ShowsBackArrow => true;   // the same as Android Back (client, 30 Oct 2026)

        /// <summary>The details as entered, cleaned the way the server stores them.</summary>
        public SignupDetails Details => new SignupDetails
        {
            FirstName = AuthValidation.CleanName(firstName.Value),
            LastName = AuthValidation.CleanName(lastName.Value),
            Gender = gender.Selected,
        };

        protected override void OnCreate()
        {
            AddProgress(SignupFlowFor(IsParent ? "parent" : "adult"), SignupStep.Details);
            SetText(Q<Label>("subtitle"), IsParent ? "details.parent_subtitle" : "details.subtitle");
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

            next = OnClick("continue-button", Continue);
            KeyboardAvoider.Attach(Q<ScrollView>("scroll"));
            UpdateState();
        }

        void UpdateState()
        {
            ShowGenderError(genderTouched ? AuthValidation.Gender(gender.Selected) : null);
            next.SetEnabled(AuthValidation.DetailsValid(Details));
        }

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
            if (!AuthValidation.DetailsValid(details)) return;
            SoftKeyboard.Dismiss(Root);
            App.Screens.Push(new RegisterScreen(accountType, dob, details, ShowServerError));
        }

        /// <summary>The server refused one of these fields (RegisterScreen went Back to here first).</summary>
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

        protected override void OnDestroy() => dob = null;
    }
}
