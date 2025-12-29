using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Sandbox;
using AuraEngine.Utilities;
using OpenTK.Graphics.ES11;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public partial class Animation
    {
        private class BlockBreakAnimation : GameEntity<IWorldSceneData>
        {
            vec2i _worldCoord;
            IDType _blkId;
            ShatterShader _shader = null!;

            public BlockBreakAnimation(IBlockBreakArgs args) 
            {
                _blkId = args.OldBlockId;
                _worldCoord = args.WorldCoord;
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

            public override void Draw(IFrameEventArgs args)
            {
                var atlasSurf = SceneData.SurfaceManager.BlockAtlas;
                var texture = atlasSurf.RenderTarget;
                if (texture is null) return;
                var spb = GameStates.Global.SpriteBatch;
                spb.Draw(
                    texture, new rect(this._worldCoord + _offset, vec2.One), new rect(_srcArea.TopLeft * texture.Size, _srcArea.Size * texture.Size),
                    col.White, 0.0f, vec2.Zero, vec2.One, Microsoft.Xna.Framework.Graphics.SpriteEffects.None, 0.0f,
                    _shader
                );
            }

            rect _srcArea;
            vec2 _offset = vec2.Zero;

            public override void Update(IFrameEventArgs args)
            {
                var atlasSurf = SceneData.SurfaceManager.BlockAtlas;
                var atlasMng = this.SceneData.BlockDrawer.BlockAtlasManager;
                rect area = atlasSurf.Read(atlasMng.TryGetIndex(_blkId));
                _shader.CoordTL = area.TopLeft;
                _shader.CoordBR = area.BottomRight;
                _srcArea = area;
                BlockTemplate? template = SceneData.SyncInteractManager.IdTable.TryGetBlock(_blkId);
                if (template is null) return;
                var config = template.RenderConfig;
                _offset = config.GetOffset(_worldCoord);
            }
        }
    }
}
