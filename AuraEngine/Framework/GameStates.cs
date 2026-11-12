using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenTK;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Windowing.GraphicsLibraryFramework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace AuraEngine.Framework
{
    public static partial class GameStates
    {
        public static IScene CurrentScene { get; private set; } = null!;
        public static ISceneData SceneData => CurrentScene.Data;

        /// <summary>
        /// Indicates if the game is running on a mobile platform.
        /// </summary>
        public static bool IsMobile { get; } = OperatingSystem.IsAndroid() || OperatingSystem.IsIOS();

        /// <summary>
        /// Indicates if the game is running on a desktop platform.
        /// </summary>
        public static bool IsDesktop { get; } = OperatingSystem.IsMacOS() || OperatingSystem.IsLinux() || OperatingSystem.IsWindows();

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

        [DllImport("SDL2", CallingConvention = CallingConvention.Cdecl, EntryPoint = "SDL_GL_GetProcAddress")]
        private static extern IntPtr SDL_GL_GetProcAddress([MarshalAs(UnmanagedType.LPStr)] string proc);

        class MonogameSDLBindingContext : IBindingsContext
        {
            public nint GetProcAddress(string procName)
            {
                return SDL_GL_GetProcAddress(procName);
            }
        }
         
        public static void InitializeOpenTK()
        {
            // Try to initialize OpenTK GL bindings using SDL's proc address getter.
            // This is necessary because we call OpenTK.GL.* directly elsewhere (GenerateMipmaps).
            var glType = typeof(GL);
            GL.LoadBindings(new MonogameSDLBindingContext()); 
            string versionString = GL.GetString(StringName.Version);
            string glslVersionString = GL.GetString(StringName.ShadingLanguageVersion);
            Console.WriteLine($"OpenGL Version: {versionString}");
            Console.WriteLine($"GLSL Shader Version: {glslVersionString}");
        }

        /// <summary>
        /// The first step for initializing the engine.<br/>
        /// Global data and scene are initialized here.<br/>
        /// </summary>
        /// <param name="game"></param>
        public static void Initialize(Game game, MonogameSettings settings)
        {
            _game = game;
            KeyInput.Attach(game);
            AuraSpriteBatch batch = new(game.GraphicsDevice);
            _global = new Globals()
            {
                GameSettings = settings,
                SpriteBatch = batch,
                Window = game.Window,
                Device = game.GraphicsDevice,
                ServiceProvider = game.Services,
                DefaultContents = new(game.Services, "Content"), 
            };
            InitializeOpenTK();

            // force load all the assemblies from dlls in the root and mod directory.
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
        internal static bool IsSceneChangePending => _sceneChangeTarget is not null;
        public static void ChangeScene(IScene target)
        {
            BeforeSceneChanged?.Invoke();
            if (_sceneChangeTarget != null)
            {
                // scene is changing. Throw an exception
                throw new InvalidOperationException("In one frame you cannot call ChangeScene multiple times.");
            }
            _sceneChangeTarget = target;
        }
        public static event Action? BeforeSceneChanged;
        public static event Action? AfterSceneChanged;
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
                AfterSceneChanged?.Invoke();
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

        public static event Action? BeforeExit;

        public static void ExitGame()
        {
            BeforeExit?.Invoke();
            _game?.Exit();
        }
    }
}
