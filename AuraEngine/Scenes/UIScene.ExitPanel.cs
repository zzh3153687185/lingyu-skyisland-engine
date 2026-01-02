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

                // Bottom left diagonal corner - triangle from bottom-left
                // Points: bottom-left, top-left of corner area, bottom-right of corner area
                vec2[] leftTriangle =
                [
                    new vec2(0, SCREEN_HEIGHT),                          // Bottom-left of screen
                    new vec2(0, SCREEN_HEIGHT - cornerHeight),           // Top-left of corner
                    new vec2(cornerWidth, SCREEN_HEIGHT)                 // Bottom-right of corner
                ];
                DrawFilledTriangle(spb, leftTriangle, leftColor, 0.02f);

                // Bottom right diagonal corner - triangle from bottom-right
                // Points: bottom-right, top-right of corner area, bottom-left of corner area
                vec2[] rightTriangle =
                [
                    new vec2(SCREEN_WIDTH, SCREEN_HEIGHT),                       // Bottom-right of screen
                    new vec2(SCREEN_WIDTH, SCREEN_HEIGHT - cornerHeight),        // Top-right of corner
                    new vec2(SCREEN_WIDTH - cornerWidth, SCREEN_HEIGHT)          // Bottom-left of corner
                ];
                DrawFilledTriangle(spb, rightTriangle, rightColor, 0.02f);
            }

            private static void DrawFilledTriangle(AuraSpriteBatch spb, vec2[] vertices, col color, float depth)
            {
                // Draw triangle using horizontal scanlines
                // Sort vertices by Y coordinate
                vec2 v0 = vertices[0], v1 = vertices[1], v2 = vertices[2];
                if (v0.Y > v1.Y) (v0, v1) = (v1, v0);
                if (v1.Y > v2.Y) (v1, v2) = (v2, v1);
                if (v0.Y > v1.Y) (v0, v1) = (v1, v0);

                // Now v0.Y <= v1.Y <= v2.Y
                float totalHeight = v2.Y - v0.Y;
                if (totalHeight < 1f) return;

                // Draw scanlines
                for (float y = v0.Y; y <= v2.Y; y += 1f)
                {
                    float t = (y - v0.Y) / totalHeight;

                    // Calculate x bounds for this scanline
                    float xLeft, xRight;

                    if (y < v1.Y)
                    {
                        // Upper segment (v0 to v1)
                        float segmentHeight = v1.Y - v0.Y;
                        if (segmentHeight > 0)
                        {
                            float tSeg = (y - v0.Y) / segmentHeight;
                            float x01 = Lerp(v0.X, v1.X, tSeg);
                            float x02 = Lerp(v0.X, v2.X, t);
                            xLeft = MathF.Min(x01, x02);
                            xRight = MathF.Max(x01, x02);
                        }
                        else
                        {
                            xLeft = xRight = v0.X;
                        }
                    }
                    else
                    {
                        // Lower segment (v1 to v2)
                        float segmentHeight = v2.Y - v1.Y;
                        if (segmentHeight > 0)
                        {
                            float tSeg = (y - v1.Y) / segmentHeight;
                            float x12 = Lerp(v1.X, v2.X, tSeg);
                            float x02 = Lerp(v0.X, v2.X, t);
                            xLeft = MathF.Min(x12, x02);
                            xRight = MathF.Max(x12, x02);
                        }
                        else
                        {
                            xLeft = xRight = v2.X;
                        }
                    }

                    float width = xRight - xLeft;
                    if (width > 0)
                    {
                        rect area = new rect(xLeft, y, width, 1f);
                        spb.Draw(Textures.PixUnit, area, null, color, 0f, vec2.Zero, vec2.One,
                            SpriteEffects.None, depth);
                    }
                }
            }
        }
    }
}
