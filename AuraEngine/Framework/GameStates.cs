using AuraEngine.Framework.Input;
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
using static AuraEngine.Framework.GameStates;

namespace AuraEngine.Framework
{
    public static partial class GameStates
    { 
        public static IScene CurrentScene { get; private set; } = null!;
        public static ISceneData SceneData => CurrentScene.Data;
 
        /// <summary>
        /// The second step for initializing the engine.<br/>
        /// Calls all static methods with <see cref="Initialize.GameInitializerAttribute"/> in the loaded assemblies.<br/>
        /// The call order is determined by the <see cref="Initialize.GameInitializerAttribute.EstimatedWorkTime"/> specified in the attribute.<br/>
        /// </summary>
        public static void InitializeContent()
        {
            InitializeHelper.CallInitializeMethods(_initializeData.LoadedAssemblies ?? throw Step1NotFinish);
        }

        private static InvalidOperationException Step1NotFinish => new("GameStates is not initialized. Call Initialize() first.");

        public static IGlobals Global => _global ?? throw Step1NotFinish;
        private static Globals? _global;

        public static IInitializeData InitializeData => _initializeData;
        private static readonly InitializeDataSource _initializeData = new();
        private static Game? _game;
        public static bool GameOnFocus => _game?.IsActive ?? false;
        public static KeyManager KeyInput { get; private set; } = new();

        /// <summary>
        /// The first step for initializing the engine.<br/>
        /// Global data and scene are initialized here.<br/>
        /// </summary>
        /// <param name="game"></param>
        public static void Initialize(Game game, MonogameSettings settings)
        {
            _game = game;
            AuraSpriteBatch batch = new(game.GraphicsDevice);
            _global = new Globals()
            {
                GameSettings = settings,
                SpriteBatch = batch,
                Window = game.Window,
                Device = game.GraphicsDevice,
                ServiceProvider = game.Services,
                DefaultContents = new(game.Services, "Content")
            };

            // force load all the assemblies from dlls in the root directory.
            Assembly[] assemblies = InitializeHelper.LoadAssemblies();

            List<Assembly> loadedAssemblies = [];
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

            CurrentScene = InitializeHelper.GetMainScene(loadedAssemblies);
            _initializeData.LoadedAssemblies = loadedAssemblies;
        }

        private static IScene? _sceneChangeTarget;
        public static void ChangeScene(IScene target)
        {
            if (_sceneChangeTarget != null)
            {
                // scene is changing. Throw an exception
                throw new InvalidOperationException("In one frame you cannot call ChangeScene multiple times.");
            }
            _sceneChangeTarget = target;
        }
        public static event Action<GameTime>? BeforeUpdate;
        public static event Action<GameTime>? AfterUpdate;
        public static event Action<GameTime>? BeforeDraw;

        public static void Update(GameTime time)
        {
            // In every frame we check whether scene is changed. 
            if (_sceneChangeTarget != null)
            {
                CurrentScene?.Leave();
                CurrentScene = _sceneChangeTarget;
                _sceneChangeTarget = null;
            }
            BeforeUpdate?.Invoke(time);
            CurrentScene.Update(time);
            AfterUpdate?.Invoke(time);
        }

        public static RenderTarget2D Draw(GameTime time)
        {
            BeforeDraw?.Invoke(time);
            return CurrentScene.Draw(time);
        }
    }
}
