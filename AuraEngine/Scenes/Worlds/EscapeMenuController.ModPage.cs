using System;
using System.Collections.Generic;
using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Framework.SimpleControls;
using AuraEngine.Profile;
using Microsoft.Xna.Framework.Input;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public partial class EscapeMenuController
    {
        /// <summary>
        /// Mod page that slides in from the right of the escape menu.
        /// Takes up right 75% of the screen width.
        /// </summary>
        private class ModPage : EscapePage
        {
            private const float SCREEN_WIDTH = 800f;
            private const float SCREEN_HEIGHT = 480f;
            private const float RIGHT_AREA_START = 200f;
            private const float RIGHT_AREA_WIDTH = 600f;
            private const int ItemsPerPage = 4;

            #region Fields

            private TextEntity<IWorldSceneData> _title = null!;
            private TextEntity<IWorldSceneData> _emptyLabel = null!;

            // Mod entry arrays (4 items per page, 2 rows each)
            private readonly TextEntity<IWorldSceneData>[] _modNames = new TextEntity<IWorldSceneData>[ItemsPerPage];
            private readonly LightTextButton<IWorldSceneData>[] _enableButtons = new LightTextButton<IWorldSceneData>[ItemsPerPage];
            private readonly TextEntity<IWorldSceneData>[] _modVersions = new TextEntity<IWorldSceneData>[ItemsPerPage];
            private readonly TextEntity<IWorldSceneData>[] _modAuthors = new TextEntity<IWorldSceneData>[ItemsPerPage];

            // Navigation elements
            private LightTextButton<IWorldSceneData> _firstButton = null!;
            private LightTextButton<IWorldSceneData> _prevButton = null!;
            private TextEntity<IWorldSceneData> _currentPageLabel = null!;
            private TextEntity<IWorldSceneData> _pageSeparator = null!;
            private TextEntity<IWorldSceneData> _totalPageLabel = null!;
            private LightTextButton<IWorldSceneData> _nextButton = null!;
            private LightTextButton<IWorldSceneData> _lastButton = null!;

            // Toolbar buttons
            private LightTextButton<IWorldSceneData> _deleteButton = null!;
            private LightTextButton<IWorldSceneData> _importButton = null!;
            private LightTextButton<IWorldSceneData> _backButton = null!;

            // Data and state
            private readonly List<ModSettings> _mods = [];
            private int _pageIndex;
            private int _selectedIndex = -1;
            private bool _dirtyRows = true;

            private float _slideProgress = 0f;
            private bool _slidingOut = false;
            private float _scaleFactor = 1f;

            // Reference resolution for scaling
            private const float REF_WIDTH = 800f;
            private const float REF_HEIGHT = 480f;

            #endregion

            #region Layout Constants (as percentages of 800x480 base resolution)

            // X positions as percentage of width
            private const float NAV_BUTTON_X_PCT = 220f / 800f;      // 0.275
            private const float PAGE_LABEL_X_PCT = 220f / 800f;      // 0.275
            private const float TITLE_X_PCT = 760f / 800f;           // 0.95
            private const float MOD_NAME_X_PCT = 250f / 800f;        // 0.3125
            private const float ENABLE_BUTTON_X_PCT = 750f / 800f;   // 0.9375
            private const float VERSION_X_PCT = 250f / 800f;         // 0.3125
            private const float AUTHOR_X_PCT = 750f / 800f;          // 0.9375
            private const float DELETE_X_PCT = 300f / 800f;          // 0.375
            private const float IMPORT_X_PCT = 500f / 800f;          // 0.625
            private const float BACK_X_PCT = 700f / 800f;            // 0.875
            private const float EMPTY_LABEL_X_PCT = 500f / 800f;     // 0.625

            #endregion

            private record FrameEventArgs(float SceneTime, float TimeElapsed) : IFrameEventArgs { }

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                ISurface surface = this.SceneData.SurfaceManager.EscapeUI;

                // Title
                string titleText = MenuLocalization.UIModsTitle ?? "Mods";
                this._title = new TextEntity<IWorldSceneData>(titleText)
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.105f),
                    Scale = 1f,
                    Color = col.White,
                    ShadowColor = new col(0.1f, 0.1f, 0.1f, 1f),
                    ShadowOffset = vec2.One * 2f,
                    Depth = 0.1f
                };
                vec2 titleSize = this._title.Font.MeasureString(titleText);
                this._title.Anchor = new vec2(titleSize.X, titleSize.Y * 0.5f);
                this.AddInstance(this._title);

                // Empty label
                this._emptyLabel = new TextEntity<IWorldSceneData>(MenuLocalization.UIModsEmpty ?? "No mods found")
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.50f),
                    Scale = 0.85f,
                    Color = col.Silver,
                    ShadowColor = new col(0.1f, 0.1f, 0.1f, 0.8f),
                    ShadowOffset = vec2.One * 1.5f,
                    Depth = 0.1f
                };
                this.AddInstance(this._emptyLabel);

                InitializeModEntries(surface);
                InitializeNavigationButtons(surface);
                InitializeToolbarButtons(surface);
                ReloadMods();

                // Hide empty label if mods were found
                bool showEmpty = this._mods.Count == 0;
                this._emptyLabel.Color = showEmpty ? col.Silver : col.Transparent;
                this._emptyLabel.Text = showEmpty ? (MenuLocalization.UIModsEmpty ?? "No mods found") : string.Empty;

                if (this._mods.Count > 0)
                    this._selectedIndex = 0;
            }

            private void InitializeModEntries(ISurface surface)
            {
                for (int i = 0; i < ItemsPerPage; i++)
                {
                    float nameYPercent = 0.21f + (i * 0.14f) + 0.035f;
                    float detailsYPercent = 0.21f + (i * 0.14f) + 0.105f;
                    int capturedIndex = i;

                    this._modNames[i] = new TextEntity<IWorldSceneData>("")
                    {
                        Surface = surface,
                        Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * nameYPercent),
                        Scale = 0.85f,
                        Color = col.White,
                        ShadowColor = new col(0.1f, 0.1f, 0.1f, 0.8f),
                        ShadowOffset = vec2.One * 1.5f,
                        Depth = 0.1f
                    };
                    this._modNames[i].Anchor = new vec2(0, 0);
                    this.AddInstance(this._modNames[i]);

                    this._enableButtons[i] = new LightTextButton<IWorldSceneData>(MenuLocalization.UIModsDisabled ?? "OFF")
                    {
                        Surface = surface,
                        Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * nameYPercent),
                        Scale = 0.65f
                    };
                    this._enableButtons[i].LeftClick += (_, _) => ToggleModEnabled(capturedIndex);
                    this.AddInstance(this._enableButtons[i]);

                    this._modVersions[i] = new TextEntity<IWorldSceneData>("")
                    {
                        Surface = surface,
                        Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * detailsYPercent),
                        Scale = 0.65f,
                        Color = col.Silver,
                        ShadowColor = new col(0.1f, 0.1f, 0.1f, 0.6f),
                        ShadowOffset = vec2.One * 1f,
                        Depth = 0.1f
                    };
                    this._modVersions[i].Anchor = new vec2(0, 0);
                    this.AddInstance(this._modVersions[i]);

                    this._modAuthors[i] = new TextEntity<IWorldSceneData>("")
                    {
                        Surface = surface,
                        Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * detailsYPercent),
                        Scale = 0.65f,
                        Color = col.Silver,
                        ShadowColor = new col(0.1f, 0.1f, 0.1f, 0.6f),
                        ShadowOffset = vec2.One * 1f,
                        Depth = 0.1f
                    };
                    this.AddInstance(this._modAuthors[i]);
                }
            }

            private void InitializeNavigationButtons(ISurface surface)
            {
                this._firstButton = new LightTextButton<IWorldSceneData>(MenuLocalization.UIWorldsFirstPage ?? "^^")
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.245f),
                    Scale = 0.65f
                };
                this._firstButton.LeftClick += (_, _) => SetPage(0);
                this.AddInstance(this._firstButton);

                this._prevButton = new LightTextButton<IWorldSceneData>(MenuLocalization.UIWorldsPrevPage ?? "^")
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.315f),
                    Scale = 0.65f
                };
                this._prevButton.LeftClick += (_, _) => ChangePage(-1);
                this.AddInstance(this._prevButton);

                this._currentPageLabel = new TextEntity<IWorldSceneData>("1")
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.42f),
                    Scale = 0.65f,
                    Color = col.White,
                    Depth = 0.1f
                };
                this.AddInstance(this._currentPageLabel);

                this._pageSeparator = new TextEntity<IWorldSceneData>(MenuLocalization.UIWorldsPageSeparator ?? "-")
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.49f),
                    Scale = 0.65f,
                    Color = col.Silver,
                    Depth = 0.1f
                };
                this.AddInstance(this._pageSeparator);

                this._totalPageLabel = new TextEntity<IWorldSceneData>("1")
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.56f),
                    Scale = 0.65f,
                    Color = col.Silver,
                    Depth = 0.1f
                };
                this.AddInstance(this._totalPageLabel);

                this._nextButton = new LightTextButton<IWorldSceneData>(MenuLocalization.UIWorldsNextPage ?? "v")
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.665f),
                    Scale = 0.65f
                };
                this._nextButton.LeftClick += (_, _) => ChangePage(1);
                this.AddInstance(this._nextButton);

                this._lastButton = new LightTextButton<IWorldSceneData>(MenuLocalization.UIWorldsLastPage ?? "vv")
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.735f),
                    Scale = 0.65f
                };
                this._lastButton.LeftClick += (_, _) =>
                {
                    int totalPages = Math.Max(1, (int)Math.Ceiling(this._mods.Count / (float)ItemsPerPage));
                    SetPage(totalPages - 1);
                };
                this.AddInstance(this._lastButton);
            }

            private void InitializeToolbarButtons(ISurface surface)
            {
                float toolbarY = SCREEN_HEIGHT * 0.885f;

                this._deleteButton = new LightTextButton<IWorldSceneData>(MenuLocalization.UIModsDelete ?? "Delete")
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, toolbarY),
                    Scale = 0.85f
                };
                this._deleteButton.LeftClick += (_, _) => DeleteSelectedMod();
                this.AddInstance(this._deleteButton);

                this._importButton = new LightTextButton<IWorldSceneData>(MenuLocalization.UIModsImport ?? "Import")
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, toolbarY),
                    Scale = 0.85f
                };
                this.AddInstance(this._importButton);

                this._backButton = new LightTextButton<IWorldSceneData>(MenuLocalization.UIBack ?? "Back")
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, toolbarY),
                    Scale = 0.85f
                };
                this._backButton.LeftClick += (_, args) => this.MoveBack(new FrameEventArgs(args.SceneTime, 0f));
                this.AddInstance(this._backButton);
            }

            private void ReloadMods()
            {
                this._mods.Clear();
                this._mods.AddRange(ModSettings.GetAllModSettings());
                int maxPageIndex = Math.Max(0, (int)Math.Ceiling(this._mods.Count / (float)ItemsPerPage) - 1);
                this._pageIndex = Math.Min(this._pageIndex, maxPageIndex);
                this._dirtyRows = true;
            }

            private void RefreshRows()
            {
                int startIndex = this._pageIndex * ItemsPerPage;
                for (int i = 0; i < ItemsPerPage; i++)
                {
                    int modIndex = startIndex + i;
                    if (modIndex < this._mods.Count)
                    {
                        ModSettings mod = this._mods[modIndex];
                        string name = string.IsNullOrWhiteSpace(mod.DisplayName) ? mod.DirectoryName : mod.DisplayName;
                        string version = string.IsNullOrWhiteSpace(mod.Version) ? (MenuLocalization.UIModsNoVersion ?? "-") : mod.Version;
                        string author = string.IsNullOrWhiteSpace(mod.Author) ? (MenuLocalization.UIModsNoAuthor ?? "-") : mod.Author;
                        string enableText = mod.Enabled ? (MenuLocalization.UIModsEnabled ?? "ON") : (MenuLocalization.UIModsDisabled ?? "OFF");

                        this._modNames[i].Text = name;
                        this._modVersions[i].Text = version;
                        this._modAuthors[i].Text = author;
                        this._enableButtons[i].Text = enableText;

                        vec2 nameSize = this._modNames[i].Font.MeasureString(name);
                        this._modNames[i].Anchor = new vec2(0, nameSize.Y * 0.5f);
                        vec2 versionSize = this._modVersions[i].Font.MeasureString(version);
                        this._modVersions[i].Anchor = new vec2(0, versionSize.Y * 0.5f);
                        vec2 authorSize = this._modAuthors[i].Font.MeasureString(author);
                        this._modAuthors[i].Anchor = new vec2(authorSize.X, authorSize.Y * 0.5f);

                        this._modNames[i].Color = col.White;
                        this._modVersions[i].Color = col.Silver;
                        this._modAuthors[i].Color = col.Silver;
                        this._enableButtons[i].InteractEnabled = true;
                    }
                    else
                    {
                        this._modNames[i].Text = "";
                        this._modVersions[i].Text = "";
                        this._modAuthors[i].Text = "";
                        this._enableButtons[i].Text = "";
                        this._enableButtons[i].InteractEnabled = false;
                    }
                }
            }

            private void ToggleModEnabled(int rowIndex)
            {
                int modIndex = this._pageIndex * ItemsPerPage + rowIndex;
                if (modIndex < 0 || modIndex >= this._mods.Count) return;

                this._selectedIndex = modIndex;
                ModSettings mod = this._mods[modIndex];
                mod.Enabled = !mod.Enabled;
                ModSettings.SaveModEnabled(mod.DirectoryName, mod.Enabled);
                this._dirtyRows = true;
            }

            private void DeleteSelectedMod()
            {
                if (this._selectedIndex < 0 || this._selectedIndex >= this._mods.Count) return;
                ModSettings mod = this._mods[this._selectedIndex];
                if (!ModSettings.DeleteMod(mod.DirectoryName)) return;
                int deletedIndex = this._selectedIndex;
                ReloadMods();
                if (this._mods.Count == 0) this._selectedIndex = -1;
                else if (deletedIndex >= this._mods.Count) this._selectedIndex = this._mods.Count - 1;
                else this._selectedIndex = deletedIndex;
            }

            private void ChangePage(int delta)
            {
                int totalPages = Math.Max(1, (int)Math.Ceiling(this._mods.Count / (float)ItemsPerPage));
                this._pageIndex += delta;
                if (this._pageIndex < 0) this._pageIndex = totalPages - 1;
                if (this._pageIndex >= totalPages) this._pageIndex = 0;
                this._dirtyRows = true;
            }

            private void SetPage(int index)
            {
                int totalPages = Math.Max(1, (int)Math.Ceiling(this._mods.Count / (float)ItemsPerPage));
                if (index < 0 || index >= totalPages || this._pageIndex == index) return;
                this._pageIndex = index;
                this._dirtyRows = true;
            }

            public override void Update(IFrameEventArgs args)
            {
                if (this._slidingOut)
                {
                    float step = args.TimeElapsed * 0.25f; // Faster during slide-out
                    this._slideProgress = Lerp(this._slideProgress, 0f, step);
                    UpdateSlidePositions();
                    UpdateModEntryPositionsDirect(); // Direct positioning during slide-out
                    if (this._slideProgress < 0.01f)
                        this.InstanceDestroy(args);
                    return;
                }

                if (this._dirtyRows)
                {
                    this._dirtyRows = false;
                    RefreshRows();
                }

                int totalPages = Math.Max(1, (int)Math.Ceiling(this._mods.Count / (float)ItemsPerPage));
                this._currentPageLabel.Text = (this._pageIndex + 1).ToString();
                this._totalPageLabel.Text = totalPages.ToString();

                bool showEmpty = this._mods.Count == 0;
                this._emptyLabel.Color = showEmpty ? col.Silver : col.Transparent;
                this._emptyLabel.Text = showEmpty ? (MenuLocalization.UIModsEmpty ?? "No mods found") : string.Empty;

                float step2 = args.TimeElapsed * 0.15f;
                this._slideProgress = Lerp(this._slideProgress, 1f, step2);

                HandleKeyboardInput(args);
                UpdateSlidePositions();
                UpdateModEntryPositions(step2);
            }

            private void HandleKeyboardInput(IFrameEventArgs args)
            {
                if (this._mods.Count > 0)
                {
                    if (GameStates.KeyInput.OnPress(Keys.Up))
                    {
                        int newIndex = this._selectedIndex - 1;
                        if (newIndex < 0) newIndex = this._mods.Count - 1;
                        this._selectedIndex = newIndex;
                        int targetPage = newIndex / ItemsPerPage;
                        if (this._pageIndex != targetPage) { this._pageIndex = targetPage; this._dirtyRows = true; }
                    }
                    else if (GameStates.KeyInput.OnPress(Keys.Down))
                    {
                        int newIndex = this._selectedIndex + 1;
                        if (newIndex >= this._mods.Count) newIndex = 0;
                        this._selectedIndex = newIndex;
                        int targetPage = newIndex / ItemsPerPage;
                        if (this._pageIndex != targetPage) { this._pageIndex = targetPage; this._dirtyRows = true; }
                    }
                    else if (GameStates.KeyInput.OnPress(Keys.Enter) && this._selectedIndex >= 0)
                    {
                        int rowIndex = this._selectedIndex - (this._pageIndex * ItemsPerPage);
                        if (rowIndex >= 0 && rowIndex < ItemsPerPage) ToggleModEnabled(rowIndex);
                    }
                    else if (GameStates.KeyInput.OnPress(Keys.Delete) && this._selectedIndex >= 0)
                    {
                        DeleteSelectedMod();
                    }
                }
                if (GameStates.KeyInput.OnPress(Keys.Escape)) this.MoveBack(args);
            }

            private void UpdateSlidePositions()
            {
                ISurface surf = this.SceneData.SurfaceManager.EscapeUI;
                vec2 resolution = surf.XY(1f, 1f);
                // Use larger offset during slide-out to ensure elements go fully off screen
                float offsetMultiplier = this._slidingOut ? 0.75f : 0.375f;
                float offsetX = (1f - this._slideProgress) * resolution.X * offsetMultiplier;

                // Calculate scale factor based on resolution
                this._scaleFactor = MathF.Min(resolution.X / REF_WIDTH, resolution.Y / REF_HEIGHT);

                // Apply scale to title
                this._title.Scale = 1f * this._scaleFactor;
                // Update anchor for title (anchor is in unscaled coordinates)
                vec2 titleSize = this._title.Font.MeasureString(this._title.Text ?? string.Empty);
                this._title.Anchor = new vec2(titleSize.X, titleSize.Y * 0.5f);
                this._title.Centre = new vec2(resolution.X * TITLE_X_PCT + offsetX, resolution.Y * 0.105f);

                // Apply scale to empty label
                this._emptyLabel.Scale = 0.85f * this._scaleFactor;
                this._emptyLabel.Centre = new vec2(resolution.X * EMPTY_LABEL_X_PCT + offsetX, resolution.Y * 0.50f);

                // Apply scale to navigation buttons
                this._firstButton.Scale = 0.65f * this._scaleFactor;
                this._firstButton.Centre = new vec2(resolution.X * NAV_BUTTON_X_PCT + offsetX, resolution.Y * 0.245f);
                this._prevButton.Scale = 0.65f * this._scaleFactor;
                this._prevButton.Centre = new vec2(resolution.X * NAV_BUTTON_X_PCT + offsetX, resolution.Y * 0.315f);
                this._currentPageLabel.Scale = 0.65f * this._scaleFactor;
                this._currentPageLabel.Centre = new vec2(resolution.X * PAGE_LABEL_X_PCT + offsetX, resolution.Y * 0.42f);
                this._pageSeparator.Scale = 0.65f * this._scaleFactor;
                this._pageSeparator.Centre = new vec2(resolution.X * PAGE_LABEL_X_PCT + offsetX, resolution.Y * 0.49f);
                this._totalPageLabel.Scale = 0.65f * this._scaleFactor;
                this._totalPageLabel.Centre = new vec2(resolution.X * PAGE_LABEL_X_PCT + offsetX, resolution.Y * 0.56f);
                this._nextButton.Scale = 0.65f * this._scaleFactor;
                this._nextButton.Centre = new vec2(resolution.X * NAV_BUTTON_X_PCT + offsetX, resolution.Y * 0.665f);
                this._lastButton.Scale = 0.65f * this._scaleFactor;
                this._lastButton.Centre = new vec2(resolution.X * NAV_BUTTON_X_PCT + offsetX, resolution.Y * 0.735f);

                // Apply scale to toolbar buttons
                float toolbarY = resolution.Y * 0.885f;
                this._deleteButton.Scale = 0.85f * this._scaleFactor;
                this._deleteButton.Centre = new vec2(resolution.X * DELETE_X_PCT + offsetX, toolbarY);
                this._importButton.Scale = 0.85f * this._scaleFactor;
                this._importButton.Centre = new vec2(resolution.X * IMPORT_X_PCT + offsetX, toolbarY);
                this._backButton.Scale = 0.85f * this._scaleFactor;
                this._backButton.Centre = new vec2(resolution.X * BACK_X_PCT + offsetX, toolbarY);
            }

            private void UpdateModEntryPositions(float step)
            {
                ISurface surf = this.SceneData.SurfaceManager.EscapeUI;
                vec2 resolution = surf.XY(1f, 1f);
                float offsetX = (1f - this._slideProgress) * resolution.X * 0.375f;

                for (int i = 0; i < ItemsPerPage; i++)
                {
                    float nameYPercent = 0.21f + (i * 0.14f) + 0.035f;
                    float detailsYPercent = 0.21f + (i * 0.14f) + 0.105f;
                    float staggerName = MathF.Max(0, this._slideProgress - (i * 2) * 0.05f);
                    float staggerDetails = MathF.Max(0, this._slideProgress - (i * 2 + 1) * 0.05f);

                    int modIndex = this._pageIndex * ItemsPerPage + i;
                    bool isSelected = modIndex == this._selectedIndex && modIndex < this._mods.Count;

                    // Apply scale factor to mod names
                    this._modNames[i].Color = isSelected ? col.Gold : col.White;
                    this._modNames[i].Scale = (isSelected ? 1.0f : 0.85f) * this._scaleFactor;

                    // Apply scale factor to enable buttons
                    this._enableButtons[i].Scale = 0.65f * this._scaleFactor;

                    // Apply scale factor to version and author
                    this._modVersions[i].Color = isSelected ? col.Gold : col.Silver;
                    this._modVersions[i].Scale = 0.65f * this._scaleFactor;
                    this._modAuthors[i].Color = isSelected ? col.Gold : col.Silver;
                    this._modAuthors[i].Scale = 0.65f * this._scaleFactor;

                    this._modNames[i].Centre = vec2.Lerp(
                        this._modNames[i].Centre,
                        new vec2(resolution.X * MOD_NAME_X_PCT + offsetX, resolution.Y * nameYPercent),
                        step * (0.5f + staggerName));

                    this._enableButtons[i].Centre = vec2.Lerp(
                        this._enableButtons[i].Centre,
                        new vec2(resolution.X * ENABLE_BUTTON_X_PCT + offsetX, resolution.Y * nameYPercent),
                        step * (0.5f + staggerName));

                    this._modVersions[i].Centre = vec2.Lerp(
                        this._modVersions[i].Centre,
                        new vec2(resolution.X * VERSION_X_PCT + offsetX, resolution.Y * detailsYPercent),
                        step * (0.5f + staggerDetails));

                    this._modAuthors[i].Centre = vec2.Lerp(
                        this._modAuthors[i].Centre,
                        new vec2(resolution.X * AUTHOR_X_PCT + offsetX, resolution.Y * detailsYPercent),
                        step * (0.5f + staggerDetails));
                }
            }

            /// <summary>
            /// Direct positioning for slide-out animation (no Lerp, immediate positioning).
            /// </summary>
            private void UpdateModEntryPositionsDirect()
            {
                ISurface surf = this.SceneData.SurfaceManager.EscapeUI;
                vec2 resolution = surf.XY(1f, 1f);
                float offsetX = (1f - this._slideProgress) * resolution.X * 0.75f; // Slide fully off screen

                for (int i = 0; i < ItemsPerPage; i++)
                {
                    float nameYPercent = 0.21f + (i * 0.14f) + 0.035f;
                    float detailsYPercent = 0.21f + (i * 0.14f) + 0.105f;

                    this._modNames[i].Centre = new vec2(resolution.X * MOD_NAME_X_PCT + offsetX, resolution.Y * nameYPercent);
                    this._enableButtons[i].Centre = new vec2(resolution.X * ENABLE_BUTTON_X_PCT + offsetX, resolution.Y * nameYPercent);
                    this._modVersions[i].Centre = new vec2(resolution.X * VERSION_X_PCT + offsetX, resolution.Y * detailsYPercent);
                    this._modAuthors[i].Centre = new vec2(resolution.X * AUTHOR_X_PCT + offsetX, resolution.Y * detailsYPercent);
                }
            }

            public override void Activate(IEscapePageActivateArgs args)
            {
                // Reload mods to pick up any changes
                ReloadMods();

                // Update empty label visibility
                bool showEmpty = this._mods.Count == 0;
                this._emptyLabel.Color = showEmpty ? col.Silver : col.Transparent;
                this._emptyLabel.Text = showEmpty ? (MenuLocalization.UIModsEmpty ?? "No mods found") : string.Empty;

                // Reset selection if mods changed
                if (this._mods.Count > 0 && this._selectedIndex < 0)
                    this._selectedIndex = 0;
                else if (this._selectedIndex >= this._mods.Count)
                    this._selectedIndex = this._mods.Count > 0 ? this._mods.Count - 1 : -1;
            }

            public override void MoveBack(IFrameEventArgs args)
            {
                this._slidingOut = true;
            }
        }
    }
}
