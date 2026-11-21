using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Add child ends on the festive Congratulations page (client, 18 Nov 2026), for every new child: the child's
    /// username, the age group as a small gold chip, no "+100 Sparks" (the sign-up bonus is reserved per account at email
    /// verification, never for a child profile); "Let's start" → Set Parent PIN after the first child, else back to the
    /// parent area. The old "Welcome, {name}!" step is gone.
    /// </summary>
    public class AddChildCongrats18NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static string Rule(string uss, string selector) =>
            Regex.Match(uss, @"(^|\n)" + Regex.Escape(selector) + @"(,[^{]*)?\s*\{([^}]*)\}").Groups[3].Value;

        [Test]
        public void EveryNewChild_EndsOnCongratulations_WithTheAgeGroup_NoSparks()
        {
            var code = Source("Scripts/UI/Screens/AddChildScreen.cs");
            StringAssert.Contains("if (created != null && App.Congratulations.TryClaim(created.id))", code, "first and later children alike");
            StringAssert.Contains("ShowCongratulations(created.username ?? request.username, created.ageGroup);", code, "the child's username + age group");
            StringAssert.Contains("App.Screens.Replace(congrats);", code);
            var show = code.Substring(code.IndexOf("void ShowCongratulations("));
            show = show.Substring(0, show.IndexOf("void OnCreateFailed("));
            StringAssert.Contains("}, ageGroup);", show, "no sparks argument: the chip stays hidden for a child");
            StringAssert.DoesNotContain("SignupBonus", code);
            StringAssert.Contains("if (sparks > 0)", Source("Scripts/UI/Screens/CongratulationsScreen.cs"), "0 hides +100 Sparks");
        }

        [Test]
        public void LetsStart_FirstChild_ParentPin_LaterChildren_BackToTheParentArea()
        {
            var code = Source("Scripts/UI/Screens/AddChildScreen.cs");
            var show = code.Substring(code.IndexOf("void ShowCongratulations("));
            show = show.Substring(0, show.IndexOf("void OnCreateFailed("));
            StringAssert.Contains("if (first) AfterFirstChild(app);", show, "first child: Set Parent PIN as before");
            StringAssert.Contains("app.Screens.PopWithoutAsking(congrats);", show, "later children: where Add child was opened");
            StringAssert.Contains("app.Screens.ResetTo(new ParentHomeScreen())", show, "Add child was the root: Who is playing?");
            // The parent area rebuilds its list every time it is shown (Build() first, unconditionally: the new child is
            // there at once), then refreshes from the server (21 Nov 2026) and rebuilds again when something changed.
            var area = Source("Scripts/UI/Screens/ParentAreaScreen.cs");
            StringAssert.IsMatch(@"protected override void OnShow\(\)\s*\{\s*Build\(\);\s*_ = App\.RefreshProfiles\(\);", area,
                "the parent area rebuilds its list when shown again: the new child is there");
            StringAssert.IsMatch(@"!= shown\) Build\(\);", area, "after the refresh: rebuilt when the list changed");
        }

        [Test]
        public void OldWelcomeStep_Removed()
        {
            var code = Source("Scripts/UI/Screens/AddChildScreen.cs");
            foreach (var gone in new[] { "DoneStep", "ShowDone", "done-slot", "done-title", "done-badge-slot", "done-button" })
                StringAssert.DoesNotContain(gone, code);
            var uxml = Source("UI/Resources/Screens/AddChild.uxml");
            // The old Welcome card is gone (its elements and texts). "step-4" is the real Avatar & finish step since
            // 21 Nov 2026 (Loyadham Online Classes became step 3), so the step number itself is not checked.
            foreach (var gone in new[] { "done-slot", "done-title", "done-badge-slot", "done-button", "add-child__badge" })
                StringAssert.DoesNotContain(gone, uxml);
            StringAssert.DoesNotContain("add_child.done", uxml);
            StringAssert.DoesNotContain("name=\"step-5\"", uxml, "no step after Avatar & finish: every child ends on Congratulations");
            StringAssert.DoesNotContain("add-child__badge", Source("UI/Resources/Screens/AddChild.uss"));
            foreach (var lang in new[] { "en", "gu" })
            {
                var keys = JObject.Parse(Source($"Localization/{lang}.json")).Properties().Select(p => p.Name).ToList();
                CollectionAssert.DoesNotContain(keys, "add_child.done_title", lang);
                CollectionAssert.DoesNotContain(keys, "add_child.done_hint", lang);
            }
            StringAssert.DoesNotContain("ForChild", Source("Scripts/Core/Congratulations.cs"), "no first-child-only rule any more");
        }

        [Test]
        public void AgeGroup_SmallGoldChip_OnTheCongratulationsPage()
        {
            var uss = Source("UI/Resources/Screens/Congratulations.uss");
            var chip = Rule(uss, ".screen--navy .congrats__badge > .age-badge");
            StringAssert.Contains("border-color: var(--color-festive-gold)", chip);
            StringAssert.Contains("color: var(--color-festive-gold)", chip);
            StringAssert.Contains("background-color: var(--color-navy-card)", chip, "never a translucent fill on navy");
            var screen = Source("Scripts/UI/Screens/CongratulationsScreen.cs");
            StringAssert.Contains("badge.SetGroup(ageGroup);", screen);
        }
    }
}
