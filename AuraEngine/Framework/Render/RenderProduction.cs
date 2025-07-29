using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AuraEngine.Framework.Render
{
    /// <summary>
    /// The default implement of the IRenderProduction interface. 
    /// </summary>
    public abstract class RenderProduction : IRenderProduction
    {
        public bool Disposed { get; private set; }

        public void Dispose()
        {
            if (Disposed) return;
            Disposed = true;
            DisposedEvent?.Invoke();
        }
        public event Action? DisposedEvent;

        public abstract RenderTarget2D Apply(RenderTarget2D source, IFrameEventArgs args);

        /// <summary>
        /// Get a pre-created render target buffer from pool with the specified width and height.
        /// If pool has no suitable buffer, it will create a new one and return it.
        /// If pool has too many buffers after created, Some unused buffers with other size may be removed to keep the pool size reasonable.
        /// </summary>
        /// <param name="width"></param>
        /// <param name="height"></param>
        /// <returns></returns>
        public static RenderTarget2D GetBuffer(int width, int height)
        {
            return new RenderTarget2D(Global.Device, width, height);
          //  throw new NotImplementedException("RenderProduction.GetBuffer is not implemented yet. You should implement a buffer pool to manage render targets.");
        }

        /// <summary>
        /// Mark the render target buffer as unused and return it to the pool.
        /// </summary>
        /// <param name="target"></param>
        public static void ReleaseBuffer(RenderTarget2D target)
        {
            target.Dispose();
            return;
 //           throw new NotImplementedException("RenderProduction.ReleaseBuffer is not implemented yet. You should implement a buffer pool to manage render targets.");
        }
    }
}
