using System;
using System.Collections.Generic;

namespace AuraEngine.Sandbox;

public partial class WorldBuffer
{
    public partial class ChunkBuffer(World world)
    {
        private const int CHUNK_COUNT_THRESHOLD = 1000;

        private readonly World _world = world;
        private Dictionary<vec2i, ForceLoadMarker> _forceLoads = [];
        private Dictionary<vec2i, BlockChunk> _loadedChunks = [];

        private void Evict(IWorldEventArgs e)
        {
            // TO DO: implement a better chunk evict algorithm

            // temporarily we don't implement a nice algorithm.
            // we just randomly choose a chunk which is not force load and simply remove it.

            if (_forceLoads.Count * 2 > _loadedChunks.Count) return;
            BlockChunk tar = null!;
            foreach(var kvp in _loadedChunks)
            {
                if (IsForceLoad(kvp.Key)) continue;
                tar = kvp.Value;
            }
            Remove(tar);
        }

        private void Insert(BlockChunk chunk)
        {
            _loadedChunks.Add(chunk.ChunkCoord, chunk);
            if(_loadedChunks.Count > CHUNK_COUNT_THRESHOLD)
            {
                _world.GameTicks.RegisterOnce(this.Evict);
            }
        }
        private void Remove(BlockChunk chunk)
        {
            _loadedChunks.Remove(chunk.ChunkCoord);
            chunk.Dispose();
        }

        public bool IsForceLoad(vec2i coord)
        {
            if (!_loadedChunks.ContainsKey(coord))
            {
                Insert(new BlockChunk(_world, coord));
            }
            if(_forceLoads.TryGetValue(coord, out var obj))
            {
                if(!obj.ForceLoad)
                    _forceLoads.Remove(coord);
                else 
                    return true;
            }
            return false;
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="st"></param>
        /// <returns></returns>
        public IForceLoadMarker MarkForceLoad(vec2i st)
        {
            var marker = new ForceLoadMarker(this, st);
            _forceLoads.Add(st, marker);
            return marker;
        }

        public BlockChunk GetChunkAt(vec2i st)
        {
            if(_loadedChunks.TryGetValue(st, out var chunk))
            {
                return chunk;
            }
            var newChunk = new BlockChunk(this._world, st);
            Insert(newChunk);
            return newChunk;
        }

        private void MoveForceLoadMarker(ForceLoadMarker marker, vec2i targetChunk)
        {
            if (marker.ChunkCoord == targetChunk) return;
            this._forceLoads.Remove(marker.ChunkCoord);
            marker.ChunkCoord = targetChunk;
            this._forceLoads.Add(targetChunk, marker);
        }
    }
}