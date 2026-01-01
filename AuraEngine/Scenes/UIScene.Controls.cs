using AuraEngine.AssetLoading;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Framework.SimpleControls;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.IO;
using System.Threading.Tasks;
using AuraEngine.Framework;
using AuraEngine.Sandbox;
using AuraEngine.Profile;
using AuraEngine.Scenes.Worlds;

namespace AuraEngine.Scenes
{
    public sealed partial class UIScene
    {
        private class Controls : GameObject<UISceneData>
        {
#if FALSE
            private bool _buttonInitialized = false;

            private Button? _playButton, _wikiButton, _settingsButton, _creditsButton;
            private Button[] _buttons = [];

            private bool _down = false;
#endif

#if FALSE
            private void InitializeButton()
            {
                var surfDefault = this.SceneData.SurfaceManager.Default;
                this._playButton = new Button(new vec2(210, 170), new rect(14, 46, 62, 62))
                {
                    Surface = surfDefault
                };
                this._wikiButton = new Button(new vec2(320, 312), new rect(92, 46, 62, 62))
                {
                    Surface = surfDefault
                };
                this._settingsButton = new Button(new vec2(480, 312), new rect(92, 120, 62, 62))
                {
                    Surface = surfDefault
                };
                this._creditsButton = new Button(new vec2(590, 170), new rect(92, 194, 62, 62))
                {
                    Surface = surfDefault
                };
                this._buttons = [this._playButton, this._wikiButton, this._settingsButton, this._creditsButton];
                for (int i = 0; i < 4; i++)
                {
                    Button cur = this._buttons[i];
                    this.RunAfter(i * 8f + 30f, () => this.AddInstance(cur));
                    cur.LeftClick += this.MoveDown;
                }
            }

            private void MoveDown(object? sender, IGameEventArgs e)
            {
                this._down = true;
                GameStates.Global.GameSettings.EscQuit = false;
            }
            private void MoveUp(object? _, IGameEventArgs __)
            {
                this._down = false;
                this.RunWhen(_ => !GameStates.KeyInput.Hold(Keys.Escape), () =>
                {
                    GameStates.Global.GameSettings.EscQuit = true;
                });
            }

            private float yRoll = 0.0f;

            public override void Update(IFrameEventArgs args)
            {
                float alp = GameStates.Global.GameSettings.MasterAlpha;
                alp = MathF.Min(1.0f, alp + args.TimeElapsed / 20f);
                GameStates.Global.GameSettings.MasterAlpha = alp;

                if (this._down && GameStates.KeyInput.OnPress(Keys.Escape))
                {
                    this.MoveUp(this, args);
                }

#if DEBUG
                // debug reset
                if (GameStates.KeyInput.Hold(Keys.LeftControl) && GameStates.KeyInput.OnPress(Keys.R))
                {
                    List<IGameObject> children = [];
                    this.Extract(children);
                    this._down = false;
                    foreach (var child in children)
                    {
                        if (child == this) continue;
                        child.InstanceDestroy(args);
                    }
                    this._buttonInitialized = false;
                }
#endif
                if (alp >= 0.99f && !this._buttonInitialized)
                {
                    this._buttonInitialized = true;
                    this.InitializeButton();
                }

                this.yRoll = Lerp(this.yRoll, this._down ? -320f : 0f, args.TimeElapsed * 0.19f);
                this.SceneData.SurfaceManager.Default.Transform = Matrix.CreateTranslation(0f, this.yRoll, 0f);
            }
#endif
            private ImageEntity _title = null!;
            private LightTextButton
                _continue = null!,
                _createWorld = null!,
                _selectWorld = null!,
                _settings = null!,
                _mods = null!,
                _contributors = null!;

            private SettingsPanel? _settingsPanel = null;
            private SelectWorldPanel? _selectWorldPanel = null;
            private CreateWorldPanel? _createWorldPanel = null;
            private ModPanel? _modPanel = null;
            private DeveloperPanel? _developerPanel = null;

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                this.AddInstance(this._title = new ImageEntity(Textures.TitleUI)
                {
                    Surface = this.SceneData.SurfaceManager.Default,
                    Centre = new vec2(400, -100)
                });
                this.AddInstance(this._continue = new LightTextButton(MenuLocalization.UIContinue)
                {
                    Surface = this.SceneData.SurfaceManager.Default,
                    Centre = new vec2(-300, 240),
                });
                if (GlobalProfile.Instance.LastPlayedWorld.IsNullOrEmpty())
                {
                    _continue.InteractEnabled = false;
                    this._continue.MouseOffTextColor = col.Silver;
                    this._continue.MouseOnTextColor = col.Silver;
                }
                _continue.LeftClick += (obj, args) =>
                {
                    InteractHelper.Continue(SceneData);
                };
                this.AddInstance(this._createWorld = new LightTextButton(MenuLocalization.UINewWorld)
                {
                    Surface = this.SceneData.SurfaceManager.Default,
                    Centre = new vec2(-300, 300),
                });
                _createWorld.LeftClick += (obj, args) => OpenCreateWorld();
                this.AddInstance(this._selectWorld = new LightTextButton(MenuLocalization.UIWorldsList)
                {
                    Surface = this.SceneData.SurfaceManager.Default,
                    Centre = new vec2(-300, 360),
                });
                // After left click select world, open the world select panel
                _selectWorld.LeftClick += (obj, args) => OpenSelectWorld();
                this.AddInstance(this._settings = new LightTextButton(MenuLocalization.UISettings)
                {
                    Surface = this.SceneData.SurfaceManager.Default,
                    Centre = new vec2(800 + 300, 240),
                });
                this._settings.LeftClick += (obj, args) => OpenSettings();
                this.AddInstance(this._mods = new LightTextButton(MenuLocalization.UIMods)
                {
                    Surface = this.SceneData.SurfaceManager.Default,
                    Centre = new vec2(800 + 300, 300),
                });
                this._mods.LeftClick += (obj, args) => OpenMods();
                this.AddInstance(this._contributors = new LightTextButton(MenuLocalization.UIContributors)
                {
                    Surface = this.SceneData.SurfaceManager.Default,
                    Centre = new vec2(800 + 300, 360),
                });
                this._contributors.LeftClick += (obj, args) => OpenDeveloper();
                this.Extract().Foreach(s =>
                {
                    if (s is LightTextButton bt) bt.Scale = 1f;
                });
            }

            private void OpenSettings()
            {
                if (this.SceneData.IsSettingsOpen || this.SceneData.IsSelectWorldOpen) return;
                this.SceneData.IsSettingsOpen = true;

                // Move mirror to center of LEFT 25% area (x=100) and background to the left
                // Mirror base position is x=400, so delta of -300 moves it to x=100
                // This is symmetrical to SelectWorldPanel which moves mirror to the right
                this.SceneData.Paint.TargetDelta = new vec2(-300, 100f);
                this.SceneData.Background.TargetOffset = new vec2(-300, 0);

                // Create and add settings panel
                this._settingsPanel = new SettingsPanel();
                this._settingsPanel.BackClicked += (sender, args) => CloseSettings();
                this._settingsPanel.ApplyClicked += (sender, args) => ApplySettings();
                this._settingsPanel.ResetClicked += (sender, args) => ResetSettings();
                this.AddInstance(this._settingsPanel);
            }

            private void CloseSettings()
            {
                if (!this.SceneData.IsSettingsOpen) return;
                this.SceneData.IsSettingsOpen = false;

                // Move mirror and background back to center
                this.SceneData.Paint.TargetDelta = new vec2(0, 100f);
                this.SceneData.Background.TargetOffset = vec2.Zero;

                // Mark settings panel for destruction
                if (this._settingsPanel != null)
                {
                    this._settingsPanel.MarkedForDestruction = true;
                    this._settingsPanel = null;
                }
            }

            private void ApplySettings()
            {
                // Copy pending settings to actual game settings
                // This is a placeholder - actual implementation will depend on game settings structure
                if (this._settingsPanel != null)
                {
                    SettingsData pending = this._settingsPanel.PendingSettings;
                    // TODO: Apply pending settings to the game
                }
            }

            private void ResetSettings()
            {
                // Reset pending settings to match current game settings
                if (this._settingsPanel != null)
                {
                    // TODO: Copy current game settings to pending settings
                    this._settingsPanel.PendingSettings = new SettingsData();
                }
            }

            public void OpenSelectWorld()
            {
                if (this.SceneData.IsSelectWorldOpen || this.SceneData.IsSettingsOpen) return;
                this.SceneData.IsSelectWorldOpen = true;

                // Move mirror to center of right 25% area (x=700) and background to the right
                this.SceneData.Paint.TargetDelta = new vec2(300, 100f);
                this.SceneData.Background.TargetOffset = new vec2(300, 0);

                // Create and add world select panel
                this._selectWorldPanel = new SelectWorldPanel();
                this._selectWorldPanel.BackClicked += (sender, args) => CloseSelectWorld();
                this._selectWorldPanel.WorldLoadRequested += (settings) => LoadWorldFromPanel(settings);
                this.AddInstance(this._selectWorldPanel);
            }

            private void CloseSelectWorld()
            {
                if (!this.SceneData.IsSelectWorldOpen) return;
                this.SceneData.IsSelectWorldOpen = false;

                // Move mirror and background back to center
                this.SceneData.Paint.TargetDelta = new vec2(0, 100f);
                this.SceneData.Background.TargetOffset = vec2.Zero;

                // Mark world select panel for destruction
                if (this._selectWorldPanel != null)
                {
                    this._selectWorldPanel.MarkedForDestruction = true;
                    this._selectWorldPanel = null;
                }
            }

            private void LoadWorldFromPanel(WorldSettings settings)
            {
                // Move mirror back to center, but keep buttons hidden (don't set IsSelectWorldOpen = false)
                this.SceneData.Paint.TargetDelta = new vec2(0, 100f);
                this.SceneData.Background.TargetOffset = vec2.Zero;

                // Mark panel for destruction
                if (this._selectWorldPanel != null)
                {
                    this._selectWorldPanel.MarkedForDestruction = true;
                    this._selectWorldPanel = null;
                }

                // Start loading world in background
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

                // Wait for the mirror to be close to center position (delta < 50 pixels)
                // before applying the effect
                this.RunWhen(_ => MathF.Abs(this.SceneData.Paint.CentrePosition.X - 400f) < 50f, () =>
                {
                    // Apply the into-world effect
                    this.SceneData.IntoWorldEffect.ApplyEffect();

                    // Fade out music
                    this.SceneData.EasingManager.Create(30, 1.0f, 0.0f)
                        .Run(s => this.SceneData.BackgroundMusic.Volume = s)
                        .RunAfterDestroyed((obj, a) =>
                        {
                            this.SceneData.BackgroundMusic.Stop();
                            this.SceneData.BackgroundMusic.Dispose();
                        });

                    this.RunAfter(50, () => Sounds.UIMenuIntoWorld.Play());

                    this.RunAfter(200, () =>
                    {
                        this.RunWhen(_ => world != null, () =>
                        {
                            GlobalProfile.Instance.LastPlayedWorld = settings.DirectoryName;
                            GlobalProfile.SaveInstance();
                            GameStates.ChangeScene(new WorldScene(world));
                        });
                        this.RunWhen(_ => loadException != null, () =>
                        {
                            throw loadException!;
                        });
                    });
                });
            }

            public void OpenCreateWorld()
            {
                if (this.SceneData.IsAnyPanelOpen) return;
                this.SceneData.IsCreateWorldOpen = true;

                // Move mirror to center of right 25% area (x=700) and background to the right
                this.SceneData.Paint.TargetDelta = new vec2(300, 100f);
                this.SceneData.Background.TargetOffset = new vec2(300, 0);

                // Create and add create world panel
                this._createWorldPanel = new CreateWorldPanel
                {
                    Surface = this.SceneData.SurfaceManager.Default
                };
                this._createWorldPanel.BackClicked += (sender, args) => CloseCreateWorld();
                this._createWorldPanel.WorldCreateRequested += (config) => CreateWorldFromPanel(config);
                this.AddInstance(this._createWorldPanel);
            }

            private void CloseCreateWorld()
            {
                if (!this.SceneData.IsCreateWorldOpen) return;
                this.SceneData.IsCreateWorldOpen = false;

                // Move mirror and background back to center
                this.SceneData.Paint.TargetDelta = new vec2(0, 100f);
                this.SceneData.Background.TargetOffset = vec2.Zero;

                // Mark create world panel for destruction
                if (this._createWorldPanel != null)
                {
                    this._createWorldPanel.MarkedForDestruction = true;
                    this._createWorldPanel = null;
                }
            }

            private void CreateWorldFromPanel(CreateWorldConfig config)
            {
                // Move mirror back to center, but keep buttons hidden (don't set IsCreateWorldOpen = false)
                this.SceneData.Paint.TargetDelta = new vec2(0, 100f);
                this.SceneData.Background.TargetOffset = vec2.Zero;

                // Mark panel for destruction
                if (this._createWorldPanel != null)
                {
                    this._createWorldPanel.MarkedForDestruction = true;
                    this._createWorldPanel = null;
                }

                // Start creating world in background
                World? world = null!;
                Exception? createException = null;
                Task.Run(() =>
                {
#if !DEBUG
                    try
                    {
#endif
                        string inputName = config.WorldName;
                        if (inputName.IsNullOrEmpty()) inputName = "world_";

                        // Create directory name from world name + timestamp
                        string directoryName =
                            inputName.Replace(' ', '_').Replace(Path.PathSeparator, '_') +
                            DateTime.Now.ToString("yyyyMMdd_HHmmss");
                        try
                        {
                            Directory.CreateDirectory(Path.Combine(FileBuffer.ProfileDirectory, FileBuffer.WorldDirectory, directoryName));
                        }
                        catch
                        {
                            directoryName = "world_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
                            Directory.CreateDirectory(Path.Combine(FileBuffer.ProfileDirectory, FileBuffer.WorldDirectory, directoryName));
                        }

                        world = new World(new WorldSettings(directoryName)
                        {
                            DisplayName = config.WorldName,
                            Difficulty = config.Difficulty,
                            Seeds = new WorldSeed() { ChunkSeed = config.Seed }
                        });
#if !DEBUG
                    }
                    catch (Exception ex)
                    {
                        createException = ex;
                    }
#endif
                });

                // Wait for the mirror to be close to center position (delta < 50 pixels)
                // before applying the effect
                this.RunWhen(_ => MathF.Abs(this.SceneData.Paint.CentrePosition.X - 400f) < 50f, () =>
                {
                    // Apply the into-world effect
                    this.SceneData.IntoWorldEffect.ApplyEffect();

                    // Fade out music
                    this.SceneData.EasingManager.Create(30, 1.0f, 0.0f)
                        .Run(s => this.SceneData.BackgroundMusic.Volume = s)
                        .RunAfterDestroyed((obj, a) =>
                        {
                            this.SceneData.BackgroundMusic.Stop();
                            this.SceneData.BackgroundMusic.Dispose();
                        });

                    this.RunAfter(50, () => Sounds.UIMenuIntoWorld.Play());

                    this.RunAfter(200, () =>
                    {
                        this.RunWhen(_ => world != null, () =>
                        {
                            GlobalProfile.Instance.LastPlayedWorld = world.Settings.DirectoryName;
                            GlobalProfile.SaveInstance();
                            GameStates.ChangeScene(new WorldScene(world));
                        });
                        this.RunWhen(_ => createException != null, () =>
                        {
                            throw createException!;
                        });
                    });
                });
            }

            private void OpenMods()
            {
                if (this.SceneData.IsAnyPanelOpen) return;
                this.SceneData.IsModsOpen = true;

                // Move mirror to center of LEFT 25% area (x=100) and background to the left
                // This is symmetrical to SelectWorldPanel which moves mirror to the right
                this.SceneData.Paint.TargetDelta = new vec2(-300, 100f);
                this.SceneData.Background.TargetOffset = new vec2(-300, 0);

                // Create and add mods panel
                this._modPanel = new ModPanel();
                this._modPanel.BackClicked += (sender, args) => CloseMods();
                this._modPanel.DeleteClicked += (sender, args) => DeleteMod();
                this._modPanel.ImportClicked += (sender, args) => ImportMod();
                this.AddInstance(this._modPanel);
            }

            private void CloseMods()
            {
                if (!this.SceneData.IsModsOpen) return;
                this.SceneData.IsModsOpen = false;

                // Move mirror and background back to center
                this.SceneData.Paint.TargetDelta = new vec2(0, 100f);
                this.SceneData.Background.TargetOffset = vec2.Zero;

                // Mark mods panel for destruction
                if (this._modPanel != null)
                {
                    this._modPanel.MarkedForDestruction = true;
                    this._modPanel = null;
                }
            }

            private void DeleteMod()
            {
                // TODO: Delete selected mod
            }

            private void ImportMod()
            {
                // TODO: Import mod from file
            }

            private void OpenDeveloper()
            {
                if (this.SceneData.IsAnyPanelOpen) return;
                this.SceneData.IsDeveloperOpen = true;

                // Move mirror to center of LEFT 25% area (x=100) and background to the left
                // This is symmetrical to SelectWorldPanel which moves mirror to the right
                this.SceneData.Paint.TargetDelta = new vec2(-300, 100f);
                this.SceneData.Background.TargetOffset = new vec2(-300, 0);

                // Create and add developer panel
                this._developerPanel = new DeveloperPanel();
                this._developerPanel.BackClicked += (sender, args) => CloseDeveloper();
                this._developerPanel.GithubClicked += (sender, args) => OpenGithubPage();
                this.AddInstance(this._developerPanel);
            }

            private void CloseDeveloper()
            {
                if (!this.SceneData.IsDeveloperOpen) return;
                this.SceneData.IsDeveloperOpen = false;

                // Move mirror and background back to center
                this.SceneData.Paint.TargetDelta = new vec2(0, 100f);
                this.SceneData.Background.TargetOffset = vec2.Zero;

                // Mark developer panel for destruction
                if (this._developerPanel != null)
                {
                    this._developerPanel.MarkedForDestruction = true;
                    this._developerPanel = null;
                }
            }

            private void OpenGithubPage()
            {
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "https://github.com/Undertale-T-mas/AuraEngine",
                        UseShellExecute = true
                    });
                }
                catch
                {
                    // Silently fail if unable to open browser
                }
            }

            public override void Update(IFrameEventArgs args)
            {
                this._title.Depth = 0.1f;
                if (args.SceneTime >= 50f)
                {
                    float step = args.TimeElapsed * 0.1f;

                    // Determine target positions based on panel state
                    bool panelOpen = this.SceneData.IsAnyPanelOpen;
                    vec2 titleTarget = panelOpen ? new vec2(400, -100) : new vec2(400, 97);
                    vec2 continueTarget = panelOpen ? new vec2(-300, 240) : new vec2(156, 240);
                    vec2 createWorldTarget = panelOpen ? new vec2(-300, 300) : new vec2(156, 300);
                    vec2 selectWorldTarget = panelOpen ? new vec2(-300, 360) : new vec2(156, 360);
                    vec2 settingsTarget = panelOpen ? new vec2(800 + 300, 240) : new vec2(800 - 156, 240);
                    vec2 modsTarget = panelOpen ? new vec2(800 + 300, 300) : new vec2(800 - 156, 300);
                    vec2 contributorsTarget = panelOpen ? new vec2(800 + 300, 360) : new vec2(800 - 156, 360);

                    this._title.Centre = vec2.Lerp(this._title.Centre, titleTarget, step);
                    this._continue.Centre = vec2.Lerp(this._continue.Centre, continueTarget, step);
                    this._createWorld.Centre = vec2.Lerp(this._createWorld.Centre, createWorldTarget, step);
                    this._selectWorld.Centre = vec2.Lerp(this._selectWorld.Centre, selectWorldTarget, step);
                    this._settings.Centre = vec2.Lerp(this._settings.Centre, settingsTarget, step);
                    this._mods.Centre = vec2.Lerp(this._mods.Centre, modsTarget, step);
                    this._contributors.Centre = vec2.Lerp(this._contributors.Centre, contributorsTarget, step);
                }
            }
        }
    }
}