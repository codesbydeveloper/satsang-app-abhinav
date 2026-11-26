using System;
using System.Collections.Generic;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// News &amp; Updates (Milestone 2, chunk 2.3B; from Home and Explore Home): GET /news, pinned first then newest
    /// first, 20 per page with "Load more"; a row opens <see cref="NewsDetailScreen"/>. Texts in the content language,
    /// English when no Gujarati was written. The saved first page shows at once (also offline, with a note); pull down
    /// to refresh. Public: works without an account (Explore mode).
    /// </summary>
    public sealed class NewsScreen : AppScreen
    {
        readonly List<NewsItem> items = new List<NewsItem>();
        readonly HashSet<long> ids = new HashSet<long>();
        Label offlineNote, errorText;
        VisualElement loading, list, empty, error;
        Button loadMore;
        int loadedPages, total;
        bool loadingPage, loadedOnce;

        protected override string UxmlPath => "Screens/News";

        protected override ScreenLook Look => ScreenLook.Navy;

        public override bool FestiveBackground => true;

        protected override void OnCreate()
        {
            offlineNote = Q<Label>("offline-note");
            loading = Q<VisualElement>("loading");
            list = Q<VisualElement>("list");
            empty = Q<VisualElement>("empty");
            error = Q<VisualElement>("error");
            errorText = Q<Label>("error-text");
            loadMore = OnClick("load-more", () => Load(loadedPages + 1));
            OnClick("retry-button", () => Load(1));
            PullToRefresh.Attach(Q<ScrollView>("scroll"), () => Load(1), Q<VisualElement>("pull-hint"));
            Loc.LanguageChanged += Rebuild;
            App.Settings.ContentLanguageChanged += Rebuild;

            var cached = App.Home?.Cache.News;   // the saved first page at once
            if (cached?.items != null) Take(cached, replace: true);
        }

        protected override void OnDestroy()
        {
            Loc.LanguageChanged -= Rebuild;
            App.Settings.ContentLanguageChanged -= Rebuild;
        }

        protected override void OnShow()
        {
            if (!loadedOnce) Load(1);
            else ApplyState();
        }

        string Language => App.Settings.ContentLanguage;   // no profile (Explore, parent area): the app language

        async void Load(int page)
        {
            if (loadingPage || App.Home == null) return;
            loadingPage = true;
            error.style.display = DisplayStyle.None;
            loadMore.SetEnabled(false);
            if (items.Count == 0) loading.style.display = DisplayStyle.Flex;
            try
            {
                var p = await App.Home.News(page);
                if (IsDestroyed) return;
                loadedOnce = true;
                offlineNote.style.display = DisplayStyle.None;
                Take(p, replace: page == 1);
            }
            catch (ApiException e)
            {
                if (IsDestroyed) return;
                if (!e.IsNetwork) Debug.LogWarning($"News: load failed ({e.Status} {e.Code})");
                if (e.IsNetwork && items.Count > 0) offlineNote.style.display = DisplayStyle.Flex;   // saved news stays
                else
                {
                    SetText(errorText, e.IsNetwork ? "news.offline" : "news.error");
                    error.style.display = DisplayStyle.Flex;
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (IsDestroyed) return;
                SetText(errorText, "news.error");
                error.style.display = DisplayStyle.Flex;
            }
            finally
            {
                loadingPage = false;
                if (!IsDestroyed) ApplyState();
            }
        }

        void Take(NewsPage p, bool replace)
        {
            if (p == null) return;
            if (replace)
            {
                items.Clear();
                ids.Clear();
                loadedPages = 0;
            }
            loadedPages = Math.Max(loadedPages, p.page > 0 ? p.page : loadedPages + 1);
            total = Math.Max(0, p.total);
            if (p.items != null)
                foreach (var i in p.items)
                    if (i != null && ids.Add(i.id)) items.Add(i);
            Rebuild();
        }

        void Rebuild()
        {
            if (IsDestroyed) return;
            list.Clear();
            foreach (var item in NewsRules.Ordered(items))
            {
                var row = NewsRow.Build(item, Language, compact: false);
                var captured = item;
                row.clicked += () => App.Screens.Push(new NewsDetailScreen(captured));
                list.Add(row);
            }
            ApplyState();
        }

        void ApplyState()
        {
            loading.style.display = loadingPage && items.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            empty.style.display = loadedOnce && items.Count == 0 && error.style.display != DisplayStyle.Flex ? DisplayStyle.Flex : DisplayStyle.None;
            loadMore.style.display = loadedOnce && items.Count < total ? DisplayStyle.Flex : DisplayStyle.None;
            loadMore.SetEnabled(!loadingPage);
        }
    }
}
