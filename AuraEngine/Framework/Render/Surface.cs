using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace AuraEngine.Framework.Render
{
    /// <summary>
    /// The default implementation of the ISurface interface.
    /// </summary>
    public class Surface : ISurface
    {
        private int _width, _height;

        public Surface()
        {
            this._width = -1;
            this._height = -1;
        }

        public string Name { get; init; } = string.Empty;

        public BlendState Blend { get; set; } = BlendState.Opaque;
        public SpriteSortMode RenderOrder { get; set; } = SpriteSortMode.Deferred;
        public Matrix ViewTransform { get => _transform ?? Matrix.Identity; set => _transform = value; }
        private Matrix? _transform = null;
        public col BackgroundColor { get; set; } = col.Transparent;
        public SamplerState Sampler { get; set; } = SamplerState.PointClamp;
        public SurfaceSize Size { get; set; } = SurfaceSize.Auto;

        private RenderTarget2D? _first;
        protected RenderTarget2D? RawBuffer => _first!;
        public RenderTarget2D? RenderTarget { get; protected set; }

        public float Priority { get; init; } = 0.0f; 

        private readonly List<IRenderProduction> _renderProductions = [];

        public T AppendProduction<T>(T production) where T : IRenderProduction
        {
            this._renderProductions.Add(production);
            return production;
        }

        protected virtual RenderTarget2D GenerateRawTarget(int width, int height)
        {
            return new RenderTarget2D(
                GameStates.Global.Device, width, height,
                false, SurfaceFormat.Color, DepthFormat.None)
            { Name = this.Name + "_FIRST" };
        }

        [MemberNotNull(nameof(_first))]
        protected void ValidateBound()
        {
            // if client bound is changed, we need to recreate the render target
            int curWidth = Size.Width,
                curHeight = Size.Height;
            if (_first is null || this._width != curWidth || this._height != curHeight)
            {
                this._width = curWidth;
                this._height = curHeight;
                this._first?.Dispose();
                this._first = GenerateRawTarget(this._width, this._height);
            }
        }

        private bool _drawBegan = false;
        private IFrameEventArgs? _args;
        public virtual void BeginDraw(IFrameEventArgs args)
        {
            if (_drawBegan)
            {
                throw new System.InvalidOperationException("BeginDraw has already been called. Call EndDraw before calling BeginDraw again.");
            }
            _drawBegan = true;
            this._args = args;
            this.ValidateBound();
            // we will draw to the first render target
            this._first.UseRenderTarget();
            DrawingUtil.Clear(this.BackgroundColor);
            GameStates.Global.SpriteBatch.Begin(
                this.RenderOrder, this.Blend, this.Sampler,
                DepthStencilState.None, RasterizerState.CullNone,
                null, this.ViewTransform * Size.Transform
            );
        }

        private void ValidateRenderProductions()
        {
            this._renderProductions.RemoveAll(p => p.Disposed);
        }

        [MemberNotNull(nameof(RenderTarget))]
        public virtual void EndDraw()
        {
            if (!_drawBegan)
            {
                throw new System.InvalidOperationException("BeginDraw must be called before EndDraw.");
            }
            GameStates.Global.SpriteBatch.End();

            this.ValidateRenderProductions();
            RenderTarget2D cur = this._first!;
            // apply all render productions
            foreach (var production in this._renderProductions)
            {
                cur = production.Apply(cur, this._args!);
            }
            this.RenderTarget = cur;
            _drawBegan = false;
        }

        // The output may refer to a shared post-processing pool. Only _first is owned here.
        internal virtual void ReleaseOwnedTargets()
        {
            _first?.Dispose();
            _first = null;
            RenderTarget = null;
        }

        public vec2 XY(float u, float v)
        {
            ValidateBound();
            Matrix m = Matrix.Invert(Size.Transform);
            return new vec2(u * _width, v * _height) * m; 
        } 
    }
}
