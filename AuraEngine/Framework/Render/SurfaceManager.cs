using AuraEngine.Framework.Objects;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace AuraEngine.Framework.Render
{
    /// <summary>
    /// The default implementation of the ISurfaceManager interface. 
    /// </summary>
    public class SurfaceManager : ISurfaceManager
    {
        public Surface Default { get; private set; } = new Surface() { Name = "Default", Priority = 0.0f, RenderOrder = SpriteSortMode.FrontToBack };

        ISurface ISurfaceManager.Default => this.Default;

        public ISurface Get(string name)
        {
            if (this._surfaces.TryGetValue(name, out ISurface? surface))
            {
                return surface;
            }
            throw new KeyNotFoundException($"Surface '{name}' does not exist.");
        }
        public void DrawAll(ISurfaceDrawArgs args)
        {
            SortedDictionary<ISurface, List<IDrawableObject>> surfacesToDraw = [];
            surfacesToDraw.Add(Default, []);
            foreach (var obj in args.DrawableObjects)
            {
                if (!surfacesToDraw.TryGetValue(obj.Surface, out List<IDrawableObject>? list))
                {
                    list = [];
                    surfacesToDraw.Add(obj.Surface, list);
                }
                list.Add(obj);
            }
            foreach (var kvp in surfacesToDraw)
            {
                var surf = kvp.Key;
                surf.BeginDraw(args);
                foreach(var obj in kvp.Value)
                {
                    obj.Draw(args);
                }
                surf.EndDraw();
            }
        }

        private readonly Dictionary<string, ISurface> _surfaces = [];

        public void Add(ISurface surface)
        {
            this._surfaces.Add(surface.Name, surface);
        }

        public SurfaceManager()
        {
            this.Add(this.Default);
        }
    }
}