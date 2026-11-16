using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Verify email, client screenshot of 16 Nov 2026 (Gujarati): "Loading…" never over "Resend code in 39 s", the
    /// boxes / resend / "Change email" stay above the keyboard, Gujarati and long emails wrap cleanly; paste a code.
    /// </summary>
    public class VerifyEmail16NovTests
    {
        static string Project => Path.Combine(Application.dataPath, "_Project");
        static string Source(string relative) => File.ReadAllText(Path.Combine(Project, relative));

        static string Rule(string uss, string selector) =>
            Regex.Match(uss, @"(^|\n)" + Regex.Escape(selector) + @"(,[^{]*)?\s*\{([^}]*)\}").Groups[3].Value;

        // ---- B) Paste a code ----

        [TestCase("Your code is 573049", "573049")]
        [TestCase("573049", "573049")]
        [TestCase("573 049", "573049")]
        [TestCase("On 12/11 your Satsang Spark code is 573049. It expires in 10 minutes.", "573049")]
        [TestCase("Code: ૫૭૩૦૪૯", "573049")]   // Gujarati digits become 0–9
        [TestCase("1234", "1234")]               // fewer than 6: from the first box
        [TestCase("abc", "")]                    // no digits: nothing
        public void ExtractCode_FromPastedText(string pasted, string expected) =>
            Assert.AreEqual(expected, AuthValidation.ExtractCode(pasted));

        [TestCase("", "1", "1")]                                       // typing
        [TestCase("12", "123", "123")]
        [TestCase("12", "12Your code is 573049", "573049")]            // keyboard clipboard suggestion: replaces
        [TestCase("12", "12573049", "573049")]                         // a whole code pasted after typed digits
        [TestCase("123", "12", "12")]                                  // Backspace
        [TestCase("", "Your code is 5730", "5730")]                    // fewer than 6: from the first box
        [TestCase("12", "1234", "1234")]                               // two digits at once (fast typing) are added
        public void CodeAfterEdit_PasteReplaces_TypingAdds(string before, string after, string expected) =>
            Assert.AreEqual(expected, AuthValidation.CodeAfterEdit(before, after));

        [Test]
        public void InsertedText_IsWhatTheEditAdded()
        {
            Assert.AreEqual("4", AuthValidation.InsertedText("123", "1234"));
            Assert.AreEqual("abc", AuthValidation.InsertedText("12", "1abc2"));
            Assert.AreEqual("", AuthValidation.InsertedText("123", "12"));
        }

        [Test]
        public void CodeInput_LongPressPaste_FillsAllBoxes_AndSubmits()
        {
            var root = new VisualElement();
            var host = new VisualElement { name = "code" };
            for (int i = 0; i < 6; i++)
            {
                var box = new Label();
                box.AddToClassList("code-box");
                host.Add(box);
            }
            var field = new TextField();
            field.AddToClassList(CodeInput.FieldClass);
            host.Add(field);
            root.Add(host);
            var code = new CodeInput(root, "code");
            string submitted = null;
            code.Completed += v => submitted = v;

            field.value = "12";
            Assert.IsTrue(CodeInput.Paste(field, "Your code is 573049"));
            Assert.AreEqual("573049", code.Value, "from the first box, not after the typed digits");
            Assert.AreEqual("573049", submitted, "sent like typing the 6th digit");
            Assert.IsFalse(CodeInput.Paste(new TextField(), "573049"), "other fields paste as usual");
            Assert.AreEqual(TouchScreenKeyboardType.OneTimeCode, field.textEdition.keyboardType, "numeric + one-time code");
            Assert.GreaterOrEqual(field.textEdition.maxLength, 200, "a whole pasted message reaches its code");
        }

        [Test]
        public void TextEditMenu_Paste_GoesThroughCodeInput()
        {
            StringAssert.Contains("if (CodeInput.Paste(field, text)) return;", Source("Scripts/UI/TextEditing.cs"));
        }

        // ---- A) Layout ----

        [Test]
        public void Verifying_NoScreenWideOverlay_LoadingTakesThePlaceOfTheTextsBelow()
        {
            var code = Source("Scripts/UI/Screens/VerifyEmailScreen.cs");
            StringAssert.DoesNotContain("App.Shell.Loading()", code, "the see-through overlay lay over the resend text");
            StringAssert.Contains("ShowVerifying(true);", code);
            var uxml = Source("UI/Resources/Screens/VerifyEmail.uxml");
            StringAssert.IsMatch(@"name=""below""[\s\S]*name=""resend-button""[\s\S]*name=""change-email-button""[\s\S]*name=""verifying""", uxml);
            var uss = Source("UI/Resources/Screens/VerifyEmail.uss");
            StringAssert.Contains("visibility: hidden", Rule(uss, ".verify__below--busy > .form__error"), "texts under the boxes hidden while loading");
            StringAssert.Contains("position: absolute", Rule(uss, ".verify__verifying"));
            StringAssert.Contains("--color-scrim-light: rgba(247, 248, 252, 0.97)", Source("UI/Styles/Theme.uss"), "other screens: text under the overlay hidden");
        }

        [Test]
        public void Keyboard_KeepsBoxesResendAndChangeEmailInView()
        {
            StringAssert.Contains("KeyboardAvoider.Attach(Q<ScrollView>(\"scroll\"), changeEmail);",
                Source("Scripts/UI/Screens/VerifyEmailScreen.cs"));
            StringAssert.Contains("public static void Attach(ScrollView scroll, VisualElement keepInView = null)", Source("Scripts/UI/Forms.cs"));
        }

        [Test]
        public void Gujarati_CleanWrapping_NoWidow_LongEmailBreaks()
        {
            Assert.AreEqual("અમે a@b.co પર કોડ મોકલ્યો છે", LineBreaks.NoWidow("અમે a@b.co પર કોડ મોકલ્યો છે"));
            Assert.AreEqual("તમારું ઇમેઇલ ચકાસો", LineBreaks.NoWidow("તમારું ઇમેઇલ ચકાસો"));
            Assert.AreEqual("ઇમેઇલ બદલો", LineBreaks.NoWidow("ઇમેઇલ બદલો"), "two words: nothing to glue");
            Assert.AreEqual("We sent a code to verylongname.surname@example.com",
                LineBreaks.NoWidow("We sent a code to verylongname.surname@example.com"), "a long last word may go alone");

            var email = LineBreaks.Email("very.long_name+tag@mail.example.com");
            Assert.AreEqual("very.long_name+tag@mail.example.com", email.Replace("​", ""), "looks the same");
            StringAssert.Contains("@​", email, "may break after @");
            StringAssert.Contains("​.example", email, "may break before a dot");

            var code = Source("Scripts/UI/Screens/VerifyEmailScreen.cs");
            StringAssert.Contains("SetTextNoWidow(Q<Label>(\"sent-to\"), \"verify.sent_to\", LineBreaks.Email(email));", code);
            StringAssert.Contains("SetTextNoWidow(Q<Label>(\"title\"), \"verify.title\");", code);
            StringAssert.Contains("SetTextNoWidow(resend, \"verify.resend_in\", secondsLeft);", code);
            var uss = Source("UI/Resources/Screens/VerifyEmail.uss");
            StringAssert.Contains("white-space: normal", Rule(uss, ".verify__title"));
            StringAssert.DoesNotContain("ellipsis", uss, "never cut");
        }
    }
}
