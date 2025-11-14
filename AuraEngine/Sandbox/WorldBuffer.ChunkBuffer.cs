using System.Collections.Generic;

namespace AuraEngine.Sandbox;

public partial class WorldBuffer
{
    public class ChunkBuffer
    {
        private readonly World _world;
        public ChunkBuffer(World world)
        {
            this._world = world;
        }

        private Dictionary<(int, int), BlockChunk> _loadedChunks = [];

        private void Insert(BlockChunk chunk)
        {
            _loadedChunks.Add((chunk.ChunkCoord.X, chunk.ChunkCoord.Y), chunk);
        }

        public BlockChunk GetChunkAt(vec2i st)
        {
            if(_loadedChunks.TryGetValue((st.X, st.Y), out var chunk))
            {
                return chunk;
            }
            var newChunk = new BlockChunk(this._world, st);
            Insert(newChunk);
            return newChunk;
        }
    }
}