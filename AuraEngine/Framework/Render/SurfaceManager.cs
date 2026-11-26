using AuraEngine.Framework.Objects;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Buffers;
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
        SortedSet<ISurface> _surfacesToDraw = [];
        Dictionary<ISurface, int> _surfaceIds = [];
        List<List<IDrawableObject>> _surfaceObjects = [];
        public void DrawAll(ISurfaceDrawArgs args)
        {
            int sz = _surfaceIds.Count;
            _surfaceObjects.ForEach(s => s.Clear());
            foreach(var obj in args.DrawableObjects)
            {
                if(_surfaceIds.TryGetValue(obj.Surface, out int id))
                {
                    _surfaceObjects[id].Add(obj);
                }
                else
                {
                    _surfaceIds.Add(obj.Surface, sz);
                    sz++; 
                    _surfacesToDraw.Add(obj.Surface); 
                    _surfaceObjects.Add(new(8) { obj });
                }
            }
            foreach (var surf in _surfacesToDraw)
            {
                List<IDrawableObject> objs = _surfaceObjects[_surfaceIds[surf]];
                surf.BeginDraw(args);
                foreach(var obj in objs)
                {
                    obj.Draw(args);
                }
                surf.EndDraw();
            }
            foreach(var surf in _surfacesToDraw)
            {
                RenderProduction.ReleaseBuffer(surf.RenderTarget);
            }
        }

        internal void ReleaseOwnedTargets()
        {
            var released = new HashSet<ISurface>(ReferenceEqualityComparer.Instance);
            foreach (var surface in _surfaces.Values)
                if (released.Add(surface) && surface is Surface owned) owned.ReleaseOwnedTargets();
            foreach (var surface in _surfaceIds.Keys)
                if (released.Add(surface) && surface is Surface owned) owned.ReleaseOwnedTargets();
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