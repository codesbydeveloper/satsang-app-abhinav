using System;
using System.Threading.Tasks;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// One full screen: a UXML (+ USS) under a Resources folder and this controller. Created once when first shown;
    /// OnShow/OnHide run every time it becomes visible or hidden; OnDestroy runs when it leaves the back stack.
    /// </summary>
    public abstract class AppScreen
    {
        public VisualElement Root { get; private set; }
        public bool IsDestroyed { get; private set; }
        protected AppServices App { get; private set; }
        LocBinder loc;

        /// <summary>Resources path of the UXML, for example "Screens/Home".</summary>
        protected abstract string UxmlPath { get; }

        protected virtual VisualElement CreateRoot()
        {
            var tree = Resources.Load<VisualTreeAsset>(UxmlPath);
            if (tree == null) throw new InvalidOperationException($"{GetType().Name}: Resources/{UxmlPath}.uxml not found.");
            return tree.Instantiate();
        }

        internal void Create(AppServices app)
        {
            if (Root != null) return;
            App = app;
            Root = CreateRoot();
            Root.name = GetType().Name;
            Root.AddToClassList("screen");
            loc = new LocBinder(Root);
            OnCreate();
        }

        internal void Show() => OnShow();
        internal void Hide() => OnHide();

        internal void Destroy()
        {
            if (IsDestroyed) return;
            IsDestroyed = true;
            loc?.Dispose();
            OnDestroy();
        }

        protected virtual void OnCreate() { }
        protected virtual void OnShow() { }
        protected virtual void OnHide() { }
        protected virtual void OnDestroy() { }

        /// <summary>Android back / Escape. Return true if the screen handled it; false lets the manager go back.</summary>
        public virtual bool OnBack() => false;

        protected T Q<T>(string name) where T : VisualElement =>
            Root.Q<T>(name) ?? throw new InvalidOperationException($"{GetType().Name}: element '{name}' not found in {UxmlPath}.");

        protected Button OnClick(string name, Action action)
        {
            var button = Q<Button>(name);
            button.clicked += action;
            return button;
        }

        /// <summary>Runs async work from a button. Errors become a toast instead of being lost in an async void.</summary>
        protected async void Run(Func<Task> work)
        {
            try { await work(); }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"{GetType().Name}: {e.Status} {e.Code} {e.Message}");
                App?.Shell.Toast(e.IsNetwork ? Loc.Get("common.offline_banner") : e.Message);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                App?.Shell.Toast(Loc.Get("common.error"));
            }
        }

        /// <summary>Localized text set from code; kept up to date when the language changes.</summary>
        protected void SetText(TextElement element, string key, params object[] args) => loc.Set(element, key, args);
    }
}
