using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Framework.Objects
{
    /// <summary>
    /// Defines the interface for surfaces in the Aura Engine framework. Surfaces are used to render drawable objects.
    /// </summary>
    public interface ISurface
    {
        /// <summary>
        /// Gets the name of the surface.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Gets or sets the render target for the surface.
        /// </summary>
        public BlendState Blend { get; set; }
    }
}
