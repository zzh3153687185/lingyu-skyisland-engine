using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public partial class Animation
    {
        private class BlockBreakAnimation : ImageEntity<IWorldSceneData>
        {
            IBlockBreakArgs _args;
            ShatterShader _shader = null!;

            public BlockBreakAnimation(IBlockBreakArgs args) : base(null)
            { 
                _args = args;
                this.Destroy += this.BlockBreakAnimation_Destroy;
            }

            private void BlockBreakAnimation_Destroy(IGameObject obj, IDestroyEventArgs args)
            {
                _shader.InstanceDestroy(args);
            }

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                _shader = this.SceneData.ShaderManager.Create<ShatterShader>();
            } 

            public override void Update(IFrameEventArgs args)
            {
                var atlasMng = this.SceneData.BlockDrawer.BlockAtlasManager;
                var atlasSurf = SceneData.SurfaceManager.BlockAtlas;
                this.Texture = atlasSurf.RenderTarget;
                rect area = atlasSurf.Read(atlasMng.TryGetIndex(_args.OldBlockId));
                _shader.CoordTL = area.TopLeft;
                _shader.CoordBR = area.BottomRight;
                this.Source = area;
                this.ScaleXY = vec2.One / atlasSurf.BlockTextureSize;
                this.Centre = this._args.WorldCoord + vec2.One * 0.5f;
            }
        }
    }
}
