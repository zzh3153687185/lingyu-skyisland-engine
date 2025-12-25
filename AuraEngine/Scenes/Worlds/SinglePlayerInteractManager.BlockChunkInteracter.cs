using AuraEngine.Sandbox;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class SinglePlayerInteractManager
    {
        private class BlockChunkInteracter(World world) : IBlockChunkInteracter
        {
            private readonly World _world = world;

            public IReadonlyBlockChunk? GetChunkAt(vec2i st)
            {
                return this._world.DataBuffers.Chunk.GetChunkAt(st);
            }
        }
    }
}
