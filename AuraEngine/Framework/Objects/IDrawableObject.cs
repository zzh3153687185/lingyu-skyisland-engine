using AuraEngine.Framework.Render;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AuraEngine.Framework.Objects
{
    /// <summary>
    /// Defines the interface for drawable objects in the Aura Engine framework. In every frame the game engine will call the draw method of each drawable object to render it on an indicated surface.
    /// </summary>
    public interface IDrawableObject : IGameObject
    {
        ISurface Surface { get; set; }
        void Draw(IFrameEventArgs args);
    }
}
