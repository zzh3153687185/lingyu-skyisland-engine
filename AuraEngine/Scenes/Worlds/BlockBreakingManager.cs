using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Blocks;
using System;
using System.Collections.Generic;

namespace AuraEngine.Scenes.Worlds;

internal class BlockBreakingManager
{
    private class EntityEntry
    {
        public vec2i Target { get; set; }
        public float Progress { get; set; }
    }
    private readonly Dictionary<Guid, EntityEntry> _map = []; 
    public bool Dig(IIdTable tables, IBlockChunkBuffer buffer, IWorldEntity<IEntityData> source, float intensity, vec2i worldLoc)
    {
        vec2i chkLoc = vec2.Floor(worldLoc * 1.0f / BlockChunk.CHUNK_SIZE);
        vec2i localCoord = worldLoc - chkLoc * BlockChunk.CHUNK_SIZE;
        IReadonlyBlockChunk? chunk = buffer.GetChunkAt(chkLoc);
        if (chunk is null) return false;
        IDType blkId = chunk[localCoord].Overlay;
        if (blkId == VoidOverlay.ID) return false;
        BlockTemplate? template = tables.TryGetBlock(blkId);
        if (template is null) return false;
        BlockConfig config = template.Config;
        float progress = intensity / MathF.Max(0.01f, config.Hardness);
        if (this._map.TryGetValue(source.Id, out var entry))
        {
            if (entry.Target != worldLoc)
            {
                entry.Progress = 0.0f;
            }
            entry.Progress += progress;
            if (entry.Progress >= 1.0f)
            {
                entry.Progress = 0.0f;
                return true;
            }
        }
        else
        {
            if (progress >= 1.0f)
                return true;
            this._map.Add(source.Id, new() { Target = worldLoc, Progress = progress });
        }
        return false;
    }
}
