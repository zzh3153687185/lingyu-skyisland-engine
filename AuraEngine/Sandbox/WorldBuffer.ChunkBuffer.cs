using AuraEngine.Profile;
using OpenTK.Platform.Windows;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace AuraEngine.Sandbox;

public partial class WorldBuffer
{
    public partial class ChunkBuffer : IBlockChunkBuffer
    {
        private const int CHUNK_COUNT_THRESHOLD = 1000;

        private readonly World _world;
        private Dictionary<vec2i, ForceLoadMarker> _forceLoads = [];
        private Dictionary<vec2i, BlockChunk?> _loadedChunks = [];

        public  event Action<BlockChunk>? ChunkLoaded; 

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
                if (kvp.Value is null) continue;
                tar = kvp.Value;
            }
            Remove(tar);
        }

        private void Insert(BlockChunk chunk)
        { 
            if(!_loadedChunks.TryAdd(chunk.ChunkCoord, chunk))
            {
                _loadedChunks[chunk.ChunkCoord] = chunk;
            }
            if(_loadedChunks.Count > CHUNK_COUNT_THRESHOLD)
            {
                _world.GameTicks.RegisterOnce(this.Evict);
            }
            this.ChunkLoaded?.Invoke(chunk);
        }
        private void Remove(BlockChunk chunk)
        {
            _loadedChunks.Remove(chunk.ChunkCoord);
            chunk.Dispose();
        }

        public bool IsForceLoad(vec2i coord)
        {
            if(_forceLoads.TryGetValue(coord, out var obj))
            {
                if (!obj.ForceLoad)
                {
                    _forceLoads.Remove(coord);
                    return false;
                }

                RegisterLoadIfNotLoaded(coord);
                return true;
            }
            return false;
        }

        private void RegisterLoadIfNotLoaded(vec2i st)
        {
            lock (_chunkLoadLock)
            {
                if (!_loadedChunks.ContainsKey(st))
                {
                    _loadedChunks[st] = null;
                    this.RegisterGenerate(st);
                }
            }
        }
         
        public IForceLoadMarker MarkForceLoad(vec2i st)
        {
            RegisterLoadIfNotLoaded(st);
            var marker = new ForceLoadMarker(this, st);
            _forceLoads.Add(st, marker);
            return marker;
        }


        object _chunkLoadLock = new();

        private string Path => System.IO.Path.Combine(
            FileBuffer.WorldDirectory, this._world.Settings.DirectoryName,
            BlockChunk.CHUNK_DIRECTORY);

        public ChunkBuffer(World world)
        {
            this._world = world;
            Directory.CreateDirectory(System.IO.Path.Combine(FileBuffer.ProfileDirectory, this.Path));
        }

        public BlockChunk? GetChunkAt(vec2i st)
        {
            lock (_chunkLoadLock)
            {
                if (!_loadedChunks.TryGetValue(st, out var result))
                {
                    _loadedChunks[st] = null;
                    this.RegisterGenerate(st);
                    return null;
                }
                return result;
            }
        }
        IReadonlyBlockChunk? IBlockChunkBuffer.GetChunkAt(vec2i st)
        {
            return this.GetChunkAt(st);
        }

        private void RegisterGenerate(vec2i st)
        {
            this._world.GameTicks.RegisterOnce(_ =>
            {
                var newChunk = new BlockChunk(this._world, st);
                Insert(newChunk);
            });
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