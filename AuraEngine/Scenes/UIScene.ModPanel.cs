using System;
using System.Collections.Generic;
using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Framework.SimpleControls;
using AuraEngine.Profile;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace AuraEngine.Scenes;

public sealed partial class UIScene
{
    /// <summary>
    /// Mod panel that slides in from the right of the UIScene.
    /// Takes up right 75% of the screen width with mirror on the left 25%.
    /// Layout mirrors SelectWorldPanel but on the opposite side.
    /// </summary>
    private class ModPanel : GameObject<UISceneData>
    {
        private const float SCREEN_WIDTH = 800f;
        private const float SCREEN_HEIGHT = 480f;
        private const float RIGHT_AREA_START = 200f; // 25% of 800 - where right panel starts
        private const float RIGHT_AREA_WIDTH = 600f; // 75% of 800
        private const int ItemsPerPage = 4;

        private BackgroundOverlay _backgroundOverlay = null!;

        private TextEntity<UISceneData> _title = null!;
        private TextEntity<UISceneData> _emptyLabel = null!;

        // Mod entry arrays (4 items per page, 2 rows each)
        private readonly TextEntity<UISceneData>[] _modNames = new TextEntity<UISceneData>[ItemsPerPage];
        private readonly LightTextButton<UISceneData>[] _enableButtons = new LightTextButton<UISceneData>[ItemsPerPage];
        private readonly TextEntity<UISceneData>[] _modVersions = new TextEntity<UISceneData>[ItemsPerPage];
        private readonly TextEntity<UISceneData>[] _modAuthors = new TextEntity<UISceneData>[ItemsPerPage];

        // Navigation elements (left 5% column of right panel)
        private LightTextButton<UISceneData> _firstButton = null!;
        private LightTextButton<UISceneData> _prevButton = null!;
        private TextEntity<UISceneData> _currentPageLabel = null!;
        private TextEntity<UISceneData> _pageSeparator = null!;
        private TextEntity<UISceneData> _totalPageLabel = null!;
        private LightTextButton<UISceneData> _nextButton = null!;
        private LightTextButton<UISceneData> _lastButton = null!;

        // Toolbar buttons
        private LightTextButton<UISceneData> _deleteButton = null!;
        private LightTextButton<UISceneData> _importButton = null!;
        private LightTextButton<UISceneData> _backButton = null!;

        // Data and state
        private readonly List<ModSettings> _mods = [];
        private int _pageIndex;
        private int _selectedIndex = -1;
        private bool _dirtyRows = true;

        /// <summary>
        /// Set to true to mark this panel for destruction on next update.
        /// </summary>
        public bool MarkedForDestruction { get; set; } = false;

        /// <summary>
        /// Fired when the Delete button is clicked.
        /// </summary>
        public event GameEventHandler<IGameEventArgs>? DeleteClicked;

        /// <summary>
        /// Fired when the Import button is clicked.
        /// </summary>
        public event GameEventHandler<IGameEventArgs>? ImportClicked;

        /// <summary>
        /// Fired when the Back button is clicked.
        /// </summary>
        public event GameEventHandler<IGameEventArgs>? BackClicked;

        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);

            ISurface surface = this.SceneData.SurfaceManager.Default;

            // Create background overlay that draws the gradient
            this._backgroundOverlay = new BackgroundOverlay
            {
                Surface = surface
            };
            this.AddInstance(this._backgroundOverlay);

            // Title at 10.5% height (center of 21% area), right aligned
            string titleText = MenuLocalization.UIModsTitle ?? "Mods";
            this._title = new TextEntity<UISceneData>(titleText)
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

            // Empty label shown when no mods exist
            this._emptyLabel = new TextEntity<UISceneData>(MenuLocalization.UIModsEmpty ?? "No mods found")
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

            // Create mod entry rows (4 items, 2 rows each = 14% height per item)
            // Row heights: 21% title, 4 items × 14% each = 56%, rest for toolbar
            for (int i = 0; i < ItemsPerPage; i++)
            {
                // Name row (first row of each item): 21% + i*14% + 3.5%
                float nameYPercent = 0.21f + (i * 0.14f) + 0.035f;
                // Details row (second row of each item): 21% + i*14% + 10.5%
                float detailsYPercent = 0.21f + (i * 0.14f) + 0.105f;

                // Mod name - right aligned (mirrored from world select's left align)
                this._modNames[i] = new TextEntity<UISceneData>("")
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

                // Enable/disable toggle button - left aligned (on same row as name)
                string enableText = MenuLocalization.UIModsDisabled ?? "OFF";
                this._enableButtons[i] = new LightTextButton<UISceneData>(enableText)
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * nameYPercent),
                    Scale = 0.65f
                };
                int capturedIndex = i;
                this._enableButtons[i].LeftClick += (_, _) => ToggleModEnabled(capturedIndex);
                this.AddInstance(this._enableButtons[i]);

                // Version - right aligned
                this._modVersions[i] = new TextEntity<UISceneData>("")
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

                // Author - left aligned (on same row as version, opposite side)
                this._modAuthors[i] = new TextEntity<UISceneData>("")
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

            // Create navigation buttons in the left 5% column of right panel (200-240px, center at 220)
            this._firstButton = new LightTextButton<UISceneData>(MenuLocalization.UIWorldsFirstPage ?? "^^")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.245f),
                Scale = 0.65f
            };
            this._firstButton.LeftClick += (_, _) => SetPage(0);
            this.AddInstance(this._firstButton);

            this._prevButton = new LightTextButton<UISceneData>(MenuLocalization.UIWorldsPrevPage ?? "^")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.315f),
                Scale = 0.65f
            };
            this._prevButton.LeftClick += (_, _) => ChangePage(-1);
            this.AddInstance(this._prevButton);

            this._currentPageLabel = new TextEntity<UISceneData>("1")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.42f),
                Scale = 0.65f,
                Color = col.White,
                Depth = 0.1f
            };
            this.AddInstance(this._currentPageLabel);

            this._pageSeparator = new TextEntity<UISceneData>(MenuLocalization.UIWorldsPageSeparator ?? "-")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.49f),
                Scale = 0.65f,
                Color = col.Silver,
                Depth = 0.1f
            };
            this.AddInstance(this._pageSeparator);

            this._totalPageLabel = new TextEntity<UISceneData>("1")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.56f),
                Scale = 0.65f,
                Color = col.Silver,
                Depth = 0.1f
            };
            this.AddInstance(this._totalPageLabel);

            this._nextButton = new LightTextButton<UISceneData>(MenuLocalization.UIWorldsNextPage ?? "v")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.665f),
                Scale = 0.65f
            };
            this._nextButton.LeftClick += (_, _) => ChangePage(1);
            this.AddInstance(this._nextButton);

            this._lastButton = new LightTextButton<UISceneData>(MenuLocalization.UIWorldsLastPage ?? "vv")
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

            // Toolbar buttons at 88.5% height
            float toolbarY = SCREEN_HEIGHT * 0.885f;

            // Delete button (left third of right 75% area)
            this._deleteButton = new LightTextButton<UISceneData>(MenuLocalization.UIModsDelete ?? "Delete")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, toolbarY),
                Scale = 0.85f
            };
            this._deleteButton.LeftClick += (sender, args) => DeleteClicked?.Invoke(this, args);
            this.AddInstance(this._deleteButton);

            // Import button (middle third of right 75% area)
            this._importButton = new LightTextButton<UISceneData>(MenuLocalization.UIModsImport ?? "Import")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, toolbarY),
                Scale = 0.85f
            };
            this._importButton.LeftClick += (sender, args) => ImportClicked?.Invoke(this, args);
            this.AddInstance(this._importButton);

            // Back button (right third of right 75% area)
            this._backButton = new LightTextButton<UISceneData>(MenuLocalization.UIBack ?? "Back")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, toolbarY),
                Scale = 0.85f
            };
            this._backButton.LeftClick += (sender, args) => BackClicked?.Invoke(this, args);
            this.AddInstance(this._backButton);

            // Load mods
            ReloadMods();

            // Auto-select first mod if any exist
            if (this._mods.Count > 0)
            {
                this._selectedIndex = 0;
            }

            // Set initial visibility of empty label
            bool showEmpty = this._mods.Count == 0;
            this._emptyLabel.Color = showEmpty ? col.Silver : col.Transparent;
            this._emptyLabel.ShadowColor = showEmpty ? new col(0.1f, 0.1f, 0.1f, 0.8f) : col.Transparent;
        }

        // Target positions for slide-in animation (from right side)
        // Right 75% area is from x=200 to x=800
        // Layout: left 5% (200-240) for navigation, right 70% (240-800) for content
        private const float NAV_BUTTON_X = 220f;
        private const float PAGE_LABEL_X = 220f;
        // Title at 5% margin from right edge = 800 - 40 = 760
        private const float TITLE_X = 760f;
        // Content area: 250 (left edge) to 750 (right edge)
        private const float MOD_NAME_X = 250f;      // Left-aligned mod names
        private const float ENABLE_BUTTON_X = 750f; // Right-aligned enable button
        private const float VERSION_X = 250f;       // Left-aligned version
        private const float AUTHOR_X = 750f;        // Right-aligned author
        // Toolbar buttons spread across right 75% (200 to 800)
        private const float DELETE_X = 300f;
        private const float IMPORT_X = 500f;
        private const float BACK_X = 700f;

        private float _slideProgress = 0f;

        public override void Update(IFrameEventArgs args)
        {
            if (this.MarkedForDestruction)
            {
                this.InstanceDestroy(args);
                return;
            }

            if (this._dirtyRows)
            {
                this._dirtyRows = false;
                RefreshRows();
            }

            // Update page indicators
            int totalPages = Math.Max(1, (int)Math.Ceiling(this._mods.Count / (float)ItemsPerPage));
            this._currentPageLabel.Text = (this._pageIndex + 1).ToString();
            this._totalPageLabel.Text = totalPages.ToString();

            // Hide empty label when mods exist
            bool showEmpty = this._mods.Count == 0;
            this._emptyLabel.Color = showEmpty ? col.Silver : col.Transparent;
            this._emptyLabel.ShadowColor = showEmpty ? new col(0.1f, 0.1f, 0.1f, 0.8f) : col.Transparent;

            float step = args.TimeElapsed * 0.15f;
            this._slideProgress = Lerp(this._slideProgress, 1f, step);

            // Animate title sliding in
            this._title.Centre = vec2.Lerp(
                this._title.Centre,
                new vec2(TITLE_X, SCREEN_HEIGHT * 0.105f),
                step
            );

            // Animate empty label
            this._emptyLabel.Centre = vec2.Lerp(
                this._emptyLabel.Centre,
                new vec2(500, SCREEN_HEIGHT * 0.50f),
                step
            );

            // Animate navigation buttons
            float stagger1 = MathF.Max(0, this._slideProgress - 0.05f);
            this._firstButton.Centre = vec2.Lerp(this._firstButton.Centre, new vec2(NAV_BUTTON_X, SCREEN_HEIGHT * 0.245f), step * (0.5f + stagger1));

            float stagger2 = MathF.Max(0, this._slideProgress - 0.10f);
            this._prevButton.Centre = vec2.Lerp(this._prevButton.Centre, new vec2(NAV_BUTTON_X, SCREEN_HEIGHT * 0.315f), step * (0.5f + stagger2));

            float stagger3 = MathF.Max(0, this._slideProgress - 0.15f);
            this._currentPageLabel.Centre = vec2.Lerp(this._currentPageLabel.Centre, new vec2(PAGE_LABEL_X, SCREEN_HEIGHT * 0.42f), step * (0.5f + stagger3));

            float stagger3b = MathF.Max(0, this._slideProgress - 0.175f);
            this._pageSeparator.Centre = vec2.Lerp(this._pageSeparator.Centre, new vec2(PAGE_LABEL_X, SCREEN_HEIGHT * 0.49f), step * (0.5f + stagger3b));

            float stagger4 = MathF.Max(0, this._slideProgress - 0.20f);
            this._totalPageLabel.Centre = vec2.Lerp(this._totalPageLabel.Centre, new vec2(PAGE_LABEL_X, SCREEN_HEIGHT * 0.56f), step * (0.5f + stagger4));

            float stagger5 = MathF.Max(0, this._slideProgress - 0.25f);
            this._nextButton.Centre = vec2.Lerp(this._nextButton.Centre, new vec2(NAV_BUTTON_X, SCREEN_HEIGHT * 0.665f), step * (0.5f + stagger5));

            float stagger6 = MathF.Max(0, this._slideProgress - 0.30f);
            this._lastButton.Centre = vec2.Lerp(this._lastButton.Centre, new vec2(NAV_BUTTON_X, SCREEN_HEIGHT * 0.735f), step * (0.5f + stagger6));

            // Animate background alpha
            this._backgroundOverlay.OverlayAlpha = Lerp(this._backgroundOverlay.OverlayAlpha, 0.85f, step);

            // Animate mod entries with staggered effect
            for (int i = 0; i < ItemsPerPage; i++)
            {
                float nameYPercent = 0.21f + (i * 0.14f) + 0.035f;
                float detailsYPercent = 0.21f + (i * 0.14f) + 0.105f;

                float staggerName = MathF.Max(0, this._slideProgress - (i * 2) * 0.05f);
                float staggerDetails = MathF.Max(0, this._slideProgress - (i * 2 + 1) * 0.05f);

                int modIndex = this._pageIndex * ItemsPerPage + i;
                bool isSelected = modIndex == this._selectedIndex && modIndex < this._mods.Count;

                // Update selection highlight
                this._modNames[i].Color = isSelected ? col.Gold : col.White;
                this._modNames[i].Scale = isSelected ? 1.0f : 0.85f;
                this._modVersions[i].Color = isSelected ? col.Gold : col.Silver;
                this._modAuthors[i].Color = isSelected ? col.Gold : col.Silver;

                // Animate positions
                this._modNames[i].Centre = vec2.Lerp(
                    this._modNames[i].Centre,
                    new vec2(MOD_NAME_X, SCREEN_HEIGHT * nameYPercent),
                    step * (0.5f + staggerName)
                );

                this._enableButtons[i].Centre = vec2.Lerp(
                    this._enableButtons[i].Centre,
                    new vec2(ENABLE_BUTTON_X, SCREEN_HEIGHT * nameYPercent),
                    step * (0.5f + staggerName)
                );

                this._modVersions[i].Centre = vec2.Lerp(
                    this._modVersions[i].Centre,
                    new vec2(VERSION_X, SCREEN_HEIGHT * detailsYPercent),
                    step * (0.5f + staggerDetails)
                );

                this._modAuthors[i].Centre = vec2.Lerp(
                    this._modAuthors[i].Centre,
                    new vec2(AUTHOR_X, SCREEN_HEIGHT * detailsYPercent),
                    step * (0.5f + staggerDetails)
                );
            }

            // Animate toolbar buttons
            float toolbarY = SCREEN_HEIGHT * 0.885f;
            this._deleteButton.Centre = vec2.Lerp(this._deleteButton.Centre, new vec2(DELETE_X, toolbarY), step);
            this._importButton.Centre = vec2.Lerp(this._importButton.Centre, new vec2(IMPORT_X, toolbarY), step);
            this._backButton.Centre = vec2.Lerp(this._backButton.Centre, new vec2(BACK_X, toolbarY), step);

            // Handle mod selection via click on mod entry areas
            vec2 mouseLoc = this.SceneData.SurfaceManager.Default.GetMouseXY();
            for (int i = 0; i < ItemsPerPage; i++)
            {
                int modIndex = this._pageIndex * ItemsPerPage + i;
                if (modIndex >= this._mods.Count) continue;

                // Check if mouse is in the mod entry area (content area, not navigation)
                float nameY = this._modNames[i].Centre.Y;
                float detailsY = this._modVersions[i].Centre.Y;
                float minY = nameY - 20f;
                float maxY = detailsY + 20f;
                float minX = 240f;   // After navigation column
                float maxX = 720f;   // Before enable button area

                if (mouseLoc.X >= minX && mouseLoc.X <= maxX &&
                    mouseLoc.Y >= minY && mouseLoc.Y <= maxY &&
                    MouseSystem.IsLeftClick())
                {
                    SelectMod(modIndex);
                    break;
                }
            }

            // Keyboard navigation
            if (this._mods.Count > 0)
            {
                // Up arrow: select previous mod
                if (GameStates.KeyInput.OnPress(Keys.Up))
                {
                    int newIndex = this._selectedIndex - 1;
                    if (newIndex < 0) newIndex = this._mods.Count - 1;
                    SelectModAndNavigate(newIndex);
                }
                // Down arrow: select next mod
                else if (GameStates.KeyInput.OnPress(Keys.Down))
                {
                    int newIndex = this._selectedIndex + 1;
                    if (newIndex >= this._mods.Count) newIndex = 0;
                    SelectModAndNavigate(newIndex);
                }
                // Enter: toggle enable state
                else if (GameStates.KeyInput.OnPress(Keys.Enter) && this._selectedIndex >= 0)
                {
                    ToggleSelectedModEnabled();
                }
                // Delete: delete selected mod
                else if (GameStates.KeyInput.OnPress(Keys.Delete) && this._selectedIndex >= 0)
                {
                    DeleteClicked?.Invoke(this, IGameEventArgs.Empty);
                }
            }

            // Space: import mod
            if (GameStates.KeyInput.OnPress(Keys.Space))
            {
                ImportClicked?.Invoke(this, args);
            }

            // Escape: back to UIScene
            if (GameStates.KeyInput.OnPress(Keys.Escape))
            {
                BackClicked?.Invoke(this, args);
            }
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
                    string name = string.IsNullOrWhiteSpace(mod.DisplayName)
                        ? mod.DirectoryName
                        : mod.DisplayName;
                    string version = string.IsNullOrWhiteSpace(mod.Version)
                        ? (MenuLocalization.UIModsNoVersion ?? "-")
                        : mod.Version;
                    string author = string.IsNullOrWhiteSpace(mod.Author)
                        ? (MenuLocalization.UIModsNoAuthor ?? "-")
                        : mod.Author;
                    string enableText = mod.Enabled
                        ? (MenuLocalization.UIModsEnabled ?? "ON")
                        : (MenuLocalization.UIModsDisabled ?? "OFF");

                    this._modNames[i].Text = name;
                    this._modVersions[i].Text = version;
                    this._modAuthors[i].Text = author;
                    this._enableButtons[i].Text = enableText;

                    // Update anchors for proper alignment
                    // Name: left-aligned
                    vec2 nameSize = this._modNames[i].Font.MeasureString(name);
                    this._modNames[i].Anchor = new vec2(0, nameSize.Y * 0.5f);

                    // Version: left-aligned
                    vec2 versionSize = this._modVersions[i].Font.MeasureString(version);
                    this._modVersions[i].Anchor = new vec2(0, versionSize.Y * 0.5f);

                    // Author: right-aligned
                    vec2 authorSize = this._modAuthors[i].Font.MeasureString(author);
                    this._modAuthors[i].Anchor = new vec2(authorSize.X, authorSize.Y * 0.5f);

                    // Show elements
                    this._modNames[i].Color = col.White;
                    this._modVersions[i].Color = col.Silver;
                    this._modAuthors[i].Color = col.Silver;
                    this._enableButtons[i].InteractEnabled = true;
                }
                else
                {
                    // Empty row
                    this._modNames[i].Text = "";
                    this._modVersions[i].Text = "";
                    this._modAuthors[i].Text = "";
                    this._enableButtons[i].Text = "";
                    this._enableButtons[i].InteractEnabled = false;
                }
            }
        }

        private void SelectMod(int modIndex)
        {
            if (modIndex < 0 || modIndex >= this._mods.Count) return;
            this._selectedIndex = modIndex;
            Sounds.UIMenuTextClick.Play();
        }

        private void SelectModAndNavigate(int modIndex)
        {
            if (modIndex < 0 || modIndex >= this._mods.Count) return;

            this._selectedIndex = modIndex;
            Sounds.UIMenuTextClick.Play();

            // Navigate to the page containing this mod
            int targetPage = modIndex / ItemsPerPage;
            if (this._pageIndex != targetPage)
            {
                this._pageIndex = targetPage;
                this._dirtyRows = true;
            }
        }

        private void ToggleModEnabled(int rowIndex)
        {
            int modIndex = this._pageIndex * ItemsPerPage + rowIndex;
            if (modIndex < 0 || modIndex >= this._mods.Count) return;

            // Select the mod
            this._selectedIndex = modIndex;

            // Toggle enabled state
            ModSettings mod = this._mods[modIndex];
            mod.Enabled = !mod.Enabled;

            // Save the change (TODO: implement persistence)
            ModSettings.SaveModEnabled(mod.DirectoryName, mod.Enabled);

            // Refresh display
            this._dirtyRows = true;
            Sounds.UIMenuTextClick.Play();
        }

        private void ToggleSelectedModEnabled()
        {
            if (this._selectedIndex < 0 || this._selectedIndex >= this._mods.Count) return;

            int rowIndex = this._selectedIndex - (this._pageIndex * ItemsPerPage);
            if (rowIndex >= 0 && rowIndex < ItemsPerPage)
            {
                ToggleModEnabled(rowIndex);
            }
        }

        /// <summary>
        /// Gets the currently selected mod, or null if none selected.
        /// </summary>
        public ModSettings? GetSelectedMod()
        {
            if (this._selectedIndex < 0 || this._selectedIndex >= this._mods.Count)
                return null;
            return this._mods[this._selectedIndex];
        }

        /// <summary>
        /// Deletes the currently selected mod and refreshes the list.
        /// </summary>
        public void DeleteSelectedMod()
        {
            if (this._selectedIndex < 0 || this._selectedIndex >= this._mods.Count) return;

            int deletedIndex = this._selectedIndex;
            ModSettings mod = this._mods[this._selectedIndex];

            // Delete the mod (TODO: implement actual deletion)
            if (!ModSettings.DeleteMod(mod.DirectoryName)) return;

            // Reload mods
            ReloadMods();

            // Auto-select the next mod after deletion
            if (this._mods.Count == 0)
            {
                this._selectedIndex = -1;
            }
            else if (deletedIndex >= this._mods.Count)
            {
                this._selectedIndex = this._mods.Count - 1;
            }
            else
            {
                this._selectedIndex = deletedIndex;
            }

            // Navigate to page containing selected mod
            if (this._selectedIndex >= 0)
            {
                int targetPage = this._selectedIndex / ItemsPerPage;
                if (this._pageIndex != targetPage)
                {
                    this._pageIndex = targetPage;
                    this._dirtyRows = true;
                }
            }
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
            if (index < 0 || index >= totalPages) return;
            if (this._pageIndex == index) return;
            this._pageIndex = index;
            this._dirtyRows = true;
        }

        /// <summary>
        /// Background overlay that draws a gradient semi-transparent black tint on the right 75% of the screen.
        /// </summary>
        private class BackgroundOverlay : GameEntity<UISceneData>
        {
            public float OverlayAlpha { get; set; } = 0f;

            public override void Update(IFrameEventArgs args)
            {
            }

            public override void Draw(IFrameEventArgs args)
            {
                AuraSpriteBatch spb = GameStates.Global.SpriteBatch;

                int startX = (int)RIGHT_AREA_START;
                int totalWidth = (int)RIGHT_AREA_WIDTH;
                int gradientSteps = 120;

                for (int i = 0; i < gradientSteps; i++)
                {
                    int localX = totalWidth * i / gradientSteps;
                    int nextLocalX = totalWidth * (i + 1) / gradientSteps;
                    int width = nextLocalX - localX;
                    int x = startX + localX;

                    // t goes from 0 (at left edge of right area) to 1 (at right edge)
                    float t = (float)i / gradientSteps;
                    // Fade alpha from less on left to full on right
                    float alpha = this.OverlayAlpha * (0.3f + t * 0.7f);
                    col color = new col(0f, 0f, 0f, alpha);

                    rect area = new rect(x, 0, width, SCREEN_HEIGHT);
                    spb.Draw(Textures.PixUnit, area, null, color, 0f, vec2.Zero, vec2.One,
                        SpriteEffects.None, 0.02f);
                }
            }
        }
    }
}
