using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using AuraEngine.AssetLoading;
using AuraEngine.Framework;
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
    /// Configuration for creating a new world.
    /// </summary>
    public class CreateWorldConfig
    {
        public string WorldName { get; set; } = string.Empty;
        public SeedType Seed { get; set; }
        public WorldDifficulty Difficulty { get; set; }
    }

    /// <summary>
    /// World creation panel that slides in from the left of the UIScene.
    /// Takes up 75% of the screen width with mirror on the right 25%.
    /// Layout: 21% title, 8 rows × 7% content, 8% empty, 7% toolbar, 8% empty.
    /// </summary>
    private class CreateWorldPanel : GameEntity<UISceneData>
    {
        private const float SCREEN_WIDTH = 800f;
        private const float SCREEN_HEIGHT = 480f;
        private const float LEFT_AREA_WIDTH = 600f; // 75% of 800

        // Layout constants - 5% margin on each side = 40px
        private const float CONTENT_LEFT = 40f;   // 5% of 800
        private const float CONTENT_RIGHT = 560f; // 600 - 40
        private const float INPUT_LEFT = 80f;     // 10% of 800, inputs have extra 5% margin

        private static readonly col _panelBackground = new(0.12f, 0.08f, 0.06f, 1f);

        // Vertical layout: same as SelectWorldPanel
        // Title: 0-21%, center at 10.5%
        // Row 1: 21%-28%, center at 24.5% - Name label
        // Row 2: 28%-35%, center at 31.5% - Name input
        // Row 3: 35%-42%, center at 38.5% - EMPTY
        // Row 4: 42%-49%, center at 45.5% - Seed label
        // Row 5: 49%-56%, center at 52.5% - Seed input
        // Row 6: 56%-63%, center at 59.5% - EMPTY
        // Row 7: 63%-70%, center at 66.5% - Difficulty label
        // Row 8: 70%-77%, center at 73.5% - Difficulty buttons
        // Empty: 77%-85%
        // Toolbar: 85%-92%, center at 88.5%
        // Empty: 92%-100%

        // Difficulty button X positions: 20%, 25%, 20% of screen width
        // Starting at 5% margin (40px)
        private const float EXPLORER_X = 120f;   // 40 + 80 (center of 40-200)
        private const float BALANCED_X = 300f;   // 200 + 100 (center of 200-400)
        private const float CHALLENGER_X = 480f; // 400 + 80 (center of 400-560)

        // Toolbar positions: Back 25% (0-200), Create 50% (200-600)
        private const float BACK_X = 100f;    // center of 0-200
        private const float CREATE_X = 400f;  // center of 200-600

        private BackgroundLeftOverlay _backgroundOverlay = null!;

        private TextEntity<UISceneData> _title = null!;
        private TextEntity<UISceneData> _labelNaming = null!;
        private TextEntity<UISceneData> _labelSeed = null!;
        private TextEntity<UISceneData> _labelDifficulty = null!;

        private InputBox _boxNaming = null!;
        private InputBox _boxSeed = null!;
        private DifficultyPanel _difficultyPanel = null!;

        private LightTextButton<UISceneData> _backButton = null!;
        private LightTextButton<UISceneData> _createButton = null!;

        private readonly List<InputBox> _inputBoxes = [];
        private bool _interactionLocked;

        private CreateWorldConfig _config = new();

        /// <summary>
        /// Set to true to mark this panel for destruction on next update.
        /// </summary>
        public bool MarkedForDestruction { get; set; } = false;

        /// <summary>
        /// Fired when the Back button is clicked.
        /// </summary>
        public event GameEventHandler<IGameEventArgs>? BackClicked;

        /// <summary>
        /// Fired when a world should be created. The panel will close first, then the effect plays.
        /// </summary>
        public event Action<CreateWorldConfig>? WorldCreateRequested;

        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);

            ISurface surface = this.SceneData.SurfaceManager.Default;

            // Create background overlay that draws the gradient
            this._backgroundOverlay = new BackgroundLeftOverlay(_panelBackground, LEFT_AREA_WIDTH * 1.0f / SCREEN_WIDTH)
            {
                Surface = surface
            };
            this.AddInstance(this._backgroundOverlay);

            // Title at 10.5% height (center of 21% area), left aligned
            // Using 5% of width as left margin = 40px
            string titleText = MenuLocalization.CreateWizardTitle ?? "Create World";
            this._title = new TextEntity<UISceneData>(titleText)
            {
                Surface = surface,
                Centre = new vec2(-300, SCREEN_HEIGHT * 0.105f), // Start off-screen left
                Scale = 1f,
                Color = col.White,
                ShadowColor = new col(0.1f, 0.1f, 0.1f, 1f),
                ShadowOffset = vec2.One * 2f,
                Depth = 0.1f
            };
            this._title.Anchor = new vec2(0, this._title.Font.MeasureString(titleText).Y * 0.5f);
            this.AddInstance(this._title);

            // Row 1 (21%-28%): Name label, Scale 0.85 (same as world time)
            string namingText = MenuLocalization.CreateWizardNaming ?? "World Name";
            this._labelNaming = new TextEntity<UISceneData>(namingText)
            {
                Surface = surface,
                Centre = new vec2(-300, SCREEN_HEIGHT * 0.245f), // 21% + 3.5%
                Scale = 0.65f,
                Color = col.White,
                ShadowColor = new col(0.1f, 0.1f, 0.1f, 0.8f),
                ShadowOffset = vec2.One * 1.5f,
                Depth = 0.1f
            };
            // Vertically center within row
            this._labelNaming.Anchor = new vec2(0, this._labelNaming.Font.MeasureString(namingText).Y * 0.5f);
            this.AddInstance(this._labelNaming);

            // Row 2 (28%-35%): Name input, smaller scale to fit within bounds
            this._boxNaming = new InputBox()
            {
                Surface = surface,
                Bound = new rect(INPUT_LEFT, SCREEN_HEIGHT * 0.28f, CONTENT_RIGHT - INPUT_LEFT, SCREEN_HEIGHT * 0.07f - 4),
                ShadowColor = new col(0.1f, 0.1f, 0.1f),
                ShadowOffset = vec2.One * 1f,
                Scale = 0.65f
            };
            this.AddInstance(this._boxNaming);
            this._inputBoxes.Add(this._boxNaming);

            // Row 4 (42%-49%): Seed label, Scale 0.85
            string seedText = MenuLocalization.CreateWizardSeed ?? "Seed";
            this._labelSeed = new TextEntity<UISceneData>(seedText)
            {
                Surface = surface,
                Centre = new vec2(-300, SCREEN_HEIGHT * 0.455f), // 42% + 3.5%
                Scale = 0.65f,
                Color = col.White,
                ShadowColor = new col(0.1f, 0.1f, 0.1f, 0.8f),
                ShadowOffset = vec2.One * 1.5f,
                Depth = 0.1f
            };
            // Vertically center within row
            this._labelSeed.Anchor = new vec2(0, this._labelSeed.Font.MeasureString(seedText).Y * 0.5f);
            this.AddInstance(this._labelSeed);

            // Row 5 (49%-56%): Seed input, smaller scale to fit within bounds
            this._boxSeed = new InputBox()
            {
                Surface = surface,
                Bound = new rect(INPUT_LEFT, SCREEN_HEIGHT * 0.49f, CONTENT_RIGHT - INPUT_LEFT, SCREEN_HEIGHT * 0.07f - 4),
                ShadowColor = new col(0.1f, 0.1f, 0.1f),
                ShadowOffset = vec2.One * 1f,
                Scale = 0.65f
            };
            this.AddInstance(this._boxSeed);
            this._inputBoxes.Add(this._boxSeed);

            // Row 7 (63%-70%): Difficulty label, Scale 0.85
            string difficultyText = MenuLocalization.CreateWizardDifficulty ?? "Difficulty";
            this._labelDifficulty = new TextEntity<UISceneData>(difficultyText)
            {
                Surface = surface,
                Centre = new vec2(-300, SCREEN_HEIGHT * 0.665f), // 63% + 3.5%
                Scale = 0.65f,
                Color = col.White,
                ShadowColor = new col(0.1f, 0.1f, 0.1f, 0.8f),
                ShadowOffset = vec2.One * 1.5f,
                Depth = 0.1f
            };
            // Vertically center within row
            this._labelDifficulty.Anchor = new vec2(0, this._labelDifficulty.Font.MeasureString(difficultyText).Y * 0.5f);
            this.AddInstance(this._labelDifficulty);

            // Row 8 (70%-77%): Difficulty buttons
            this._difficultyPanel = new DifficultyPanel
            {
                Surface = surface
            };
            this.AddInstance(this._difficultyPanel);

            // Toolbar at 88.5% height (center of 85%-92%)
            float toolbarY = SCREEN_HEIGHT * 0.885f;

            // Back button - 25% of screen width (0-200), center at 100
            this._backButton = new LightTextButton<UISceneData>(MenuLocalization.CreateWizardReturn ?? "Back")
            {
                Surface = surface,
                Centre = new vec2(-300, toolbarY),
                Scale = 0.85f
            };
            this._backButton.LeftClick += (sender, args) =>
            {
                if (this._interactionLocked) return;
                BackClicked?.Invoke(this, args);
            };
            this.AddInstance(this._backButton);

            // Create button - 50% of screen width (200-600), center at 400
            this._createButton = new LightTextButton<UISceneData>(MenuLocalization.CreateWizardConfirm ?? "Create")
            {
                Surface = surface,
                Centre = new vec2(-300, toolbarY),
                Scale = 0.85f
            };
            this._createButton.LeftClick += (sender, args) => CreateWorld();
            this.AddInstance(this._createButton);

            // Enable IME for text input
            this.SceneData.IMM.OpenInputMethod();

            // Auto-focus the name input box
            this._boxNaming.OnFocus();
        }

        // Target positions for slide-in animation
        private const float TITLE_X = 40f;
        private const float LABEL_X = 40f;  // Labels have 5% margin

        private float _slideProgress = 0f;

        public override void Update(IFrameEventArgs args)
        {
            if (this.MarkedForDestruction)
            {
                // Close IME when panel is destroyed
                this.SceneData.IMM.CloseInputMethod();
                this.InstanceDestroy(args);
                return;
            }

            float step = args.TimeElapsed * 0.15f;
            this._slideProgress = Lerp(this._slideProgress, 1f, step);

            // Animate title sliding in
            this._title.Centre = vec2.Lerp(
                this._title.Centre,
                new vec2(TITLE_X, SCREEN_HEIGHT * 0.105f),
                step
            );

            // Animate labels with staggered effect
            float stagger1 = MathF.Max(0, this._slideProgress - 0.05f);
            this._labelNaming.Centre = vec2.Lerp(
                this._labelNaming.Centre,
                new vec2(LABEL_X, SCREEN_HEIGHT * 0.245f),
                step * (0.5f + stagger1)
            );

            float stagger2 = MathF.Max(0, this._slideProgress - 0.15f);
            this._labelSeed.Centre = vec2.Lerp(
                this._labelSeed.Centre,
                new vec2(LABEL_X, SCREEN_HEIGHT * 0.455f),
                step * (0.5f + stagger2)
            );

            float stagger3 = MathF.Max(0, this._slideProgress - 0.25f);
            this._labelDifficulty.Centre = vec2.Lerp(
                this._labelDifficulty.Centre,
                new vec2(LABEL_X, SCREEN_HEIGHT * 0.665f),
                step * (0.5f + stagger3)
            );

            // Input boxes are positioned at final location (Bound is init-only)

            // Animate difficulty panel
            this._difficultyPanel.SlideProgress = this._slideProgress;

            // Difficulty is focused when no input box is focused
            bool anyInputFocused = false;
            foreach (InputBox box in this._inputBoxes)
            {
                if (box.IsFocused)
                {
                    anyInputFocused = true;
                    break;
                }
            }
            this._difficultyPanel.IsFocused = !anyInputFocused;

            // Animate background alpha
            this._backgroundOverlay.OverlayAlpha = Lerp(this._backgroundOverlay.OverlayAlpha, 0.85f, step);

            // Animate toolbar buttons
            float toolbarY = SCREEN_HEIGHT * 0.885f;
            this._backButton.Centre = vec2.Lerp(this._backButton.Centre, new vec2(BACK_X, toolbarY), step);
            this._createButton.Centre = vec2.Lerp(this._createButton.Centre, new vec2(CREATE_X, toolbarY), step);

            // Update difficulty label with current selection
            string newDifficultyText = MenuLocalization.CreateWizardDifficulty + ": " + this._difficultyPanel.Difficulty switch
            {
                WorldDifficulty.Balanced => MenuLocalization.WorldDifficultyBalanced,
                WorldDifficulty.Explorer => MenuLocalization.WorldDifficultyExplorer,
                WorldDifficulty.Challenger => MenuLocalization.WorldDifficultyChallenger,
                WorldDifficulty.Insane => MenuLocalization.WorldDifficultyInsane,
                _ => "?"
            };
            this._labelDifficulty.Text = newDifficultyText;
            // Update anchor for new text size
            this._labelDifficulty.Anchor = new vec2(0, this._labelDifficulty.Font.MeasureString(newDifficultyText).Y * 0.5f);

            // Handle keyboard navigation
            if (!this._interactionLocked)
            {
                // Tab to cycle: Name input → Seed input → Difficulty (no input focused) → Name input
                if (GameStates.KeyInput.OnPress(Keys.Tab))
                {
                    // Find currently focused input box
                    int focusedIndex = -1;
                    for (int i = 0; i < this._inputBoxes.Count; i++)
                    {
                        if (this._inputBoxes[i].IsFocused)
                        {
                            focusedIndex = i;
                            break;
                        }
                    }

                    if (focusedIndex >= 0)
                    {
                        this._inputBoxes[focusedIndex].OffFocus();
                        if (focusedIndex < this._inputBoxes.Count - 1)
                        {
                            // Move to next input box
                            this._inputBoxes[focusedIndex + 1].OnFocus();
                        }
                        // else: last input box → unfocus all, so difficulty becomes focused
                    }
                    else
                    {
                        // No input focused (difficulty focused) → focus first input box
                        this._inputBoxes[0].OnFocus();
                    }
                }

                // Enter: create world
                if (GameStates.KeyInput.OnPress(Keys.Enter))
                {
                    CreateWorld();
                }

                // Escape: back to UIScene
                if (GameStates.KeyInput.OnPress(Keys.Escape))
                {
                    // Unfocus any input boxes first
                    foreach (InputBox box in this._inputBoxes)
                    {
                        box.OffFocus();
                    }
                    BackClicked?.Invoke(this, args);
                }
            }
        }

        public override void Draw(IFrameEventArgs args)
        {
            AuraSpriteBatch spb = GameStates.Global.SpriteBatch;

            // Draw darker brown backgrounds for input boxes
            // Drawn at depth 0.025f (above BackgroundOverlay at 0.02f, below InputBox content)
            col inputBgColor = new col(0.15f, 0.10f, 0.08f, 0.9f); // darker brown, 90% opaque

            // Name input box background
            rect namingBound = this._boxNaming.Bound;
            spb.Draw(Textures.PixUnit, namingBound, null, inputBgColor, 0f, vec2.Zero, vec2.One,
                SpriteEffects.None, 0.025f);

            // Seed input box background
            rect seedBound = this._boxSeed.Bound;
            spb.Draw(Textures.PixUnit, seedBound, null, inputBgColor, 0f, vec2.Zero, vec2.One,
                SpriteEffects.None, 0.025f);
        }

        private void WriteConfig()
        {
            this._config.WorldName = this._boxNaming.Text;

            if (this._boxSeed.Text.IsNullOrEmpty())
            {
                unchecked
                {
                    this._config.Seed = (SeedType)DateTime.Now.Ticks * 998244353UL;
                }
            }
            else if (SeedType.TryParse(this._boxSeed.Text, out SeedType seed))
            {
                this._config.Seed = seed;
            }
            else
            {
                this._config.Seed = (SeedType)this._boxSeed.Text.GetHashCode();
            }

            this._config.Difficulty = this._difficultyPanel.Difficulty;
        }

        private void CreateWorld()
        {
            if (this._interactionLocked) return;

            this._interactionLocked = true;
            DisableAllButtons();

            WriteConfig();
            Sounds.UIMenuTextClick.Play();

            // Fire the event to let Controls handle closing the panel and playing the effect
            WorldCreateRequested?.Invoke(this._config);
        }

        private void DisableAllButtons()
        {
            this._backButton.InteractEnabled = false;
            this._createButton.InteractEnabled = false;
            foreach (InputBox box in this._inputBoxes)
            {
                box.OffFocus();
            }
        }

        /// <summary>
        /// Difficulty selection panel with three options using colored, bordered VertexButton style.
        /// Row 8 (70%-77%): Uses 20%, 25%, 20% of content width for Explorer, Balanced, Challenger.
        /// </summary>
        private class DifficultyPanel : GameEntity<UISceneData>
        {
            public WorldDifficulty Difficulty { get; private set; } = WorldDifficulty.Balanced;
            public float SlideProgress { get; set; } = 0f;
            public bool IsFocused { get; set; } = false;

            private class DifficultyControlData : IControlData
            {
                public bool Enabled { get; set; } = false;
            }

            private VertexButton<DifficultyControlData, UISceneData> _explorer = null!;
            private VertexButton<DifficultyControlData, UISceneData> _balanced = null!;
            private VertexButton<DifficultyControlData, UISceneData> _challenger = null!;
            private int _selectedIndex = 1; // 0=Explorer, 1=Balanced, 2=Challenger

            // Store current bounds for drawing backgrounds
            private vec2[] _explorerBounds = [];
            private vec2[] _balancedBounds = [];
            private vec2[] _challengerBounds = [];

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);

                ISurface surf = this.SceneData.SurfaceManager.Default;

                // Row 8: 70%-77%
                float top = SCREEN_HEIGHT * 0.70f;
                float bottom = SCREEN_HEIGHT * 0.77f;
                float midY = (top + bottom) / 2f;

                // Button regions match input horizontal bounds: INPUT_LEFT (80) to CONTENT_RIGHT (560)
                // Total width = 480px, with 4px gaps between buttons
                // Explorer: 80-236, gap 4px, Balanced: 240-396, gap 4px, Challenger: 400-560
                float left = INPUT_LEFT;        // 80
                float right = CONTENT_RIGHT;    // 560
                float gap = 4f;
                float btnWidth = (right - left - gap * 2) / 3f;  // ~157.3px each

                // Explorer button - blue, angled left edge, opaque background
                this._explorer = new VertexButton<DifficultyControlData, UISceneData>([
                    new vec2(-560, top),
                    new vec2(-570, midY),
                    new vec2(-560, bottom),
                    new vec2(-400, bottom),
                    new vec2(-400, top)
                ])
                {
                    Surface = surf,
                    Scale = 0.65f,
                    DefaultBoundColor = new col(0.4f, 0.4f, 0.4f),
                    MouseOnBoundColor = new col(0.7f, 0.7f, 0.7f),
                    ClickedBoundColor = new col(1.0f, 0.85f, 0.4f),
                    Color = new col(0.5f, 0.8f, 1.0f),
                    BackgroundColor = new col(0.2f, 0.35f, 0.6f, 1f),
                    Text = MenuLocalization.WorldDifficultyExplorer ?? "Explorer"
                };
                this._explorer.LeftClick += (_, _) => SelectDifficulty(0);
                this.AddInstance(this._explorer);

                // Balanced button - green, rectangle, opaque background
                this._balanced = new VertexButton<DifficultyControlData, UISceneData>([
                    new vec2(-400, top),
                    new vec2(-400, bottom),
                    new vec2(-200, bottom),
                    new vec2(-200, top)
                ])
                {
                    Surface = surf,
                    Scale = 0.65f,
                    DefaultBoundColor = new col(0.4f, 0.4f, 0.4f),
                    MouseOnBoundColor = new col(0.7f, 0.7f, 0.7f),
                    ClickedBoundColor = new col(1.0f, 0.85f, 0.4f),
                    Color = new col(0.6f, 1.0f, 0.7f),
                    BackgroundColor = new col(0.2f, 0.45f, 0.25f, 1f),
                    Text = MenuLocalization.WorldDifficultyBalanced ?? "Balanced"
                };
                this._balanced.LeftClick += (_, _) => SelectDifficulty(1);
                this.AddInstance(this._balanced);

                // Challenger button - orange, angled right edge, opaque background
                this._challenger = new VertexButton<DifficultyControlData, UISceneData>([
                    new vec2(-200, top),
                    new vec2(-200, bottom),
                    new vec2(-40, bottom),
                    new vec2(-30, midY),
                    new vec2(-40, top)
                ])
                {
                    Surface = surf,
                    Scale = 0.65f,
                    DefaultBoundColor = new col(0.4f, 0.4f, 0.4f),
                    MouseOnBoundColor = new col(0.7f, 0.7f, 0.7f),
                    ClickedBoundColor = new col(1.0f, 0.85f, 0.4f),
                    Color = new col(1.0f, 0.7f, 0.5f),
                    BackgroundColor = new col(0.55f, 0.25f, 0.15f, 1f),
                    Text = MenuLocalization.WorldDifficultyChallenger ?? "Challenger"
                };
                this._challenger.LeftClick += (_, _) => SelectDifficulty(2);
                this.AddInstance(this._challenger);

                // Start with Balanced selected
                this._balanced.ControlData.Enabled = true;
            }

            private void SelectDifficulty(int index)
            {
                this._selectedIndex = index;
                this._explorer.ControlData.Enabled = index == 0;
                this._balanced.ControlData.Enabled = index == 1;
                this._challenger.ControlData.Enabled = index == 2;
                Sounds.UIMenuTextClick.Play();
            }

            public override void Update(IFrameEventArgs args)
            {
                float step = args.TimeElapsed * 0.15f;

                // Row 8: 70%-77%
                float top = SCREEN_HEIGHT * 0.70f;
                float bottom = SCREEN_HEIGHT * 0.77f;
                float midY = (top + bottom) / 2f;

                // Target positions with gaps between buttons
                float left = INPUT_LEFT;        // 80
                float right = CONTENT_RIGHT;    // 560
                float gap = 4f;
                float btnWidth = (right - left - gap * 2) / 3f;  // ~157.3px each

                // Explorer: left to left+btnWidth, with angled left edge
                float stagger1 = MathF.Max(0, this.SlideProgress - 0.30f);
                vec2[] explorerTarget = [
                    new vec2(left + 10, top),
                    new vec2(left, midY),
                    new vec2(left + 10, bottom),
                    new vec2(left + btnWidth, bottom),
                    new vec2(left + btnWidth, top)
                ];

                // Balanced: left+btnWidth+gap to left+btnWidth*2+gap
                float stagger2 = MathF.Max(0, this.SlideProgress - 0.35f);
                float balancedStart = left + btnWidth + gap;
                float balancedEnd = balancedStart + btnWidth;
                vec2[] balancedTarget = [
                    new vec2(balancedStart, top),
                    new vec2(balancedStart, bottom),
                    new vec2(balancedEnd, bottom),
                    new vec2(balancedEnd, top)
                ];

                // Challenger: left+btnWidth*2+gap*2 to right, with angled right edge
                float stagger3 = MathF.Max(0, this.SlideProgress - 0.40f);
                float challengerStart = left + btnWidth * 2 + gap * 2;
                vec2[] challengerTarget = [
                    new vec2(challengerStart, top),
                    new vec2(challengerStart, bottom),
                    new vec2(right - 10, bottom),
                    new vec2(right, midY),
                    new vec2(right - 10, top)
                ];

                // Animate bounds and store for drawing
                this._explorerBounds = LerpBounds(this._explorerBounds, explorerTarget, step * (0.5f + stagger1));
                this._balancedBounds = LerpBounds(this._balancedBounds, balancedTarget, step * (0.5f + stagger2));
                this._challengerBounds = LerpBounds(this._challengerBounds, challengerTarget, step * (0.5f + stagger3));

                this._explorer.Bounds = this._explorerBounds;
                this._balanced.Bounds = this._balancedBounds;
                this._challenger.Bounds = this._challengerBounds;

                // Set VertexButton backgrounds to transparent - we draw them ourselves
                this._explorer.BackgroundColor = col.Transparent;
                this._balanced.BackgroundColor = col.Transparent;
                this._challenger.BackgroundColor = col.Transparent;

                // Selected effect: colored border (different from lighter hover effect)
                col explorerSelectedBorder = new col(0.5f, 0.8f, 1.0f);   // bright blue
                col balancedSelectedBorder = new col(0.6f, 1.0f, 0.7f);   // bright green
                col challengerSelectedBorder = new col(1.0f, 0.7f, 0.5f); // bright orange
                col unselectedBorder = new col(0.4f, 0.4f, 0.4f);         // gray

                this._explorer.DefaultBoundColor = col.Lerp(this._explorer.DefaultBoundColor,
                    this._explorer.ControlData.Enabled ? explorerSelectedBorder : unselectedBorder, step);
                this._balanced.DefaultBoundColor = col.Lerp(this._balanced.DefaultBoundColor,
                    this._balanced.ControlData.Enabled ? balancedSelectedBorder : unselectedBorder, step);
                this._challenger.DefaultBoundColor = col.Lerp(this._challenger.DefaultBoundColor,
                    this._challenger.ControlData.Enabled ? challengerSelectedBorder : unselectedBorder, step);

                // Update difficulty value
                this.Difficulty = this._selectedIndex switch
                {
                    0 => WorldDifficulty.Explorer,
                    2 => WorldDifficulty.Challenger,
                    _ => WorldDifficulty.Balanced
                };

                // Left/Right arrow navigation for difficulty selection (only when focused)
                if (this.IsFocused)
                {
                    if (GameStates.KeyInput.OnPress(Keys.Left))
                    {
                        int newIndex = (this._selectedIndex + 2) % 3;  // wrap left
                        SelectDifficulty(newIndex);
                    }
                    else if (GameStates.KeyInput.OnPress(Keys.Right))
                    {
                        int newIndex = (this._selectedIndex + 1) % 3;  // wrap right
                        SelectDifficulty(newIndex);
                    }
                }
            }

            public override void Draw(IFrameEventArgs args)
            {
                AuraSpriteBatch spb = GameStates.Global.SpriteBatch;

                // Draw opaque backgrounds at depth 0.03f (above BackgroundOverlay at 0.02f, below text at 0.1f)
                float depth = 0.03f;

                // Background colors (slightly transparent)
                col explorerBg = new col(0.2f, 0.35f, 0.6f, 0.85f);   // blue
                col balancedBg = new col(0.2f, 0.45f, 0.25f, 0.85f);  // green
                col challengerBg = new col(0.55f, 0.25f, 0.15f, 0.85f); // orange

                DrawPolygonBackground(spb, this._explorerBounds, explorerBg, depth);
                DrawPolygonBackground(spb, this._balancedBounds, balancedBg, depth);
                DrawPolygonBackground(spb, this._challengerBounds, challengerBg, depth);
            }

            private static void DrawPolygonBackground(AuraSpriteBatch spb, vec2[] bounds, col color, float depth)
            {
                if (bounds.Length == 0) return;

                Vp3ct[] vertices = new Vp3ct[bounds.Length];
                for (int i = 0; i < bounds.Length; i++)
                {
                    vertices[i] = new Vp3ct(new vec3(bounds[i].X, bounds[i].Y, 0), color, vec2.Zero);
                }
                spb.DrawVertex(Textures.PixUnit, depth, vertices);
            }

            private static vec2[] GetCurrentBounds(VertexButton<DifficultyControlData, UISceneData> button)
            {
                // Use reflection or store bounds separately - for now, recreate from Centre
                // This is a simplified approach; we'll track bounds in the animation
                return [];
            }

            private static vec2[] LerpBounds(vec2[] current, vec2[] target, float t)
            {
                if (current.Length == 0) return target;
                vec2[] result = new vec2[target.Length];
                for (int i = 0; i < target.Length; i++)
                {
                    int ci = i < current.Length ? i : current.Length - 1;
                    result[i] = vec2.Lerp(current[ci], target[i], t);
                }
                return result;
            }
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
                int totalWidth = (int)LEFT_AREA_WIDTH;
                int gradientSteps = 120;

                for (int i = 0; i < gradientSteps; i++)
                {
                    int x = totalWidth * i / gradientSteps;
                    int nextX = totalWidth * (i + 1) / gradientSteps;
                    int width = nextX - x;

                    float t = (float)i / gradientSteps;
                    float alpha = this.OverlayAlpha * (1f - t * 0.7f);
                    // Dark earth brown color with gradient
                    col color = new col(0.12f, 0.08f, 0.06f, alpha);

                    rect area = new rect(x, 0, width, SCREEN_HEIGHT);
                    spb.Draw(Textures.PixUnit, area, null, color, 0f, vec2.Zero, vec2.One,
                        SpriteEffects.None, 0.02f);
                }
            }
        }
    }
}
