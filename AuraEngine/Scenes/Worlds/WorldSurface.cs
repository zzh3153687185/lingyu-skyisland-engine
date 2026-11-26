using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using System.Runtime.InteropServices;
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
                false, SurfaceFormat.Color, DepthFormat.Depth16, 0, RenderTargetUsage.PreserveContents)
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
            base.BeginDraw(args);
        }
        public override void EndDraw()
        {
            this.RawBuffer.UseRenderTarget();
            base.EndDraw();
        }

        internal override void ReleaseOwnedTargets()
        {
            ShadowMapTarget?.Dispose();
            ShadowMapTarget = null;
            LightMapTarget?.Dispose();
            LightMapTarget = null;
            base.ReleaseOwnedTargets();
        }

        public vec3 LightColorMap(vec3 xyz)
        {
            //float3 colorMap(float3 v)
            //{
            //    float3 mask = step(0.5.rrr, v);

            //    float3 branch1 = v * 2.;
            //    float3 branch2 = 0.5 / (1. - v);

            //    return lerp(branch1, branch2, mask);
            //}
            vec3 mask = vec3.Step(0.5f.XXX, xyz);
            vec3 branch1 = xyz * 2.0f;
            vec3 branch2 = 0.5f.XXX / (1.0f.XXX - xyz);
            return vec3.Lerp(branch1, branch2, mask);
        }

        public vec3 LightColorRemap(vec3 xyz)
        { 
            //float3 colorRemap(float3 v)
            //{
            //    // y = 0.5 / (1. - x) 
            //    // x = 1. - .5 / y
            //    float3 mask = step(1.0.rrr, v);

            //    float3 branch1 = v * 0.5;
            //    float3 branch2 = 1.0 - 0.5 / v;

            //    return lerp(branch1, branch2, mask);
            //}
            vec3 mask = vec3.Step(0.5f.XXX, xyz);
            vec3 branch1 = xyz * 0.5f;
            vec3 branch2 = 1.0f.XXX - 0.5f.XXX / xyz;
            return vec3.Lerp(branch1, branch2, mask);
        }
    } 
}
