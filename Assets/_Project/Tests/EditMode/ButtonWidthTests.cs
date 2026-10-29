using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Phone bug 29 Oct 2026: "Add your first child" (parent home, empty state) collapsed into a small orange circle
    /// with its text one letter per line. A filled button gets a ShadowLayer child (Decorations); a Button with
    /// children is no longer measured by its text, so inside a card that centres its children its width was ~0.
    /// Same cause as the old squashed toast. Filled buttons now always stretch to their container.
    /// </summary>
    public class ButtonWidthTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Theme => File.ReadAllText(Path.Combine(Project, "UI/Styles/Theme.uss"));

        static readonly Regex Rule = new Regex(@"([^{}]+)\{([^}]*)\}");
        static string StripComments(string uss) => Regex.Replace(uss, @"/\*[\s\S]*?\*/", "");

        /// <summary>The declarations of the rule whose selector list starts exactly like <paramref name="selector"/>.</summary>
        static string Block(string uss, string selector)
        {
            foreach (Match m in Rule.Matches(StripComments(uss)))
                if (m.Groups[1].Value.Trim().StartsWith(selector)) return m.Groups[2].Value;
            Assert.Fail("rule not found: " + selector);
            return null;
        }

        static float Px(string block, string property, string uss)
        {
            var m = Regex.Match(block, property + @":\s*([^;]+);");
            Assert.IsTrue(m.Success, property);
            var value = m.Groups[1].Value.Trim();
            var v = Regex.Match(value, @"var\((--[\w-]+)\)");
            if (v.Success) value = Regex.Match(uss, Regex.Escape(v.Groups[1].Value) + @":\s*([\d.]+)px").Groups[1].Value + "px";
            return float.Parse(value.Replace("px", ""), System.Globalization.CultureInfo.InvariantCulture);
        }

        [Test]
        public void FilledButtons_StretchToTheirContainer_WithAMinimumSize()
        {
            var theme = Theme;
            var btn = Block(theme, ".unity-button.btn,");
            StringAssert.IsMatch(@"align-self:\s*stretch", btn, "full width of their card / column, whatever the parent's align-items");
            StringAssert.IsMatch(@"flex-shrink:\s*0", btn, "never shrunk by their content");
            Assert.GreaterOrEqual(Px(btn, "min-width", theme), 100f, "never narrower than a short word row");
            Assert.GreaterOrEqual(Px(btn, "min-height", theme), 52f, "min height 52 dp");
            StringAssert.IsMatch(@"white-space:\s*normal", btn, "wraps only at spaces (TextFit shrinks a word that is too long)");

            foreach (var quiet in new[] { ".unity-button.btn--text,", ".unity-button.btn--link," })
            {
                var block = Block(theme, quiet);
                Assert.GreaterOrEqual(Px(block, "min-width", theme), 44f, quiet + ": a 44 dp tap target at least");
            }
        }

        [Test]
        public void QuietButtons_HaveNoShadowChild_SoTheirTextSizesThem()
        {
            var decorations = File.ReadAllText(Path.Combine(Project, "Scripts/UI/Art/Decorations.cs"));
            StringAssert.Contains("if (e.ClassListContains(\"btn--text\") || e.ClassListContains(\"btn--link\")) return;", decorations);
            StringAssert.Contains("align-self: auto", Block(Theme, ".unity-button.btn--text,"));
        }

        static readonly HashSet<string> Shared = new HashSet<string> { "btn", "btn--secondary", "btn--danger", "unity-button" };

        /// <summary>Every button with the btn class in every UXML: (file, name, classes, filled?).</summary>
        static IEnumerable<(string file, string name, string[] classes, bool filled)> Buttons()
        {
            foreach (var file in Directory.GetFiles(Path.Combine(Project, "UI/Resources"), "*.uxml", SearchOption.AllDirectories))
            {
                var doc = XDocument.Load(file);
                foreach (var el in doc.Descendants().Where(e => e.Name.LocalName == "Button"))
                {
                    var classes = ((string)el.Attribute("class") ?? "").Split(' ').Where(c => c.Length > 0).ToArray();
                    if (!classes.Contains("btn")) continue;
                    bool filled = !classes.Contains("btn--text") && !classes.Contains("btn--link");
                    yield return (Path.GetFileName(file), (string)el.Attribute("name") ?? "?", classes, filled);
                }
            }
        }

        static IEnumerable<(string file, string name, string[] classes)> FilledButtons() =>
            Buttons().Where(b => b.filled).Select(b => (b.file, b.name, b.classes));

        [Test]
        public void NoScreenStyle_ShrinksOrCentresAFilledButton()
        {
            var buttons = FilledButtons().ToList();
            Assert.Greater(buttons.Count, 40, "the scan sees the app's buttons");
            var own = new HashSet<string>(buttons.SelectMany(b => b.classes).Where(c => !Shared.Contains(c)));
            // Text / link buttons (no shadow child, sized by their text) may be placed freely; two are made in C#.
            var quiet = new HashSet<string>(Buttons().Where(b => !b.filled).SelectMany(b => b.classes).Where(c => !Shared.Contains(c)))
                { "notice-card__view", "child-card__edit" };
            quiet.ExceptWith(own);

            var ussFiles = Directory.GetFiles(Path.Combine(Project, "UI/Resources"), "*.uss", SearchOption.AllDirectories)
                .Append(Path.Combine(Project, "UI/Styles/Theme.uss"));
            foreach (var file in ussFiles)
            foreach (Match m in Rule.Matches(StripComments(File.ReadAllText(file))))
            {
                var body = m.Groups[2].Value;
                foreach (var selector in m.Groups[1].Value.Split(','))
                {
                    var last = Regex.Split(selector.Trim(), @"[\s>]+").Last();
                    var classes = Regex.Matches(last, @"\.([\w-]+)").Cast<Match>().Select(c => c.Groups[1].Value).ToList();
                    if (!classes.Contains("btn") && !classes.Any(own.Contains)) continue;
                    if (classes.Contains("btn--text") || classes.Contains("btn--link") || classes.Any(quiet.Contains)) continue;
                    var where = $"{Path.GetFileName(file)}: {selector.Trim()}";
                    Assert.IsFalse(Regex.IsMatch(body, @"align-self:\s*(center|flex-start|flex-end)"), where + " centres a filled button (its width would collapse)");
                    Assert.IsFalse(Regex.IsMatch(body, @"(?<![-\w])width:\s*0"), where + " gives a filled button no width");
                    if (Regex.IsMatch(body, @"min-width:\s*0"))
                        StringAssert.IsMatch(@"flex-grow:\s*1", body, where + ": min-width 0 only in a row that gives the width with flex-grow");
                }
            }
        }

        [Test]
        public void ParentHome_EmptyState_ButtonsTakeTheCardWidth()
        {
            var empty = FilledButtons().Where(b => b.file == "ParentHome.uxml").Select(b => b.name).ToList();
            CollectionAssert.IsSubsetOf(new[] { "add-first", "set-pin" }, empty);
            // The card centres its art; the buttons stretch anyway (the shared rule above), nothing here overrides it.
            var uss = File.ReadAllText(Path.Combine(Project, "UI/Resources/Screens/ParentHome.uss"));
            StringAssert.DoesNotContain("#add-first", uss);
            Assert.IsFalse(Regex.IsMatch(StripComments(uss), @"\.btn[^{]*\{[^}]*align-self:\s*center"));
        }
    }
}
