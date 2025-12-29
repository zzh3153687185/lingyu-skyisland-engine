using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Blocks;
using AuraEngine.Sandbox.Entities;
using AuraEngine.Sandbox.Slots;
using System;
using System.Threading;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class SinglePlayerInteractManager
    {
        private class InitiativeInteractManager(World world) : IClientInitiativeInteractManager
        {
            private readonly World _world = world;
            private readonly BlockBreakingManager _breakMng = new();

            public void Dig(IWorldEntity<IDigAnimator> digger, vec2i worldLoc)
            {
                if (!digger.Data.DigAt(worldLoc))
                    return;
                var tables = this._world.WorldTables;
                float intensity = digger.Data.CalcDigIntensity();
                bool digFinished = this._breakMng.Dig(tables, this._world.DataBuffers.Chunk, digger, intensity, worldLoc);
                if (digFinished)
                {
                    BreakBlock(digger, worldLoc);
                }
            }

            private class BlockBreakArgs : IGameEventArgs, IBlockBreakArgs
            {
                public float SceneTime { get; set; }
                public IDType OldBlockId { get; set; }
                public vec2i WorldCoord { get; set; }
            }
            private BlockBreakArgs _blockBreakArgs = new();
            public event Action<IBlockBreakArgs>? AfterOverlayBreak;

            public void BreakBlock(IWorldEntity breaker, vec2i worldCoord)
            {
                var chunk = this._world.DataBuffers.Chunk.GetChunkAt(vec2.Floor(worldCoord * 1.0f / BlockChunk.CHUNK_SIZE))
                    ?? throw new InvalidOperationException("You cannot break a block on the chunk which is not loaded");
                BlockTemplate tpl = this._world.WorldTables.GetBlock(VoidOverlay.ID);
                _blockBreakArgs.SceneTime = (float)_world.GlobalData.WorldStandardTimeTicks;
                _blockBreakArgs.WorldCoord = worldCoord;
                vec2i localCoord = worldCoord - chunk.ChunkCoord * BlockChunk.CHUNK_SIZE;
                _blockBreakArgs.OldBlockId = chunk[localCoord].Overlay;
                chunk.SetBlock(localCoord, tpl);
                this.AfterOverlayBreak?.Invoke(_blockBreakArgs);
            }

            public void SaveWorld()
            {
                this._world.Files.SaveAll();
            } 
        }
    }
}
