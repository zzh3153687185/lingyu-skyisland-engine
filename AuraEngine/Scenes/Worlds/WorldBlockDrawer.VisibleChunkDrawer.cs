using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using AuraEngine.Framework;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class WorldBlockDrawer
    {
        private class VisibleChunkDrawer(IVisibleAreaProvider visibleAreaProvider) : GameEntity<IWorldSceneData>
        {
            private readonly IVisibleAreaProvider _visibleAreaProvider = visibleAreaProvider;

            public override void Draw(IFrameEventArgs args)
            {
                var viewport = _visibleAreaProvider.VisibleArea();
                int left = viewport.Left, right = viewport.Right, top = viewport.Top, bottom = viewport.Bottom;

                int sleft = left >> BlockChunk.CHUNK_SIZE_BIT, sright = right >> BlockChunk.CHUNK_SIZE_BIT,
                    ttop = top >> BlockChunk.CHUNK_SIZE_BIT, tbottom = bottom >> BlockChunk.CHUNK_SIZE_BIT;

                var chks = SceneData.SyncInteractManager.ChunkBuffer;

                for(int s = sleft;  s <= sright; s++) 
                    for(int t = ttop; t <= tbottom; t++)
                    {
                        var chk = chks.GetChunkAt(new(s, t));
                        if (chk == null) continue; 
                        
                        recti local = viewport;
                        local -= new vec2i(s << BlockChunk.CHUNK_SIZE_BIT, t << BlockChunk.CHUNK_SIZE_BIT);
                        int locLeft = local.Left, locRight = local.Right, locTop = local.Top, locBottom = local.Bottom;
                        if (locLeft < 0) locLeft = 0;
                        if (locTop < 0) locTop = 0;
                        if (locRight >= BlockChunk.CHUNK_SIZE) locRight = BlockChunk.CHUNK_SIZE - 1;
                        if (locBottom >= BlockChunk.CHUNK_SIZE) locBottom = BlockChunk.CHUNK_SIZE - 1;
                        local = new recti(locLeft, locTop, locRight - locLeft, locBottom - locTop);

                        chk.DrawInLocalArea(local);
                    }
            }

            public override void Update(IFrameEventArgs args)
            {
            }
        }
    }
}
