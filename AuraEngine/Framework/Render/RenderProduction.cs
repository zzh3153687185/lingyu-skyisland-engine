using AuraEngine.Framework.Initialize;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Transactions;

namespace AuraEngine.Framework.Render
{
    /// <summary>
    /// The default implement of the IRenderProduction interface.  
    /// </summary>
    public abstract class RenderProduction : IRenderProduction
    {
        private RenderTarget2D? _curTarget;

        /// <summary>
        /// Activates the specified shader for subsequent rendering operations.
        /// </summary>
        /// <param name="shader">The shader to be used. Must not be null or disposed.</param>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="shader"/> is null.</exception>
        /// <exception cref="ObjectDisposedException">Thrown if <paramref name="shader"/> has been disposed.</exception>
        protected void UseShader(IShader shader)
        {
            if (shader is null) throw new ArgumentNullException(nameof(shader), "Shader cannot be null.");
            if (shader.Disposed) throw new ObjectDisposedException(nameof(shader), "Shader has been disposed and cannot be used.");
            if (shader == this._currentShader) return;
            shader.ApplyParameters();
            shader.ApplyTextures(1);
            shader.InnerEffect.CurrentTechnique.Passes[0].Apply();
            this._currentShader = shader;
        }

        protected void UseRenderTarget(RenderTarget2D target)
        {
            _curTarget = target;
            DrawingUtil.UseRenderTarget(target);
        }

        protected void DrawTexture(Texture2D source)
        {
            if(source == _curTarget) 
                throw new InvalidOperationException("You cannot draw a rendertarget to itself.");
            
            var spriteBatch = GameStates.Global.SpriteBatch;
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone, this._currentShader);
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

        private static readonly bool[] _bufferAllocated = new bool[8];
        private static readonly bool[] _bufferUsed = new bool[8];
        private static readonly RenderTarget2D[] _buffer = new RenderTarget2D[8];
        private static int _bufferPointer = 0;

        [GameInitializer(estimatedWorkTime: 0)]
        public static void Initialize()
        {
            GameStates.BeforeDraw += (t) =>
            {
                Array.Fill(_bufferAllocated, false);
            };
        }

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
            // Use clock algorithm to allocate buffer. When no suitable buffer, dispose a recently unused buffer is preferred.
            for (; true; _bufferPointer = (_bufferPointer + 1) & 7)
            {
                int i = _bufferPointer;
                // if all buffer is allocated this may cause an infinite loop, but this case is rare, we may handle it in future.
                if (_bufferAllocated[i]) continue;
                if (_buffer[i] == null)
                {
                    _bufferAllocated[i] = true;
                    _bufferUsed[i] = true;
                    return _buffer[i] = new RenderTarget2D(GameStates.Global.Device, width, height);
                }
                if(_buffer[i].Width == width && _buffer[i].Height == height)
                {
                    _bufferAllocated[i] = true;
                    _bufferUsed[i] = true;
                    return _buffer[i];
                }
                if (_bufferUsed[i])
                {
                    _bufferUsed[i] = false; // Remove the mark but keep the buffer.
                    continue;
                }
                // Remove this buffer and create a new one.
                _bufferAllocated[i] = true;
                _bufferUsed[i] = true;
                _buffer[i].Dispose();
                return _buffer[i] = new RenderTarget2D(GameStates.Global.Device, width, height);
            }
        }

        /// <summary>
        /// Check if the render target buffer is in the pool.
        /// </summary>
        /// <param name="target"></param>
        /// <returns></returns>
        public static bool BufferInPool(RenderTarget2D target)
        {
            for(int i = 0; i < _buffer.Length; i++)
            {
                if (_buffer[i] == target)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Mark the render target buffer as unused and return it to the pool.
        /// </summary>
        /// <param name="target"></param>
        public static void ReleaseBuffer(RenderTarget2D target)
        {
            for (int i = 0; i < _buffer.Length; i++)
            {
                if (_buffer[i] == target)
                {
                    _bufferAllocated[i] = false;
                    return;
                }
            } 
        }
    }
}
