using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using Microsoft.Xna.Framework;
using AuraEngine.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{ 
    public class WorldSurface : Surface
    {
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
        public override void BeginDraw(IFrameEventArgs args)
        {
            this.RenderOrder = SpriteSortMode.FrontToBack;
            this.ViewTransform = _data.Camera.ViewTransform * Matrix.CreateTranslation(this.Size.Width * 0.5f, this.Size.Height * 0.5f, 0.0f);
            var device = GameStates.Global.Device;
            device.DepthStencilState = DepthStencilState.Default;
            base.BeginDraw(args);
        }
    } 
}
