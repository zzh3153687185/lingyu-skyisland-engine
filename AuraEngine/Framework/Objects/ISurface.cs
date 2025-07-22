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

        /// <summary>
        /// Gets or sets the sort order for entities in this surface
        /// </summary>
        public SpriteSortMode RenderOrder { get; set; }

        /// <summary>
        /// Gets or sets the render target for the surface. This is where drawable objects will be rendered.
        /// </summary>
        public RenderTarget2D RenderTarget { get; set; }

        /// <summary>
        /// Begins the drawing process for the surface. This method is called at the start of each frame to prepare the surface for rendering drawable objects.
        /// </summary>
        /// <param name="args"></param>
        public void BeginDraw(IFrameEventArgs args);

        /// <summary>
        /// Ends the drawing process for the surface. This method is called at the end of each frame to finalize the rendering of drawable objects.
        /// After this method is called, render target is updated and ready to use.
        /// </summary> 
        public void EndDraw();
    }
}
