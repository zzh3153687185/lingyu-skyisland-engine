using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using System.Xml.Linq;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{ 
    public class WorldSurface : Surface, IWorldSurface
    {
        public RenderTarget2D? ColorTarget => this.RawBuffer;
        public RenderTarget2D? ShadowMapTarget { get; private set; } 
        public RenderTarget2D? LightMapTarget { get; private set; } 

        IWorldSceneData _data;
        public WorldSurface(IWorldSceneData data) : base()
        {
            _data = data;
            this.Name = "World";
            this.Size = SurfaceSize.Auto;
        }
        protected override RenderTarget2D GenerateRawTarget(int width, int height)
        {
            return new RenderTarget2D(
                GameStates.Global.Device, width, height,
                false, SurfaceFormat.Color, DepthFormat.Depth16)
            { Name = this.Name + "_FIRST" };
        }
        private int _width, _height;

        private void PrepareMap()
        {
            int curWidth = Size.Width,
                curHeight = Size.Height;

            if (ShadowMapTarget is null || this._width != curWidth || this._height != curHeight)
            {
                this.ShadowMapTarget?.Dispose();
                this.ShadowMapTarget = new RenderTarget2D(
                    GameStates.Global.Device, curWidth, curHeight,
                    false, SurfaceFormat.Color, DepthFormat.None)
                    { Name = this.Name + "_SHADOW" };
            }
            if (LightMapTarget is null || this._width != curWidth || this._height != curHeight)
            {
                this.LightMapTarget?.Dispose();
                this.LightMapTarget = new RenderTarget2D(
                    GameStates.Global.Device, curWidth, curHeight,
                    false, SurfaceFormat.Color, DepthFormat.None)
                    { Name = this.Name + "_LIGHTMAP" };
            }
            this._width = curWidth;
            this._height = curHeight;
        }
        public override void BeginDraw(IFrameEventArgs args)
        {
            this.RenderOrder = SpriteSortMode.FrontToBack;
            this.ViewTransform = _data.Camera.ViewTransform * Matrix.CreateTranslation(this.Size.Width * 0.5f, this.Size.Height * 0.5f, 0.0f);
            var device = GameStates.Global.Device;
            device.DepthStencilState = DepthStencilState.Default;
            this.PrepareMap();
            this.LightMapTarget.UseRenderTarget();
            DrawingUtil.Clear(new col(0.5f, 0.5f, 0.5f, 1.0f));
            base.BeginDraw(args);
        }
        public override void EndDraw()
        {
            this.RawBuffer.UseRenderTarget();
            base.EndDraw();
        }
    } 
}
