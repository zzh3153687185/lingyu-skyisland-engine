using AuraEngine.Framework.Render;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace AuraEngine.Framework
{ 
    public static partial class GameStates
    {
        public interface IGlobals
        {
            GraphicsDevice Device { get; }
            AuraSpriteBatch SpriteBatch { get; }
            GameWindow Window { get; }
            IServiceProvider ServiceProvider { get; }
            ContentManager DefaultContents { get; }
            MonogameSettings GameSettings { get; }
            /// <summary>
            /// Exits the game.
            /// </summary>
            void Exit();
        }

        private class Globals : IGlobals
        {
            public required AuraSpriteBatch SpriteBatch { get;  set; }
            public required GameWindow Window { get; set; }
            public required GraphicsDevice Device { get; set; }
            public required IServiceProvider ServiceProvider { get; set; }
            public required ContentManager DefaultContents { get; set; }
            public required MonogameSettings GameSettings { get; set; }
            public required Action ExitAction { get; set; }
            public void Exit() => ExitAction();
        }
    }
}
