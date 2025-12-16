using AuraEngine.Sandbox;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class ClientInteractManager
    {
        private class BlockChunkInteracter(World world) : IBlockChunkInteracter
        {
            private readonly World _world = world;

            public BlockChunk? GetChunkAt(vec2i st)
            {
                return this._world.GeneratingBuffers.Chunk.GetChunkAt(st);
            }
        }
    }
}
