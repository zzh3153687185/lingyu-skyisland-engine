using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Audio;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Framework.SimpleControls;
using AuraEngine.Sandbox;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.IO;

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
            private TextEntity<IWorldSceneData> _labelOnlinePlayers = null!;

            // Right column buttons (all 6 buttons now in right column)
            private LightTextButton<IWorldSceneData> _back = null!;
            private LightTextButton<IWorldSceneData> _tasks = null!;
            private LightTextButton<IWorldSceneData> _statistics = null!;
            private LightTextButton<IWorldSceneData> _settings = null!;
            private LightTextButton<IWorldSceneData> _mod = null!;
            private LightTextButton<IWorldSceneData> _save = null!;

            // Map placeholder (middle column)
            private PlaceholderBox _mapPlaceholder = null!;

            // World info (middle column, above map)
            private TextEntity<IWorldSceneData> _worldName = null!;
            private TextEntity<IWorldSceneData> _worldDifficulty = null!;

            // Online players (left column)
            private PlaceholderBox _playersPlaceholder = null!;

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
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
                this._labelOnlinePlayers = new TextEntity<IWorldSceneData>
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
                this._back = new LightTextButton<IWorldSceneData>(MenuLocalization.EscapeMenuBack)
                {
                    Surface = surf,
                    Scale = BASE_BUTTON_SCALE
                };
                this.AddInstance(this._back);

                this._tasks = new LightTextButton<IWorldSceneData>(MenuLocalization.EscapeMenuTasks)
                {
                    Surface = surf,
                    Scale = BASE_BUTTON_SCALE
                };
                this.AddInstance(this._tasks);

                this._statistics = new LightTextButton<IWorldSceneData>(MenuLocalization.EscapeMenuStatistic)
                {
                    Surface = surf,
                    Scale = BASE_BUTTON_SCALE
                };
                this.AddInstance(this._statistics);

                this._settings = new LightTextButton<IWorldSceneData>(MenuLocalization.EscapeMenuSettings)
                {
                    Surface = surf,
                    Scale = BASE_BUTTON_SCALE
                };
                this.AddInstance(this._settings);

                this._mod = new LightTextButton<IWorldSceneData>(MenuLocalization.EscapeMenuMod)
                {
                    Surface = surf,
                    Scale = BASE_BUTTON_SCALE
                };
                this.AddInstance(this._mod);

                this._save = new LightTextButton<IWorldSceneData>(MenuLocalization.EscapeMenuSave)
                {
                    Surface = surf,
                    Scale = BASE_BUTTON_SCALE
                };
                this.AddInstance(this._save);

                // Map placeholder (middle column)
                this._mapPlaceholder = new PlaceholderBox(MenuLocalization.EscapeMenuMapPlaceholder)
                {
                    Surface = surf,
                };
                this.AddInstance(this._mapPlaceholder);

                // World info (middle column, above map)
                this._worldName = new TextEntity<IWorldSceneData>
                {
                    Surface = surf,
                    Scale = 0.85f,
                    Color = col.White,
                    ShadowColor = col.Black,
                    ShadowOffset = vec2.One * 1.5f,
                    Depth = 0.1f,
                };
                this.AddInstance(this._worldName);

                this._worldDifficulty = new TextEntity<IWorldSceneData>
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
                this._playersPlaceholder = new PlaceholderBox(MenuLocalization.EscapeMenuPlayersPlaceholder)
                {
                    Surface = surf,
                };
                this.AddInstance(this._playersPlaceholder);

                // Back button resumes gameplay
                this._back.LeftClick += (_, args) => this.MoveBack(new FrameEventArgs(args.SceneTime, 0f));

                // Save button saves world and returns to main menu
                this._save.LeftClick += (_, args) => this.SaveAndQuit();
            }

            private void SaveAndQuit()
            {
                // Dispose world (saves all data)
                this.SceneData.World.Dispose();

                // Create background music for UIScene
                string musicPath = Musics.MusicHeavenAwaits ?? Path.Combine("Content", "Musics", "heaven_awaits.ogg");
                DynamicSongFactory musicFactory = new(musicPath);
                DynamicSong music = musicFactory.CreateInstance();
                music.Play();

                // Navigate to UIScene
                GameStates.ChangeScene(new UIScene(new BackgroundMusicData(music)));
            }

            /// <summary>
            /// Simple implementation of IBackgroundMusicData for passing to UIScene.
            /// </summary>
            private class BackgroundMusicData : IBackgroundMusicData
            {
                public DynamicSong? BackgroundMusic { get; }

                public BackgroundMusicData(DynamicSong music)
                {
                    this.BackgroundMusic = music;
                }
            }

            private record FrameEventArgs(float SceneTime, float TimeElapsed) : IFrameEventArgs { }

            private vec2 _oldResolution = vec2.Zero;

            private void ResetPage(vec2 resolution)
            {
                this._oldResolution = resolution;
                ISurface surf = this.SceneData.SurfaceManager.EscapeUI;

                // Calculate scale factor based on current resolution vs reference
                float scaleFactor = MathF.Min(resolution.X / REF_WIDTH, resolution.Y / REF_HEIGHT);

                // Update background overlay resolution
                this._backgroundOverlay.Resolution = resolution;

                // Update scales for title and buttons
                this._labelTitle.Scale = BASE_TITLE_SCALE * scaleFactor;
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

            public override void Update(IFrameEventArgs args)
            {
                // Handle Enter key to save and quit
                if (GameStates.KeyInput.OnPress(Keys.Enter))
                {
                    this.SaveAndQuit();
                    return;
                }

                // Update title based on time flow state
                this._labelTitle.Text = this.SceneData.SyncInteractManager.TimeInteracter.TimeFlow ?
                    MenuLocalization.EscapeMenuTitleTimeFlow : MenuLocalization.EscapeMenuTitleTimePause;

                // Update world info from world settings
                var settings = this.SceneData.World.Settings;
                this._worldName.Text = string.IsNullOrEmpty(settings.DisplayName)
                    ? settings.DirectoryName
                    : settings.DisplayName;
                this._worldDifficulty.Text = GetDifficultyText(settings.Difficulty);

                ISurface surf = this.SceneData.SurfaceManager.EscapeUI;
                vec2 resolution = surf.XY(1f, 1f);
                if (resolution != this._oldResolution)
                {
                    this.ResetPage(resolution);
                }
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

            public override void Activate(IEscapePageActivateArgs args)
            {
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
                    int screenWidth = (int)Resolution.X;
                    int screenHeight = (int)Resolution.Y;
                    int gradientSteps = 100;

                    for (int i = 0; i < gradientSteps; i++)
                    {
                        int x = screenWidth * i / gradientSteps;
                        int nextX = screenWidth * (i + 1) / gradientSteps;
                        int width = nextX - x;

                        // t goes from 0 (left edge) to 1 (right edge)
                        float t = (float)i / gradientSteps;

                        // Color interpolates from brown (t=0) to black (t=1)
                        float r = BrownR * (1f - t);
                        float g = BrownG * (1f - t);
                        float b = BrownB * (1f - t);

                        // Alpha strongest at edges, fading toward center
                        // |t - 0.5| gives 0.5 at edges, 0 at center
                        // Multiply by 2 to get 1 at edges, 0 at center
                        float alpha = BaseAlpha * 2f * MathF.Abs(t - 0.5f);
                        col color = new col(r, g, b, alpha);

                        rect area = new rect(x, 0, width, screenHeight);
                        spb.Draw(Textures.PixUnit, area, null, color, 0f, vec2.Zero, vec2.One,
                            SpriteEffects.None, 0.02f);
                    }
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
        }
    }
}
