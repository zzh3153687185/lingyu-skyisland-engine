using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Blocks;
using AuraEngine.Sandbox.Entities;
using AuraEngine.Sandbox.Slots;
using System;

namespace AuraEngine.Scenes.Worlds;

internal class BlockBreakingManager
{

}

public partial class WorldScene
{
    private partial class SinglePlayerInteractManager
    {
        private class InitiativeInteractManager(World world) : IClientInitiativeInteractManager
        {
            World _world = world;
            BlockBreakingManager _breakMng = new();
              
            public void Dig(IWorldEntity<IDigAnimator> digger, vec2i loc)
            { 
                digger.Data.DigAt(loc);
                var tables = _world.WorldTables;
                float intensity = digger.Data.CalcDigIntensity();

            }

            public void BreakBlock(IWorldEntity breaker, vec2i loc)
            {
                var chunk = _world.DataBuffers.Chunk.GetChunkAt(vec2.Floor(loc * 1.0f / BlockChunk.CHUNK_SIZE)) 
                    ?? throw new InvalidOperationException("You cannot break a block on the chunk which is not loaded");
                BlockTemplate tpl = _world.WorldTables.GetBlock(VoidOverlay.ID);
                chunk.SetBlock(loc - chunk.ChunkCoord * BlockChunk.CHUNK_SIZE, tpl);
            }

            public void SaveWorld()
            {
                _world.Files.SaveAll();
            }
        }
    }
}
