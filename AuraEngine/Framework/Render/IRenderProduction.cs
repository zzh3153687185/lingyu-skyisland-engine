using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Framework.Render
{
    /// <summary>
    /// Defines the interface for render productions in the Aura Engine framework. Render productions are used for post effect for surfaces.
    /// </summary>
    public interface IRenderProduction
    {
        /// <summary>
        /// Indicates whether the render production has been disposed. A disposed render production cannot be used and should be removed from the list before applying.
        /// </summary>
        public bool Disposed { get; }

        /// <summary>
        /// Applies the render production to the given source render target and returns a new render target with the applied effect.
        /// </summary>
        /// <param name="source"></param>
        /// <param name="args"></param>
        /// <returns></returns>
        public RenderTarget2D Apply(RenderTarget2D source, IFrameEventArgs args);

        /// <summary>
        /// Disposes the render production. This method should be called when the render production is no longer needed to free up resources.
        /// </summary>
        void Dispose();
    }
}
