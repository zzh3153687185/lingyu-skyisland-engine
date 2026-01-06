using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Framework.SimpleControls;
using AuraEngine.Sandbox;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public partial class EscapeMenuController
    {
        private class MainMenuPage : EscapePage
        {
            // Column X positions (percentage of screen width)
            private const float COL_LEFT_CENTER = 0.15f;   // Center of left column (5-25%)
            private const float COL_MID_START = 0.30f;     // Middle column starts at 30%
            private const float COL_MID_WIDTH = 0.40f;     // Middle column is 40% wide
            private const float COL_RIGHT_CENTER = 0.85f;  // Center of right column (75-95%)

            // Left column Y positions: 21% title, 3% empty, 4% label, 1% empty, 63% online players, 8% empty
            private const float LEFT_TITLE_Y = 0.105f;         // Title center (0-21%)
            private const float LEFT_PLAYERS_LABEL_Y = 0.23f;  // Online players label center
            private const float LEFT_PLAYERS_START = 0.29f;    // Online players start (29%)
            private const float LEFT_PLAYERS_HEIGHT = 0.63f;   // Online players height (63%)

            // Middle column Y positions: 14% empty, 14% world info, 1% empty, 63% map, 8% empty
            private const float MID_WORLD_NAME_Y = 0.115f;     // World name (bottom-aligned with title)
            private const float MID_WORLD_DIFF_Y = 0.23f;      // World difficulty (aligned with online players label)
            private const float MID_MAP_START = 0.29f;         // Map starts at 29%
            private const float MID_MAP_HEIGHT = 0.63f;        // Map height (63%)

            // Right column Y positions: 8% empty, then 6 buttons at 14% each, 8% empty
            private const float RIGHT_SAVE_Y = 0.15f;          // Save center (8-22%)
            private const float RIGHT_TASKS_Y = 0.29f;         // Tasks center (22-36%)
            private const float RIGHT_STATS_Y = 0.43f;         // Statistics center (36-50%)
            private const float RIGHT_SETTINGS_Y = 0.57f;      // Settings center (50-64%)
            private const float RIGHT_MOD_Y = 0.71f;           // Mod center (64-78%)
            private const float RIGHT_BACK_Y = 0.85f;          // Back center (78-92%)

            // Reference resolution for scaling (matching UIScene)
            private const float REF_WIDTH = 800f;
            private const float REF_HEIGHT = 480f;

            // Base font scales (at reference resolution)
            private const float BASE_BUTTON_SCALE = 1f;
            private const float BASE_TITLE_SCALE = 1.25f;

            private BackgroundOverlay _backgroundOverlay = null!;
            private TextEntity<IWorldSceneData> _labelTitle = null!;
            private ToggleTextEntity _labelOnlinePlayers = null!;

            // Right column buttons (all 6 buttons now in right column)
            private ToggleLightTextButton _back = null!;
            private ToggleLightTextButton _tasks = null!;
            private ToggleLightTextButton _statistics = null!;
            private ToggleLightTextButton _settings = null!;
            private ToggleLightTextButton _mod = null!;
            private ToggleLightTextButton _save = null!;

            // Button navigation
            private LightTextButton<IWorldSceneData>[] _buttons = null!;
            private int _selectedButtonIndex = 0;

            // Map placeholder (middle column)
            private PlaceholderBox _mapPlaceholder = null!;

            // World info (middle column, above map)
            private ToggleTextEntity _worldName = null!;
            private ToggleTextEntity _worldDifficulty = null!;

            // Online players (left column)
            private PlaceholderBox _playersPlaceholder = null!;

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                this.DrawWhenNotActive = true;
                ISurface surf = this.SceneData.SurfaceManager.EscapeUI;

                // Background overlay
                this._backgroundOverlay = new BackgroundOverlay
                {
                    Surface = surf,
                };
                this.AddInstance(this._backgroundOverlay);

                // Title
                this._labelTitle = new TextEntity<IWorldSceneData>
                {
                    Surface = surf,
                    Scale = BASE_TITLE_SCALE,
                    Color = col.White,
                    ShadowColor = col.Black,
                    ShadowOffset = vec2.One * 1.5f,
                    Depth = 0.1f,
                };
                this.AddInstance(this._labelTitle);

                // Online players label
                this._labelOnlinePlayers = new ToggleTextEntity
                {
                    Surface = surf,
                    Text = MenuLocalization.EscapeMenuOnlinePlayersLabel,
                    Scale = 0.65f,
                    Color = col.Silver,
                    ShadowColor = col.Black,
                    ShadowOffset = vec2.One * 1f,
                    Depth = 0.1f,
                };
                this.AddInstance(this._labelOnlinePlayers);

                // Right column buttons (6 buttons)
                this._back = new ToggleLightTextButton(MenuLocalization.UIBack)
                {
                    Surface = surf,
                    Scale = BASE_BUTTON_SCALE
                };
                this.AddInstance(this._back);

                this._tasks = new ToggleLightTextButton(MenuLocalization.EscapeMenuTasks)
                {
                    Surface = surf,
                    Scale = BASE_BUTTON_SCALE
                };
                this.AddInstance(this._tasks);

                this._statistics = new ToggleLightTextButton(MenuLocalization.EscapeMenuStatistic)
                {
                    Surface = surf,
                    Scale = BASE_BUTTON_SCALE
                };
                this.AddInstance(this._statistics);

                this._settings = new ToggleLightTextButton(MenuLocalization.EscapeMenuSettings)
                {
                    Surface = surf,
                    Scale = BASE_BUTTON_SCALE
                };
                this.AddInstance(this._settings);

                this._mod = new ToggleLightTextButton(MenuLocalization.EscapeMenuMod)
                {
                    Surface = surf,
                    Scale = BASE_BUTTON_SCALE
                };
                this.AddInstance(this._mod);

                this._save = new ToggleLightTextButton(MenuLocalization.EscapeMenuSave)
                {
                    Surface = surf,
                    Scale = BASE_BUTTON_SCALE
                };
                this.AddInstance(this._save);

                // Map placeholder (middle column)
                this._mapPlaceholder = new PlaceholderBox(MenuLocalization.EscapeMenuMap)
                {
                    Surface = surf,
                };
                this.AddInstance(this._mapPlaceholder);

                // World info (middle column, above map)
                this._worldName = new ToggleTextEntity
                {
                    Surface = surf,
                    Scale = 0.85f,
                    Color = col.White,
                    ShadowColor = col.Black,
                    ShadowOffset = vec2.One * 1.5f,
                    Depth = 0.1f,
                };
                this.AddInstance(this._worldName);

                this._worldDifficulty = new ToggleTextEntity
                {
                    Surface = surf,
                    Scale = 0.65f,
                    Color = col.Silver,
                    ShadowColor = col.Black,
                    ShadowOffset = vec2.One * 1f,
                    Depth = 0.1f,
                };
                this.AddInstance(this._worldDifficulty);

                // Online players placeholder (left column)
                this._playersPlaceholder = new PlaceholderBox(MenuLocalization.EscapeMenuOnlinePlayersLabel)
                {
                    Surface = surf,
                };
                this.AddInstance(this._playersPlaceholder);

                // Back button resumes gameplay
                this._back.LeftClick += (_, args) => this.MoveBack(new FrameEventArgs(args.SceneTime, 0f));

                // Save button saves world and returns to main menu
                this._save.LeftClick += (_, args) => this.SaveAndQuit();

                // Settings button opens settings page
                this._settings.LeftClick += (_, args) => this.StartSlideOut(new SettingsPage());

                // Mod button opens mod page
                this._mod.LeftClick += (_, args) => this.StartSlideOut(new ModPage());

                // Initialize button array for navigation (order: Save, Tasks, Statistics, Settings, Mod, Back)
                this._buttons = new[] { this._save, this._tasks, this._statistics, this._settings, this._mod, this._back };
                this._selectedButtonIndex = 0; // Auto-select Save button

                // Initial button highlighting
                for (int i = 0; i < this._buttons.Length; i++)
                {
                    this._buttons[i].MouseOffTextColor = i == this._selectedButtonIndex ? col.Gold : col.White;
                }

                this.SetContentVisibility(true);
            }

            private void SaveAndQuit()
            {
                // Navigate to saving scene which handles async save and transition to main menu
                GameStates.ChangeScene(new SavingScene(this.SceneData.World));
            }

            private void ActivateSelectedButton()
            {
                switch (this._selectedButtonIndex)
                {
                    case 0: // Save
                        this.SaveAndQuit();
                        break;
                    case 1: // Tasks
                        // TODO: Implement tasks page
                        break;
                    case 2: // Statistics
                        // TODO: Implement statistics page
                        break;
                    case 3: // Settings
                        this.StartSlideOut(new SettingsPage());
                        break;
                    case 4: // Mod
                        this.StartSlideOut(new ModPage());
                        break;
                    case 5: // Back
                        this.MoveBack(new FrameEventArgs(0f, 0f));
                        break;
                }
            }

            private record FrameEventArgs(float SceneTime, float TimeElapsed) : IFrameEventArgs { }

            private vec2 _oldResolution = vec2.Zero;

            // Animation state for slide-out (when entering panels)
            private bool _slidingOut = false;
            private float _slideOutProgress = 0f;
            private EscapePage? _pendingNextPage = null;

            // Animation state for slide-in (when returning from panels)
            private bool _slidingIn = false;
            private float _slideInProgress = 0f;

            private void StartSlideOut(EscapePage nextPage)
            {
                this._slidingOut = true;
                this._slideOutProgress = 0f;
                this._pendingNextPage = nextPage;
            }

            private void SetContentVisibility(bool visible)
            {
                this._labelOnlinePlayers.IsVisible = visible;
                this._worldName.IsVisible = visible;
                this._worldDifficulty.IsVisible = visible;

                this._playersPlaceholder.Visible = visible;
                this._mapPlaceholder.Visible = visible;

                foreach (LightTextButton<IWorldSceneData> button in this._buttons)
                {
                    if (button is ToggleLightTextButton toggleButton)
                    {
                        toggleButton.IsVisible = visible;
                        toggleButton.InteractEnabled = visible;
                    }
                }
            }

            private void ResetPage(vec2 resolution)
            {
                this._oldResolution = resolution;
                ISurface surf = this.SceneData.SurfaceManager.EscapeUI;

                // Calculate scale factor based on current resolution vs reference
                float scaleFactor = MathF.Min(resolution.X / REF_WIDTH, resolution.Y / REF_HEIGHT);

                // Update background overlay resolution
                this._backgroundOverlay.Resolution = resolution;

                // Set title text before calculating anchor (must happen before MeasureString)
                this._labelTitle.Text = this.SceneData.SyncInteractManager.TimeInteracter.TimeFlow ?
                    MenuLocalization.EscapeMenuTitleTimeFlow : MenuLocalization.EscapeMenuTitleTimePause;

                // Update scales for title and buttons
                this._labelTitle.Scale = BASE_TITLE_SCALE * scaleFactor;
                // Update anchor for title (anchor is in unscaled coordinates)
                vec2 titleSize = this._labelTitle.Font.MeasureString(this._labelTitle.Text ?? string.Empty);
                this._labelTitle.Anchor = new vec2(titleSize.X * 0.5f, titleSize.Y * 0.5f);
                this._labelOnlinePlayers.Scale = 0.65f * scaleFactor;
                this._back.Scale = BASE_BUTTON_SCALE * scaleFactor;
                this._tasks.Scale = BASE_BUTTON_SCALE * scaleFactor;
                this._statistics.Scale = BASE_BUTTON_SCALE * scaleFactor;
                this._settings.Scale = BASE_BUTTON_SCALE * scaleFactor;
                this._mod.Scale = BASE_BUTTON_SCALE * scaleFactor;
                this._save.Scale = BASE_BUTTON_SCALE * scaleFactor;

                // Update scales for world info
                this._worldName.Scale = 0.85f * scaleFactor;
                this._worldDifficulty.Scale = 0.65f * scaleFactor;

                // Title position (left column)
                this._labelTitle.Centre = surf.XY(COL_LEFT_CENTER, LEFT_TITLE_Y);

                // Online players label (left column, 24-28%)
                this._labelOnlinePlayers.Centre = surf.XY(COL_LEFT_CENTER, LEFT_PLAYERS_LABEL_Y);

                // Online players placeholder (left column, 29-92%)
                float playersX = resolution.X * 0.05f;  // 5% from left
                float playersY = resolution.Y * LEFT_PLAYERS_START;
                float playersWidth = resolution.X * 0.20f;  // 20% width
                float playersHeight = resolution.Y * LEFT_PLAYERS_HEIGHT;
                this._playersPlaceholder.Bounds = new rect(playersX, playersY, playersWidth, playersHeight);
                this._playersPlaceholder.ScaleFactor = scaleFactor;

                // World info (middle column, 14-28%)
                float midCenter = COL_MID_START + COL_MID_WIDTH / 2f;
                this._worldName.Centre = surf.XY(midCenter, MID_WORLD_NAME_Y);
                this._worldDifficulty.Centre = surf.XY(midCenter, MID_WORLD_DIFF_Y);

                // Map placeholder (middle column, 29-92%)
                float mapX = resolution.X * COL_MID_START;
                float mapY = resolution.Y * MID_MAP_START;
                float mapWidth = resolution.X * COL_MID_WIDTH;
                float mapHeight = resolution.Y * MID_MAP_HEIGHT;
                this._mapPlaceholder.Bounds = new rect(mapX, mapY, mapWidth, mapHeight);
                this._mapPlaceholder.ScaleFactor = scaleFactor;

                // Right column buttons (all 6 buttons)
                this._back.Centre = surf.XY(COL_RIGHT_CENTER, RIGHT_BACK_Y);
                this._tasks.Centre = surf.XY(COL_RIGHT_CENTER, RIGHT_TASKS_Y);
                this._statistics.Centre = surf.XY(COL_RIGHT_CENTER, RIGHT_STATS_Y);
                this._settings.Centre = surf.XY(COL_RIGHT_CENTER, RIGHT_SETTINGS_Y);
                this._mod.Centre = surf.XY(COL_RIGHT_CENTER, RIGHT_MOD_Y);
                this._save.Centre = surf.XY(COL_RIGHT_CENTER, RIGHT_SAVE_Y);
            }

            public override void OnResolutionChange(vec2 resolution)
            {
                this.ResetPage(resolution);
                if (this._slidingOut)
                {
                    this.UpdateSlideOutPositions(resolution);
                }
                else if (this._slidingIn)
                {
                    this.UpdateSlideInPositions(resolution);
                }
            }

            public override void Update(IFrameEventArgs args)
            {
                ISurface surf = this.SceneData.SurfaceManager.EscapeUI;
                vec2 resolution = surf.XY(1f, 1f);
                if (resolution != this._oldResolution)
                {
                    this.ResetPage(resolution);
                }

                // Handle slide-out animation (when entering panels)
                if (this._slidingOut)
                {
                    float step = args.TimeElapsed * 0.15f;
                    this._slideOutProgress = Lerp(this._slideOutProgress, 1f, step);
                    UpdateSlideOutPositions(resolution);

                    if (this._slideOutProgress > 0.95f && this._pendingNextPage != null)
                    {
                        this.SetContentVisibility(false);
                        this.MoveNext(this._pendingNextPage, args);
                        this._pendingNextPage = null;
                        this._slidingOut = false;
                    }
                    return;
                }

                // Handle slide-in animation (when returning from panels)
                if (this._slidingIn)
                {
                    float step = args.TimeElapsed * 0.15f;
                    this._slideInProgress = Lerp(this._slideInProgress, 1f, step);
                    UpdateSlideInPositions(resolution);

                    if (this._slideInProgress > 0.95f)
                    {
                        this._slidingIn = false;
                        this.ResetPage(resolution);
                    }
                    return;
                }

                // Handle keyboard navigation
                if (GameStates.KeyInput.OnPress(Keys.Up))
                {
                    this._selectedButtonIndex--;
                    if (this._selectedButtonIndex < 0)
                    this._selectedButtonIndex = this._buttons.Length - 1;
                }
                if (GameStates.KeyInput.OnPress(Keys.Down))
                {
                    this._selectedButtonIndex++;
                    if (this._selectedButtonIndex >= this._buttons.Length)
                        this._selectedButtonIndex = 0;
                }
                if (GameStates.KeyInput.OnPress(Keys.Enter))
                {
                    this.ActivateSelectedButton();
                }

                // Update button highlighting
                for (int i = 0; i < this._buttons.Length; i++)
                {
                    this._buttons[i].MouseOffTextColor = i == this._selectedButtonIndex ? col.Gold : col.White;
                }

                // Update world info from world settings
                var settings = this.SceneData.World.Settings;
                this._worldName.Text = string.IsNullOrEmpty(settings.DisplayName)
                    ? settings.DirectoryName
                    : settings.DisplayName;
                this._worldDifficulty.Text = GetDifficultyText(settings.Difficulty);
            }

            private static string GetDifficultyText(WorldDifficulty difficulty)
            {
                return difficulty switch
                {
                    WorldDifficulty.Explorer => MenuLocalization.WorldDifficultyExplorer,
                    WorldDifficulty.Balanced => MenuLocalization.WorldDifficultyBalanced,
                    WorldDifficulty.Challenger => MenuLocalization.WorldDifficultyChallenger,
                    WorldDifficulty.Insane => MenuLocalization.WorldDifficultyInsane,
                    _ => difficulty.ToString()
                };
            }

            private void UpdateSlideOutPositions(vec2 resolution)
            {
                ISurface surf = this.SceneData.SurfaceManager.EscapeUI;
                float offsetY = this._slideOutProgress * resolution.Y;

                // Online players label slides down
                this._labelOnlinePlayers.Centre = surf.XY(COL_LEFT_CENTER, LEFT_PLAYERS_LABEL_Y) + new vec2(0, offsetY);

                // Online players placeholder slides down
                float playersX = resolution.X * 0.05f;
                float playersY = resolution.Y * LEFT_PLAYERS_START + offsetY;
                float playersWidth = resolution.X * 0.20f;
                float playersHeight = resolution.Y * LEFT_PLAYERS_HEIGHT;
                this._playersPlaceholder.Bounds = new rect(playersX, playersY, playersWidth, playersHeight);

                // World info slides down
                float midCenter = COL_MID_START + COL_MID_WIDTH / 2f;
                this._worldName.Centre = surf.XY(midCenter, MID_WORLD_NAME_Y) + new vec2(0, offsetY);
                this._worldDifficulty.Centre = surf.XY(midCenter, MID_WORLD_DIFF_Y) + new vec2(0, offsetY);

                // Map placeholder slides down
                float mapX = resolution.X * COL_MID_START;
                float mapY = resolution.Y * MID_MAP_START + offsetY;
                float mapWidth = resolution.X * COL_MID_WIDTH;
                float mapHeight = resolution.Y * MID_MAP_HEIGHT;
                this._mapPlaceholder.Bounds = new rect(mapX, mapY, mapWidth, mapHeight);

                // All buttons slide down
                this._back.Centre = surf.XY(COL_RIGHT_CENTER, RIGHT_BACK_Y) + new vec2(0, offsetY);
                this._tasks.Centre = surf.XY(COL_RIGHT_CENTER, RIGHT_TASKS_Y) + new vec2(0, offsetY);
                this._statistics.Centre = surf.XY(COL_RIGHT_CENTER, RIGHT_STATS_Y) + new vec2(0, offsetY);
                this._settings.Centre = surf.XY(COL_RIGHT_CENTER, RIGHT_SETTINGS_Y) + new vec2(0, offsetY);
                this._mod.Centre = surf.XY(COL_RIGHT_CENTER, RIGHT_MOD_Y) + new vec2(0, offsetY);
                this._save.Centre = surf.XY(COL_RIGHT_CENTER, RIGHT_SAVE_Y) + new vec2(0, offsetY);

                // Title stays in place (no offset)
            }

            private void UpdateSlideInPositions(vec2 resolution)
            {
                ISurface surf = this.SceneData.SurfaceManager.EscapeUI;
                // Elements start off-screen below and slide up
                float offsetY = (1f - this._slideInProgress) * resolution.Y;

                // Online players label slides up
                this._labelOnlinePlayers.Centre = surf.XY(COL_LEFT_CENTER, LEFT_PLAYERS_LABEL_Y) + new vec2(0, offsetY);

                // Online players placeholder slides up
                float playersX = resolution.X * 0.05f;
                float playersY = resolution.Y * LEFT_PLAYERS_START + offsetY;
                float playersWidth = resolution.X * 0.20f;
                float playersHeight = resolution.Y * LEFT_PLAYERS_HEIGHT;
                this._playersPlaceholder.Bounds = new rect(playersX, playersY, playersWidth, playersHeight);

                // World info slides up
                float midCenter = COL_MID_START + COL_MID_WIDTH / 2f;
                this._worldName.Centre = surf.XY(midCenter, MID_WORLD_NAME_Y) + new vec2(0, offsetY);
                this._worldDifficulty.Centre = surf.XY(midCenter, MID_WORLD_DIFF_Y) + new vec2(0, offsetY);

                // Map placeholder slides up
                float mapX = resolution.X * COL_MID_START;
                float mapY = resolution.Y * MID_MAP_START + offsetY;
                float mapWidth = resolution.X * COL_MID_WIDTH;
                float mapHeight = resolution.Y * MID_MAP_HEIGHT;
                this._mapPlaceholder.Bounds = new rect(mapX, mapY, mapWidth, mapHeight);

                // All buttons slide up
                this._back.Centre = surf.XY(COL_RIGHT_CENTER, RIGHT_BACK_Y) + new vec2(0, offsetY);
                this._tasks.Centre = surf.XY(COL_RIGHT_CENTER, RIGHT_TASKS_Y) + new vec2(0, offsetY);
                this._statistics.Centre = surf.XY(COL_RIGHT_CENTER, RIGHT_STATS_Y) + new vec2(0, offsetY);
                this._settings.Centre = surf.XY(COL_RIGHT_CENTER, RIGHT_SETTINGS_Y) + new vec2(0, offsetY);
                this._mod.Centre = surf.XY(COL_RIGHT_CENTER, RIGHT_MOD_Y) + new vec2(0, offsetY);
                this._save.Centre = surf.XY(COL_RIGHT_CENTER, RIGHT_SAVE_Y) + new vec2(0, offsetY);

                // Title stays in place (no offset)
            }

            public override void Activate(IEscapePageActivateArgs args)
            {
                if (args.ActivateType.HasFlag(EscapePageActivateType.Back))
                {
                    this.SetContentVisibility(true);
                    // Returning from a panel - start slide-in animation
                    this._slidingIn = true;
                    this._slideInProgress = 0f;

                    // Position elements off-screen below
                    ISurface surf = this.SceneData.SurfaceManager.EscapeUI;
                    vec2 resolution = surf.XY(1f, 1f);
                    UpdateSlideInPositions(resolution);
                }
            }

            public override void MoveBack(IFrameEventArgs args)
            {
                this.InstanceDestroy(args);
            }

            /// <summary>
            /// Background overlay with smooth gradient:
            /// Color transitions from brown (left) to black (right)
            /// Alpha strongest at edges, fading toward center
            /// </summary>
            private class BackgroundOverlay : GameEntity<IWorldSceneData>
            {
                private const float BaseAlpha = 1.0f;

                // Brown color components
                private const float BrownR = 0.12f;
                private const float BrownG = 0.08f;
                private const float BrownB = 0.06f;

                public vec2 Resolution { get; set; } = vec2.Zero;

                public override void Update(IFrameEventArgs args)
                {
                    // No update logic needed
                }

                public override void Draw(IFrameEventArgs args)
                {
                    if (Resolution == vec2.Zero) return;

                    AuraSpriteBatch spb = GameStates.Global.SpriteBatch;
                    //int screenWidth = (int)Resolution.X;
                    //int screenHeight = (int)MathF.Ceiling(Resolution.Y); 

                    float bottom = this.Surface.XY(0f, 1f).Y;
                    float midEnd = COL_MID_START + COL_MID_WIDTH;

                    vec2[] v = [
                        new(0f, 0.68f), 
                        new(COL_MID_START - 0.035f, 0.36f), 
                        new(COL_MID_START + 0.035f, 0.14f), 
                        new(0.5f, 0.03f),
                        new(midEnd - 0.035f, 0.14f), 
                        new(midEnd + 0.035f, 0.33f), 
                        new(1.0f, 0.61f)
                    ];

                    col brown = new col(BrownR, BrownG, BrownB);
                    for (int i = 0; i < v.Length - 1; i++)
                    {
                        float x1 = this.Surface.XY(v[i].X, 0.0f).X;
                        float x2 = this.Surface.XY(v[i + 1].X, 0.0f).X;
                        col c1 = col.Lerp(brown, col.Black, v[i].X);
                        col c2 = col.Lerp(brown, col.Black, v[i+ 1].X);
                        float d1 = v[i].Y;
                        float d2 = v[i + 1].Y;
                        c1 *= d1;
                        c2 *= d2;
                        spb.DrawVertex(
                            Textures.PixUnit, 0.02f, [0, 1, 2, 0, 2, 3], null,
                            new Vp3c[] {
                                new(new vec3(x1, 0, 0), c1),
                                new(new vec3(x1, bottom, 0), c1),
                                new(new vec3(x2, bottom, 0), c2),
                                new(new vec3(x2, 0, 0), c2)
                            }
                        );
                    }

                    //for (int i = 0; i < gradientSteps; i++)
                    //{
                    //    int x = screenWidth * i / gradientSteps;
                    //    int nextX = screenWidth * (i + 1) / gradientSteps;
                    //    int width = nextX - x;

                    //    // t goes from 0 (left edge) to 1 (right edge)
                    //    float t = (float)i / gradientSteps;

                    //    // Color interpolates from brown (t=0) to black (t=1)
                    //    float r = BrownR * (1f - t);
                    //    float g = BrownG * (1f - t);
                    //    float b = BrownB * (1f - t);

                    //    // Alpha strongest at edges, fading toward center
                    //    // |t - 0.5| gives 0.5 at edges, 0 at center
                    //    // Multiply by 2 to get 1 at edges, 0 at center
                    //    float alpha = BaseAlpha * 2f * MathF.Abs(t - 0.5f);
                    //    col color = new col(r, g, b, alpha);

                    //    rect area = new rect(x, 0, width, screenHeight);
                    //    spb.Draw(Textures.PixUnit, area, null, color, 0f, vec2.Zero, vec2.One,
                    //        SpriteEffects.None, 0.02f);
                    //}
                }
            }

            /// <summary>
            /// A simple placeholder box with border and centered label.
            /// </summary>
            private class PlaceholderBox : GameEntity<IWorldSceneData>
            {
                private readonly string _label;
                private static readonly col BorderColor = col.White;
                private static readonly col FillColor = new col(0.05f, 0.05f, 0.05f, 0.5f);
                private const int BorderWidth = 2;

                public rect Bounds { get; set; }
                public float ScaleFactor { get; set; } = 1f;
                public bool Visible { get; set; } = true;

                public PlaceholderBox(string label)
                {
                    this._label = label;
                }

                public override void Update(IFrameEventArgs args)
                {
                    // No update logic needed
                }

                public override void Draw(IFrameEventArgs args)
                {
                    if (!Visible) return;
                    if (Bounds.Width <= 0 || Bounds.Height <= 0) return;

                    AuraSpriteBatch spb = GameStates.Global.SpriteBatch;

                    // Draw fill
                    spb.Draw(Textures.PixUnit, Bounds, null, FillColor, 0f, vec2.Zero, vec2.One,
                        SpriteEffects.None, 0.03f);

                    // Draw border (top, bottom, left, right)
                    rect top = new rect(Bounds.X, Bounds.Y, Bounds.Width, BorderWidth);
                    rect bottom = new rect(Bounds.X, Bounds.Y + Bounds.Height - BorderWidth, Bounds.Width, BorderWidth);
                    rect left = new rect(Bounds.X, Bounds.Y, BorderWidth, Bounds.Height);
                    rect right = new rect(Bounds.X + Bounds.Width - BorderWidth, Bounds.Y, BorderWidth, Bounds.Height);

                    spb.Draw(Textures.PixUnit, top, null, BorderColor, 0f, vec2.Zero, vec2.One,
                        SpriteEffects.None, 0.04f);
                    spb.Draw(Textures.PixUnit, bottom, null, BorderColor, 0f, vec2.Zero, vec2.One,
                        SpriteEffects.None, 0.04f);
                    spb.Draw(Textures.PixUnit, left, null, BorderColor, 0f, vec2.Zero, vec2.One,
                        SpriteEffects.None, 0.04f);
                    spb.Draw(Textures.PixUnit, right, null, BorderColor, 0f, vec2.Zero, vec2.One,
                        SpriteEffects.None, 0.04f);

                    // Draw centered label with scaled font
                    float labelScale = 0.8f * this.ScaleFactor;
                    vec2 textSize = Fonts.Unifont.MeasureString(this._label) * labelScale;
                    vec2 center = new vec2(Bounds.X + Bounds.Width / 2f, Bounds.Y + Bounds.Height / 2f);
                    spb.DrawString(Fonts.Unifont, this._label, center, col.White,
                        0f, Fonts.Unifont.MeasureString(this._label) / 2f, labelScale, SpriteEffects.None, 0.05f);
                }
            }

            private class ToggleTextEntity : TextEntity<IWorldSceneData>
            {
                public bool IsVisible
                {
                    get => this.Visible;
                    set => this.Visible = value;
                }
            }

            private class ToggleLightTextButton : LightTextButton<IWorldSceneData>
            {
                public ToggleLightTextButton() { }
                public ToggleLightTextButton(string text) : base(text) { }

                public bool IsVisible
                {
                    get => this.Visible;
                    set => this.Visible = value;
                }

                public override void Update(IFrameEventArgs args)
                {
                    if (!this.Visible) return;
                    base.Update(args);
                }

                public override void Draw(IFrameEventArgs args)
                {
                    if (!this.Visible) return;
                    base.Draw(args);
                }
            }
        }
    }
}
