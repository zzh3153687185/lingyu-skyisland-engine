using System;
using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Framework.SimpleControls;
using AuraEngine.Profile;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Scenes;

public sealed partial class UIScene
{
    /// <summary>
    /// Settings panel that slides in from the right of the UIScene.
    /// Takes up right 75% of the screen width with mirror on the left 25%.
    /// This is symmetrical to WorldSelectPanel which uses the left 75%.
    /// </summary>
    private class SettingsPanel : GameObject<UISceneData>
    {
        private const float SCREEN_WIDTH = 800f;
        private const float SCREEN_HEIGHT = 480f;
        private const float RIGHT_AREA_START = 200f; // 25% of 800 - where right panel starts
        private const float RIGHT_AREA_WIDTH = 600f; // 75% of 800

        private BackgroundOverlay _backgroundOverlay = null!;

        private TextEntity<UISceneData> _title = null!;
        private TextEntity<UISceneData>[] _optionLabels = null!;
        private LightTextButton<UISceneData> _backButton = null!;
        private LightTextButton<UISceneData> _applyButton = null!;
        private LightTextButton<UISceneData> _resetButton = null!;

        /// <summary>
        /// Settings data for this panel. Changes are stored here until Apply is clicked.
        /// </summary>
        public SettingsData PendingSettings { get; set; } = new();

        /// <summary>
        /// Set to true to mark this panel for destruction on next update.
        /// </summary>
        public bool MarkedForDestruction { get; set; } = false;

        /// <summary>
        /// Fired when the Back button is clicked.
        /// </summary>
        public event GameEventHandler<IGameEventArgs>? BackClicked;

        /// <summary>
        /// Fired when the Apply button is clicked.
        /// </summary>
        public event GameEventHandler<IGameEventArgs>? ApplyClicked;

        /// <summary>
        /// Fired when the Reset button is clicked.
        /// </summary>
        public event GameEventHandler<IGameEventArgs>? ResetClicked;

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

            // Use fallback strings in case localization isn't loaded
            string titleText = MenuLocalization.UISettingsTitle ?? "Setting";

            // Title at 10.5% height (center of 21% area), right aligned
            // Start off-screen to the right
            this._title = new TextEntity<UISceneData>(titleText)
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.105f), // Start off-screen right
                Scale = 1.5f,
                Color = col.White,
                ShadowColor = new col(0.1f, 0.1f, 0.1f, 1f),
                ShadowOffset = vec2.One * 2f,
                Depth = 0.1f
            };
            // Right align the title by setting anchor to right edge
            vec2 titleSize = this._title.Font.MeasureString(titleText);
            this._title.Anchor = new vec2(titleSize.X, titleSize.Y * 0.5f);
            this.AddInstance(this._title);

            // Create 8 placeholder option labels with fallbacks
            string[] optionTexts =
            [
                MenuLocalization.UISettingsOption1 ?? "Option 1",
                MenuLocalization.UISettingsOption2 ?? "Option 2",
                MenuLocalization.UISettingsOption3 ?? "Option 3",
                MenuLocalization.UISettingsOption4 ?? "Option 4",
                MenuLocalization.UISettingsOption5 ?? "Option 5",
                MenuLocalization.UISettingsOption6 ?? "Option 6",
                MenuLocalization.UISettingsOption7 ?? "Option 7",
                MenuLocalization.UISettingsOption8 ?? "Option 8"
            ];

            this._optionLabels = new TextEntity<UISceneData>[8];
            for (int i = 0; i < 8; i++)
            {
                // Layout: 21% title, 8 rows of 7% each (56%), 8% empty, 7% toolbar, 8% empty
                // Options start at 21%, center of each 7% row is at +3.5%
                float yPercent = 0.21f + (i * 0.07f) + 0.035f;
                this._optionLabels[i] = new TextEntity<UISceneData>(optionTexts[i])
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * yPercent), // Start off-screen right
                    Scale = 1.0f,
                    Color = col.White,
                    ShadowColor = new col(0.1f, 0.1f, 0.1f, 0.8f),
                    ShadowOffset = vec2.One * 1.5f,
                    Depth = 0.1f
                };
                // Right align
                vec2 optionSize = this._optionLabels[i].Font.MeasureString(optionTexts[i]);
                this._optionLabels[i].Anchor = new vec2(optionSize.X, optionSize.Y * 0.5f);
                this.AddInstance(this._optionLabels[i]);
            }

            // Toolbar buttons at 88.5% height (85% + 7%/2) - after 8% empty space
            float toolbarY = SCREEN_HEIGHT * 0.885f;

            // Back button (left third of right 75% area)
            this._backButton = new LightTextButton<UISceneData>(MenuLocalization.UIBack ?? "Back")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, toolbarY)
            };
            this._backButton.LeftClick += (sender, args) => BackClicked?.Invoke(this, args);
            this.AddInstance(this._backButton);

            // Apply button (middle third of right 75% area)
            this._applyButton = new LightTextButton<UISceneData>(MenuLocalization.UISettingsApply ?? "Apply")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, toolbarY)
            };
            this._applyButton.LeftClick += (sender, args) => ApplyClicked?.Invoke(this, args);
            this.AddInstance(this._applyButton);

            // Reset button (right third of right 75% area)
            this._resetButton = new LightTextButton<UISceneData>(MenuLocalization.UISettingsReset ?? "Reset")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, toolbarY)
            };
            this._resetButton.LeftClick += (sender, args) => ResetClicked?.Invoke(this, args);
            this.AddInstance(this._resetButton);
        }

        // Target positions for slide-in animation (from right side)
        // Right 75% area is from x=200 to x=800
        // Title at 5% margin from right edge = 800 - 40 = 760
        private const float TITLE_X = 760f;
        // Options at same position as title
        private const float OPTION_X = 760f;
        // Toolbar buttons spread across right 75% (200 to 800)
        // Left third center: 200 + 100 = 300
        // Middle third center: 200 + 300 = 500
        // Right third center: 200 + 500 = 700
        private const float BACK_X = 300f;
        private const float APPLY_X = 500f;
        private const float RESET_X = 700f;

        private float _slideProgress = 0f;

        public override void Update(IFrameEventArgs args)
        {
            // Check if marked for destruction
            if (this.MarkedForDestruction)
            {
                this.InstanceDestroy(args);
                return;
            }

            float step = args.TimeElapsed * 0.15f;
            this._slideProgress = Lerp(this._slideProgress, 1f, step);

            // Animate background alpha
            this._backgroundOverlay.OverlayAlpha = Lerp(this._backgroundOverlay.OverlayAlpha, 0.6f, step);

            // Animate title sliding in from right
            this._title.Centre = vec2.Lerp(
                this._title.Centre,
                new vec2(TITLE_X, SCREEN_HEIGHT * 0.105f),
                step
            );

            // Animate option labels sliding in with staggered effect
            for (int i = 0; i < 8; i++)
            {
                // Same layout as Initialize: 21% + row * 7% + 3.5% center offset
                float yPercent = 0.21f + (i * 0.07f) + 0.035f;
                float staggerFactor = MathF.Max(0, this._slideProgress - i * 0.05f);
                this._optionLabels[i].Centre = vec2.Lerp(
                    this._optionLabels[i].Centre,
                    new vec2(OPTION_X, SCREEN_HEIGHT * yPercent),
                    step * (0.5f + staggerFactor)
                );
            }

            // Animate toolbar buttons sliding in
            float toolbarY = SCREEN_HEIGHT * 0.885f;
            this._backButton.Centre = vec2.Lerp(this._backButton.Centre, new vec2(BACK_X, toolbarY), step);
            this._applyButton.Centre = vec2.Lerp(this._applyButton.Centre, new vec2(APPLY_X, toolbarY), step);
            this._resetButton.Centre = vec2.Lerp(this._resetButton.Centre, new vec2(RESET_X, toolbarY), step);
        }

        /// <summary>
        /// Animates the panel sliding out to the right and destroys it when done.
        /// </summary>
        public void SlideOut(IFrameEventArgs args)
        {
            // We'll handle this in the Controls class by moving elements back off-screen
            this.InstanceDestroy(args);
        }

        /// <summary>
        /// Background overlay that draws a gradient semi-transparent black tint on the right 75% of the screen.
        /// This is symmetrical to WorldSelectPanel's overlay on the left.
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

                // Draw gradient semi-transparent black overlay on right 75% of screen
                // This is symmetrical to WorldSelectPanel - gradient fades from right to left
                // Use integer pixel positions to avoid gaps/overlaps from floating point errors
                int startX = (int)RIGHT_AREA_START;
                int totalWidth = (int)RIGHT_AREA_WIDTH;
                int gradientSteps = 120;

                for (int i = 0; i < gradientSteps; i++)
                {
                    // Calculate exact integer pixel boundaries to avoid gaps/overlaps
                    int localX = totalWidth * i / gradientSteps;
                    int nextLocalX = totalWidth * (i + 1) / gradientSteps;
                    int width = nextLocalX - localX;
                    int x = startX + localX;

                    // t goes from 0 (at right edge) to 1 (at left edge of right area)
                    float t = (float)(gradientSteps - 1 - i) / gradientSteps;
                    // Fade alpha from full on right to less on left
                    float alpha = this.OverlayAlpha * (1f - t * 0.7f);
                    // Semi-transparent black color
                    col color = new col(0f, 0f, 0f, alpha);

                    rect area = new rect(x, 0, width, SCREEN_HEIGHT);
                    // Draw at depth 0.02 to be on top of background (0.01) but behind text (0.1)
                    spb.Draw(Textures.PixUnit, area, null, color, 0f, vec2.Zero, vec2.One,
                        SpriteEffects.None, 0.02f);
                }
            }
        }
    }
}
