using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Blocks;
using AuraEngine.Sandbox.Entities;
using AuraEngine.Sandbox.Slots;
using AuraEngine.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class SinglePlayerInteractManager
    {
        private class InitiativeClientInteractManager(World world) : GameObject<IWorldSceneData>, IClientInitiativeInteractManager
        {
            private readonly World _world = world;
            private readonly BlockBreakingManager _breakMng = new();

            public DigActionResult Dig(IWorldEntity<IDigAnimator> digger, vec2 worldLoc)
            {
                var result = digger.Data.DigAt(worldLoc);
                if (!result.Success)
                    return result;
                DoBlockDamage(digger, vec2.Floor(worldLoc), result);
                return result;
            }

            private void DoBlockDamage(IWorldEntity<IDigAnimator> digger, vec2i worldLoc, DigActionResult result)
            {
                var tables = this._world.WorldTables;
                float intensity = result.Intensity;

                this.RunAfter(result.DelayFr, () => {
                    PlayBreakSound(digger, worldLoc);
                    bool digFinished = this._breakMng.Dig(tables, this._world.DataBuffers.Chunk, digger, intensity, worldLoc);
                    if (digFinished)
                    {
                        BreakBlock(digger, worldLoc);
                    }
                });
            }

            private void PlayBreakSound(IWorldEntity<IDigAnimator> digger, vec2i worldLoc)
            {
                var chunk = this._world.DataBuffers.Chunk.GetChunkAt(vec2.Floor(worldLoc * 1.0f / BlockChunk.CHUNK_SIZE));
                if (chunk is not null)
                {
                    vec2i localCoord = worldLoc - chunk.ChunkCoord * BlockChunk.CHUNK_SIZE;
                    var id = chunk[localCoord].Overlay;
                    var config = this._world.WorldTables.GetBlock(id);
                    if (config.BreakConfig.BreakSound is not null)
                    {
                        var brk = config.BreakConfig;
                        float pitch = GetRandom(brk.BreakSoundPitchLow, brk.BreakSoundPitchHigh);
                        var ins = brk.BreakSound.CreateInstance();
                        ins.Pitch = pitch;
                        ins.Play();
                    }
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
                BlockTemplate oldTpl = this._world.WorldTables.GetBlock(_blockBreakArgs.OldBlockId);
                chunk.SetBlock(localCoord, tpl);
                this.AfterOverlayBreak?.Invoke(_blockBreakArgs);
                if (oldTpl.LootGenerater is LootGenerater gen) {
                    var loot = gen.Generate(_world, breaker);
                    List<ItemRegistery> notReceived;
                    if (breaker.Data is IInventoryEntityData dat)
                    {
                        notReceived = [];
                        ItemContainer container = _world.DataBuffers.Container.Access<ItemContainer>(dat.InventoryId);
                        foreach (var item in loot)
                        {
                            ItemRegistery rest = container.Insert(0, item);
                            if(rest != ItemRegistery.None && rest.Count > 0)
                                notReceived.Add(rest);
                        }
                    }
                    else
                    {
                        notReceived = loot;
                    }
                    if (notReceived.Count > 0)
                    {
                        // TO DO: we should drop these item to the ground.
                        throw new NotImplementedException();
                    }
                } 
            }

            public void SaveWorld()
            {
                this._world.Files.SaveAll();
            }

            public void RunCraftRecipe(IRecipeInfo currentRecipe, IPlayerEntityData entityData)
            {
                var recipeExecuter = currentRecipe.Executer;
                var buf = this.SceneData.SyncInteractManager;
                var inventory = buf.ContainerBuffer.Access<ItemContainer>(entityData.InventoryId);
                IDType[] matIds = new IDType[currentRecipe.Materials.Count];
                for (int i = 0; i < matIds.Length; i++)
                {
                    var mat = currentRecipe.Materials[i];
                    IDType matId = buf.IdTable.TryGetIdForItem(mat.ItemNamespaceIdentifier);
                    if (matId == IDType.MaxValue)
                        return;

                    long available = 0;
                    foreach (var slot in inventory.Slots)
                    {
                        if (slot.Port != 0 || slot.Stored == ItemRegistery.None) continue;
                        if (slot.Stored.ItemId != matId) continue;
                        if (mat.Tag != null && slot.Stored.Tag != mat.Tag) continue;
                        available += slot.Stored.Count;
                    }
                    if (available < mat.Count)
                        return;

                    matIds[i] = matId;
                }

                ItemRegistery[] items = new ItemRegistery[currentRecipe.Materials.Count];
                for (int i = 0; i < items.Length; i++)
                {
                    var mat = currentRecipe.Materials[i];
                    items[i] = inventory.Fetch(0, matIds[i], mat.Tag, mat.Count);
                }
                foreach(var item in currentRecipe.Results)
                {
                    this._world.WorldTables.Register(StaticTable.Find(typeof(ItemTemplate), item.ItemNamespaceIdentifier));
                }
                var results = recipeExecuter.Execute(buf.IdTable, items);
                List<ItemRegistery> rests = [];
                foreach (var item in results)
                {
                    var rest = inventory.Insert(0, item);
                    if (rest != ItemRegistery.None && rest.Count > 0)
                        rests.Add(rest);
                }
                if (rests.Count > 0)
                {
                    throw new NotImplementedException();
                }
            }

            public override void Update(IFrameEventArgs args)
            { 
            }
        }
    }
}
