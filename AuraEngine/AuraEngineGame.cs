using AuraEngine.Framework;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Principal;
using static System.Net.Mime.MediaTypeNames;

namespace AuraEngine
{
    /// <summary>
    /// The main class for the game, responsible for managing game components, settings, 
    /// and platform-specific configurations.
    /// </summary>
    public class AuraEngineGame : Game
    {
        // Resources for drawing.
        private readonly GraphicsDeviceManager _graphicsDeviceManager;

        /// <summary>
        /// Indicates if the game is running on a mobile platform.
        /// </summary>
        public static readonly bool IsMobile = OperatingSystem.IsAndroid() || OperatingSystem.IsIOS();

        /// <summary>
        /// Indicates if the game is running on a desktop platform.
        /// </summary>
        public static readonly bool IsDesktop = OperatingSystem.IsMacOS() || OperatingSystem.IsLinux() || OperatingSystem.IsWindows();

        MonogameSettings _settings = new();

        /// <summary>
        /// Initializes a new instance of the game. Configures platform-specific settings, 
        /// initializes services like settings and leaderboard managers, and sets up the 
        /// screen manager for screen transitions.
        /// </summary>
        public AuraEngineGame()
        {
            this._graphicsDeviceManager = new GraphicsDeviceManager(this);
            this.Window.AllowUserResizing = true;
            this.IsMouseVisible = true;

            // Share GraphicsDeviceManager as a service.
            this.Services.AddService(typeof(GraphicsDeviceManager), this._graphicsDeviceManager);
            this.TargetElapsedTime = new(0, 0, 0, 0, 7);
            this.Content.RootDirectory = "Content"; 

            // Configure screen orientations.
            this._graphicsDeviceManager.SupportedOrientations = DisplayOrientation.LandscapeLeft | DisplayOrientation.LandscapeRight;
        }

        /// <summary>
        /// Initializes the game, including setting up localization and adding the 
        /// initial screens to the ScreenManager.
        /// </summary>
        protected override void Initialize()
        {
            GameStates.Initialize(this, _settings);
            base.Initialize();
        }

        /// <summary>
        /// Loads game content, such as textures and particle systems.
        /// </summary>
        protected override void LoadContent()
        {
            base.LoadContent();
        }

        double _escHoldTime = 0;
        /// <summary>
        /// Updates the game's logic, called once per frame.
        /// </summary>
        /// <param name="gameTime">
        /// Provides a snapshot of timing values used for game updates.
        /// </param>
        protected override void Update(GameTime gameTime)
        {
            // Exit the game if the Back button (GamePad) or Escape key (Keyboard) is hold for 1 sec.
            if (_settings.EscQuit && (GamePad.GetState(PlayerIndex.One).Buttons.Back == ButtonState.Pressed
                || Keyboard.GetState().IsKeyDown(Keys.Escape)))
                _escHoldTime += gameTime.ElapsedGameTime.TotalSeconds;
            else
                _escHoldTime = 0;

            if (_escHoldTime >= 1.0)
                this.Exit();

            // TODO: Add your update logic here
            GameStates.Update(gameTime);

            base.Update(gameTime);
        }

        /// <summary>
        /// Draws the game's graphics, called once per frame.
        /// </summary>
        /// <param name="gameTime">
        /// Provides a snapshot of timing values used for rendering.
        /// </param>
        protected override void Draw(GameTime gameTime)
        {
            RenderTarget2D target = GameStates.Draw(gameTime);
            // draw the target to the screen.
            DrawingUtil.UseRenderTarget(null);
            DrawingUtil.Clear(Color.Transparent);
            int targetWidth = target.Width, targetHeight = target.Height;
            int screenWidth = this.Window.ClientBounds.Width, screenHeight = this.Window.ClientBounds.Height;
            vec2 centre = new(screenWidth / 2f, screenHeight / 2f);
            float scale = MathF.Min(screenWidth / targetWidth, screenHeight / targetHeight);
            var spb = GameStates.Global.SpriteBatch;
            spb.Begin(samplerState: SamplerState.LinearClamp);
            spb.Draw(target, centre, col.White * _settings.MasterAlpha, 0.0f, target.Bounds.Size.ToVector2() / 2f, scale, 0.0f);
            spb.End();

            base.Draw(gameTime);
        }
    }
}