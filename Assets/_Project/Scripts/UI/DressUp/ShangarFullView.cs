using SatsangSpark.Core;
using SatsangSpark.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI
{
    /// <summary>
    /// "Full view" on the Dressing screen (Thakorji Shangar, 22 Dec 2026): an overlay with the whole 990 × 1760 picture,
    /// the same as Download Image, fitted to the screen (Dressing.uxml `full-view`). Closes with the Close button, a tap
    /// outside the card, Android Back or when the screen hides. The picture is rendered by the caller
    /// (<see cref="ThakorjiShangarAtlas.RenderFullAsync"/>); <see cref="Open"/> returns a ticket so a late result for an
    /// overlay that was closed (or opened again) is never shown.
    /// </summary>
    public sealed class ShangarFullView
    {
        public const string ButtonName = "full-view-button";
        public const string ScrimName = "full-view";
        public const string CardName = "full-view-card";
        public const string CloseName = "full-view-close";
        public const string PictureName = "full-view-picture";
        public const string LoadingName = "full-view-loading";

        readonly VisualElement scrim, card, picture, loading;
        readonly Button close;
        int ticket;

        public ShangarFullView(VisualElement root)
        {
            scrim = root.Q<VisualElement>(ScrimName);
            card = root.Q<VisualElement>(CardName);
            picture = root.Q<VisualElement>(PictureName);
            loading = root.Q<VisualElement>(LoadingName);
            close = root.Q<Button>(CloseName);
            close.Add(new DressUpGlyph(DressUpGlyph.Kind.Close));
            close.clicked += Close;
            scrim.RegisterCallback<PointerDownEvent>(e =>
            {
                if (!TapCloses(e.target as VisualElement)) return;
                Close();
                e.StopPropagation();
            });
            RefreshLanguage();
        }

        public bool IsOpen => scrim.style.display == DisplayStyle.Flex;

        /// <summary>The picture on show (null while it is being made, or when closed).</summary>
        public Texture2D Shown { get; private set; }

        public VisualElement Picture => picture;
        public bool Loading => loading.style.display != DisplayStyle.None;

        /// <summary>Only a tap on the dim area around the card closes it; taps on the picture or the title do not.</summary>
        public bool TapCloses(VisualElement target) => target != null && target == scrim;

        /// <summary>Shows the overlay with the loading Spark; returns the ticket for <see cref="Show"/>.</summary>
        public int Open()
        {
            Shown = null;
            picture.style.backgroundImage = new StyleBackground(StyleKeyword.None);
            loading.style.display = DisplayStyle.Flex;
            scrim.style.display = DisplayStyle.Flex;
            if (card.panel != null) Motion.PopIn(card);
            return ++ticket;
        }

        /// <summary>Shows the finished picture if the overlay is still the one <paramref name="openTicket"/> opened.</summary>
        public bool Show(int openTicket, Texture2D full)
        {
            if (openTicket != ticket || !IsOpen || full == null) return false;
            Shown = full;
            picture.style.backgroundImage = new StyleBackground(full);
            loading.style.display = DisplayStyle.None;
            return true;
        }

        public void Close()
        {
            if (!IsOpen) return;
            ticket++;   // a picture still being made is not shown any more
            Shown = null;
            picture.style.backgroundImage = new StyleBackground(StyleKeyword.None);
            scrim.style.display = DisplayStyle.None;
        }

        /// <summary>The Close button's tooltip (the title is `#dressup.full_view` in the markup).</summary>
        public void RefreshLanguage() => close.tooltip = Loc.Get("dressup.close");
    }
}
