using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// "When is your birthday?" — the neutral age gate for independent accounts, asked before any personal detail
    /// (contract 4.1). Nothing hints at the cut-off age. Under the regional consent age → "ask a parent" (nothing is
    /// sent or stored, and the date cannot be changed again in this session). Otherwise → email/password.
    /// The date of birth is never shown elsewhere or logged; it only travels to the register call.
    /// </summary>
    public class BirthdayScreen : AppScreen
    {
        DropdownField day, month, year;
        Button next;
        Label error;
        readonly List<int> years = new List<int>();

        static readonly string[] MonthKeys =
        {
            "month.1", "month.2", "month.3", "month.4", "month.5", "month.6",
            "month.7", "month.8", "month.9", "month.10", "month.11", "month.12",
        };

        protected override string UxmlPath => "Screens/Birthday";

        protected override void OnCreate()
        {
            day = Q<DropdownField>("day");
            month = Q<DropdownField>("month");
            year = Q<DropdownField>("year");
            error = Q<Label>("birthday-error");

            day.choices = Enumerable.Range(1, 31).Select(d => d.ToString(CultureInfo.InvariantCulture)).ToList();
            int thisYear = AgeGate.Today().Year;
            for (int y = thisYear; y >= AgeGate.MinYear; y--) years.Add(y);   // newest first, no pre-selected year
            year.choices = years.Select(y => y.ToString(CultureInfo.InvariantCulture)).ToList();
            FillMonths();

            foreach (var field in new[] { day, month, year })
                field.RegisterValueChangedCallback(_ => UpdateState());
            next = OnClick("continue-button", Continue);
            Loc.LanguageChanged += FillMonths;
            UpdateState();
        }

        protected override void OnDestroy() => Loc.LanguageChanged -= FillMonths;

        void FillMonths()
        {
            int selected = month.index;
            month.choices = MonthKeys.Select(k => Loc.Get(k)).ToList();
            if (selected >= 0) month.SetValueWithoutNotify(month.choices[selected]);
        }

        static int? Selected(DropdownField f) => f.index >= 0 ? f.index : (int?)null;

        string Check(out DateTime dob)
        {
            int? d = Selected(day) + 1, m = Selected(month) + 1;
            int? y = Selected(year) is int i ? years[i] : (int?)null;
            return AgeGate.Birthday(d, m, y, AgeGate.Today(), out dob);
        }

        void UpdateState()
        {
            var problem = Check(out _);
            bool complete = problem != "birthday.incomplete";
            // Only say something once all three are chosen (e.g. 31 February).
            error.text = complete && problem != null ? Loc.Get(problem) : "";
            error.style.display = complete && problem != null ? DisplayStyle.Flex : DisplayStyle.None;
            next.SetEnabled(problem == null);
        }

        void Continue()
        {
            if (Check(out var dob) != null) return;
            if (AgeGate.NeedsParentAccount(dob, AgeGate.Today(), App.ConsentAge))
            {
                App.AgeGateBlocked = true;
                App.Screens.ResetTo(new AgeGateScreen());   // no way back to this date in this session
                return;
            }
            App.Screens.Push(new RegisterScreen("adult", dob));
        }
    }
}
