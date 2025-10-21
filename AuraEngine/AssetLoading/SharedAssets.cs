using AuraEngine.Framework;
using AuraEngine.Framework.Initialize;
using AuraEngine.Framework.Render;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;

namespace AuraEngine.AssetLoading
{
    public static class SharedAssets
    { 
        [AttributeUsage(AttributeTargets.Property | AttributeTargets.Class, Inherited = false, AllowMultiple = true)]
        private sealed class AssetAttribute(bool heavy = false, params string[] paths) : Attribute
        {
            public bool Heavy => heavy;
            public string[] Paths => paths;
        }

        public static class AssetLoadingStates
        {
            public static string LoadingInfo { get; internal set; } 
            public static bool HeavyContentLoaded { get; internal set; } = false;
            public static bool LightContentLoaded { get; internal set; } = false;

            static AssetLoadingStates()
            {
                LoadingInfo = Localization.GameStartTip;
            }
        }
        [GameInitializer(estimatedWorkTime: 100)]
        public static void LoadLightContent()
        {
            GameStates.Global.Window.Title = RandIn(
                Localization.LoadingTitle0, Localization.LoadingTitle1, 
                Localization.LoadingTitle2, Localization.LoadingTitle3
            );
            Textures.Initialize();
            LoadContent(false);
            AssetLoadingStates.LightContentLoaded = true;
            Console.WriteLine("Light content loaded successfully.");
        }

        [GameInitializer(estimatedWorkTime: 10000)]
        public static void LoadHeavyContent()
        {
            LoadContent(true);
            AssetLoadingStates.HeavyContentLoaded = true;

            // temporarily we have not so much heavy content
            // to test the loading scene async we sleep in the loading thread.
            Thread.Sleep(1000 * 1);

            GameStates.Global.Window.Title = Localization.GameTitle;
            Console.WriteLine("Heavy content loaded successfully.");
        }

        private static void LoadContent(bool heavy)
        {
            var loader = GameStates.Global.DefaultContents;
            foreach (var type in typeof(SharedAssets).Assembly.GetTypes())
            {
                if (type.GetCustomAttributes(typeof(AssetAttribute), false).FirstOrDefault() is not AssetAttribute assetAttribute)
                    continue;
                if (!heavy && assetAttribute.Heavy)
                    continue;

                LoadIn(Path.Combine("Content", Path.Combine(assetAttribute.Paths)), loader, type, heavy);
            }
        }

        private static void LoadIn(string root, ContentManager loader, Type target, bool heavy)
        {
            loader.RootDirectory = root;
            foreach (var prop in target.GetProperties())
            {
                if (prop.GetCustomAttributes(typeof(AssetAttribute), false).FirstOrDefault() is not AssetAttribute assetAttribute)
                    continue;
                if (prop.SetMethod == null)
                {
                    Console.WriteLine($"Property {prop.Name} in {target.Name} is not writable. Skipping asset loading for this property.");
                    continue; // skip properties that are not writable
                }
                if (!prop.SetMethod.IsStatic)
                {
                    Console.WriteLine($"Property {prop.Name} in {target.Name} is not static. Skipping asset loading for this property.");
                    continue; // skip non-static properties
                }
                if (assetAttribute.Heavy && !heavy)
                    continue; // skip heavy assets if not loading heavy content
                string[] paths = assetAttribute.Paths;
                if (paths.Length == 0)
                    continue;
                if (prop.GetValue(prop.DeclaringType) != null)
                    continue; // already loaded
                string fullPath = Path.GetFileNameWithoutExtension(Path.Combine(paths));
                try
                {
                    LoadProperty(loader, prop, fullPath);
                }
                catch (ContentLoadException e)
                {
                    Console.WriteLine($"Warn: Failed to load asset for property {prop.Name} in {target.Name}. {e.Message}"); 
                }
                catch (Exception e)
                {
                    Console.WriteLine($"Error: Failed to load asset for property {prop.Name} in {target.Name}. Error: {e.Message}");
                    throw;
                }
            }
        }

        /// <summary>
        /// Default types that can be loaded by the SharedAssets loader.
        /// </summary>
        private static readonly HashSet<Type> _defaultLoadTypes = [
            typeof(Texture2D),
            typeof(SoundEffect)
        ];

        private static readonly HashSet<Type> _effectTypes = [
            typeof(Effect), typeof(IShader)
        ];
        private static readonly HashSet<Type> _visualTypes = [
            typeof(Texture), typeof(Texture2D), typeof(Texture3D), typeof(FontWrapper), typeof(SpriteFont)
        ];
        private static readonly HashSet<Type> _soundTypes = [
            typeof(SoundEffect)
        ];
        private static void DisplayInfo(Type? declaringType)
        {
            if (declaringType == null) return;
            if (_effectTypes.Contains(declaringType)) AssetLoadingStates.LoadingInfo = Localization.LoadingShaderTip;
            else if (_soundTypes.Contains(declaringType)) AssetLoadingStates.LoadingInfo = Localization.LoadingSoundTip;
            else if (_visualTypes.Contains(declaringType)) AssetLoadingStates.LoadingInfo = Localization.LoadingTextureTip;
            else AssetLoadingStates.LoadingInfo = declaringType.Name + " is loading...";
        }

        private static void LoadProperty(ContentManager loader, System.Reflection.PropertyInfo prop, string path)
        {
            DisplayInfo(prop.PropertyType);

            if (_defaultLoadTypes.Contains(prop.PropertyType))
            {
                // Use ContentManager to load the asset in the default way.
                prop.SetValue(prop.DeclaringType, loader.Load<object>(path));
                return;
            }
            else if (prop.PropertyType == typeof(Effect))
            { 
                // Use the LoadingUtil to load the effect.
                prop.SetValue(prop.DeclaringType, LoadingUtil.LoadEffect(Path.Combine(loader.RootDirectory, path)));
                return;
            }
            else if(prop.PropertyType == typeof(IShader))
            {
                Effect eff = LoadingUtil.LoadEffect(Path.Combine(loader.RootDirectory, path));
                prop.SetValue(prop.DeclaringType, new StaticShader(eff));
                return;
            }
            else if (prop.PropertyType == typeof(FontWrapper))
            {
                SpriteFont font = loader.Load<SpriteFont>(path);
                prop.SetValue(prop.DeclaringType, new FontWrapper(font));
                return;
            }
            throw new NotImplementedException();
        }


        [Asset(false, "Textures")]
        public static class Textures
        {
            // called from SharedAssets.LoadContent(). Do not need Initialize Attribute
            internal static void Initialize()
            {
                PixUnit = new Texture2D(GameStates.Global.Device, 1, 1);
                PixUnit.SetData([col.White]);
            }

            // This one is special. It does not load from content.
            // We init it by new Texture and fill with a single white pixel.
            public static Texture2D PixUnit { get; internal set; } = null!;

            [Asset(false, "spr_loading_day")]
            public static Texture2D LoadingDay {  get; internal set; } = null!;

            [Asset(false, "spr_loading_sun")]
            public static Texture2D LoadingSun { get; internal set; } = null!;

            [Asset(false, "spr_loading_night")]
            public static Texture2D LoadingNight { get; internal set; } = null!;

            [Asset(false, "spr_loading_moon")]
            public static Texture2D LoadingMoon { get; internal set; } = null!;

            [Asset(true, "ui_main")]
            public static Texture2D MainUI { get; internal set; } = null!;

            [Asset(true, "blk_grass")]
            public static Texture2D BlockGrass { get; internal set; } = null!;

            [Asset(true, "blk_dune")]
            public static Texture2D BlockDune { get; internal set; } = null!;

            [Asset(true, "blk_water")]
            public static Texture2D BlockWater { get; internal set; } = null!;
        }

        /// <summary>
        /// Shaders used in the engine.  <br/>
        /// IShader are static shaders with no uniform parameters. <br/>
        /// Effects should be referenced by dynamic shader types to set parameters.  <br/>
        /// </summary>
        [Asset(false, "Shaders")]
        public static class Shaders
        {
            [Asset(false, "anim_init.fx")]
            public static Effect AnimInit { get; private set; } = null!;

            [Asset(false, "anim_initbg.fx")]
            public static Effect AnimInitBack { get; private set; } = null!;

            [Asset(false, "eff_transparent.fx")]
            public static IShader EffTransparent { get; private set; } = null!;

            [Asset(true, "eff_bound.fx")]
            public static Effect EffBound { get; private set; } = null!;

            [Asset(true, "eff_glow.fx")]
            public static Effect EffGlow { get; private set; } = null!;
        }

        [Asset(false, "Fonts")]
        public static class Fonts
        {
            [Asset(false, "ft_unifont")]
            public static FontWrapper Unifont { get; private set; } = null!;
        }
    }
}
