using System;
using System.Globalization;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Settings "My referral code" (client, 30 Oct 2026): the account's code (GET /me/referral), how many friends used
    /// it and how many still have to finish their first quiz (no names). Share opens the system share sheet behind the
    /// parental gate for a parent account (<see cref="ReferralRules.ShareNeedsGate"/>); Copy copies the code. The code
    /// is never logged.
    /// </summary>
    public class MyReferralScreen : AppScreen, IParentAreaScreen
    {
        ReferralView view;
        VisualElement loading, content;
        Label loadError;
        Button retry;
        bool isParent;

        public bool ClosesWhenLocked => isParent;   // opened from Settings in the parent area

        protected override string UxmlPath => "Screens/MyReferral";

        protected override void OnCreate()
        {
            isParent = App.Settings.IsParent;
            loading = Q<VisualElement>("loading");
            content = Q<VisualElement>("content");
            loadError = Q<Label>("load-error");
            retry = OnClick("retry", Load);
            OnClick("share", Share);
            OnClick("copy", Copy);
            Loc.LanguageChanged += Show;
            Load();
        }

        protected override void OnDestroy() => Loc.LanguageChanged -= Show;

        async void Load()
        {
            loading.style.display = DisplayStyle.Flex;
            loadError.style.display = DisplayStyle.None;
            retry.style.display = DisplayStyle.None;
            try
            {
                view = await App.Auth.GetReferral();
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"MyReferralScreen: load failed ({e.Status} {e.Code})");
                view = null;
            }
            if (IsDestroyed) return;
            loading.style.display = DisplayStyle.None;
            bool ok = view != null && !string.IsNullOrEmpty(view.code);
            loadError.style.display = ok ? DisplayStyle.None : DisplayStyle.Flex;
            retry.style.display = ok ? DisplayStyle.None : DisplayStyle.Flex;
            content.style.display = ok ? DisplayStyle.Flex : DisplayStyle.None;
            if (ok)
            {
                ShowReferral();
                Motion.SlideUp(content);
            }
        }

        void ShowReferral()
        {
            if (view == null || IsDestroyed) return;
            Q<Label>("code").text = view.code;   // the code itself, not a translation
            SetText(Q<Label>("explain"), "my_referral.subtitle", N(view.newUserSparks), N(view.referrerSparks));
            SetText(Q<Label>("count-joined"), "my_referral.counts", N(view.counts?.total ?? 0));
            SetText(Q<Label>("count-waiting"), "my_referral.waiting", N(view.counts?.waitingForFirstQuiz ?? 0));
        }

        static string N(int n) => n.ToString(CultureInfo.InvariantCulture);

        string ShareText => Loc.Get("my_referral.share_text", view.code);

        void Share()
        {
            if (view == null) return;
            bool child = App.Settings.ActiveChildId != null;
            if (ReferralRules.ShareNeedsGate(isParent, child)) App.Screens.Push(new ParentalGateScreen(OpenShareSheet));
            else OpenShareSheet();
        }

        void OpenShareSheet()
        {
            if (view == null) return;
            if (!ShareSheet.Share(ShareText, Loc.Get("my_referral.share"))) App.Shell.Toast(Loc.Get("my_referral.copied"));
        }

        void Copy()
        {
            if (view == null) return;
            ShareSheet.Copy(view.code);
            App.Shell.Toast(Loc.Get("my_referral.copied"));
        }
    }
}
