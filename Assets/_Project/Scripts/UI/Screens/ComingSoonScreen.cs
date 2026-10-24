using System;
using SatsangSpark.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>Placeholder for a screen of a later part. As a root screen (parent setup) it offers Log out instead of Back.</summary>
    public class ComingSoonScreen : AppScreen
    {
        readonly string titleKey, bodyKey;
        readonly bool isRoot;

        public ComingSoonScreen(string titleKey, string bodyKey, bool isRoot = false)
        {
            this.titleKey = titleKey;
            this.bodyKey = bodyKey;
            this.isRoot = isRoot;
        }

        /// <summary>After login for a parent without child profiles (the parent dashboard and Add child come in Part 8).</summary>
        public static ComingSoonScreen ParentSetup() => new ComingSoonScreen("parent_setup.title", "comingsoon.part8", isRoot: true);

        protected override string UxmlPath => "Screens/ComingSoon";

        protected override void OnCreate()
        {
            SetText(Q<Label>("title"), titleKey);
            SetText(Q<Label>("body"), bodyKey);
            var back = OnClick("back-button", () => App.Screens.Back());
            var logout = OnClick("logout-button", LogOut);
            back.style.display = isRoot ? DisplayStyle.None : DisplayStyle.Flex;
            logout.style.display = isRoot ? DisplayStyle.Flex : DisplayStyle.None;
        }

        async void LogOut()
        {
            try
            {
                using (App.Shell.Loading()) await App.Auth.Logout();
            }
            catch (Exception e) { Debug.LogException(e); }
            App.Screens.ResetTo(new WelcomeScreen());
        }
    }
}
