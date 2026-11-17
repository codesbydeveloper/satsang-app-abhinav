using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// After the account was deleted (or the server says it already was): a calm goodbye, then Welcome. It is the root
    /// screen and this device no longer holds anything of the account (AppServices.ForgetAccountOnDevice).
    /// </summary>
    public class FarewellScreen : AppScreen
    {
        readonly bool alreadyDeleted;

        public FarewellScreen(bool alreadyDeleted) { this.alreadyDeleted = alreadyDeleted; }

        protected override string UxmlPath => "Screens/Farewell";

        public override bool AutoBackArrow => false;   // a root / end screen: no back arrow (client, 16 Nov 2026)

        protected override void OnCreate()
        {
            SetText(Q<Label>("title"), alreadyDeleted ? "farewell.title_already" : "farewell.title");
            SetText(Q<Label>("message"), alreadyDeleted ? "farewell.message_already" : "farewell.message");
            OnClick("done-button", Done);
        }

        /// <summary>Back also goes to Welcome (there is nothing to go back to).</summary>
        public override bool OnBack()
        {
            Done();
            return true;
        }

        void Done() => App.Screens.ResetTo(new WelcomeScreen());
    }
}
