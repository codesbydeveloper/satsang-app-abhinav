using System;
using System.Collections.Generic;
using System.Globalization;
using SatsangSpark.Core;
using SatsangSpark.Localization;
using SatsangSpark.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SatsangSpark.UI.Screens
{
    /// <summary>
    /// Dressing one idol (chunk 2.5B; redesign 5 Dec 2026 after the contract mockups docs/dressup-mockup-krishna.png and
    /// -thakorji-gallery.png). One screen: the top bar (back, the idol's title in Baloo Bhai 2 with a small ornament, the
    /// Sparks pill); the stage, most of the screen: the temple arch (the client's Art/dressup/stage_bg.png, else drawn),
    /// the idol LARGE (<see cref="ShangarPreview"/>: the base and one item per category in the server's layer order), the
    /// categories as a column of round buttons on the right (<see cref="DressUpDesign.Rail"/>; locked Backgrounds /
    /// Special Effects say "Coming soon!"), Save Shangar at the bottom-left; the bottom panel: the open category's title
    /// with "View all", a sideways strip of item cards (thumbnail, name, Spark price or Owned / Free, lock, worn = orange
    /// border), then Previous Shangars, Download Image (the look being dressed, full canvas size) and 10-Second Shorts
    /// (locked, Coming Soon).
    /// An idol with the client's pictures (<see cref="DressingPage"/>; Thakorji since 15 Dec 2026): the page background instead
    /// of the arch and one picture per category in the column; the open one has a glowing gold outline and is a little larger.
    /// Items: an owned / free item → tap to wear, tap again to take it off; a locked item → "Buy X for N Sparks?" →
    /// POST …/buy with a transactionId (the same id again after a network error, so the server charges once) → the
    /// balance updates and the item is worn. Not enough Sparks: the balance and how to earn them (the Daily Spin). Save
    /// Shangar → an optional name → POST …/shangars (the server keeps it; a blocked word → the sheet opens again). Offline: owned items still work from the
    /// device's pictures; buying and saving wait for the internet. Only the profile playing here can buy or save.
    /// </summary>
    public sealed class DressingScreen : AppScreen
    {
        readonly long profileId;
        readonly string idolKey;
        ShangarPreview preview;
        VisualElement topBar, rail, railFade, strip, allItems, allBox, previewSlot, saveSheet, categoryIcon, viewAllChevron;
        Label title, sparksBalance, offline, missing, empty, categoryTitle, viewAllText;
        Button saveButton, downloadButton, viewAll;
        FormField nameField;
        string category;
        VisualElement stageBox, panel;
        bool expanded;
        bool pictures;   // the client's page background and category pictures for this idol (DressingPage)
        Dictionary<string, long> look = new Dictionary<string, long>();
        bool busy;
        // Ported thakorji-kids Shangar engine: activates automatically for Thakorji while the server only has placeholder items.
        bool localShangar;
        bool backgroundsOpen;   // Backgrounds only when the server's Thakorji Shangar catalogue unlocks them (ShangarBackgrounds.IsOpen)
        // Thakorji Shangar on the server (part 3): prices, owned items, locks. Loaded on every open; no catalogue = no items
        // (loading, or an error with Retry), never "everything free".
        ThakorjiShangarState shangarState;
        bool shangarLoading, shangarFailed, buyAsking;
        int shangarRequest;
        List<string> pendingLookKeys;   // a look from Previous Shangars, worn once the catalogue is here
        VisualElement shangarError;
        Label shangarLoadingText;
        ThakorjiShangarAtlas localAtlas;
        ShangarOutfit localOutfit;
        Texture2D localTexture;
        VisualElement localCanvas;
        VisualElement localSceneFill;  // the chosen Background enlarged to cover the stage, dimmed (beside the exact one)
        VisualElement localScene;      // the chosen Background exactly as in the Download Image (same placement as Thakorji)
        Texture2D localSceneTexture;
        FigureArea localArea;
        ShangarFullView fullView;      // the whole Download picture in an overlay
        Button fullViewButton;
        Button localSaveButton;   // local Shangar: Save Shangar as a heart icon below Full view (POST …/thakorji-shangar/looks)
        bool savingLocal;         // the name sheet is open for the local Shangar
        Texture2D fullTexture;

        public DressingScreen(long profileId, string idolKey)
        {
            this.profileId = profileId;
            this.idolKey = idolKey;
        }

        protected override string UxmlPath => "Screens/Dressing";

        protected override ScreenLook Look => ScreenLook.Default;

        /// <summary>The idol stands in its own temple arch (redesign, 5 Dec 2026), not on the festive night sky.</summary>
        public override bool FestiveBackground => false;

        protected override VisualElement BackArrowHost => topBar;

        DressUpIdol Idol => DressUpRules.Idol(App.DressUp?.Catalog, idolKey);
        DressUpState State => App.DressUp?.CachedState(profileId);
        bool Offline => App.DressUp == null || App.DressUp.IsOffline(profileId) || App.DressUp.CatalogOffline;

        protected override void OnCreate()
        {
            Root.AddToClassList("dressup-screen");
            topBar = Q<VisualElement>("top-bar");
            title = Q<Label>("title");
            sparksBalance = Q<Label>("sparks-balance");
            offline = Q<Label>("offline");
            missing = Q<Label>("missing");
            empty = Q<Label>("empty");
            rail = Q<VisualElement>("rail");
            railFade = Q<VisualElement>("rail-fade");
            railFade.style.backgroundImage = new StyleBackground(RailFade.Texture);
            Q<VisualElement>("rail-fade-chevron").Add(DressUpScreen.Glyph(DressUpGlyph.Kind.ChevronDown));
            rail.RegisterCallback<GeometryChangedEvent>(_ => SizeRail());
            if (rail is ScrollView railScroll)
            {
                railScroll.verticalScroller.valueChanged += _ => UpdateRailFade();
                railScroll.contentContainer.RegisterCallback<GeometryChangedEvent>(_ => UpdateRailFade());
            }
            strip = Q<VisualElement>("strip");
            allItems = Q<VisualElement>("all-items");
            allBox = Q<VisualElement>("all-items-box");
            previewSlot = Q<VisualElement>("preview-slot");
            saveSheet = Q<VisualElement>("save-sheet");
            categoryIcon = Q<VisualElement>("category-icon");
            categoryTitle = Q<Label>("category-title");
            viewAllText = Q<Label>("view-all-text");
            viewAllChevron = Q<VisualElement>("view-all-chevron");

            Q<VisualElement>("title-ornament").Add(new DressUpOrnament());
            Q<VisualElement>("sheet-ornament").Add(new DressUpOrnament());
            Q<VisualElement>("save-icon").Add(DressUpScreen.Glyph(DressUpGlyph.Kind.Heart));
            Q<VisualElement>("previous-icon").Add(DressUpScreen.Glyph(DressUpGlyph.Kind.History));
            Q<VisualElement>("download-icon").Add(DressUpScreen.Glyph(DressUpGlyph.Kind.Download));
            stageBox = Q<VisualElement>("stage");
            panel = Q<VisualElement>("panel");
            var background = DressUpArt.Picture(DressingPage.Background(idolKey));
            pictures = background != null;
            if (pictures)
            {
                Root.AddToClassList(PicturesClass);
                Root.style.backgroundImage = new StyleBackground(background);   // the page's own background: never in front of its content
                Root.RegisterCallback<GeometryChangedEvent>(_ =>
                    Root.EnableInClassList(SmallPicturesClass, DressingPage.Small(Root.resolvedStyle.width, Root.resolvedStyle.height)));
            }
            else DressUpArt.ApplyStage(stageBox);

            if (App.DressUpImages != null)
            {
                // The figure fills the stage height (FigureFit, 14 Dec 2026): the slot covers the whole stage and the preview
                // places the canvas inside it, clear of the category column and the Save button.
                preview = ShangarPreview.ForFigure(App.DressUpImages);
                preview.Updated += () => { if (!IsDestroyed) missing.style.display = preview.Missing ? DisplayStyle.Flex : DisplayStyle.None; };
                previewSlot.AddToClassList(FigureSlotClass);
                previewSlot.Add(preview);
            }
            stageBox.RegisterCallback<GeometryChangedEvent>(_ => LogLayout());
            strip.RegisterCallback<GeometryChangedEvent>(_ => LogLayout());
            // 16:9 and other short screens: smaller rail, cards and title (only classes change, never the root's size).
            Root.RegisterCallback<GeometryChangedEvent>(_ => Root.EnableInClassList("dressing--compact", DressUpDesign.Compact(Root.resolvedStyle.height)));

            saveButton = OnClick("save-button", Save);
            if (preview != null)
            {
                // None of these sizes depends on the preview (it only moves its canvas inside its own box): no layout loop.
                preview.RegisterCallback<GeometryChangedEvent>(_ => FitPreview());
                rail.RegisterCallback<GeometryChangedEvent>(_ => FitPreview());
                saveButton.RegisterCallback<GeometryChangedEvent>(_ => FitPreview());
            }
            previewSlot.RegisterCallback<GeometryChangedEvent>(_ => FitPreview());
            downloadButton = OnClick("download-button", DownloadLook);
            fullView = new ShangarFullView(Root);
            fullViewButton = OnClick(ShangarFullView.ButtonName, OpenFullView);
            fullViewButton.Q("full-view-circle").Add(DressUpScreen.Glyph(DressUpGlyph.Kind.Expand));
            localSaveButton = OnClick(LocalSaveButtonName, SaveLocal);
            shangarError = Q<VisualElement>(ShangarErrorName);
            shangarLoadingText = Q<Label>(ShangarLoadingName);
            OnClick(ShangarRetryName, LoadShangar);
            localSaveButton.Q("local-save-circle").Add(DressUpScreen.Glyph(DressUpGlyph.Kind.Heart));
            viewAll = OnClick("view-all", ToggleViewAll);
            OnClick("previous-button", () => App.Screens.Push(new ShangarGalleryScreen(profileId)));
            OnClick("shorts-button", () => App.Shell.Toast(Loc.Get("home.coming_soon_toast")));

            nameField = new FormField(Root, "shangar-name", FieldKind.Text);
            nameField.Field.textEdition.maxLength = ShangarNames.MaxLength;
            nameField.Submit = ConfirmSave;
            OnClick("save-confirm", ConfirmSave);
            OnClick("save-cancel", CloseSaveSheet);

            look = App.DressUp?.Look(profileId, idolKey) ?? new Dictionary<string, long>();
            if (App.DressUp != null)
            {
                App.DressUp.CatalogChanged += Render;
                App.DressUp.StateChanged += OnStateChanged;
            }
            if (App.ThakorjiShangar != null) App.ThakorjiShangar.Changed += OnStateChanged;
            if (App.Sparks != null) App.Sparks.Changed += OnSparksChanged;
            Loc.LanguageChanged += Render;
        }

        /// <summary>The catalogue error (text + Retry) and loading line in the panel (Dressing.uxml).</summary>
        public const string ShangarErrorName = "shangar-error", ShangarRetryName = "shangar-retry", ShangarLoadingName = "shangar-loading";

        /// <summary>The client's background and category pictures (DressUp.uss); the small pictures on short or narrow phones.</summary>
        public const string PicturesClass = "dressing--pictures", SmallPicturesClass = "dressing--small-pictures";

        public const string PictureClass = "dressing-pic", PictureSelectedClass = "dressing-pic--selected";

        /// <summary>The slot covers the whole stage in figure mode (DressUp.uss).</summary>
        public const string FigureSlotClass = "dressing__preview--figure";

        /// <summary>
        /// True for Thakorji when the ported thakorji-kids atlases exist AND the server catalog only has placeholder
        /// items for Thakorji (keeps real server art and synthetic EditMode test fixtures completely untouched).
        /// </summary>
        public static bool UseLocalShangar(DressUpIdol idol)
        {
            if (idol == null || !string.Equals(idol.key, "thakorji", StringComparison.OrdinalIgnoreCase)) return false;
            if (!ThakorjiShangarAtlas.IsAvailable) return false;
            var cats = DressUpRules.Categories(idol);
            int total = 0;
            foreach (var c in cats)
            foreach (var item in DressUpRules.Items(c))
            {
                if (!item.placeholder) return false;
                total++;
            }
            return total > 0;
        }

        /// <summary>The stage as the preview sees it: its box, where the category column starts, where the Save button is.</summary>
        void FitPreview()
        {
            if (IsDestroyed) return;
            var box = (!localShangar && preview != null) ? preview.worldBound : previewSlot.worldBound;
            if (float.IsNaN(box.width) || box.width <= 0f || box.height <= 0f) return;
            var railBox = rail.worldBound;
            // The big Save card is hidden for the local Shangar (its heart icon sits at the top left, placed with the picture).
            bool saveShown = !localShangar && saveButton != null && saveButton.resolvedStyle.display != DisplayStyle.None && saveButton.worldBound.width > 0f;
            var saveBox = saveShown ? saveButton.worldBound : default;
            FigureArea area;
            if (!localShangar && preview != null)
            {
                preview.Area = new FigureArea
                {
                    Width = box.width,
                    Height = box.height,
                    RailLeft = railBox.width > 0f ? railBox.xMin - box.xMin : 0f,
                    SaveRight = saveShown ? saveBox.xMax - box.xMin : 0f,
                    SaveTop = saveShown ? saveBox.yMin - box.yMin : 0f,
                };
                area = preview.Area;
            }
            else
            {
                area = new FigureArea
                {
                    Width = box.width,
                    Height = box.height,
                    RailLeft = railBox.width > 0f ? railBox.xMin - box.xMin : 0f,
                    SaveRight = saveShown ? saveBox.xMax - box.xMin : 0f,
                    SaveTop = saveShown ? saveBox.yMin - box.yMin : 0f,
                };
            }
            if (!localArea.Same(area, 0.5f))
            {
                localArea = area;
                PlaceLocalCanvas();
            }
        }

        /// <summary>Name of the exact Background layer (second child of the preview slot, right behind Thakorji).</summary>
        public const string SceneLayerName = "thakorji-shangar-scene";

        /// <summary>Name of the enlarged, dimmed Background layer (first child of the preview slot).</summary>
        public const string SceneFillLayerName = "thakorji-shangar-scene-fill";

        /// <summary>The dark veil over the enlarged copy (DressUp.uss, --color-shangar-scene-dim).</summary>
        public const string SceneDimClass = "dressing__scene-dim";

        /// <summary>
        /// The exact Background: placed by <see cref="PlaceLocalCanvas"/> on the same box as Thakorji's canvas
        /// (<see cref="ThakorjiShangarStage.SceneRect"/>) and stretched over it like the compositor does for Download
        /// Image, so Thakorji stands in the same place in the scene as in the downloaded picture. Taps pass through.
        /// </summary>
        public static VisualElement SceneLayer()
        {
            var layer = new VisualElement { name = SceneLayerName, pickingMode = PickingMode.Ignore };
            layer.style.position = Position.Absolute;
            layer.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            layer.style.backgroundRepeat = new StyleBackgroundRepeat(new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat));
            layer.style.display = DisplayStyle.None;
            return layer;
        }

        /// <summary>
        /// The soft fill: the same Background over the whole preview slot (= the stage in figure mode), cover scaling
        /// (no empty space, no stretching, edges cropped), centred, no border, dimmed by a veil, taps pass through. It
        /// shows where the exact picture is narrower or shorter than the stage.
        /// </summary>
        public static VisualElement SceneFillLayer()
        {
            var layer = new VisualElement { name = SceneFillLayerName, pickingMode = PickingMode.Ignore };
            layer.style.position = Position.Absolute;
            layer.style.left = 0;
            layer.style.top = 0;
            layer.style.right = 0;
            layer.style.bottom = 0;
            layer.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            layer.style.backgroundPositionX = new StyleBackgroundPosition(new BackgroundPosition(BackgroundPositionKeyword.Center));
            layer.style.backgroundPositionY = new StyleBackgroundPosition(new BackgroundPosition(BackgroundPositionKeyword.Center));
            layer.style.backgroundRepeat = new StyleBackgroundRepeat(new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat));
            layer.style.borderTopWidth = 0;
            layer.style.borderBottomWidth = 0;
            layer.style.borderLeftWidth = 0;
            layer.style.borderRightWidth = 0;
            layer.style.display = DisplayStyle.None;
            var veil = new VisualElement { pickingMode = PickingMode.Ignore };
            veil.AddToClassList(SceneDimClass);
            layer.Add(veil);
            return layer;
        }

        void PlaceLocalCanvas()
        {
            if (localCanvas == null || !localArea.IsValid) return;
            // One placement for Thakorji AND the exact scene (22 Dec 2026): the stage is a window of the Download picture.
            // It never depends on the Background, so choosing one never moves or resizes Thakorji.
            var p = ThakorjiShangarStage.Place(localOutfit, localArea);
            if (p.CanvasWidth <= 0f) return;
            localCanvas.style.left = p.CanvasLeft;
            localCanvas.style.top = p.CanvasTop;
            localCanvas.style.width = p.CanvasWidth;
            localCanvas.style.height = p.CanvasHeight;
            if (localScene == null) return;
            var scene = ThakorjiShangarStage.SceneRect(p);
            localScene.style.left = scene.x;
            localScene.style.top = scene.y;
            localScene.style.width = scene.width;
            localScene.style.height = scene.height;
            // Full view: at the stage's top left, clear of the picture (the arch) and of Thakorji.
            var spot = ThakorjiShangarStage.FullViewSpot(p);
            fullViewButton.style.left = spot.x - FullViewTapPadding;
            fullViewButton.style.top = spot.y - FullViewTapPadding;
            var saveSpot = ThakorjiShangarStage.SaveSpot(p);   // Save Shangar right below it
            localSaveButton.style.left = saveSpot.x - FullViewTapPadding;
            localSaveButton.style.top = saveSpot.y - FullViewTapPadding;
        }

        /// <summary>The Save Shangar heart icon of the local Shangar (Dressing.uxml).</summary>
        public const string LocalSaveButtonName = "local-save-button";

        /// <summary>The Full view button's tap area around its circle: DressUp.uss (44 − 32) / 2.</summary>
        public const float FullViewTapPadding = 6f;

        /// <summary>On the stage while the Full view button shows: the notes move below it (DressUp.uss).</summary>
        public const string FullViewStageClass = "dressing__stage--full-view";

        void EnsureLocalShangar()
        {
            if (localAtlas == null) localAtlas = new ThakorjiShangarAtlas();
            if (localOutfit == null)
            {
                // Start with the Royal Suvarna look on a transparent backdrop so the fitted Shangar is visible right away:
                // the default look never has a Background, even when they are open.
                localOutfit = ShangarBackgrounds.FromPreset(ThakorjiShangarCatalog.Presets[0], backgroundsOpen: false);
            }
            // Backgrounds locked (client, 23 Dec 2026; now the server's lock): a scene chosen earlier is taken off, so none is shown.
            ShangarBackgrounds.Enforce(localOutfit, backgroundsOpen);
            // Only what the profile may wear: unowned paid items and locked categories come off (server catalogue).
            ThakorjiShangarRules.KeepWearable(shangarState, localOutfit);
            if (localCanvas == null)
            {
                localCanvas = new VisualElement { name = "thakorji-shangar-canvas", pickingMode = PickingMode.Ignore };
                localCanvas.style.position = Position.Absolute;
                localCanvas.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                previewSlot.Add(localCanvas);
            }
            if (localScene == null)
            {
                localSceneFill = SceneFillLayer();
                localScene = SceneLayer();
                previewSlot.Insert(0, localSceneFill);   // at the back: the enlarged, dimmed copy over the whole stage
                previewSlot.Insert(1, localScene);       // then the exact scene, then Thakorji (and the hidden server preview)
                previewSlot.AddToClassList(FigureSlotClass);   // the slot covers the whole stage, so the fill does too
            }
            if (preview != null) preview.style.display = DisplayStyle.None;
            localCanvas.style.display = DisplayStyle.Flex;
            // Thakorji always on a transparent backdrop; the Background fills the stage behind him (ThakorjiShangarStage).
            localSceneTexture = localAtlas.RenderScene(localOutfit, localSceneTexture);
            var sceneImage = localSceneTexture != null ? new StyleBackground(localSceneTexture) : new StyleBackground(StyleKeyword.None);
            var sceneShown = localSceneTexture != null ? DisplayStyle.Flex : DisplayStyle.None;
            foreach (var layer in new[] { localSceneFill, localScene })
            {
                layer.style.backgroundImage = sceneImage;
                layer.style.display = sceneShown;
                layer.MarkDirtyRepaint();   // a scene of the same size refills the same texture
            }
            localTexture = localAtlas.RenderPreview(localOutfit, localTexture, includeScene: false);
            localCanvas.style.backgroundImage = new StyleBackground(localTexture);
            localCanvas.MarkDirtyRepaint();
            FitPreview();
            PlaceLocalCanvas();
        }

        bool HasLocalWorn(string categoryKey)
        {
            if (localOutfit == null) return false;
            foreach (var g in ThakorjiShangarCatalog.GroupsForAppCategory(categoryKey))
            {
                int v = localOutfit.Get(g);
                if (g == "scene" ? v >= 0 : v > 0) return true;
            }
            return false;
        }

        protected override void OnDestroy()
        {
            if (localTexture != null)
            {
                UnityObjects.Release(localTexture);
                localTexture = null;
            }
            if (localSceneTexture != null)
            {
                UnityObjects.Release(localSceneTexture);
                localSceneTexture = null;
            }
            fullView?.Close();
            UnityObjects.Release(fullTexture);
            fullTexture = null;
            localAtlas?.Dispose();
            localAtlas = null;
            if (App.DressUp != null)
            {
                App.DressUp.CatalogChanged -= Render;
                App.DressUp.StateChanged -= OnStateChanged;
            }
            if (App.ThakorjiShangar != null) App.ThakorjiShangar.Changed -= OnStateChanged;
            if (App.Sparks != null) App.Sparks.Changed -= OnSparksChanged;
            Loc.LanguageChanged -= Render;
        }

        protected override void OnShow()
        {
            TakePendingWear();
            Render();
            if (App.DressUp != null) _ = App.DressUp.RefreshState(profileId);   // owned items may have changed
            _ = App.RefreshSparks();
            PrefetchOwned();
            if (localShangar) LoadShangar();   // prices, owned items and locks: fresh on every open
        }

        /// <summary>True for this profile's Thakorji screen (Previous Shangars goes back to it to wear a look).</summary>
        public bool IsThakorjiOf(long id) => id == profileId && string.Equals(idolKey, "thakorji", StringComparison.OrdinalIgnoreCase);

        void TakePendingWear()
        {
            var pending = App.ThakorjiShangar?.PendingWear;
            if (pending == null || !IsThakorjiOf(pending.Value.profileId)) return;
            App.ThakorjiShangar.PendingWear = null;
            pendingLookKeys = pending.Value.keys ?? new List<string>();
        }

        /// <summary>GET …/thakorji-shangar for the playing profile; a failure shows the error with Retry (no free fallback).</summary>
        async void LoadShangar()
        {
            if (IsDestroyed || App.ThakorjiShangar == null) return;
            int mine = ++shangarRequest;
            shangarLoading = true;
            shangarFailed = false;
            Render();
            try
            {
                var state = await App.ThakorjiShangar.Load(profileId);
                if (IsDestroyed || mine != shangarRequest) return;
                shangarState = state;
                shangarFailed = state == null;
                WearPendingLook();
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"DressUp: Thakorji Shangar catalogue failed ({e.Status} {e.Code})");
                if (!IsDestroyed && mine == shangarRequest) shangarFailed = true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (!IsDestroyed && mine == shangarRequest) shangarFailed = true;
            }
            finally
            {
                if (!IsDestroyed && mine == shangarRequest)
                {
                    shangarLoading = false;
                    Render();
                }
            }
        }

        /// <summary>A look from Previous Shangars: worn now; items the profile may not wear any more are left off (toast).</summary>
        void WearPendingLook()
        {
            if (pendingLookKeys == null || shangarState == null) return;
            var outfit = ThakorjiShangarRules.OutfitOf(pendingLookKeys);
            pendingLookKeys = null;
            bool dropped = ThakorjiShangarRules.KeepWearable(shangarState, outfit);
            localOutfit = outfit;
            App.Shell.Toast(Loc.Get(dropped ? "dressup.look_partly" : "dressup.look_worn"));
        }

        /// <summary>The state of the Thakorji Shangar catalogue on this screen.</summary>
        public ShangarCatalogState CatalogState => ThakorjiShangarRules.CatalogState(shangarLoading, shangarFailed, shangarState);

        string loggedLayout;

        /// <summary>
        /// Development builds: the sizes of the page's parts in the Console (a part with size 0 is not on the screen). Called
        /// when the layout changed (no timer); the same sizes are logged once.
        /// </summary>
        void LogLayout()
        {
            if (!BootLog.Enabled || IsDestroyed || Root.panel == null) return;
            string Size(VisualElement e) => string.Format(CultureInfo.InvariantCulture, "{0:0}×{1:0} at y {2:0}", e.layout.width, e.layout.height, e.worldBound.y - Root.worldBound.y);
            var sizes = $"Dressing {idolKey}: client pictures {pictures}; stage {Size(stageBox)}; column {Size(rail)}, {rail.childCount} categories; "
                + $"items {Size(strip)}, {strip.childCount} shown; panel {Size(panel)}";
            if (sizes == loggedLayout) return;
            loggedLayout = sizes;
            BootLog.Step(sizes);
        }

        protected override void OnHide()
        {
            CloseSaveSheet();
            fullView.Close();
        }

        /// <summary>Android Back with Full view or the Save sheet open closes it.</summary>
        public override bool OnBack()
        {
            if (fullView.IsOpen)
            {
                fullView.Close();
                return true;
            }
            if (saveSheet.style.display != DisplayStyle.Flex) return false;
            CloseSaveSheet();
            return true;
        }

        void OnStateChanged(long id)
        {
            if (id == profileId && !IsDestroyed) Render();
        }

        void OnSparksChanged(long id)
        {
            if (id == profileId && !IsDestroyed) ShowSparks();
        }

        void Render()
        {
            if (IsDestroyed) return;
            var idol = Idol;
            if (idol == null)
            {
                SetText(title, "dressup.title");
                rail.Clear();
                strip.Clear();
                allItems.Clear();
                categoryTitle.text = string.Empty;   // no idol: no category title (nothing to translate)
                empty.style.display = DisplayStyle.Flex;
                saveButton.SetEnabled(false);
                downloadButton.SetEnabled(false);
                return;
            }
            SetText(title, "dressup.idol_title", DressUpRules.Text(idol.name, Loc.Language));
            localShangar = UseLocalShangar(idol);
            backgroundsOpen = ShangarBackgrounds.IsOpen(shangarState);   // the server's lock (Thakorji Shangar catalogue)
            fullViewButton.style.display = localShangar ? DisplayStyle.Flex : DisplayStyle.None;   // the local atlases make the picture
            stageBox.EnableInClassList(FullViewStageClass, localShangar);   // the notes move below the button
            fullViewButton.tooltip = Loc.Get("dressup.full_view");
            // Local Shangar: the heart icon (saves the look's keys to the server) instead of the big Save card; Krishna and
            // server items keep the card and its saving unchanged.
            saveButton.style.display = localShangar ? DisplayStyle.None : DisplayStyle.Flex;
            localSaveButton.style.display = localShangar ? DisplayStyle.Flex : DisplayStyle.None;
            localSaveButton.tooltip = Loc.Get("dressup.save");
            fullView.RefreshLanguage();
            var categories = DressUpRules.Categories(idol);
            bool validCategory = category != null && (categories.Exists(c => c.key == category)
                || (localShangar && ShangarBackgrounds.LocalOpens(category, shangarState)));
            if (!validCategory) category = DressUpDesign.FirstCategory(idol);
            look = DressUpRules.SaveItems(idol, look);   // only this idol's categories, items it still has
            if (localShangar)
            {
                EnsureLocalShangar();
                FitPreview();   // the Save card is no longer part of the stage area (it may have been measured with it)
            }
            else
            {
                if (localCanvas != null) localCanvas.style.display = DisplayStyle.None;
                if (localScene != null) localScene.style.display = DisplayStyle.None;
                if (localSceneFill != null) localSceneFill.style.display = DisplayStyle.None;
                if (preview != null) preview.style.display = DisplayStyle.Flex;
                preview?.Show(idol, look);
            }
            BuildRail(idol);
            BuildItems(idol);
            ShowSparks();
            offline.style.display = Offline ? DisplayStyle.Flex : DisplayStyle.None;
            saveButton.SetEnabled(DressUpRules.CanSave(idol, look, Offline, busy));
            downloadButton.SetEnabled(!busy);
        }

        void ShowSparks()
        {
            var profile = App.Settings.ActiveProfile;
            var known = SparksText.Known(profile == null ? null : App.Sparks?.Cached(profile.id), profile);
            sparksBalance.text = SparksText.Balance(known);
        }

        int? Balance
        {
            get
            {
                var profile = App.Settings.ActiveProfile;
                var known = SparksText.Known(profile == null ? null : App.Sparks?.Cached(profile.id), profile);
                return known?.balance ?? State?.sparks;
            }
        }

        // ---- The category column ----

        void Open(string key)
        {
            if (category == key) return;
            category = key;
            Render();
            if (strip is ScrollView s) s.scrollOffset = Vector2.zero;   // a new category starts at its first item
            if (allItems is ScrollView a) a.scrollOffset = Vector2.zero;
        }

        /// <summary>
        /// A category as the client's picture: the whole picture is the button; its name, frame and lock are drawn in it, so
        /// nothing of ours but the gold outline of the open one and the small dot of a worn item. A locked one calls
        /// <paramref name="comingSoon"/>, never <paramref name="open"/>.
        /// </summary>
        public static Button PictureButton(RailEntry entry, Texture2D picture, string name, bool selected, bool worn, Action open, Action comingSoon)
        {
            var button = new Button { name = "cat-" + entry.Key, tooltip = name };
            button.AddToClassList(PictureClass);
            button.EnableInClassList(PictureSelectedClass, selected && !entry.Locked);
            button.style.backgroundImage = new StyleBackground(picture);
            foreach (var part in new[] { "dressing-pic__glow", "dressing-pic__ring" })
            {
                var line = new VisualElement { pickingMode = PickingMode.Ignore };
                line.AddToClassList(part);
                button.Add(line);
            }
            if (worn && !entry.Locked)
            {
                var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                dot.AddToClassList("dressing-pic__worn");
                button.Add(dot);
            }
            var tap = TapOf(entry, open, comingSoon);
            if (tap != null) button.clicked += tap;
            return button;
        }

        /// <summary>
        /// Our name on a category picture without a drawn name (<see cref="TileLabel.Category"/>: 11 dp, down to 8.5 for a long
        /// name, one or two lines in the blank bottom strip; the tile keeps its size, the picture is not covered).
        /// </summary>
        public static Label ShowCategoryLabel(Button pictureButton, string name) =>
            TileLabels.Show(pictureButton, name, TileLabel.Category, TileLabels.CategoryClass);

        /// <summary>What a tap on a category does: a locked one only says "Coming soon!".</summary>
        public static Action TapOf(RailEntry entry, Action open, Action comingSoon) => entry.Locked ? comingSoon : open;

        /// <summary>
        /// The toast of a locked category: on the local Thakorji Shangar, Backgrounds say "Backgrounds are coming soon."
        /// (<see cref="ShangarBackgrounds.SoonKey"/>); everything else (and Krishna / server items, unchanged) "Coming soon!".
        /// </summary>
        public static string LockedToastKey(string categoryKey, bool localShangar) =>
            localShangar ? ShangarBackgrounds.LockedToastKey(categoryKey) : ShangarBackgrounds.OtherSoonKey;

        void BuildRail(DressUpIdol idol)
        {
            rail.Clear();
            foreach (var rawEntry in DressUpDesign.Rail(idol, pictures))
            {
                var entry = rawEntry;
                // Local Shangar: its own categories open unless the server's catalogue locks them (Backgrounds today).
                if (localShangar && ThakorjiShangarCatalog.GroupsForAppCategory(entry.Key).Length > 0)
                    entry.Locked = !ShangarBackgrounds.LocalOpens(entry.Key, shangarState);
                var lockedToast = Loc.Get(LockedToastKey(entry.Key, localShangar));
                bool isWorn = localShangar ? HasLocalWorn(entry.Key) : look.ContainsKey(entry.Key);
                // A copy without the drawn name (TileLabel.Plain, requested from the client) wins: then our own label.
                var plain = pictures ? DressUpArt.Picture(TileLabel.Plain(DressingPage.CategoryImage(idolKey, entry.Key))) : null;
                var picture = plain != null ? plain : pictures ? DressUpArt.Picture(DressingPage.CategoryImage(idolKey, entry.Key)) : null;
                if (picture != null)
                {
                    var name = entry.Category != null ? DressUpRules.Text(entry.Category.name, Loc.Language) : Loc.Get(entry.LabelKey);
                    var pictureButton = PictureButton(entry, picture, name, entry.Key == category, isWorn,
                        () => Open(entry.Key), () => App.Shell.Toast(lockedToast));
                    if (plain != null) ShowCategoryLabel(pictureButton, name);
                    rail.Add(pictureButton);
                    continue;
                }
                var button = new Button { name = "cat-" + entry.Key };
                button.AddToClassList("dressing-cat");
                button.EnableInClassList("dressing-cat--selected", !entry.Locked && entry.Key == category);
                button.EnableInClassList("dressing-cat--worn", !entry.Locked && isWorn);
                button.EnableInClassList("dressing-cat--locked", entry.Locked);
                var circle = new VisualElement { pickingMode = PickingMode.Ignore };
                circle.AddToClassList("dressing-cat__circle");
                var icon = DressUpArt.CategoryIcon(entry.Key);
                icon.AddToClassList("dressing-cat__icon");
                circle.Add(icon);
                if (entry.Locked)
                {
                    var lockIcon = new ArtElement("lock", 0) { pickingMode = PickingMode.Ignore };
                    lockIcon.AddToClassList("dressing-cat__lock");
                    circle.Add(lockIcon);
                }
                var worn = new VisualElement { pickingMode = PickingMode.Ignore };
                worn.AddToClassList("dressing-cat__worn");
                circle.Add(worn);
                button.Add(circle);
                var label = new Label { pickingMode = PickingMode.Ignore };
                label.AddToClassList("dressing-cat__label");
                if (entry.Category == null) SetText(label, entry.LabelKey);
                else label.text = DressUpRules.Text(entry.Category.name, Loc.Language);   // server text
                button.Add(label);
                var key = entry.Key;
                if (entry.Locked) button.clicked += () => App.Shell.Toast(lockedToast);
                else button.clicked += () => Open(key);
                rail.Add(button);
            }
            Decorations.Apply(rail);
            railCount = -1;   // new buttons: size them again
            SizeRail();
        }

        // ---- Every category reachable (polish, 5 Dec 2026): buttons sized from the column's height, else it scrolls ----

        int railCount = -1;
        float railHeight = -1f;

        /// <summary>
        /// Sizes the round buttons so all of them fit the column (46 → 32 dp circles, smaller labels); if even the smallest
        /// do not fit (most phones with 10 entries), the column scrolls and a soft fade at its bottom shows there is more.
        /// The column has fixed edges (absolute), so resizing its buttons never changes its own height: no layout loop.
        /// </summary>
        void SizeRail()
        {
            if (IsDestroyed) return;
            if (pictures) { UpdateRailFade(); return; }   // the pictures' sizes are in DressUp.uss; the column scrolls
            float h = rail.resolvedStyle.height;
            int count = rail.childCount;
            if (float.IsNaN(h) || h <= 0) return;
            if (count == railCount && Mathf.Abs(h - railHeight) < 0.5f) { UpdateRailFade(); return; }
            railCount = count;
            railHeight = h;
            var size = DressUpDesign.RailFor(h, count);
            foreach (var button in rail.Children())
            {
                button.style.width = size.Width;
                button.style.marginBottom = size.Gap;
                var circle = button.Q(className: "dressing-cat__circle");
                if (circle != null)
                {
                    circle.style.width = size.Circle;
                    circle.style.height = size.Circle;
                    circle.style.borderTopLeftRadius = circle.style.borderTopRightRadius =
                        circle.style.borderBottomLeftRadius = circle.style.borderBottomRightRadius = size.Circle / 2f;
                }
                var icon = button.Q(className: "dressing-cat__icon");
                if (icon != null) { icon.style.width = size.Icon; icon.style.height = size.Icon; }
                var label = button.Q<Label>(className: "dressing-cat__label");
                if (label != null) label.style.fontSize = size.Font;
            }
            UpdateRailFade();
        }

        /// <summary>The fade (with a small chevron) shows while there are buttons below the visible part.</summary>
        void UpdateRailFade()
        {
            if (railFade == null || !(rail is ScrollView sv)) return;
            float max = sv.contentContainer.layout.height - sv.contentViewport.layout.height;
            bool more = !float.IsNaN(max) && max > 2f && sv.scrollOffset.y < max - 2f;
            railFade.style.display = more ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // ---- The items: strip (or all of them with "View all") ----

        void BuildItems(DressUpIdol idol)
        {
            strip.Clear();
            allItems.Clear();
            var c = DressUpRules.Categories(idol).Find(x => x.key == category);
            if (localShangar)
            {
                BuildLocalItems(c);
                return;
            }
            if (shangarError != null) shangarError.style.display = DisplayStyle.None;
            if (shangarLoadingText != null) shangarLoadingText.style.display = DisplayStyle.None;
            categoryTitle.text = c == null ? string.Empty : DressUpRules.Text(c.name, Loc.Language);   // server text
            categoryIcon.Clear();
            if (c != null)
            {
                var icon = DressUpArt.CategoryIcon(c.key);
                icon.style.flexGrow = 1;
                categoryIcon.Add(icon);
            }
            var items = DressUpRules.Items(c);
            empty.style.display = items.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            viewAll.style.display = items.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            var target = expanded ? allItems : strip;
            foreach (var item in items) target.Add(Tile(idol, c.key, item));
            strip.style.display = !expanded && items.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            allBox.style.display = expanded && items.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            SetText(viewAllText, expanded ? "dressup.show_less" : "dressup.view_all");
            viewAllChevron.Clear();
            viewAllChevron.Add(DressUpScreen.Glyph(expanded ? DressUpGlyph.Kind.ChevronDown : DressUpGlyph.Kind.ChevronRight));
            Decorations.Apply(target);
        }

        void BuildLocalItems(DressUpCategory serverCategory)
        {
            categoryTitle.text = serverCategory != null
                ? DressUpRules.Text(serverCategory.name, Loc.Language)
                : Loc.Get(DressUpDesign.LockedLabelKey(category));
            categoryIcon.Clear();
            if (!string.IsNullOrEmpty(category))
            {
                var icon = DressUpArt.CategoryIcon(category);
                icon.style.flexGrow = 1;
                categoryIcon.Add(icon);
            }
            var target = expanded ? allItems : strip;
            int count = 0;
            var catalogState = CatalogState;
            // The items only from the server's catalogue (prices, owned, active): loading / error show no items at all.
            if (catalogState == ShangarCatalogState.Ready)
                foreach (var groupKey in ThakorjiShangarCatalog.GroupsForAppCategory(category))
                foreach (var part in ThakorjiShangarRules.ListedParts(shangarState, groupKey))   // inactive items hidden
                {
                    target.Add(LocalTile(groupKey, part));
                    count++;
                }
            if (shangarError != null) shangarError.style.display = catalogState == ShangarCatalogState.Error ? DisplayStyle.Flex : DisplayStyle.None;
            if (shangarLoadingText != null) shangarLoadingText.style.display = catalogState == ShangarCatalogState.Loading ? DisplayStyle.Flex : DisplayStyle.None;
            empty.style.display = count == 0 && catalogState == ShangarCatalogState.Ready ? DisplayStyle.Flex : DisplayStyle.None;
            viewAll.style.display = count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            strip.style.display = !expanded && count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            allBox.style.display = expanded && count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            SetText(viewAllText, expanded ? "dressup.show_less" : "dressup.view_all");
            viewAllChevron.Clear();
            viewAllChevron.Add(DressUpScreen.Glyph(expanded ? DressUpGlyph.Kind.ChevronDown : DressUpGlyph.Kind.ChevronRight));
            Decorations.Apply(target);
        }

        /// <summary>The tile's name: the item's stable key (never its position).</summary>
        public static string LocalTileName(ShangarPart part) => "shangar-" + part.Key;

        /// <summary>The small tick before "Yours" on a bought item (DressUp.uss).</summary>
        public const string OwnedTickClass = "dressup-item__owned-tick";

        Button LocalTile(string groupKey, ShangarPart part)
        {
            bool isWorn = localOutfit != null && localOutfit.Get(groupKey) == part.Index;
            var item = ThakorjiShangarRules.Item(shangarState, part.Key);
            var priceTag = ThakorjiShangarRules.TagOf(item);
            bool locked = ThakorjiShangarRules.ItemLocked(shangarState, item);
            var tile = new Button { name = LocalTileName(part) };
            tile.AddToClassList("dressup-item");
            tile.AddToClassList(isWorn ? "dressup-item--worn" : priceTag == ShangarPriceTag.Price || locked ? "dressup-item--locked" : "dressup-item--owned");
            var name = part.Name(Loc.Language);
            tile.tooltip = name;

            var pic = new VisualElement { pickingMode = PickingMode.Ignore };
            pic.AddToClassList("dressup-item__pic");
            var thumb = new VisualElement { pickingMode = PickingMode.Ignore };
            thumb.style.width = Length.Percent(100);
            thumb.style.height = Length.Percent(100);
            thumb.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            var tex = localAtlas?.GetIcon(groupKey, part);
            if (tex != null) thumb.style.backgroundImage = new StyleBackground(tex);
            pic.Add(thumb);

            var check = new ArtElement("check", 0);
            check.AddToClassList("dressup-item__check");
            pic.Add(check);
            if (priceTag == ShangarPriceTag.Price || locked)
            {
                var lockIcon = new ArtElement("lock", 0);
                lockIcon.AddToClassList("dressup-item__lock");
                pic.Add(lockIcon);
            }
            tile.Add(pic);

            var label = new Label(name) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("dressup-item__name");
            label.AddToClassList("text-fit--off");
            tile.Add(label);
            tile.Add(PriceTag(item));

            tile.clicked += () => TapLocal(groupKey, part);
            return tile;
        }

        /// <summary>
        /// The card's tag from the server: "Free", the price with the Spark (not owned), or a tick + "Yours" (bought).
        /// </summary>
        public static VisualElement PriceTag(ShangarServerItem item)
        {
            var tag = new VisualElement { pickingMode = PickingMode.Ignore };
            tag.AddToClassList("dressup-item__tag");
            var tagText = new Label { pickingMode = PickingMode.Ignore };
            tagText.AddToClassList("dressup-item__price");
            switch (ThakorjiShangarRules.TagOf(item))
            {
                case ShangarPriceTag.Free:
                    tagText.AddToClassList("dressup-item__price--owned");
                    tagText.text = Loc.Get("dressup.free");
                    break;
                case ShangarPriceTag.Owned:
                    var tick = new ArtElement("check", 0) { pickingMode = PickingMode.Ignore };
                    tick.AddToClassList(OwnedTickClass);
                    tag.Add(tick);
                    tagText.AddToClassList("dressup-item__price--owned");
                    tagText.text = Loc.Get("dressup.owned");
                    break;
                default:
                    var spark = new ArtElement("spark", 0) { pickingMode = PickingMode.Ignore };
                    spark.AddToClassList("dressup-item__spark");
                    tag.Add(spark);
                    tagText.text = SparksText.Number(item?.price ?? 0);   // a number, no translation
                    break;
            }
            tag.Add(tagText);
            return tag;
        }

        /// <summary>A tap on a local item: wear / take off (owned or free), buy first (paid), or the lock's toast.</summary>
        void TapLocal(string groupKey, ShangarPart part)
        {
            if (localOutfit == null || busy || buyAsking) return;
            var item = ThakorjiShangarRules.Item(shangarState, part.Key);
            switch (ThakorjiShangarRules.TapOf(shangarState, part.Key))
            {
                case ThakorjiShangarRules.TapAction.Locked:
                    App.Shell.Toast(Loc.Get(ShangarBackgrounds.LockedToastKey(item?.category)));   // Backgrounds: "coming soon"
                    return;
                case ThakorjiShangarRules.TapAction.Unavailable:
                    App.Shell.Toast(Loc.Get("dressup.item_unavailable"));
                    return;
                case ThakorjiShangarRules.TapAction.Buy:
                    BuyLocal(groupKey, part, item);
                    return;
            }
            int current = localOutfit.Get(groupKey);
            int offValue = groupKey == "scene" ? -1 : 0;
            localOutfit.Set(groupKey, current == part.Index ? offValue : part.Index);
            Render();
        }

        /// <summary>
        /// The Dress Up buy flow for a local item: not enough Sparks → the balance and how to earn them; else "Buy X for N
        /// Sparks?" → POST …/thakorji-shangar/buy (one request at a time; a second tap waits for the same purchase) → the
        /// server's balance goes to the Sparks pill and the item is worn.
        /// </summary>
        async void BuyLocal(string groupKey, ShangarPart part, ShangarServerItem item)
        {
            if (busy || buyAsking || App.ThakorjiShangar == null || item == null) return;
            var name = part.Name(Loc.Language);
            if (ThakorjiShangarRules.NotEnough(Balance, item))
            {
                NotEnough(name, item.price);
                return;
            }
            buyAsking = true;
            bool yes;
            try
            {
                yes = await App.Shell.Confirm(Loc.Get("dressup.buy_title"), Loc.Count("dressup.buy_message", item.price, name, SparksText.Number(item.price)),
                    Loc.Get("dressup.buy_ok"), Loc.Get("common.cancel"));
            }
            finally { buyAsking = false; }
            if (!yes || IsDestroyed || busy) return;
            busy = true;
            Render();
            var loading = App.Shell.Loading();
            try
            {
                await App.ThakorjiShangar.Buy(profileId, part.Key);   // a retry after a network error sends the same transactionId
                if (IsDestroyed) return;
                App.PlaySound(SoundEffect.Reward);
                App.Shell.Toast(Loc.Get("dressup.bought", name));
                localOutfit?.Set(groupKey, part.Index);
                Motion.Celebrate(previewSlot);
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"DressUp: Shangar purchase refused ({e.Status} {e.Code})");
                if (IsDestroyed) return;
                switch (e.Code)
                {
                    case "INSUFFICIENT_SPARKS":
                        _ = App.RefreshSparks();
                        NotEnough(name, item.price);
                        break;
                    case "ALREADY_OWNED":   // bought on another device, or the first try went through
                        App.Shell.Toast(Loc.Get("dressup.already_owned"));
                        localOutfit?.Set(groupKey, part.Index);
                        break;
                    case "PROFILE_NOT_ACTIVE":
                        _ = App.RefreshProfiles();
                        App.Shell.Toast(Loc.Get("home.not_active"));
                        break;
                    case "CATEGORY_LOCKED":
                    case "ITEM_UNAVAILABLE":
                    case "ITEM_NOT_FOUND":
                        App.Shell.Toast(Loc.Get(ThakorjiShangarRules.ErrorKey(e)));
                        LoadShangar();   // the admin changed something: fresh prices and locks
                        break;
                    default:
                        App.Shell.Toast(Loc.Get(ThakorjiShangarRules.ErrorKey(e)));
                        break;
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                App.Shell.Toast(Loc.Get("common.error"));
            }
            finally
            {
                loading.Dispose();
                busy = false;
                _ = App.RefreshSparks();
                if (!IsDestroyed) Render();
            }
        }

        void ToggleViewAll()
        {
            expanded = !expanded;
            Render();
        }

        Button Tile(DressUpIdol idol, string categoryKey, DressUpItem item)
        {
            var state = DressUpRules.StateOf(item, State, look, categoryKey);
            var tile = new Button { name = "item-" + item.id.ToString(CultureInfo.InvariantCulture) };
            tile.AddToClassList("dressup-item");
            tile.AddToClassList("dressup-item--" + state.ToString().ToLowerInvariant());
            var name = DressUpRules.Text(item.name, Loc.Language);
            tile.tooltip = name;

            var pic = new VisualElement { pickingMode = PickingMode.Ignore };
            pic.AddToClassList("dressup-item__pic");
            if (App.DressUpImages != null)
            {
                var thumb = new ShangarPreview(App.DressUpImages, thumbnails: true, maxHeight: 0);
                thumb.AddToClassList("dressup-item__thumb");
                pic.Add(thumb);
                thumb.Show(idol, new Dictionary<string, long> { [categoryKey] = item.id });   // on the faint base: where it sits
            }
            var check = new ArtElement("check", 0);
            check.AddToClassList("dressup-item__check");
            pic.Add(check);
            if (state == DressUpItemState.Locked)
            {
                var lockIcon = new ArtElement("lock", 0);
                lockIcon.AddToClassList("dressup-item__lock");
                pic.Add(lockIcon);
            }
            tile.Add(pic);

            var label = new Label(name) { pickingMode = PickingMode.Ignore };   // server text
            label.AddToClassList("dressup-item__name");
            label.AddToClassList("text-fit--off");   // one line, "…" when long
            tile.Add(label);

            var tag = new VisualElement { pickingMode = PickingMode.Ignore };
            tag.AddToClassList("dressup-item__tag");
            var tagText = new Label { pickingMode = PickingMode.Ignore };
            tagText.AddToClassList("dressup-item__price");
            if (state == DressUpItemState.Locked)
            {
                var spark = new ArtElement("spark", 0) { pickingMode = PickingMode.Ignore };
                spark.AddToClassList("dressup-item__spark");
                tag.Add(spark);
                tagText.text = SparksText.Number(item.price);   // a number, no translation
            }
            else
            {
                tagText.AddToClassList("dressup-item__price--owned");
                SetText(tagText, DressUpRules.IsFree(item) ? "dressup.free" : "dressup.owned");
            }
            tag.Add(tagText);
            tile.Add(tag);

            tile.clicked += () => Tap(categoryKey, item);
            return tile;
        }

        void Wear(string categoryKey, long itemId, bool toggle)
        {
            look = toggle ? DressUpRules.Toggle(look, categoryKey, itemId) : new Dictionary<string, long>(look) { [categoryKey] = itemId };
            App.DressUp?.KeepLook(profileId, idolKey, look);
            Render();
        }

        async void Tap(string categoryKey, DressUpItem item)
        {
            if (busy || App.DressUp == null) return;
            if (DressUpRules.Owns(State, item))
            {
                Wear(categoryKey, item.id, toggle: true);
                return;
            }
            if (Offline)
            {
                App.Shell.Toast(Loc.Get("dressup.connect"));
                return;
            }
            var name = DressUpRules.Text(item.name, Loc.Language);
            if (DressUpRules.NotEnough(Balance, item))
            {
                NotEnough(name, item.price);
                return;
            }
            bool yes = await App.Shell.Confirm(Loc.Get("dressup.buy_title"), Loc.Count("dressup.buy_message", item.price, name, SparksText.Number(item.price)),
                Loc.Get("dressup.buy_ok"), Loc.Get("common.cancel"));
            if (!yes || IsDestroyed || busy) return;
            busy = true;
            Render();
            var loading = App.Shell.Loading();
            try
            {
                await App.DressUp.Buy(profileId, item);   // a retry after a network error sends the same transactionId
                if (IsDestroyed) return;
                App.PlaySound(SoundEffect.Reward);
                App.Shell.Toast(Loc.Get("dressup.bought", name));
                Wear(categoryKey, item.id, toggle: false);
                if (preview != null) Motion.Celebrate(preview);
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"DressUp: purchase refused ({e.Status} {e.Code})");
                if (IsDestroyed) return;
                switch (e.Code)
                {
                    case "INSUFFICIENT_SPARKS":
                        _ = App.RefreshSparks();
                        NotEnough(name, item.price);
                        break;
                    case "ALREADY_OWNED":   // bought on another device, or the first try went through
                        App.Shell.Toast(Loc.Get("dressup.already_owned"));
                        await App.DressUp.RefreshState(profileId);
                        if (!IsDestroyed && DressUpRules.Owns(State, item)) Wear(categoryKey, item.id, toggle: false);
                        break;
                    case "PROFILE_NOT_ACTIVE":
                        _ = App.RefreshProfiles();   // who is playing changed elsewhere
                        App.Shell.Toast(Loc.Get("home.not_active"));
                        break;
                    default:
                        App.Shell.Toast(Loc.Get(DressUpRules.ErrorKey(e)));
                        break;
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                App.Shell.Toast(Loc.Get("common.error"));
            }
            finally
            {
                loading.Dispose();
                busy = false;
                _ = App.RefreshSparks();
                if (!IsDestroyed) Render();
            }
        }

        /// <summary>The balance and how to earn Sparks; "Earn Sparks" opens the Daily Spin.</summary>
        async void NotEnough(string name, int price)
        {
            var have = Balance;
            bool earn = await App.Shell.Confirm(Loc.Get("dressup.not_enough_title"),
                Loc.Count("dressup.not_enough", price, name, SparksText.Number(price), have.HasValue ? SparksText.Number(have.Value) : "–"),
                Loc.Get("dressup.earn"), Loc.Get("dressup.close"));
            if (earn && !IsDestroyed) App.Screens.Push(new DailySpinScreen(profileId));
        }

        // ---- Save Shangar (optional name) ----

        /// <summary>Save Shangar: first the optional name (the sheet), then <see cref="ConfirmSave"/>.</summary>
        void Save()
        {
            savingLocal = false;
            var idol = Idol;
            if (App.DressUp == null || !DressUpRules.CanSave(idol, look, Offline, busy))
            {
                if (Offline) App.Shell.Toast(Loc.Get("dressup.connect"));
                return;
            }
            nameField.SetValue("");
            saveSheet.style.display = DisplayStyle.Flex;
            Motion.PopIn(saveSheet.Q(className: "dressing__sheet"));   // the name is optional: no keyboard until the field is tapped
        }

        void CloseSaveSheet()
        {
            if (saveSheet == null || saveSheet.style.display != DisplayStyle.Flex) return;
            SoftKeyboard.Dismiss(Root);
            saveSheet.style.display = DisplayStyle.None;
        }

        void ConfirmSave()
        {
            var name = ShangarNames.Clean(nameField.Value);   // optional; sent to the server
            CloseSaveSheet();
            if (savingLocal) SaveLocalNow(name);
            else SaveNow(name);
        }

        /// <summary>
        /// The heart icon (local Shangar): the look's keys are checked first (only owned or free items, no locked category;
        /// nothing is sent otherwise), then the optional name, then POST …/thakorji-shangar/looks.
        /// </summary>
        void SaveLocal()
        {
            if (busy || localOutfit == null) return;
            if (CatalogState != ShangarCatalogState.Ready)
            {
                App.Shell.Toast(Loc.Get("dressup.shangar_error"));
                return;
            }
            var problem = ThakorjiShangarRules.SaveProblem(shangarState, ThakorjiShangarRules.KeysOf(localOutfit));
            if (problem != ShangarSaveProblem.None)
            {
                App.Shell.Toast(Loc.Get(ThakorjiShangarRules.SaveProblemKey(problem)));
                return;
            }
            savingLocal = true;
            nameField.SetValue("");
            saveSheet.style.display = DisplayStyle.Flex;
            Motion.PopIn(saveSheet.Q(className: "dressing__sheet"));
        }

        async void SaveLocalNow(string name)
        {
            if (busy || localOutfit == null || App.ThakorjiShangar == null) return;
            busy = true;
            string reopenWith = null;
            var loading = App.Shell.Loading();
            try
            {
                await App.ThakorjiShangar.SaveLook(profileId, ThakorjiShangarRules.KeysOf(localOutfit), name);   // keys, never positions
                if (IsDestroyed) return;
                App.PlaySound(SoundEffect.Reward);
                App.Shell.Toast(Loc.Get("dressup.saved"));
                Motion.Celebrate(previewSlot);
            }
            catch (ShangarSaveRefused refused)
            {
                if (!IsDestroyed) App.Shell.Toast(Loc.Get(ThakorjiShangarRules.SaveProblemKey(refused.Problem)));
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"DressUp: Shangar look refused ({e.Status} {e.Code})");
                if (e.Code == "PROFILE_NOT_ACTIVE") _ = App.RefreshProfiles();
                if (!IsDestroyed) App.Shell.Toast(Loc.Get(ThakorjiShangarRules.ErrorKey(e), ThakorjiShangarRules.MaxShangars(shangarState)));
                if (!IsDestroyed && e.Code == "SHANGAR_NAME_BLOCKED") reopenWith = name ?? "";
                if (!IsDestroyed && (e.Code == "ITEM_NOT_OWNED" || e.Code == "CATEGORY_LOCKED" || e.Code == "ITEM_UNAVAILABLE")) LoadShangar();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                App.Shell.Toast(Loc.Get("common.error"));
            }
            finally
            {
                loading.Dispose();
                busy = false;
                if (!IsDestroyed) Render();
            }
            if (reopenWith != null && !IsDestroyed)
            {
                SaveLocal();
                nameField.SetValue(reopenWith);
            }
        }

        async void SaveNow(string name)
        {
            var idol = Idol;
            if (App.DressUp == null || !DressUpRules.CanSave(idol, look, Offline, busy))
            {
                if (Offline) App.Shell.Toast(Loc.Get("dressup.connect"));
                return;
            }
            busy = true;
            saveButton.SetEnabled(false);
            string reopenWith = null;
            var loading = App.Shell.Loading();
            try
            {
                await App.DressUp.Save(profileId, idol.key, DressUpRules.SaveItems(idol, look), name);
                if (IsDestroyed) return;
                App.PlaySound(SoundEffect.Reward);
                App.Shell.Toast(Loc.Get("dressup.saved"));
                if (preview != null) Motion.Celebrate(preview);
            }
            catch (ApiException e)
            {
                if (!e.IsNetwork) Debug.LogWarning($"DressUp: save refused ({e.Status} {e.Code})");
                if (e.Code == "PROFILE_NOT_ACTIVE") _ = App.RefreshProfiles();
                if (!IsDestroyed) App.Shell.Toast(Loc.Get(DressUpRules.ErrorKey(e), DressUpRules.MaxShangars(State)));
                if (!IsDestroyed && e.Code == "SHANGAR_NAME_BLOCKED") reopenWith = name ?? "";   // the sheet again, the name kept
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                App.Shell.Toast(Loc.Get("common.error"));
            }
            finally
            {
                loading.Dispose();
                busy = false;
                if (!IsDestroyed) Render();
            }
            if (reopenWith != null && !IsDestroyed)
            {
                Save();   // the name sheet again (after busy is cleared)
                nameField.SetValue(reopenWith);
            }
        }

        // ---- Download Image: the look being dressed, without saving it ----

        /// <summary>
        /// Full view: the overlay opens at once with the loading Spark; the whole 990 × 1760 picture is made like
        /// Download Image (same compose call, same scene choice) off the main thread and shown when ready, unless the
        /// overlay was closed meanwhile (<see cref="ShangarFullView.Show"/> checks the ticket).
        /// </summary>
        async void OpenFullView()
        {
            if (!localShangar || localAtlas == null || localOutfit == null || fullView.IsOpen) return;
            int ticket = fullView.Open();
            try
            {
                var full = await localAtlas.RenderFullAsync(localOutfit, includeScene: ShangarBackgrounds.IncludesScene(localOutfit, backgroundsOpen), fullTexture);
                if (IsDestroyed)
                {
                    UnityObjects.Release(full);
                    return;
                }
                fullTexture = full;
                fullView.Show(ticket, full);
            }
            catch (Exception e)
            {
                if (IsDestroyed) return;   // the atlas was released while the picture was being made
                Debug.LogException(e);
                fullView.Close();
                App.Shell.Toast(Loc.Get("common.error"));
            }
        }

        async void DownloadLook()
        {
            var idol = Idol;
            if (busy || idol == null) return;
            if (!localShangar && App.DressUpImages == null) return;
            busy = true;
            downloadButton.SetEnabled(false);
            var spinner = BusyButton.Show(downloadButton);
            try
            {
                byte[] png;
                if (localShangar && localAtlas != null)
                {
                    png = await localAtlas.RenderExportPngAsync(localOutfit, includeScene: ShangarBackgrounds.IncludesScene(localOutfit, backgroundsOpen));
                }
                else
                {
                    var result = await ShangarRenderer.Render(App.DressUpImages, idol, DressUpRules.SaveItems(idol, look));   // full canvas size
                    if (IsDestroyed) return;
                    if (result.MissingLayer) { App.Shell.Toast(Loc.Get("dressup.download_offline")); return; }
                    png = result.Png;
                }
                if (IsDestroyed) return;
                // Android 10+ / iOS: the gallery; Android 8–9 (or a failed gallery save): the share sheet, no permission.
                var saved = PhotoGallery.Save(png, DressUpDesign.LookFileName(idol.key, DateTime.Now), Loc.Get("dressup.share_title"));
                var message = GalleryRules.MessageKey(saved);
                if (message != null) App.Shell.Toast(Loc.Get(message));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (!IsDestroyed) App.Shell.Toast(Loc.Get("dressup.download_failed"));
            }
            finally
            {
                spinner.Dispose();
                busy = false;
                if (!IsDestroyed) Render();
            }
        }

        /// <summary>Online: the owned items' big pictures of this idol are fetched now, so they work offline later.</summary>
        async void PrefetchOwned()
        {
            var idol = Idol;
            var images = App.DressUpImages;
            if (idol == null || images == null || Offline) return;
            foreach (var c in DressUpRules.Categories(idol))
            foreach (var item in DressUpRules.Items(c))
            {
                if (IsDestroyed) return;
                if (!DressUpRules.Owns(State, item) || item.image == null) continue;
                var layer = DressUpRules.Layers(idol, new Dictionary<string, long> { [c.key] = item.id });
                if (layer.Count == 0) continue;
                var last = layer[layer.Count - 1];
                if (!await images.Ensure(last.Url, DressUpRules.FileName(last, idol.key), last.Size)) return;   // offline: stop
            }
            var b = DressUpRules.Layers(idol, null);
            if (b.Count > 0) await images.Ensure(b[0].Url, DressUpRules.FileName(b[0], idol.key));
        }
    }
}
