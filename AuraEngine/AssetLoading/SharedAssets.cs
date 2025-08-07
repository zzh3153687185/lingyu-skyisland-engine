using AuraEngine.Framework.Initialize;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AuraEngine.AssetLoading
{
    public static class SharedAssets
    {
        [AttributeUsage(AttributeTargets.Property | AttributeTargets.Class, Inherited = false, AllowMultiple = true)]
        private sealed class AssetAttribute(params string[] paths) : Attribute
        {
            public string[] Paths => paths;
        }

        [GameInitializer]
        public static void LoadContent()
        {
            Textures.Initialize();
            var loader = Global.DefaultContents;
            foreach (var type in typeof(SharedAssets).Assembly.GetTypes())
            {
                if (type.GetCustomAttributes(typeof(AssetAttribute), false).FirstOrDefault() is not AssetAttribute assetAttribute)
                    continue;

                LoadIn(Path.Combine("Content", Path.Combine(assetAttribute.Paths)), loader, type);
            }
        }
        private static void LoadIn(string root, ContentManager loader, Type target)
        {
            loader.RootDirectory = root;
            foreach (var prop in target.GetProperties())
            {
                if (prop.GetCustomAttributes(typeof(AssetAttribute), false).FirstOrDefault() is not AssetAttribute assetAttribute)
                    continue;
                string[] paths = assetAttribute.Paths;
                if (paths.Length == 0)
                    continue;
                string fullPath = Path.GetFileNameWithoutExtension(Path.Combine(paths));
                LoadProperty(loader, prop, fullPath);
            }
        }

        private static readonly HashSet<Type> _defaultLoadTypes = [
            typeof(Texture2D),
            typeof(SoundEffect)
        ];
        private static void LoadProperty(ContentManager loader, System.Reflection.PropertyInfo prop, string path)
        {
            if (_defaultLoadTypes.Contains(prop.PropertyType))
            {
                prop.SetValue(prop.DeclaringType, loader.Load<object>(path));
                return;
            }
            else if (prop.PropertyType == typeof(Effect))
            {
                prop.SetValue(prop.DeclaringType, LoadingUtil.LoadEffect(Path.Combine(loader.RootDirectory, path)));
                return;
            }
            throw new NotImplementedException();
        }

        [Asset("Textures")]
        public static class Textures
        {
            // called from SharedAssets.LoadContent(). Do not need Initialize Attribute
            internal static void Initialize()
            {
                PixUnit = new Texture2D(Global.Device, 1, 1);
                PixUnit.SetData([col.White]);
            }

            // This one is special. It does not load from content.
            // We init it by new Texture and fill with a single white pixel.
            public static Texture2D PixUnit { get; internal set; } = null!;
        }

        [Asset("Shaders")]
        public static class Shaders
        {
            [Asset("anim_init.fx")]
            public static Effect AnimInit { get; private set; } = null!;
        }
    }
}
