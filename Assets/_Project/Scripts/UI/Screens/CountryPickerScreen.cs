using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// "Country / region": a themed, searchable list (never Unity's DropdownField). Top group "Suggested": the
    /// pre-selected country (device region) when it is not pinned, then India, USA, UK, Canada, Australia; below it
    /// all 249 countries and regions in the app language's alphabetical order. The search finds the name in the app
    /// language, the English name, the code and common short names ("usa", "uk").
    /// A tap picks the country: <c>onPicked</c> runs (Settings saves it on the server there) and the screen closes.
    /// Opened from Profile setup, Add child, Edit child (parent area) and Settings (independent accounts).
    /// </summary>
    public class CountryPickerScreen : AppScreen, IParentAreaScreen
    {
        const string RowClass = "country-row";
        const string SelectedClass = "country-row--selected";

        readonly string current;
        readonly Func<string, Task> onPicked;
        readonly bool inParentArea;
        readonly List<(string code, Button row)> allRows = new List<(string, Button)>();
        readonly List<(string code, Button row)> topRows = new List<(string, Button)>();
        VisualElement topSection, allGroup, noMatch;
        TextField search;
        bool picking;

        /// <param name="current">The country shown as chosen (null: none yet).</param>
        /// <param name="onPicked">Runs with the tapped code before the screen closes; an ApiException keeps it open.</param>
        /// <param name="inParentArea">Opened from the parent area (Add child / Edit child): closes when that locks.</param>
        public CountryPickerScreen(string current, Func<string, Task> onPicked, bool inParentArea = false)
        {
            this.current = Countries.IsValid(current) ? current : null;
            this.onPicked = onPicked;
            this.inParentArea = inParentArea;
        }

        public bool ClosesWhenLocked => inParentArea;

        protected override string UxmlPath => "Screens/CountryPicker";

        public override OnboardingSound Onboarding => OnboardingSound.Keep;   // opened from setup and from Settings: the onboarding loop stays as it was

        protected override void OnCreate()
        {
            topSection = Q<VisualElement>("top-section");
            allGroup = Q<VisualElement>("all-group");
            noMatch = Q<VisualElement>("no-match");
            search = Q<TextField>("search");
            search.RegisterValueChangedCallback(_ => Filter());

            var topGroup = Q<VisualElement>("top-group");
            foreach (var code in Countries.TopGroup(current)) topRows.Add((code, AddRow(topGroup, code)));
            foreach (var code in Countries.Codes) allRows.Add((code, AddRow(allGroup, code)));
            Decorations.Apply(Q<VisualElement>("lists"));   // rows are built here, after the screen's own decoration
            Sort();
            MarkLast(topRows);
            Loc.LanguageChanged += Sort;   // the names change language: so does their order
            KeyboardAvoider.Attach(Q<ScrollView>("scroll"));
        }

        protected override void OnDestroy() => Loc.LanguageChanged -= Sort;

        Button AddRow(VisualElement group, string code)
        {
            var row = new Button { name = "country-" + code };
            row.AddToClassList("settings-row");
            row.AddToClassList(RowClass);
            var title = new Label();
            title.AddToClassList("settings-row__title");
            SetText(title, Countries.NameKey(code));
            row.Add(title);
            var check = new VisualElement();
            check.AddToClassList("country-row__check");
            check.Add(new ArtElement("check", 0));
            row.Add(check);
            row.EnableInClassList(SelectedClass, code == current);
            row.clicked += () => Pick(code);
            group.Add(row);
            return row;
        }

        /// <summary>The full list in the app language's alphabetical order.</summary>
        void Sort()
        {
            var byCode = new Dictionary<string, Button>();
            foreach (var (code, row) in allRows) byCode[code] = row;
            foreach (var code in Countries.Sorted(c => Loc.Get(Countries.NameKey(c)))) byCode[code].BringToFront();
            Filter();
        }

        void Filter()
        {
            var query = search.value ?? "";
            bool searching = Countries.Fold(query).Length > 0;
            topSection.style.display = searching ? DisplayStyle.None : DisplayStyle.Flex;
            var visible = new List<Button>();
            foreach (var (code, row) in allRows)
            {
                bool show = Countries.Matches(code, query, Loc.Get(Countries.NameKey(code)), Loc.GetIn(Loc.English, Countries.NameKey(code)));
                row.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                row.RemoveFromClassList("settings-row--last");
            }
            Button last = null;
            foreach (var child in allGroup.Children())
                if (child is Button b && b.style.display != DisplayStyle.None) last = b;
            last?.AddToClassList("settings-row--last");
            allGroup.style.display = last == null ? DisplayStyle.None : DisplayStyle.Flex;
            noMatch.style.display = last == null ? DisplayStyle.Flex : DisplayStyle.None;
        }

        static void MarkLast(List<(string code, Button row)> rows)
        {
            if (rows.Count > 0) rows[rows.Count - 1].row.AddToClassList("settings-row--last");
        }

        async void Pick(string code)
        {
            if (picking) return;
            picking = true;
            SoftKeyboard.Dismiss(Root);
            foreach (var (c, row) in topRows) row.EnableInClassList(SelectedClass, c == code);
            foreach (var (c, row) in allRows) row.EnableInClassList(SelectedClass, c == code);
            try
            {
                if (onPicked != null)
                    using (App.Shell.Loading()) await onPicked(code);
                if (!IsDestroyed) App.Screens.PopWithoutAsking(this);
            }
            catch (ApiException e)
            {
                // Saving failed (Settings): stay, show the old choice again.
                foreach (var (c, row) in topRows) row.EnableInClassList(SelectedClass, c == current);
                foreach (var (c, row) in allRows) row.EnableInClassList(SelectedClass, c == current);
                if (!IsDestroyed) App.Shell.Toast(Loc.Get(e.IsNetwork ? "common.offline_banner" : AuthErrors.MessageKey(e)));
            }
            finally { picking = false; }
        }
    }
}
