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
         
        public class AssetLoadingStates
        {
            /// <summary>
            /// Indicates the resource type that is currently being loaded. <br/>
            /// Returns null if no resource is being loaded.
            /// </summary>
            public static string? LoadingInfo { get; internal set; }
            public static bool HeavyContentLoaded { get; internal set; } = false;
            public static bool LightContentLoaded { get; internal set; } = false;
            public static float HeavyLoadingProgress { get; internal set; } = 0.0f;

            static AssetLoadingStates()
            {
                LoadingInfo = null;
            }
        }
        [GameInitializer(estimatedWorkTime: 100)]
        public static void LoadLightContent()
        {
            GameStates.Global.Window.Title = RandIn(
                MenuLocalization.LoadingTitle0, MenuLocalization.LoadingTitle1,
                MenuLocalization.LoadingTitle2, MenuLocalization.LoadingTitle3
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

            GameStates.Global.Window.Title = MenuLocalization.GameTitle;
            Console.WriteLine("Heavy content loaded successfully.");
        }

        private static void LoadContent(bool heavy)
        {
            List<(Type, AssetAttribute)> assetContainers = GetLoadTargets(heavy);

            int solved = 0;
            var loader = GameStates.Global.DefaultContents;
            string root = loader.RootDirectory;

            foreach (var (type, assetAttribute) in assetContainers)
            {
                try
                {
                    LoadIn(Path.Combine(loader.RootDirectory, Path.Combine(assetAttribute.Paths)), loader, type, heavy);
                }
                finally
                {
                    loader.RootDirectory = root;
                }

                // temporarily we have not so much heavy content
                // to test the loading scene async we sleep in the loading thread.
                if (heavy)
                {
                    Thread.Sleep(500 * 1);

                    solved++;
                    AssetLoadingStates.HeavyLoadingProgress = solved * 1.0f / assetContainers.Count;
                }
            }
            AssetLoadingStates.LoadingInfo = null;
        }

        private static List<(Type, AssetAttribute)> GetLoadTargets(bool heavy)
        {
            List<(Type, AssetAttribute)> assetContainers = [];
            foreach (var type in typeof(SharedAssets).Assembly.GetTypes())
            {
                if (type.GetCustomAttributes(typeof(AssetAttribute), false).FirstOrDefault() is not AssetAttribute assetAttribute)
                    continue;
                if (!heavy && assetAttribute.Heavy)
                    continue;

                assetContainers.Add((type, assetAttribute));
            }

            return assetContainers;
        }

        internal static void ReloadTexture(string texturePath)
        {
            string path = Path.Combine("Content", texturePath);
            LoadIn(path, GameStates.Global.DefaultContents, typeof(Textures), true, true);
            AfterReload?.Invoke();
        }
        internal static event Action? AfterReload;

        private static void LoadIn(string root, ContentManager loader, Type target, bool heavy, bool forceReload = false)
        {
            loader.RootDirectory = root;
            foreach (var prop in target.GetProperties())
            {
                if (prop.GetCustomAttributes(typeof(AssetAttribute), false).FirstOrDefault() is not AssetAttribute assetAttribute)
                    continue;
                if (prop.SetMethod is null)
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
                if (prop.GetValue(prop.DeclaringType) != null && !forceReload)
                    continue; // already loaded
                string fullPath = Path.Combine(paths);
                try
                {
                    prop.SetValue(prop.DeclaringType, LoadProperty(loader, target, prop.PropertyType, fullPath));
                }
                catch (ContentLoadException e)
                {
                    Console.WriteLine($"Warn: Failed to load asset for property {prop.Name} in {target.Name}. {e.Message}");
                }
                catch (Exception e)
                {
                    Console.WriteLine($"Error: Failed to load asset for property {prop.Name} in {target.Name}. Error: {e.Message}");
                    throw new ResourceFaultException($"When loading asset for property {prop.Name} in {target.Name}, fatal error occured.", e);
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
            typeof(Texture), typeof(Texture2D), 
            typeof(Texture3D), typeof(FontWrapper), typeof(SpriteFont),
            typeof(SpriteSet)
        ];
        private static readonly HashSet<Type> _soundTypes = [
            typeof(SoundEffect), typeof(string)
        ];
        private static void DisplayInfo(Type? declaringType)
        {
            if (declaringType is null) return;
            if (_effectTypes.Contains(declaringType)) AssetLoadingStates.LoadingInfo = MenuLocalization.LoadingShaderTip;
            else if (_soundTypes.Contains(declaringType)) AssetLoadingStates.LoadingInfo = MenuLocalization.LoadingSoundTip;
            else if (_visualTypes.Contains(declaringType)) AssetLoadingStates.LoadingInfo = MenuLocalization.LoadingTextureTip;
            else AssetLoadingStates.LoadingInfo = declaringType.Name + " is loading...";
        }

        private static object LoadProperty(ContentManager loader, Type containerType, Type objectType, string path)
        {
            if (objectType.IsArray)
            {
                int size = 0;
                string extension = Path.GetExtension(path); 
                string pathWithoutExtension = Path.Combine(Path.GetDirectoryName(path) ?? string.Empty, Path.GetFileNameWithoutExtension(path));
                while (File.Exists(
                    Path.Combine(loader.RootDirectory, pathWithoutExtension + size.ToString() + (extension.IsNullOrEmpty() ? ".xnb" : extension))
                )) size++; 
                if(size == 0)
                    throw new ContentLoadException($"Could not match any file to array from path {path}");
                Array arr = Array.CreateInstance(objectType.GetElementType()!, size);
                for (int i = 0; i < size; i++)
                {
                    arr.SetValue(
                        LoadProperty(loader, containerType, objectType.GetElementType()!, pathWithoutExtension + i.ToString() + extension),
                        i
                    );
                }
                return arr;
            }
            DisplayInfo(objectType);

            if (objectType == typeof(Effect))
            {
                // Use the LoadingUtil to load the effect.
                return LoadingUtil.LoadEffect(Path.Combine(loader.RootDirectory, path));
            }
            else if (objectType == typeof(string))
            {
                if (containerType == typeof(Musics))
                {
                    // Try loading music path
                    string pathNoExtension = Path.Combine(loader.RootDirectory, Path.GetFileNameWithoutExtension(path));
                    string oggPath = pathNoExtension + ".ogg";
                    if (File.Exists(oggPath))
                        return oggPath;
                    throw new ContentLoadException($"Could not match music file from path {path}");
                }
                else if (containerType == typeof(Shaders))
                {
                    // Try loading compute shader path
                    string csPath = Path.Combine(loader.RootDirectory, Path.GetFileNameWithoutExtension(path)) + ".comp";
                    if (File.Exists(csPath))
                    { 
                        return File.ReadAllText(csPath);
                    }
                    throw new ContentLoadException($"Could not match compute shader file from path {path}");
                }
                throw new NotImplementedException();
            }
            else if (objectType == typeof(IShader))
            {
                Effect eff = LoadingUtil.LoadEffect(Path.Combine(loader.RootDirectory, path));
                return new StaticShader(eff);
            }
            else if (objectType == typeof(FontWrapper))
            {
                SpriteFont font = loader.Load<SpriteFont>(path);
                return new FontWrapper(font);
            }
            else if (objectType == typeof(Texture2D))
            {
                string xnbPath = Path.Combine(loader.RootDirectory, Path.GetFileNameWithoutExtension(path));
                string pngPath = xnbPath + ".png";
                if (File.Exists(xnbPath + ".xnb"))
                    return loader.Load<Texture2D>(path);
                else if (File.Exists(pngPath))
                    return Texture2D.FromFile(GameStates.Global.Device, pngPath);
                else throw new ContentLoadException($"Could not match texture file from path {path}");
            }
            else if (_defaultLoadTypes.Contains(objectType))
            {
                // Use ContentManager to load the asset in the default way.
                return loader.Load<object>(path);
            }
            else if (objectType.IsAssignableTo(typeof(ILoadableResources)))
            {
                var obj = Activator.CreateInstance(objectType) as ILoadableResources;
                obj!.Load(loader, path);
                return obj;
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
                BlackUnit = new Texture2D(GameStates.Global.Device, 1, 1);
                BlackUnit.SetData([col.Black]);
            }

            // These two is special. They does not load from content.
            // We init it by new Texture and fill with a single white pixel and a single black pixel.
            public static Texture2D PixUnit { get; internal set; } = null!;
            public static Texture2D BlackUnit { get; internal set; } = null!;

            [Asset(false, "spr_loading_day")]
            public static Texture2D LoadingDay { get; internal set; } = null!;

            [Asset(false, "spr_loading_sun")]
            public static Texture2D LoadingSun { get; internal set; } = null!;

            [Asset(false, "spr_loading_night")]
            public static Texture2D LoadingNight { get; internal set; } = null!;

            [Asset(false, "spr_loading_moon")]
            public static Texture2D LoadingMoon { get; internal set; } = null!;

            [Asset(true, "ui_main")]
            public static Texture2D MainUI { get; internal set; } = null!;

            [Asset(true, "ui_title")]
            public static Texture2D TitleUI { get; internal set; } = null!;

            [Asset(true, "ui_main_back")]
            public static Texture2D[] MainUIBackground { get; internal set; } = null!;

            [Asset(true, "over_grass")]
            public static SpriteSet OverlayGrass { get; internal set; } = null!;

            [Asset(true, "over_flower_red")]
            public static SpriteSet OverlayFlowerRed { get; internal set; } = null!;

            [Asset(true, "over_flower_blue")]
            public static SpriteSet OverlayFlowerBlue { get; internal set; } = null!;

            [Asset(true, "over_flower_pink")]
            public static SpriteSet OverlayFlowerPink { get; internal set; } = null!;

            [Asset(true, "over_flower_yellow")]
            public static SpriteSet OverlayFlowerYellow { get; internal set; } = null!;

            [Asset(true, "over_gravel")]
            public static SpriteSet OverlayGravel { get; internal set; } = null!;

            [Asset(true, "over_charcoal_shard")]
            public static SpriteSet OverlayCharcoalShard { get; internal set; } = null!;

            [Asset(true, "over_oak_tree")]
            public static SpriteSet OverlayOakTree { get; internal set; } = null!;

            [Asset(true, "ent_yun_zhu")]
            public static SpriteSet EntityYunZhu { get; internal set; } = null!;

            [Asset(true, "blk_set1")]
            public static Texture2D BlockSet1 { get; internal set; } = null!;

            [Asset(true, "blk_grass")]
            public static SpriteSet BlockGrass { get; internal set; } = null!;

            [Asset(true, "blk_dune")]
            public static SpriteSet BlockDune { get; internal set; } = null!;

            [Asset(true, "blk_dunetop")]
            public static SpriteSet BlockDuneTop { get; internal set; } = null!;

            [Asset(true, "blk_sand")]
            public static SpriteSet BlockSand { get; internal set; } = null!;

            [Asset(true, "blk_sandstone")]
            public static SpriteSet BlockSandstone { get; internal set; } = null!;

            [Asset(true, "blk_water")]
            public static SpriteSet BlockWater { get; internal set; } = null!; 

            [Asset(true, "item_gravel")]
            public static Texture2D ItemGravel { get; internal set; } = null!;

            [Asset(true, "item_wood_stick")]
            public static Texture2D ItemWoodStick { get; internal set; } = null!;

            [Asset(true, "item_charcoal_shard")]
            public static Texture2D ItemCharcoalShard { get; internal set; } = null!;

            [Asset(true, "item_flower_yellow")]
            public static Texture2D ItemFlowerYellow { get; internal set; } = null!;

            [Asset(true, "item_flower_pink")]
            public static Texture2D ItemFlowerPink { get; internal set; } = null!;

            [Asset(true, "item_flower_blue")]
            public static Texture2D ItemFlowerBlue { get; internal set; } = null!;

            [Asset(true, "item_flower_red")]
            public static Texture2D ItemFlowerRed { get; internal set; } = null!;

            [Asset(true, "item_fiber")]
            public static Texture2D ItemFiber { get; internal set; } = null!;

            [Asset(true, "item_torch")]
            public static Texture2D ItemTorch { get; internal set; } = null!;

            [Asset(true, "item_simple_spear")]
            public static Texture2D ItemSimpleSpear { get; internal set; } = null!;

            [Asset(true, "item_oak_log")]
            public static Texture2D ItemOakLog { get; internal set; } = null!;

            [Asset(true, "item_spatial_ring")]
            public static Texture2D ItemSpatialRing { get; internal set; } = null!;
        }

        /// <summary>
        /// Shaders used in the engine.  <br/>
        /// IShader are static shaders with no uniform parameters. <br/>
        /// Effects should be referenced by dynamic shader types to set parameters. iTime and iResolution will be set automatically.  <br/>
        /// </summary>
        [Asset(false, "Shaders")]
        public static class Shaders
        {
            [Asset(false, "anim_init.fx")]
            public static Effect AnimInit { get; private set; } = null!;

            [Asset(false, "anim_break_magic.fx")]
            public static Effect AnimBreakMagic { get; internal set; } = null!;

            [Asset(false, "anim_initbg.fx")]
            public static Effect AnimInitBack { get; private set; } = null!;

            [Asset(true, "anim_divine.fx")]
            public static Effect AnimDivine { get; private set; } = null!;

            [Asset(true, "anim_cloud.fx")]
            public static Effect AnimCloud { get; private set; } = null!;

            [Asset(true, "eff_world_lighting.fx")]
            public static Effect EffWorldLighting { get; private set; } = null!;

            [Asset(true, "eff_atlas_vp2t.fx")]
            public static Effect EffAtlasVP2T { get; private set; } = null!;

            [Asset(true, "eff_lightmap_vp2t.fx")]
            public static Effect EffLightmapVP2T { get; private set; } = null!;

            [Asset(true, "eff_solid_shadow_vp2.fx")]
            public static Effect EffSolidShadowVP2 { get; private set; } = null!;

            [Asset(true, "eff_overlay_shadow_vp4t3.fx")]
            public static Effect EffOverlayShadowVP4T3 { get; private set; } = null!;

            [Asset(true, "eff_empty_vp2ct.fx")]
            public static Effect EffEmptyVP2CT { get; private set; } = null!;

            [Asset(true, "eff_empty_vp2t.fx")]
            public static Effect EffEmptyVP2T { get; private set; } = null!;

            [Asset(true, "eff_empty_vp4ct.fx")]
            public static Effect EffEmptyVP4CT { get; private set; } = null!;

            [Asset(true, "eff_empty_vp4t.fx")]
            public static Effect EffEmptyVP4T { get; private set; } = null!;

            [Asset(true, "eff_empty_vp3ct.fx")]
            public static Effect EffEmptyVP3CT { get; private set; } = null!;

            [Asset(true, "eff_empty_vp3t.fx")]
            public static Effect EffEmptyVP3T { get; private set; } = null!;

            [Asset(false, "eff_transparent.fx")]
            public static IShader EffTransparent { get; private set; } = null!;

            [Asset(true, "eff_bound.fx")]
            public static Effect EffBound { get; private set; } = null!;

            [Asset(true, "eff_fluid_shadow_vp2.fx")]
            public static Effect EffFluidShadowVP2 { get; private set; } = null!;

            [Asset(true, "eff_point_light.fx")]
            public static Effect EffPointLight { get; private set; } = null!;

            [Asset(true, "eff_step_sample.fx")]
            public static Effect EffStepSample { get; private set; } = null!;

            [Asset(true, "eff_glow.fx")]
            public static Effect EffGlow { get; private set; } = null!;

            [Asset(true, "eff_seismic.fx")]
            public static Effect EffSeismic { get; private set; } = null!;

            [Asset(true, "eff_transform.fx")]
            public static Effect EffTransform { get; private set; } = null!;

            [Asset(true, "eff_col_transform.fx")]
            public static Effect EffColorTransform { get; private set; } = null!;

            [Asset(true, "eff_kawase_blur.fx")]
            public static Effect EffKawaseBlur { get; private set; } = null!;

            [Asset(true, "eff_brim_highlight.fx")]
            public static Effect EffBrimHighlight { get; private set; } = null!;

            [Asset(true, "eff_shatter.fx")]
            public static Effect EffShatter { get; private set; } = null!;

            [Asset(true, "mat_water_vp2t.fx")]
            public static Effect MatWaterVP2T { get; private set; } = null!;

            [Asset(true, "mat_water_vp3t.fx")]
            public static Effect MatWaterVP3T { get; private set; } = null!;

            [Asset(true, "mat_water_generate.comp")]
            public static string MatWaterGenerate { get; internal set; } = null!;

            [Asset(true, "mat_water_sim.comp")]
            public static string MatWaterSimulate { get; internal set; } = null!;

            [Asset(true, "mat_water_interact.comp")]
            public static string MatWaterInteract { get; internal set; } = null!;
        }

        [Asset(false, "Fonts")]
        public static class Fonts
        {
            [Asset(false, "ft_unifont")]
            public static FontWrapper Unifont { get; private set; } = null!;
        }

        [Asset(true, "Sounds")]
        public static class Sounds
        {
            [Asset(false, "sndui_menu_text_click")]
            public static SoundEffect UIMenuTextClick { get; private set; } = null!;

            [Asset(false, "sndui_menu_into_world")]
            public static SoundEffect UIMenuIntoWorld { get; private set; } = null!;

            [Asset(false, "sndui_error")]
            public static SoundEffect UIError { get; private set; } = null!;

            [Asset(false, "sndblk_break_leaf")]
            public static SoundEffect BlockBreakLeaf { get; private set; } = null!;
        }

        [Asset(false, "Musics")]
        public static class Musics
        {
            [Asset(false, "heaven_awaits")]
            public static string MusicHeavenAwaits { get; private set; } = null!; 

            [Asset(false, "ambient_overworld_rebirth")]
            public static string AmbientOverworldRebirth { get; private set; } = null!; 
        }
    }
}
