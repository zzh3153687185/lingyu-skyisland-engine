using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Numerics;

namespace AuraEngine.Framework.Render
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
        /// Gets or sets the transformation matrix for the surface. This matrix is used to transform drawable objects before rendering them on the surface.
        /// </summary>
        public Matrix Transform { get; set; }

        /// <summary>
        /// Gets the render target for the surface. This is where drawable objects will be rendered.
        /// </summary>
        public RenderTarget2D RenderTarget { get; }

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

        /// <summary>
        /// Appends a render production to the surface. Render productions are used for post effects or additional rendering steps on the surface.
        /// </summary>
        /// <param name="production"></param>
        public void AppendProduction(IRenderProduction production);
    }
}
