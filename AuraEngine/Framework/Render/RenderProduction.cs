using AuraEngine.Utilities;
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
        protected void UseShader(IShader shader)
        {
            if (shader is null) throw new ArgumentNullException(nameof(shader), "Shader cannot be null.");
            if (shader.Disposed) throw new ObjectDisposedException(nameof(shader), "Shader has been disposed and cannot be used.");
            if (shader == _currentShader) return;
            shader.ApplyParameters();
            shader.ApplyTextures(1);
            shader.InnerEffect.CurrentTechnique.Passes[0].Apply();
            this._currentShader = shader;
        }

        protected void UseRenderTarget(RenderTarget2D target)
        {
            DrawingUtil.UseRenderTarget(target);
        }

        protected void DrawTexture(Texture2D source)
        {
            var spriteBatch = Global.SpriteBatch;
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone, _currentShader);
            spriteBatch.Draw(source, new rect(0, 0, source.Width, source.Height), col.White);
            spriteBatch.End();

        }

        private IShader? _currentShader;

        public bool Disposed { get; private set; }

        public void Dispose()
        {
            if (this.Disposed) return;
            this.Disposed = true;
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
        protected static RenderTarget2D GetBuffer(int width, int height)
        {
            return new RenderTarget2D(Global.Device, width, height);
            //  throw new NotImplementedException("RenderProduction.GetBuffer is not implemented yet. You should implement a buffer pool to manage render targets.");
        }

        /// <summary>
        /// Check if the render target buffer is in the pool.
        /// </summary>
        /// <param name="target"></param>
        /// <returns></returns>
        protected static bool BufferInPool(RenderTarget2D target)
        {
            //  throw new NotImplementedException("RenderProduction.BufferInPool is not implemented yet. You should implement a buffer pool to manage render targets.");
            return false; // Placeholder, as the pool management is not implemented yet.
        }

        /// <summary>
        /// Mark the render target buffer as unused and return it to the pool.
        /// </summary>
        /// <param name="target"></param>
        protected static void ReleaseBuffer(RenderTarget2D target)
        {
            target.Dispose();
            return;
            //  throw new NotImplementedException("RenderProduction.ReleaseBuffer is not implemented yet. You should implement a buffer pool to manage render targets.");
        }
    }
}
