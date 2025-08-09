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
            this._width = GameStates.Global.Window.ClientBounds.Width;
            this._height = GameStates.Global.Window.ClientBounds.Height;
            this._first = new RenderTarget2D(GameStates.Global.Device, this._width, this._height, false, SurfaceFormat.Color, DepthFormat.None);
        }

        public required string Name { get; init; }

        public BlendState Blend { get; set; } = BlendState.Opaque;
        public SpriteSortMode RenderOrder { get; set; } = SpriteSortMode.Deferred;
        public Matrix? Transform { get; set; } = null;
        public SamplerState Sampler { get; set; } = SamplerState.PointClamp;

        public RenderTarget2D _first;
        public RenderTarget2D? RenderTarget { get; private set; }

        private readonly List<IRenderProduction> _renderProductions = [];

        public T AppendProduction<T>(T production) where T : IRenderProduction
        {
            this._renderProductions.Add(production);
            return production;
        }

        private void ValidateBound()
        {
            // if client bound is changed, we need to recreate the render target
            int curWidth = GameStates.Global.Window.ClientBounds.Width,
                curHeight = GameStates.Global.Window.ClientBounds.Height;
            if (this._width != curWidth || this._height != curHeight)
            {
                this._width = curWidth;
                this._height = curHeight;
                this._first?.Dispose();
                this._first = new RenderTarget2D(GameStates.Global.Device, this._width, this._height, false, SurfaceFormat.Color, DepthFormat.None);
            }
        }

        private bool _drawBegan = false;
        private IFrameEventArgs? _args;
        public void BeginDraw(IFrameEventArgs args)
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
            DrawingUtil.Clear(col.Transparent);
            GameStates.Global.SpriteBatch.Begin(
                this.RenderOrder, this.Blend, this.Sampler,
                DepthStencilState.None, RasterizerState.CullNone,
                null, this.Transform
            );
        }

        private void ValidateRenderProductions()
        {
            this._renderProductions.RemoveAll(p => p.Disposed);
        }

        [MemberNotNull(nameof(RenderTarget))]
        public void EndDraw()
        {
            if (!_drawBegan)
            {
                throw new System.InvalidOperationException("BeginDraw must be called before EndDraw.");
            }
            GameStates.Global.SpriteBatch.End();
            RenderTarget2D cur = this._first;

            this.ValidateRenderProductions();
            // apply all render productions
            foreach (var production in this._renderProductions)
            {
                cur = production.Apply(cur, this._args!);
            }
            this.RenderTarget = cur;
            _drawBegan = false;
        }
    }
}
