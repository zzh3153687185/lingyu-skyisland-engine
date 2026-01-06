using System;
using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Framework.SimpleControls;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace AuraEngine.Scenes;

public sealed partial class UIScene
{
    /// <summary>
    /// Exit confirmation panel that appears when Escape is pressed on the main menu.
    /// Has shadow backgrounds in bottom left and bottom right corners with Cancel and Exit buttons.
    /// </summary>
    private class ExitPanel : GameObject<UISceneData>
    {
        private const float SCREEN_WIDTH = 800f;
        private const float SCREEN_HEIGHT = 480f;

        // Corner areas: 35% width, 60% height
        private const float CORNER_WIDTH = SCREEN_WIDTH * 0.35f;   // 280
        private const float CORNER_HEIGHT = SCREEN_HEIGHT * 0.60f; // 288

        private BackgroundOverlay _backgroundOverlay = null!;
        private LightTextButton<UISceneData> _cancelButton = null!;
        private LightTextButton<UISceneData> _exitButton = null!;

        private float _slideProgress = 0f;

        /// <summary>
        /// Set to true to mark this panel for destruction on next update.
        /// </summary>
        public bool MarkedForDestruction { get; set; } = false;

        /// <summary>
        /// Fired when the Cancel button is clicked or Escape is pressed.
        /// </summary>
        public event GameEventHandler<IGameEventArgs>? CancelClicked;

        /// <summary>
        /// Fired when the Exit button is clicked.
        /// </summary>
        public event GameEventHandler<IGameEventArgs>? ExitClicked;

        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);

            ISurface surface = this.SceneData.SurfaceManager.Default;

            // Create background overlay
            this._backgroundOverlay = new BackgroundOverlay
            {
                Surface = surface
            };
            this.AddInstance(this._backgroundOverlay);

            // Cancel button in bottom left corner (start off-screen left)
            this._cancelButton = new LightTextButton<UISceneData>(MenuLocalization.UIExitCancel ?? "Cancel")
            {
                Surface = surface,
                Centre = new vec2(-200, BUTTON_Y),
                Scale = 1f
            };
            this._cancelButton.LeftClick += (sender, args) => CancelClicked?.Invoke(this, args);
            this.AddInstance(this._cancelButton);

            // Exit button in bottom right corner (start off-screen right)
            this._exitButton = new LightTextButton<UISceneData>(MenuLocalization.UIExitConfirm ?? "Exit")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 200, BUTTON_Y),
                Scale = 1f
            };
            this._exitButton.LeftClick += (sender, args) => ExitClicked?.Invoke(this, args);
            this.AddInstance(this._exitButton);
        }

        // Target positions for buttons - positioned within the diagonal triangle areas
        // Left triangle spans from (0, SCREEN_HEIGHT) to (0, SCREEN_HEIGHT - CORNER_HEIGHT) to (CORNER_WIDTH, SCREEN_HEIGHT)
        // Right triangle spans from (SCREEN_WIDTH, SCREEN_HEIGHT) to (SCREEN_WIDTH, SCREEN_HEIGHT - CORNER_HEIGHT) to (SCREEN_WIDTH - CORNER_WIDTH, SCREEN_HEIGHT)
        // Place buttons in lower portion of triangles where there's more width
        private const float CANCEL_X = CORNER_WIDTH * 0.35f;  // Inside left triangle
        private const float EXIT_X = SCREEN_WIDTH - CORNER_WIDTH * 0.35f;  // Inside right triangle
        private const float BUTTON_Y = SCREEN_HEIGHT - CORNER_HEIGHT * 0.22f;  // Near bottom of triangles

        public override void Update(IFrameEventArgs args)
        {
            if (this.MarkedForDestruction)
            {
                this.InstanceDestroy(args);
                return;
            }

            float step = args.TimeElapsed * 0.15f;
            this._slideProgress = Lerp(this._slideProgress, 1f, step);

            // Animate background alpha
            this._backgroundOverlay.OverlayAlpha = Lerp(this._backgroundOverlay.OverlayAlpha, 0.85f, step);

            // Animate buttons sliding in
            this._cancelButton.Centre = vec2.Lerp(
                this._cancelButton.Centre,
                new vec2(CANCEL_X, BUTTON_Y),
                step
            );
            this._exitButton.Centre = vec2.Lerp(
                this._exitButton.Centre,
                new vec2(EXIT_X, BUTTON_Y),
                step
            );

            // Escape: cancel and close
            if (GameStates.KeyInput.OnPress(Keys.Escape))
            {
                CancelClicked?.Invoke(this, args);
            }

            // Enter: confirm exit
            if (GameStates.KeyInput.OnPress(Keys.Enter))
            {
                ExitClicked?.Invoke(this, args);
            }
        }

        /// <summary>
        /// Background overlay that draws diagonal shadow corners in bottom left and bottom right.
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

                // Colors
                col leftColor = new col(0.12f, 0.08f, 0.06f, this.OverlayAlpha);  // Dark earth brown
                col rightColor = new col(0f, 0f, 0f, this.OverlayAlpha);           // Black

                float cornerWidth = CORNER_WIDTH;
                float cornerHeight = CORNER_HEIGHT;

                float w = 15f;
                float nw = 8f;
                float a = 0.7f;

                // Bottom left diagonal corner - triangle from bottom-left
                // Points: bottom-left, top-left of corner area, bottom-right of corner area
                Vp3c[] leftTriangle =
                [
                    new Vp3c(new(0, SCREEN_HEIGHT, 0), leftColor),                          // Bottom-left of screen
                    new Vp3c(new(0, SCREEN_HEIGHT - cornerHeight + nw, 0), leftColor * a),           // Top-left of corner
                    new Vp3c(new(0, SCREEN_HEIGHT - cornerHeight - w, 0), col.Transparent),      // Top-left of corner
                    new Vp3c(new(cornerWidth - nw, SCREEN_HEIGHT, 0), leftColor * a),                // Bottom-right of corner
                    new Vp3c(new(cornerWidth + w, SCREEN_HEIGHT, 0),  col.Transparent)            // Bottom-right of corner
                ]; 

                // Bottom right diagonal corner - triangle from bottom-right
                // Points: bottom-right, top-right of corner area, bottom-left of corner area
                Vp3c[] rightTriangle =
                [
                    new Vp3c(new(SCREEN_WIDTH, SCREEN_HEIGHT, 0), rightColor),                       // Bottom-right of screen
                    new Vp3c(new(SCREEN_WIDTH, SCREEN_HEIGHT - cornerHeight + nw, 0), rightColor * a),        // Top-right of corner
                    new Vp3c(new(SCREEN_WIDTH, SCREEN_HEIGHT - cornerHeight - w, 0),  col.Transparent),   // Top-right of corner
                    new Vp3c(new(SCREEN_WIDTH - cornerWidth + nw, SCREEN_HEIGHT, 0), rightColor * a),         // Bottom-left of corner
                    new Vp3c(new(SCREEN_WIDTH - cornerWidth - w, SCREEN_HEIGHT, 0),  col.Transparent)     // Bottom-left of corner
                ];
                spb.DrawVertex(Textures.PixUnit, 0.02f, [0, 1, 3, 1, 2, 3, 2, 3, 4], null, leftTriangle);
                spb.DrawVertex(Textures.PixUnit, 0.02f, [0, 1, 3, 1, 2, 3, 2, 3, 4], null, rightTriangle);
            } 
        }
    }
}
