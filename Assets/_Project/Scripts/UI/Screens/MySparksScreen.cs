using System;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// My Sparks (Milestone 2, chunk 2.2A; opened from the Home Sparks chip): the profile's balance (big), lifetime
    /// earned, lifetime spent, pending (only when &gt; 0, "waiting for verification") and its history (icon, title per
    /// type, +/− amount in green / red, date in local time), 25 per page with "Load more". The cached balance shows at
    /// once, then the server's; offline = cached + a small "offline" note. Read only: Sparks change only on the server.
    /// </summary>
    public sealed class MySparksScreen : AppScreen
    {
        readonly long profileId;
        readonly SparksHistoryList history = new SparksHistoryList();

        Label balance, lifetimeEarned, lifetimeSpent, pending, offlineNote, errorText;
        VisualElement pendingRow, balanceError, loading, historyCard, list, empty, error;
        Button loadMore;
        bool loadingPage;

        public MySparksScreen(long profileId) { this.profileId = profileId; }

        protected override string UxmlPath => "Screens/MySparks";

        protected override ScreenLook Look => ScreenLook.Navy;

        public override bool FestiveBackground => true;   // festive, like the setup screens (chunk 2.2A)

        protected override void OnCreate()
        {
            balance = Q<Label>("balance");
            lifetimeEarned = Q<Label>("lifetime-earned");
            lifetimeSpent = Q<Label>("lifetime-spent");
            pending = Q<Label>("pending");
            pendingRow = Q<VisualElement>("pending-row");
            offlineNote = Q<Label>("offline-note");
            balanceError = Q<VisualElement>("balance-error");
            OnClick("balance-retry", RetryBalance);
            Show(pendingRow, false);     // pending 0 or unknown: hidden until a balance with pending > 0 arrives
            Show(offlineNote, false);
            Show(balanceError, false);
            loading = Q<VisualElement>("history-loading");
            historyCard = Q<VisualElement>("history-card");
            list = Q<VisualElement>("history-list");
            empty = Q<VisualElement>("history-empty");
            error = Q<VisualElement>("history-error");
            errorText = Q<Label>("history-error-text");
            loadMore = OnClick("load-more", LoadNextPage);
            OnClick("retry-button", Retry);

            if (App.Sparks != null) App.Sparks.Changed += OnSparksChanged;
            Loc.LanguageChanged += RebuildRows;   // titles and month names
        }

        protected override void OnDestroy()
        {
            if (App.Sparks != null) App.Sparks.Changed -= OnSparksChanged;
            Loc.LanguageChanged -= RebuildRows;
        }

        protected override void OnShow()
        {
            ShowBalance();                                    // cached first
            if (App.Sparks != null) _ = App.Sparks.Refresh(profileId);   // then the server's
            if (!history.Loaded) LoadNextPage();
        }

        void OnSparksChanged(long id)
        {
            if (id == profileId && !IsDestroyed && Root?.panel != null) ShowBalance();
        }

        ProfileView Profile => App.Auth.Current?.profiles?.Find(p => p.id == profileId);

        void ShowBalance()
        {
            var b = SparksText.Known(App.Sparks?.Cached(profileId), Profile);
            balance.text = SparksText.Balance(b);
            lifetimeEarned.text = b == null ? SparksText.Balance(null) : SparksText.Number(b.lifetimeEarned);
            lifetimeSpent.text = b == null ? SparksText.Balance(null) : SparksText.Number(b.lifetimeSpent);
            bool showPending = SparksText.ShowsPending(b);   // only when pending > 0 (0 / unknown: hidden)
            Show(pendingRow, showPending);
            pending.text = showPending ? SparksText.Number(b.pending) : "";
            // Offline (no connection / timeout) → the note; a server error (4xx / 5xx) → "Try again", never "offline".
            Show(offlineNote, App.Sparks != null && App.Sparks.IsOffline(profileId));
            Show(balanceError, App.Sparks != null && App.Sparks.HasError(profileId));
        }

        static void Show(VisualElement e, bool show) => e.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;

        void RetryBalance()
        {
            Show(balanceError, false);
            if (App.Sparks != null) _ = App.Sparks.Refresh(profileId);
        }

        // ---- History ----

        void Retry()
        {
            if (App.Sparks != null) _ = App.Sparks.Refresh(profileId);
            LoadNextPage();
        }

        async void LoadNextPage()
        {
            if (loadingPage || App.Sparks == null) return;
            loadingPage = true;
            error.style.display = DisplayStyle.None;
            loadMore.SetEnabled(false);
            if (!history.Loaded) loading.style.display = DisplayStyle.Flex;
            try
            {
                var page = await App.Sparks.History(profileId, history.NextPage);
                if (IsDestroyed) return;
                foreach (var t in history.Add(page)) list.Add(Row(t));
            }
            catch (ApiException e)
            {
                if (IsDestroyed) return;
                if (!e.IsNetwork) Debug.LogWarning($"MySparks: history failed ({e.Status} {e.Code})");
                SetText(errorText, e.IsNetwork ? "sparks.history_offline" : "sparks.history_error");
                error.style.display = DisplayStyle.Flex;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (IsDestroyed) return;
                SetText(errorText, "sparks.history_error");
                error.style.display = DisplayStyle.Flex;
            }
            finally
            {
                loadingPage = false;
                if (!IsDestroyed) ApplyListState();
            }
        }

        void ApplyListState()
        {
            loading.style.display = DisplayStyle.None;
            bool hasRows = history.Items.Count > 0;
            historyCard.style.display = hasRows ? DisplayStyle.Flex : DisplayStyle.None;
            empty.style.display = history.IsEmpty ? DisplayStyle.Flex : DisplayStyle.None;
            loadMore.style.display = history.HasMore ? DisplayStyle.Flex : DisplayStyle.None;
            loadMore.SetEnabled(true);
            MarkLast();
        }

        void MarkLast()
        {
            int n = list.childCount;
            for (int i = 0; i < n; i++) list[i].EnableInClassList("sparks-row--last", i == n - 1);
        }

        void RebuildRows()
        {
            if (IsDestroyed) return;
            list.Clear();
            foreach (var t in history.Items) list.Add(Row(t));
            MarkLast();
        }

        /// <summary>[icon] title / date (+ pending / reversed) … +10 (green) / −5 (red).</summary>
        VisualElement Row(SparksTransaction t)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("sparks-row");
            if (t.status == "reversed") row.AddToClassList("sparks-row--reversed");

            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("sparks-row__icon");
            var glyph = new VisualElement { pickingMode = PickingMode.Ignore };
            glyph.AddToClassList("art");
            glyph.AddToClassList("art--" + SparksText.IconKey(t.type));
            glyph.AddToClassList("sparks-row__glyph");
            icon.Add(glyph);

            var text = new VisualElement { pickingMode = PickingMode.Ignore };
            text.AddToClassList("sparks-row__text");
            var title = new Label { pickingMode = PickingMode.Ignore };
            title.AddToClassList("sparks-row__title");
            title.text = Loc.Get(SparksText.TitleKey(t.type));
            var date = new Label { pickingMode = PickingMode.Ignore };
            date.AddToClassList("sparks-row__date");
            date.text = SparksText.Date(t.createdAt);
            text.Add(title);
            text.Add(date);
            var statusKey = SparksText.StatusKey(t.status);
            if (statusKey != null)
            {
                var status = new Label { pickingMode = PickingMode.Ignore };
                status.AddToClassList("sparks-row__status");
                status.text = Loc.Get(statusKey);
                text.Add(status);
            }

            var amount = new Label { pickingMode = PickingMode.Ignore };
            amount.AddToClassList("sparks-row__amount");
            amount.AddToClassList(SparksText.IsCredit(t.amount) ? "sparks-row__amount--plus" : "sparks-row__amount--minus");
            amount.text = SparksText.Amount(t.amount);

            row.Add(icon);
            row.Add(text);
            row.Add(amount);
            Decorations.Apply(row);   // fills the .art slot
            return row;
        }
    }
}
