using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace AuraEngine.Framework
{ 
    public static partial class GameStates
    {
        public interface IGlobals
        {
            GraphicsDevice Device { get;  }
            AuraSpriteBatch SpriteBatch { get;  }
            GameWindow Window { get;  }
            IServiceProvider ServiceProvider { get; }
            ContentManager DefaultContents { get; }
        }
        private class Globals : IGlobals
        {
            public required AuraSpriteBatch SpriteBatch { get;  set; }
            public required GameWindow Window { get; set; }
            public required GraphicsDevice Device { get; set; }
            public required IServiceProvider ServiceProvider { get; set; }
            public required ContentManager DefaultContents { get; set; }
        }
        public static IGlobals Global { get; private set; } = null!;

        public static IScene CurrentScene { get; private set; } = null!;
        public static ISceneData SceneData => CurrentScene.Data;

        public static void Initialize(Game game)
        {
            AuraSpriteBatch batch = new(game.GraphicsDevice);
            Global = new Globals()
            {
                SpriteBatch = batch,
                Window = game.Window,
                Device = game.GraphicsDevice,
                ServiceProvider = game.Services,
                DefaultContents = new(game.Services, "Content")
            };

            // force load all the assemblies from dlls in the root directory.
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();

            List<Assembly> loadedAssemblies = new();
            string auraEnginePrefix = "AuraEngine";
            foreach (Assembly assembly in assemblies)
            {
                try
                {
                    if (
                        assembly.Location.StartsWith(AppDomain.CurrentDomain.BaseDirectory) && 
                        (assembly.FullName?.StartsWith(auraEnginePrefix) ?? false)
                    )
                    {
                        loadedAssemblies.Add(assembly);
                    }
                }
                catch (Exception e)
                {
                    // Ignore assemblies that cannot be loaded and warn.
                    Console.WriteLine($"Warning: Failed to load assembly {assembly.FullName}. Error: {e.Message}");
                }
            }

            InitializeHelper.CallInitializeMethods(loadedAssemblies);
            CurrentScene = InitializeHelper.GetMainScene(loadedAssemblies);
        }

        private static IScene? _sceneChangeTarget;
        public static void ChangeScene(IScene target)
        {
            if(_sceneChangeTarget != null)
            {
                // scene is changing. Throw an exception
                throw new InvalidOperationException("In one frame you cannot call ChangeScene multiple times.");
            }
            _sceneChangeTarget = target;
        }
        public static event Action? BeforeUpdate;
        public static event Action? BeforeDraw;

        public static void Update(GameTime time)
        {
            // In every frame we check whether scene is changed. 
            if(_sceneChangeTarget != null)
            {
                CurrentScene = _sceneChangeTarget;
                _sceneChangeTarget = null;
            }
            BeforeUpdate?.Invoke();
            CurrentScene.Update(time);
        }

        public static RenderTarget2D Draw(GameTime time)
        {
            BeforeDraw?.Invoke();
            return CurrentScene.Draw(time);
        }
    }
}
