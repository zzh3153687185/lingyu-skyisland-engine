using System;
using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Framework.SimpleControls;
using AuraEngine.Profile;

namespace AuraEngine.Scenes;

public sealed partial class UIScene
{
    /// <summary>
    /// Settings panel that slides in from the left of the UIScene.
    /// Takes up 75% of the screen width with mirror on the right 25%.
    /// </summary>
    private class SettingsPanel : GameObject<UISceneData>
    {
        private const float LEFT_AREA_WIDTH = 600f; // 75% of 800
        private const float SCREEN_HEIGHT = 480f;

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

            // Use fallback strings in case localization isn't loaded
            string titleText = MenuLocalization.UISettingsTitle ?? "Setting";

            // Title at 10.5% height (center of 21% area), left aligned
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
            // Left align the title by setting anchor to left edge
            this._title.Anchor = new vec2(0, this._title.Font.MeasureString(titleText).Y * 0.5f);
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
                float yPercent = 0.29f + (i * 0.07f); // Start at 29%, each row 7%
                this._optionLabels[i] = new TextEntity<UISceneData>(optionTexts[i])
                {
                    Surface = surface,
                    Centre = new vec2(-300, SCREEN_HEIGHT * yPercent), // Start off-screen
                    Scale = 1.0f,
                    Color = col.White,
                    ShadowColor = new col(0.1f, 0.1f, 0.1f, 0.8f),
                    ShadowOffset = vec2.One * 1.5f,
                    Depth = 0.1f
                };
                // Left align
                this._optionLabels[i].Anchor = new vec2(0, this._optionLabels[i].Font.MeasureString(optionTexts[i]).Y * 0.5f);
                this.AddInstance(this._optionLabels[i]);
            }

            // Toolbar buttons at 92% height (85% + 7%/2)
            float toolbarY = SCREEN_HEIGHT * 0.855f;

            // Back button (left third)
            this._backButton = new LightTextButton<UISceneData>(MenuLocalization.UIBack ?? "Back")
            {
                Surface = surface,
                Centre = new vec2(-300, toolbarY)
            };
            this._backButton.LeftClick += (sender, args) => BackClicked?.Invoke(this, args);
            this.AddInstance(this._backButton);

            // Apply button (middle third)
            this._applyButton = new LightTextButton<UISceneData>(MenuLocalization.UISettingsApply ?? "Apply")
            {
                Surface = surface,
                Centre = new vec2(-300, toolbarY)
            };
            this._applyButton.LeftClick += (sender, args) => ApplyClicked?.Invoke(this, args);
            this.AddInstance(this._applyButton);

            // Reset button (right third)
            this._resetButton = new LightTextButton<UISceneData>(MenuLocalization.UISettingsReset ?? "Reset")
            {
                Surface = surface,
                Centre = new vec2(-300, toolbarY)
            };
            this._resetButton.LeftClick += (sender, args) => ResetClicked?.Invoke(this, args);
            this.AddInstance(this._resetButton);
        }

        // Target positions for slide-in animation
        private const float TITLE_X = 50f;
        private const float OPTION_X = 50f;
        private const float BACK_X = 100f;   // Left third center
        private const float APPLY_X = 300f;  // Middle third center
        private const float RESET_X = 500f;  // Right third center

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

            // Animate title sliding in
            this._title.Centre = vec2.Lerp(
                this._title.Centre,
                new vec2(TITLE_X, SCREEN_HEIGHT * 0.105f),
                step
            );

            // Animate option labels sliding in with staggered effect
            for (int i = 0; i < 8; i++)
            {
                float yPercent = 0.29f + (i * 0.07f);
                float staggerFactor = MathF.Max(0, this._slideProgress - i * 0.05f);
                this._optionLabels[i].Centre = vec2.Lerp(
                    this._optionLabels[i].Centre,
                    new vec2(OPTION_X, SCREEN_HEIGHT * yPercent),
                    step * (0.5f + staggerFactor)
                );
            }

            // Animate toolbar buttons sliding in
            float toolbarY = SCREEN_HEIGHT * 0.855f;
            this._backButton.Centre = vec2.Lerp(this._backButton.Centre, new vec2(BACK_X, toolbarY), step);
            this._applyButton.Centre = vec2.Lerp(this._applyButton.Centre, new vec2(APPLY_X, toolbarY), step);
            this._resetButton.Centre = vec2.Lerp(this._resetButton.Centre, new vec2(RESET_X, toolbarY), step);
        }

        /// <summary>
        /// Animates the panel sliding out to the left and destroys it when done.
        /// </summary>
        public void SlideOut(IFrameEventArgs args)
        {
            // We'll handle this in the Controls class by moving elements back off-screen
            this.InstanceDestroy(args);
        }
    }
}
