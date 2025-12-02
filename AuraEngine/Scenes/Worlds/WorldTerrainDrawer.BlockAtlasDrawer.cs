using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class WorldTerrainDrawer
    {
        private class BlockAtlasDrawer(BlockAtlasManager ins) : GameEntity<IWorldSceneData>
        {
            private readonly BlockAtlasManager _blockBufferManager = ins;

            public override void Draw(IFrameEventArgs args)
            {
                var surf = (BlockAtlasSurface)this.Surface;
                foreach (BlockTemplate template in this._blockBufferManager.FetchDirty())
                {
                    if (template.Texture == null) continue;
                    surf.Write(template.Texture, template.SourceRect, this._blockBufferManager.TryGetIndex(template));
                }
            }

            public override void Update(IFrameEventArgs args)
            {
            }
        }
    }
}
