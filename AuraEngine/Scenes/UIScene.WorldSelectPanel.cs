using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Audio;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Framework.SimpleControls;
using AuraEngine.Profile;
using AuraEngine.Sandbox;
using AuraEngine.Scenes.Worlds;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace AuraEngine.Scenes;

public sealed partial class UIScene
{
    /// <summary>
    /// World selection panel that slides in from the left of the UIScene.
    /// Takes up 75% of the screen width with mirror on the right 25%.
    /// </summary>
    private class WorldSelectPanel : GameObject<UISceneData>
    {
        private const float LEFT_AREA_WIDTH = 600f; // 75% of 800
        private const float SCREEN_HEIGHT = 480f;
        private const int ItemsPerPage = 4;

        private BackgroundOverlay _backgroundOverlay = null!;

        private TextEntity<UISceneData> _title = null!;
        private TextEntity<UISceneData> _emptyLabel = null!;
        private TextEntity<UISceneData> _currentPageLabel = null!;
        private TextEntity<UISceneData> _pageSeparator = null!;
        private TextEntity<UISceneData> _totalPageLabel = null!;

        private LightTextButton<UISceneData> _backButton = null!;
        private LightTextButton<UISceneData> _loadButton = null!;
        private LightTextButton<UISceneData> _deleteButton = null!;

        private LightTextButton<UISceneData> _firstButton = null!;
        private LightTextButton<UISceneData> _prevButton = null!;
        private LightTextButton<UISceneData> _nextButton = null!;
        private LightTextButton<UISceneData> _lastButton = null!;

        private readonly TextEntity<UISceneData>[] _worldNames = new TextEntity<UISceneData>[ItemsPerPage];
        private readonly TextEntity<UISceneData>[] _worldTimes = new TextEntity<UISceneData>[ItemsPerPage];
        private readonly TextEntity<UISceneData>[] _worldDifficulties = new TextEntity<UISceneData>[ItemsPerPage];

        private readonly List<WorldSettings> _worlds = [];

        private int _pageIndex;
        private int _selectedIndex = -1;
        private bool _interactionLocked;
        private bool _dirtyRows = true;

        /// <summary>
        /// Set to true to mark this panel for destruction on next update.
        /// </summary>
        public bool MarkedForDestruction { get; set; } = false;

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

            // Title at 10.5% height (center of 21% area), left aligned
            // Using 5% of width as left margin = 40px
            string titleText = MenuLocalization.UIWorldsList ?? "List";
            this._title = new TextEntity<UISceneData>(titleText)
            {
                Surface = surface,
                Centre = new vec2(-300, SCREEN_HEIGHT * 0.105f), // Start off-screen left
                Scale = 1.5f,
                Color = col.White,
                ShadowColor = new col(0.1f, 0.1f, 0.1f, 1f),
                ShadowOffset = vec2.One * 2f,
                Depth = 0.1f
            };
            this._title.Anchor = new vec2(0, this._title.Font.MeasureString(titleText).Y * 0.5f);
            this.AddInstance(this._title);

            // Empty label shown when no worlds exist
            this._emptyLabel = new TextEntity<UISceneData>(MenuLocalization.UIWorldsEmpty ?? "No worlds found")
            {
                Surface = surface,
                Centre = new vec2(-300, SCREEN_HEIGHT * 0.50f),
                Scale = 1.0f,
                Color = col.Silver,
                ShadowColor = new col(0.1f, 0.1f, 0.1f, 0.8f),
                ShadowOffset = vec2.One * 1.5f,
                Depth = 0.1f
            };
            this.AddInstance(this._emptyLabel);

            // Create navigation buttons in the right 5% column (560-600px)
            // Row heights: 21% title, 8 rows of 7% each (56%), 8% empty, 7% toolbar, 8% empty
            // Row 1 (at 21%): first button
            this._firstButton = new LightTextButton<UISceneData>(MenuLocalization.UIWorldsFirstPage ?? "^^")
            {
                Surface = surface,
                Centre = new vec2(-300, SCREEN_HEIGHT * 0.245f), // 21% + 3.5%
                Scale = 0.8f
            };
            this._firstButton.LeftClick += (_, _) => SetPage(0);
            this.AddInstance(this._firstButton);

            // Row 2 (at 28%): prev button
            this._prevButton = new LightTextButton<UISceneData>(MenuLocalization.UIWorldsPrevPage ?? "^")
            {
                Surface = surface,
                Centre = new vec2(-300, SCREEN_HEIGHT * 0.315f), // 28% + 3.5%
                Scale = 0.8f
            };
            this._prevButton.LeftClick += (_, _) => ChangePage(-1);
            this.AddInstance(this._prevButton);

            // Row 4 (at 42%): current page index
            this._currentPageLabel = new TextEntity<UISceneData>("1")
            {
                Surface = surface,
                Centre = new vec2(-300, SCREEN_HEIGHT * 0.42f), // 42%
                Scale = 0.8f,
                Color = col.White,
                Depth = 0.1f
            };
            this.AddInstance(this._currentPageLabel);

            // Separator between current and total page (at 45.5%)
            string separatorText = MenuLocalization.UIWorldsPageSeparator ?? "-";
            this._pageSeparator = new TextEntity<UISceneData>(separatorText)
            {
                Surface = surface,
                Centre = new vec2(-300, SCREEN_HEIGHT * 0.49f), // 49%
                Scale = 0.8f,
                Color = col.Silver,
                Depth = 0.1f
            };
            this.AddInstance(this._pageSeparator);

            // Row 5 (at 49%): total page index
            this._totalPageLabel = new TextEntity<UISceneData>("1")
            {
                Surface = surface,
                Centre = new vec2(-300, SCREEN_HEIGHT * 0.56f), // 56%
                Scale = 0.8f,
                Color = col.Silver,
                Depth = 0.1f
            };
            this.AddInstance(this._totalPageLabel);

            // Row 7 (at 63%): next button
            this._nextButton = new LightTextButton<UISceneData>(MenuLocalization.UIWorldsNextPage ?? "v")
            {
                Surface = surface,
                Centre = new vec2(-300, SCREEN_HEIGHT * 0.665f), // 63% + 3.5%
                Scale = 0.8f
            };
            this._nextButton.LeftClick += (_, _) => ChangePage(1);
            this.AddInstance(this._nextButton);

            // Row 8 (at 70%): last button
            this._lastButton = new LightTextButton<UISceneData>(MenuLocalization.UIWorldsLastPage ?? "vv")
            {
                Surface = surface,
                Centre = new vec2(-300, SCREEN_HEIGHT * 0.735f), // 70% + 3.5%
                Scale = 0.8f
            };
            this._lastButton.LeftClick += (_, _) =>
            {
                int totalPages = Math.Max(1, (int)Math.Ceiling(this._worlds.Count / (float)ItemsPerPage));
                SetPage(totalPages - 1);
            };
            this.AddInstance(this._lastButton);

            // Create world name and time labels in the left 70% content area (0-560px)
            // World names are left-aligned, times are right-aligned
            for (int i = 0; i < ItemsPerPage; i++)
            {
                // World name row (odd rows: 21%, 35%, 49%, 63%) - LEFT aligned
                float nameYPercent = 0.21f + (i * 0.14f) + 0.035f;
                this._worldNames[i] = new TextEntity<UISceneData>("")
                {
                    Surface = surface,
                    Centre = new vec2(-300, SCREEN_HEIGHT * nameYPercent),
                    Scale = 1.0f,
                    Color = col.White,
                    ShadowColor = new col(0.1f, 0.1f, 0.1f, 0.8f),
                    ShadowOffset = vec2.One * 1.5f,
                    Depth = 0.1f
                };
                // Left align by setting anchor to left edge
                this._worldNames[i].Anchor = new vec2(0, 0);
                this.AddInstance(this._worldNames[i]);

                // World time row (even rows: 28%, 42%, 56%, 70%) - RIGHT aligned
                float timeYPercent = 0.28f + (i * 0.14f) + 0.035f;
                this._worldTimes[i] = new TextEntity<UISceneData>("")
                {
                    Surface = surface,
                    Centre = new vec2(-300, SCREEN_HEIGHT * timeYPercent),
                    Scale = 0.85f,
                    Color = col.Silver,
                    ShadowColor = new col(0.1f, 0.1f, 0.1f, 0.6f),
                    ShadowOffset = vec2.One * 1f,
                    Depth = 0.1f
                };
                this.AddInstance(this._worldTimes[i]);

                // World difficulty on same row as time - LEFT aligned
                this._worldDifficulties[i] = new TextEntity<UISceneData>("")
                {
                    Surface = surface,
                    Centre = new vec2(-300, SCREEN_HEIGHT * timeYPercent),
                    Scale = 0.85f,
                    Color = col.Silver,
                    ShadowColor = new col(0.1f, 0.1f, 0.1f, 0.6f),
                    ShadowOffset = vec2.One * 1f,
                    Depth = 0.1f
                };
                this._worldDifficulties[i].Anchor = new vec2(0, 0);
                this.AddInstance(this._worldDifficulties[i]);
            }

            // Toolbar buttons at 88.5% height (85% + 7%/2)
            float toolbarY = SCREEN_HEIGHT * 0.885f;

            // Back button (left third of 75% = 0-200px, center at 100px)
            this._backButton = new LightTextButton<UISceneData>(MenuLocalization.UIBack ?? "Back")
            {
                Surface = surface,
                Centre = new vec2(-300, toolbarY)
            };
            this._backButton.LeftClick += (sender, args) =>
            {
                if (this._interactionLocked) return;
                BackClicked?.Invoke(this, args);
            };
            this.AddInstance(this._backButton);

            // Load button (middle third of 75% = 200-400px, center at 300px)
            this._loadButton = new LightTextButton<UISceneData>(MenuLocalization.UIWorldsLoad ?? "Load")
            {
                Surface = surface,
                Centre = new vec2(-300, toolbarY)
            };
            this._loadButton.LeftClick += (sender, args) => LoadSelected(sender, args);
            this.AddInstance(this._loadButton);

            // Delete button (right third of 75% = 400-600px, center at 500px)
            this._deleteButton = new LightTextButton<UISceneData>(MenuLocalization.UIWorldsDelete ?? "Delete")
            {
                Surface = surface,
                Centre = new vec2(-300, toolbarY)
            };
            this._deleteButton.LeftClick += (sender, args) => DeleteSelected();
            this.AddInstance(this._deleteButton);

            ReloadWorlds();

            // Auto-select the last played world if it exists, otherwise select first world
            AutoSelectInitialWorld();

            // Set initial visibility of empty label based on loaded worlds
            bool showEmpty = this._worlds.Count == 0;
            this._emptyLabel.Color = showEmpty ? col.Silver : col.Transparent;
            this._emptyLabel.ShadowColor = showEmpty ? new col(0.1f, 0.1f, 0.1f, 0.8f) : col.Transparent;
        }

        private void AutoSelectInitialWorld()
        {
            if (this._worlds.Count == 0)
            {
                this._selectedIndex = -1;
                return;
            }

            // Try to find and select the last played world
            string? lastPlayed = GlobalProfile.Instance.LastPlayedWorld;
            if (!string.IsNullOrEmpty(lastPlayed))
            {
                for (int i = 0; i < this._worlds.Count; i++)
                {
                    if (this._worlds[i].DirectoryName == lastPlayed)
                    {
                        this._selectedIndex = i;
                        // Navigate to the page containing this world
                        this._pageIndex = i / ItemsPerPage;
                        this._dirtyRows = true;
                        return;
                    }
                }
            }

            // Fallback: select the first world
            this._selectedIndex = 0;
            this._pageIndex = 0;
            this._dirtyRows = true;
        }

        // Target positions for slide-in animation
        // Layout: left 70% (0-560) for content, right 5% (560-600) for navigation
        private const float TITLE_X = 40f;
        private const float NAV_BUTTON_X = 580f;  // Center of right 5% area (560-600)
        private const float PAGE_LABEL_X = 580f;  // Center of right 5% area
        private const float WORLD_NAME_X = 50f;   // Left edge of content area - left aligned
        private const float WORLD_TIME_X = 520f;  // Right edge of content area (before navigation) - right aligned
        private const float WORLD_DIFFICULTY_X = 50f; // Same as name X for left alignment
        private const float BACK_X = 100f;
        private const float LOAD_X = 300f;
        private const float DELETE_X = 500f;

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
            int totalPages = Math.Max(1, (int)Math.Ceiling(this._worlds.Count / (float)ItemsPerPage));
            this._currentPageLabel.Text = (this._pageIndex + 1).ToString();
            this._totalPageLabel.Text = totalPages.ToString();

            // Hide empty label when worlds exist
            bool showEmpty = this._worlds.Count == 0;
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
                new vec2(300, SCREEN_HEIGHT * 0.50f),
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

            // Animate world names, times and difficulties with staggered effect
            for (int i = 0; i < ItemsPerPage; i++)
            {
                float nameYPercent = 0.21f + (i * 0.14f) + 0.035f;
                float timeYPercent = 0.28f + (i * 0.14f) + 0.035f;

                float staggerName = MathF.Max(0, this._slideProgress - (i * 2) * 0.05f);
                float staggerTime = MathF.Max(0, this._slideProgress - (i * 2 + 1) * 0.05f);

                int worldIndex = this._pageIndex * ItemsPerPage + i;
                bool isSelected = worldIndex == this._selectedIndex && worldIndex < this._worlds.Count;

                // Update selection highlight
                this._worldNames[i].Color = isSelected ? col.Gold : col.White;
                this._worldNames[i].Scale = isSelected ? 1.1f : 1.0f;
                this._worldTimes[i].Color = isSelected ? col.Gold : col.Silver;
                this._worldDifficulties[i].Color = isSelected ? col.Gold : col.Silver;

                this._worldNames[i].Centre = vec2.Lerp(
                    this._worldNames[i].Centre,
                    new vec2(WORLD_NAME_X, SCREEN_HEIGHT * nameYPercent),
                    step * (0.5f + staggerName)
                );

                this._worldTimes[i].Centre = vec2.Lerp(
                    this._worldTimes[i].Centre,
                    new vec2(WORLD_TIME_X, SCREEN_HEIGHT * timeYPercent),
                    step * (0.5f + staggerTime)
                );

                this._worldDifficulties[i].Centre = vec2.Lerp(
                    this._worldDifficulties[i].Centre,
                    new vec2(WORLD_DIFFICULTY_X, SCREEN_HEIGHT * timeYPercent),
                    step * (0.5f + staggerTime)
                );
            }

            // Animate toolbar buttons
            float toolbarY = SCREEN_HEIGHT * 0.885f;
            this._backButton.Centre = vec2.Lerp(this._backButton.Centre, new vec2(BACK_X, toolbarY), step);
            this._loadButton.Centre = vec2.Lerp(this._loadButton.Centre, new vec2(LOAD_X, toolbarY), step);
            this._deleteButton.Centre = vec2.Lerp(this._deleteButton.Centre, new vec2(DELETE_X, toolbarY), step);

            // Handle world selection via click on world name/time areas
            if (!this._interactionLocked)
            {
                vec2 mouseLoc = this.SceneData.SurfaceManager.Default.GetMouseXY();
                for (int i = 0; i < ItemsPerPage; i++)
                {
                    int worldIndex = this._pageIndex * ItemsPerPage + i;
                    if (worldIndex >= this._worlds.Count) continue;

                    // Check if mouse is in the world entry area (content area only, not navigation)
                    float nameY = this._worldNames[i].Centre.Y;
                    float timeY = this._worldTimes[i].Centre.Y;
                    float minY = nameY - 20f;
                    float maxY = timeY + 20f;
                    float minX = 40f;
                    float maxX = 550f;  // Stop before navigation column (560-600)

                    if (mouseLoc.X >= minX && mouseLoc.X <= maxX &&
                        mouseLoc.Y >= minY && mouseLoc.Y <= maxY &&
                        MouseSystem.IsLeftClick())
                    {
                        SelectWorld(worldIndex);
                        break;
                    }
                }

                // Keyboard navigation
                if (this._worlds.Count > 0)
                {
                    // Up arrow: select previous world
                    if (GameStates.KeyInput.OnPress(Keys.Up))
                    {
                        int newIndex = this._selectedIndex - 1;
                        if (newIndex < 0) newIndex = this._worlds.Count - 1;
                        SelectWorldAndNavigate(newIndex);
                    }
                    // Down arrow: select next world
                    else if (GameStates.KeyInput.OnPress(Keys.Down))
                    {
                        int newIndex = this._selectedIndex + 1;
                        if (newIndex >= this._worlds.Count) newIndex = 0;
                        SelectWorldAndNavigate(newIndex);
                    }
                    // Enter: load selected world
                    else if (GameStates.KeyInput.OnPress(Keys.Enter) && this._selectedIndex >= 0)
                    {
                        LoadSelected(this, args);
                    }
                    // Delete: delete selected world
                    else if (GameStates.KeyInput.OnPress(Keys.Delete) && this._selectedIndex >= 0)
                    {
                        DeleteSelected();
                    }
                }

                // Escape: back to UIScene
                if (GameStates.KeyInput.OnPress(Keys.Escape))
                {
                    BackClicked?.Invoke(this, args);
                }
            }
        }

        /// <summary>
        /// Selects a world and automatically navigates to its page if needed.
        /// </summary>
        private void SelectWorldAndNavigate(int worldIndex)
        {
            if (this._interactionLocked) return;
            if (worldIndex < 0 || worldIndex >= this._worlds.Count) return;

            this._selectedIndex = worldIndex;
            Sounds.UIMenuTextClick.Play();

            // Navigate to the page containing this world
            int targetPage = worldIndex / ItemsPerPage;
            if (this._pageIndex != targetPage)
            {
                this._pageIndex = targetPage;
                this._dirtyRows = true;
            }
        }

        private void ReloadWorlds()
        {
            this._worlds.Clear();
            this._worlds.AddRange(LoadWorlds());
            int maxPageIndex = Math.Max(0, (int)Math.Ceiling(this._worlds.Count / (float)ItemsPerPage) - 1);
            this._pageIndex = Math.Min(this._pageIndex, maxPageIndex);
            this._dirtyRows = true;
        }

        private static List<WorldSettings> LoadWorlds()
        {
            string root = Path.Combine(FileBuffer.ProfileDirectory, FileBuffer.WorldDirectory);
            if (!Directory.Exists(root))
            {
                return [];
            }
            return WorldSettings.GetAllWorldSettings()
                .OrderByDescending(w => w.LastSave)
                .ToList();
        }

        private void RefreshRows()
        {
            int startIndex = this._pageIndex * ItemsPerPage;
            for (int i = 0; i < ItemsPerPage; i++)
            {
                int worldIndex = startIndex + i;
                if (worldIndex < this._worlds.Count)
                {
                    WorldSettings settings = this._worlds[worldIndex];
                    string name = string.IsNullOrWhiteSpace(settings.DisplayName)
                        ? settings.DirectoryName
                        : settings.DisplayName;
                    string time = FormatLastSave(settings.LastSave);
                    string difficulty = GetDifficultyName(settings.Difficulty);

                    this._worldNames[i].Text = name;
                    this._worldTimes[i].Text = time;
                    this._worldDifficulties[i].Text = difficulty;

                    // Update anchors for proper alignment (in local coordinates before scaling)
                    // Name: left-aligned (anchor at left edge)
                    vec2 nameSize = this._worldNames[i].Font.MeasureString(name);
                    this._worldNames[i].Anchor = new vec2(0, nameSize.Y * 0.5f);

                    // Time: right-aligned (anchor at right edge)
                    vec2 timeSize = this._worldTimes[i].Font.MeasureString(time);
                    this._worldTimes[i].Anchor = new vec2(timeSize.X, timeSize.Y * 0.5f);

                    // Difficulty: left-aligned (anchor at left edge)
                    vec2 diffSize = this._worldDifficulties[i].Font.MeasureString(difficulty);
                    this._worldDifficulties[i].Anchor = new vec2(0, diffSize.Y * 0.5f);
                }
                else
                {
                    this._worldNames[i].Text = "";
                    this._worldTimes[i].Text = "";
                    this._worldDifficulties[i].Text = "";
                }
            }
        }

        private static string GetDifficultyName(WorldDifficulty difficulty)
        {
            return difficulty switch
            {
                WorldDifficulty.Explorer => MenuLocalization.WorldDifficultyExplorer ?? "Explorer",
                WorldDifficulty.Balanced => MenuLocalization.WorldDifficultyBalanced ?? "Balanced",
                WorldDifficulty.Challenger => MenuLocalization.WorldDifficultyChallenger ?? "Challenger",
                WorldDifficulty.Insane => MenuLocalization.WorldDifficultyInsane ?? "Insane",
                _ => difficulty.ToString()
            };
        }

        private void ChangePage(int delta)
        {
            if (this._interactionLocked) return;
            int totalPages = Math.Max(1, (int)Math.Ceiling(this._worlds.Count / (float)ItemsPerPage));
            this._pageIndex += delta;
            if (this._pageIndex < 0) this._pageIndex = totalPages - 1;
            if (this._pageIndex >= totalPages) this._pageIndex = 0;
            this._dirtyRows = true;
        }

        private void SetPage(int index)
        {
            if (this._interactionLocked) return;
            int totalPages = Math.Max(1, (int)Math.Ceiling(this._worlds.Count / (float)ItemsPerPage));
            if (index < 0 || index >= totalPages) return;
            if (this._pageIndex == index) return;
            this._pageIndex = index;
            this._dirtyRows = true;
        }

        private void SelectWorld(int worldIndex)
        {
            if (this._interactionLocked) return;
            if (worldIndex < 0 || worldIndex >= this._worlds.Count) return;
            this._selectedIndex = worldIndex;
            Sounds.UIMenuTextClick.Play();
        }

        private void DeleteSelected()
        {
            if (this._interactionLocked) return;
            if (this._selectedIndex < 0 || this._selectedIndex >= this._worlds.Count) return;

            int deletedIndex = this._selectedIndex;
            WorldSettings settings = this._worlds[this._selectedIndex];
            string targetPath = Path.Combine(FileBuffer.ProfileDirectory, FileBuffer.WorldDirectory, settings.DirectoryName);
            try
            {
                if (Directory.Exists(targetPath))
                {
                    Directory.Delete(targetPath, true);
                }
            }
            catch
            {
                return;
            }

            if (GlobalProfile.Instance.LastPlayedWorld == settings.DirectoryName)
            {
                GlobalProfile.Instance.LastPlayedWorld = string.Empty;
                GlobalProfile.SaveInstance();
            }

            ReloadWorlds();

            // Auto-select the next world after deletion
            if (this._worlds.Count == 0)
            {
                // No worlds left
                this._selectedIndex = -1;
            }
            else if (deletedIndex >= this._worlds.Count)
            {
                // Deleted the last world, select the new last world
                this._selectedIndex = this._worlds.Count - 1;
            }
            else
            {
                // Select the world that took the deleted world's place
                this._selectedIndex = deletedIndex;
            }

            // Navigate to the page containing the selected world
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

        private void LoadSelected(IGameObject sender, IGameEventArgs args)
        {
            if (this._interactionLocked) return;
            if (this._selectedIndex < 0 || this._selectedIndex >= this._worlds.Count) return;

            this._interactionLocked = true;
            DisableAllButtons();

            WorldSettings settings = this._worlds[this._selectedIndex];
            Sounds.UIMenuTextClick.Play();

            World? world = null!;
            Exception? loadException = null;
            Task.Run(() =>
            {
#if !DEBUG
                try
                {
#endif
                    world = new World(settings.DirectoryName);
#if !DEBUG
                }
                catch (Exception ex)
                {
                    loadException = ex;
                }
#endif
            });

            this.SceneData.IntoWorldEffect.ApplyEffect();

            // Fade out music
            this.SceneData.EasingManager.Create(30, 1.0f, 0.0f)
                .Run(s => this.SceneData.BackgroundMusic.Volume = s)
                .RunAfterDestroyed((obj, a) =>
                {
                    this.SceneData.BackgroundMusic.Stop();
                    this.SceneData.BackgroundMusic.Dispose();
                });

            sender.RunAfter(50, () => Sounds.UIMenuIntoWorld.Play());

            sender.RunAfter(200, () =>
            {
                sender.RunWhen(_ => world != null, () =>
                {
                    GlobalProfile.Instance.LastPlayedWorld = settings.DirectoryName;
                    GlobalProfile.SaveInstance();
                    GameStates.ChangeScene(new WorldScene(world));
                });
                sender.RunWhen(_ => loadException != null, () =>
                {
                    throw loadException!;
                });
            });
        }

        private void DisableAllButtons()
        {
            this._backButton.InteractEnabled = false;
            this._loadButton.InteractEnabled = false;
            this._deleteButton.InteractEnabled = false;
            this._firstButton.InteractEnabled = false;
            this._prevButton.InteractEnabled = false;
            this._nextButton.InteractEnabled = false;
            this._lastButton.InteractEnabled = false;
        }

        private static string FormatLastSave(TimeSpan lastSave)
        {
            if (lastSave == TimeSpan.Zero)
            {
                return "-";
            }
            DateTime utc = new(lastSave.Ticks, DateTimeKind.Utc);
            return utc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
        }

        /// <summary>
        /// Background overlay that draws a gradient earth brown tint on the left 75% of the screen.
        /// </summary>
        private class BackgroundOverlay : GameEntity<UISceneData>
        {
            /// <summary>
            /// Alpha value for the overlay animation. 0 = invisible, 1 = fully visible.
            /// </summary>
            public float OverlayAlpha { get; set; } = 0f;


            public override void Update(IFrameEventArgs args)
            {
                // No update logic needed, alpha is set from parent
            }

            public override void Draw(IFrameEventArgs args)
            {
                AuraSpriteBatch spb = GameStates.Global.SpriteBatch;

                // Draw gradient semi-transparent earth brown overlay on left 75% of screen
                // Use integer pixel positions to avoid gaps/overlaps from floating point errors
                int totalWidth = (int)LEFT_AREA_WIDTH;
                int gradientSteps = 120;

                for (int i = 0; i < gradientSteps; i++)
                {
                    // Calculate exact integer pixel boundaries to avoid gaps/overlaps
                    int x = totalWidth * i / gradientSteps;
                    int nextX = totalWidth * (i + 1) / gradientSteps;
                    int width = nextX - x;

                    float t = (float)i / gradientSteps;
                    // Fade alpha from full to zero as we go right
                    float alpha = this.OverlayAlpha * (1f - t * 0.7f);
                    // Earth brown color (same as CreateWorldScene background) with gradient
                    col color = new col(0.25f, 0.15f, 0.125f, alpha);

                    rect area = new rect(x, 0, width, SCREEN_HEIGHT);
                    // Draw at depth 0.02 to be on top of background (0.01) but behind text (0.1)
                    spb.Draw(Textures.PixUnit, area, null, color, 0f, vec2.Zero, vec2.One,
                        Microsoft.Xna.Framework.Graphics.SpriteEffects.None, 0.02f);
                }
            }
        }
    }
}
