using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Diagnostics.CodeAnalysis;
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
        /// Gets the render target for the surface. This is where drawable objects will be rendered. If EndDraw is not called, this may be null.
        /// </summary>
        public RenderTarget2D? RenderTarget { get; }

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
        /// Appends a render production to the surface and return itself. Render productions are used for post effects or additional rendering steps on the surface.
        /// </summary>
        /// <param name="production"></param>
        [MemberNotNull(nameof(RenderTarget))]
        public T AppendProduction<T>(T production) where T : IRenderProduction;
    }
}
