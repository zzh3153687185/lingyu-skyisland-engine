using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices.Marshalling;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class WorldBlockDrawer
    {
        private class AtlasManager : GameObject<IWorldSceneData>, IAtlasManager
        { 
            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                this._idt = this.SceneData.SyncInteractManager.IdTable;
                _blocks = new BlockTemplate?[this.SceneData.SurfaceManager.BlockAtlas.BlockCapacity];
                SharedAssets.AfterReload += this.SharedAssets_AfterReload;
                this.Destroy += this.BlockBufferManager_Destroy; 
            }

            private void BlockBufferManager_Destroy(IGameObject obj, IDestroyEventArgs args)
            {
                SharedAssets.AfterReload -= this.SharedAssets_AfterReload;
            } 

            private void SharedAssets_AfterReload()
            {
                for (int i = 0; i < this._atlaIds.Length; i++)
                    if (this._atlaIds[i] != 0) this._dirties.Add(this._atlaIds[i]);
            }

            private BlockTemplate?[] _blocks;
            private ushort _blockPointer = 1;
            private readonly List<IDType> _dirties = new(32);

            public IEnumerable<IDType> FetchDirtyBlockIds()
            {
                for (int i = 0; i < this._dirties.Count; i++)
                {
                    IDType ret = this._dirties[i];
                    yield return ret;
                }
                this._dirties.Clear();
            }

            private readonly ushort[] _atlaIds = new ushort[IDType.MaxValue];
            private IIdTableInteracter _idt = null!; 

            /// <summary>
            /// Get the index of the block in the atlas, or 0 if the block is not in the atlas.
            /// </summary>
            /// <param name="blk"></param>
            /// <returns></returns>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public IDType TryGetIndex(IDType blkId)
            {
                ushort v = this._atlaIds[blkId];
                return v;
            } 

            public override void Update(IFrameEventArgs args)
            {
            }

            
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public IDType Insert(IDType blkId)
            {
                var old = this._atlaIds[blkId];
                if (old != 0)
                {
                    // This block exist in the atlas.
                    return old;
                }
                IIdTableInteracter idt = this._idt;
                var blk = idt.TryGetBlock(blkId) 
                    ?? throw new InvalidOperationException("Block not found in the ID table: " + blkId);
                // TO DO: this algorithm to evict old block is not good.
                // We should implement a better dispatching algorithm
                // Temporarily this is a FIFO algorithm 
                this._atlaIds[blkId] = this._blockPointer;
                this._blocks[this._blockPointer] = blk;
                this._dirties.Add(blkId);
                IDType ret = this._blockPointer;
                this._blockPointer++;
                if (this._blockPointer >= this._blocks.Length) this._blockPointer = 1;
                return ret;
            }
        }
    }
}
