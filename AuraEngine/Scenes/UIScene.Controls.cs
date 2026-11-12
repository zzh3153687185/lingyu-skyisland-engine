using AuraEngine.AssetLoading;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Framework.SimpleControls;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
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
            private TextEntity<UISceneData> _worldEntryNotice = null!;
            public void ShowWorldEntryNotice(string message) => this._worldEntryNotice.Text = message;
            private LightTextButton
                _continue = null!,
                _createWorld = null!,
                _selectWorld = null!,
                _settings = null!,
                _mods = null!,
                _contributors = null!;

            // Slanted caption overlay for disabled Continue button
            private DisabledContinueOverlay? _disabledContinueOverlay = null;

            // Keyboard navigation state
            private int _selectedColumn = 0;  // 0 = left column, 1 = right column
            private int _selectedRow = 0;     // 0-2 for each column
            private bool _keyboardActive = false;  // True after first keyboard navigation input

            private SettingsPanel? _settingsPanel = null;
            private SelectWorldPanel? _selectWorldPanel = null;
            private CreateWorldPanel? _createWorldPanel = null;
            private ModPanel? _modPanel = null;
            private DeveloperPanel? _developerPanel = null;
            private ExitPanel? _exitPanel = null;

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                this.AddInstance(this._worldEntryNotice = new TextEntity<UISceneData>("")
                {
                    Surface = this.SceneData.SurfaceManager.Default,
                    Centre = new vec2(400, 459), Scale = .72f, Color = col.Gold,
                    ShadowColor = col.Black, ShadowOffset = vec2.One, Depth = .15f
                });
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
                    _continue.Alpha = 0f;  // Hide the Continue button
                    // Add artistic caption overlay
                    this._disabledContinueOverlay = new DisabledContinueOverlay(this._continue)
                    {
                        Surface = this.SceneData.SurfaceManager.Default
                    };
                    this.AddInstance(this._disabledContinueOverlay);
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

                // Create and add settings panel
                this._settingsPanel = new SettingsPanel();
                this._settingsPanel.PendingSettings = GlobalSettings.Instance.Clone();
                this._settingsPanel.BackClicked += (sender, args) => CloseSettings();
                this._settingsPanel.ApplyClicked += (sender, args) => ApplySettings();
                this._settingsPanel.ResetClicked += (sender, args) => ResetSettings();
                this.AddInstance(this._settingsPanel);

                // Sync UI to show current settings values
                this._settingsPanel.SyncFromSettings();
            }

            private void CloseSettings()
            {
                if (!this.SceneData.IsSettingsOpen) return;
                this.SceneData.IsSettingsOpen = false;

                // Mark settings panel for destruction
                if (this._settingsPanel != null)
                {
                    this._settingsPanel.MarkedForDestruction = true;
                    this._settingsPanel = null;
                }
            }

            private void ApplySettings()
            {
                // Sync UI values to settings, then save to disk
                if (this._settingsPanel != null)
                {
                    this._settingsPanel.SyncToSettings();
                    GlobalSettings.SaveInstance();
                }
            }

            private void ResetSettings()
            {
                // Reset settings to default values, update UI, and save to file
                if (this._settingsPanel != null)
                {
                    GlobalSettings.ResetToDefaults();
                    this._settingsPanel.SyncFromSettings();
                    GlobalSettings.SaveInstance();
                }
            }

            public void OpenSelectWorld()
            {
                if (this.SceneData.IsSelectWorldOpen || this.SceneData.IsSettingsOpen) return;
                // Continue's message belongs to the main menu.  The world list has
                // its own notice and must not draw over an earlier main-menu notice.
                this._worldEntryNotice.Text = "";
                this.SceneData.IsSelectWorldOpen = true;

                // Create and add world select panel
                this._selectWorldPanel = new SelectWorldPanel();
                this._selectWorldPanel.BackClicked += (sender, args) => CloseSelectWorld();
                this._selectWorldPanel.WorldLoadRequested += (settings) => LoadWorldFromPanel(settings);
                this._selectWorldPanel.LastPlayedWorldDeleted += (sender, args) => DisableContinueButton();
                this.AddInstance(this._selectWorldPanel);
            }

            private void CloseSelectWorld()
            {
                if (!this.SceneData.IsSelectWorldOpen) return;
                this.SceneData.IsSelectWorldOpen = false;

                // Mark world select panel for destruction
                if (this._selectWorldPanel != null)
                {
                    this._selectWorldPanel.MarkedForDestruction = true;
                    this._selectWorldPanel = null;
                }
            }

            private void LoadWorldFromPanel(WorldSettings settings)
            {
                // Close the panel (this will reset mirror/background via state change)
                this.SceneData.IsSelectWorldOpen = false;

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

                // Mark create world panel for destruction
                if (this._createWorldPanel != null)
                {
                    this._createWorldPanel.MarkedForDestruction = true;
                    this._createWorldPanel = null;
                }
            }

            private void CreateWorldFromPanel(CreateWorldConfig config)
            {
                // Close the panel (this will reset mirror/background via state change)
                this.SceneData.IsCreateWorldOpen = false;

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

                // Mark mods panel for destruction
                if (this._modPanel != null)
                {
                    this._modPanel.MarkedForDestruction = true;
                    this._modPanel = null;
                }
            }

            private void DeleteMod()
            {
                // TODO: Add confirmation dialog before deletion
                this._modPanel?.DeleteSelectedMod();
            }

            private void ImportMod()
            {
                // TODO: Open file dialog to import mod from archive
            }

            private void OpenDeveloper()
            {
                if (this.SceneData.IsAnyPanelOpen) return;
                this.SceneData.IsDeveloperOpen = true;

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

                // Mark developer panel for destruction
                if (this._developerPanel != null)
                {
                    this._developerPanel.MarkedForDestruction = true;
                    this._developerPanel = null;
                }
            }

            public void OpenExit()
            {
                if (this.SceneData.IsExitOpen) return;
                this.SceneData.IsExitOpen = true;

                // Create and add exit panel
                this._exitPanel = new ExitPanel();
                this._exitPanel.CancelClicked += (sender, args) => CloseExit();
                this._exitPanel.ExitClicked += (sender, args) => GameStates.ExitGame();
                this.AddInstance(this._exitPanel);
            }

            private void CloseExit()
            {
                this.SceneData.IsExitOpen = false;

                // Mark exit panel for destruction
                if (this._exitPanel != null)
                {
                    this._exitPanel.MarkedForDestruction = true;
                    this._exitPanel = null;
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

            /// <summary>
            /// Gets the button at the current keyboard selection position.
            /// </summary>
            private LightTextButton GetSelectedButton()
            {
                return (this._selectedColumn, this._selectedRow) switch
                {
                    (0, 0) => this._continue,
                    (0, 1) => this._createWorld,
                    (0, 2) => this._selectWorld,
                    (1, 0) => this._settings,
                    (1, 1) => this._mods,
                    (1, 2) => this._contributors,
                    _ => this._continue
                };
            }

            /// <summary>
            /// Activates the currently selected button via keyboard.
            /// </summary>
            private void ActivateSelectedButton()
            {
                LightTextButton btn = GetSelectedButton();
                if (!btn.InteractEnabled) return;

                Sounds.UIMenuTextClick.Play();

                switch ((this._selectedColumn, this._selectedRow))
                {
                    case (0, 0):
                        InteractHelper.Continue(SceneData);
                        break;
                    case (0, 1):
                        OpenCreateWorld();
                        break;
                    case (0, 2):
                        OpenSelectWorld();
                        break;
                    case (1, 0):
                        OpenSettings();
                        break;
                    case (1, 1):
                        OpenMods();
                        break;
                    case (1, 2):
                        OpenDeveloper();
                        break;
                }
            }

            /// <summary>
            /// Resets all button ForceHighlight states.
            /// </summary>
            private void ResetButtonHighlights()
            {
                this._continue.ForceHighlight = false;
                this._createWorld.ForceHighlight = false;
                this._selectWorld.ForceHighlight = false;
                this._settings.ForceHighlight = false;
                this._mods.ForceHighlight = false;
                this._contributors.ForceHighlight = false;
            }

            /// <summary>
            /// Disables the Continue button when the last played world is deleted.
            /// </summary>
            private void DisableContinueButton()
            {
                this._continue.InteractEnabled = false;
                this._continue.Alpha = 0f;  // Hide the Continue button
                // Add artistic caption overlay if not already present
                if (this._disabledContinueOverlay == null)
                {
                    this._disabledContinueOverlay = new DisabledContinueOverlay(this._continue)
                    {
                        Surface = this.SceneData.SurfaceManager.Default
                    };
                    this.AddInstance(this._disabledContinueOverlay);
                }
            }

            public override void Update(IFrameEventArgs args)
            {
                // Handle keyboard navigation when no panel is open
                if (!this.SceneData.IsAnyPanelOpen)
                {
                    // Activate keyboard mode on first arrow/enter press
                    if (GameStates.KeyInput.OnPress(Keys.Up) ||
                        GameStates.KeyInput.OnPress(Keys.Down) ||
                        GameStates.KeyInput.OnPress(Keys.Left) ||
                        GameStates.KeyInput.OnPress(Keys.Right))
                    {
                        this._keyboardActive = true;
                    }

                    if (this._keyboardActive)
                    {
                        // Up/Down navigation within column (with wraparound)
                        if (GameStates.KeyInput.OnPress(Keys.Up))
                        {
                            this._selectedRow = (this._selectedRow + 2) % 3;
                            Sounds.UIMenuTextClick.Play();
                        }
                        else if (GameStates.KeyInput.OnPress(Keys.Down))
                        {
                            this._selectedRow = (this._selectedRow + 1) % 3;
                            Sounds.UIMenuTextClick.Play();
                        }

                        // Left/Right to switch columns
                        if (GameStates.KeyInput.OnPress(Keys.Left) && this._selectedColumn != 0)
                        {
                            this._selectedColumn = 0;
                            Sounds.UIMenuTextClick.Play();
                        }
                        else if (GameStates.KeyInput.OnPress(Keys.Right) && this._selectedColumn != 1)
                        {
                            this._selectedColumn = 1;
                            Sounds.UIMenuTextClick.Play();
                        }

                        // Enter to activate selected button
                        if (GameStates.KeyInput.OnPress(Keys.Enter))
                        {
                            ActivateSelectedButton();
                        }
                    }

                    // Update button highlight states
                    ResetButtonHighlights();
                    if (this._keyboardActive)
                    {
                        GetSelectedButton().ForceHighlight = true;
                    }

                    // Escape to open exit confirmation panel
                    if (GameStates.KeyInput.OnPress(Keys.Escape))
                    {
                        OpenExit();
                    }
                }
                else
                {
                    // Keep keyboard mode active while panel is open, but hide button highlights
                    // This preserves navigation state when returning from panels
                    ResetButtonHighlights();
                }

                // The main-menu notice must not appear above any open panel or
                // reappear as stale feedback when the player returns to the menu.
                bool panelShowing = this.SceneData.IsAnyPanelOpen;
                this._worldEntryNotice.Visible = !panelShowing;
                if (panelShowing) this._worldEntryNotice.Text = "";

                this._title.Depth = 0.1f;
                if (args.SceneTime >= 50f)
                {
                    float step = args.TimeElapsed * 0.1f;

                    // Determine target positions based on panel state
                    bool panelOpen = this.SceneData.IsAnyPanelOpen;
                    bool exitOpen = this.SceneData.IsExitOpen;
                    // Title stays visible when exit panel is open, hidden for other panels
                    vec2 titleTarget = (panelOpen && !exitOpen) ? new vec2(400, -100) : new vec2(400, 97);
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

            /// <summary>
            /// Overlay that displays an artistic multi-line caption when the Continue button is disabled.
            /// </summary>
            private class DisabledContinueOverlay : GameEntity<UISceneData>
            {
                private static readonly string[] _captions =
                [
                    MenuLocalization.UIContinueDisabled1,
                    MenuLocalization.UIContinueDisabled2,
                    MenuLocalization.UIContinueDisabled3,
                    MenuLocalization.UIContinueDisabled4
                ];

                private readonly LightTextButton _continueButton;
                private readonly string _caption;
                private float _alpha = 0f;

                public DisabledContinueOverlay(LightTextButton continueButton)
                {
                    this._continueButton = continueButton;
                    // Randomly select a caption
                    this._caption = _captions[Random.Shared.Next(_captions.Length)];
                }

                public override void Update(IFrameEventArgs args)
                {
                    // Fade in the overlay
                    this._alpha = Lerp(this._alpha, 1f, args.TimeElapsed * 0.1f);
                }

                public override void Draw(IFrameEventArgs args)
                {
                    AuraSpriteBatch spb = GameStates.Global.SpriteBatch;
                    FontWrapper font = Fonts.Unifont;

                    vec2 textSize = font.MeasureString(this._caption);
                    vec2 centre = this._continueButton.Centre;

                    // Draw the multi-line caption with shadow
                    float scale = 0.65f;
                    col textColor = new col(0.6f, 0.55f, 0.5f, this._alpha);
                    col shadowColor = new col(0.1f, 0.1f, 0.1f, this._alpha * 0.6f);

                    // Shadow
                    spb.DrawString(
                        font,
                        this._caption,
                        centre + new vec2(1.5f, 1.5f),
                        shadowColor,
                        0f,
                        textSize / 2f,
                        scale,
                        SpriteEffects.None,
                        0.09f,
                        null
                    );

                    // Main text
                    spb.DrawString(
                        font,
                        this._caption,
                        centre,
                        textColor,
                        0f,
                        textSize / 2f,
                        scale,
                        SpriteEffects.None,
                        0.095f,
                        null
                    );
                }
            }
        }
    }
}
