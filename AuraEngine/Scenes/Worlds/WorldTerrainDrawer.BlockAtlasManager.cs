using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class WorldTerrainDrawer
    {
        private class BlockAtlasManager(WorldTerrainDrawer fa) : GameObject<WorldSceneData>
        {
            private readonly WorldTerrainDrawer _fa = fa;

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                this._idt = this._fa.SceneData.World.WorldTable;
                SharedAssets.AfterReload += this.SharedAssets_AfterReload;
                this.Destroy += this.BlockBufferManager_Destroy;
                this.SceneData.World.GeneratingBuffers.Chunk.ChunkLoaded += this.ChunkBuffer_ChunkLoaded;
            }

            private void BlockBufferManager_Destroy(IGameObject obj, IDestroyEventArgs args)
            {
                SharedAssets.AfterReload -= this.SharedAssets_AfterReload;
            }

            private void ChunkBuffer_ChunkLoaded(BlockChunk obj)
            {
                var chks = this.SceneData.World.GeneratingBuffers.Chunk;
                foreach (var blkId in obj.ExistedBlock)
                {
                    this.TryInsert(blkId);
                }
            }

            private void SharedAssets_AfterReload()
            {
                for (int i = 0; i < this._blocks.Length; i++)
                    if (this._blocks[i] != null) this._dirties.Add(this._blocks[i]!);
            }

            private readonly BlockTemplate?[] _blocks = new BlockTemplate?[BlockAtlasSurface.BLOCK_CAPACITY];
            private ushort _blockPointer = 1;
            private readonly List<BlockTemplate> _dirties = new(32);

            public IEnumerable<BlockTemplate> FetchDirty()
            {
                for (int i = 0; i < this._dirties.Count; i++)
                {
                    BlockTemplate ret = this._dirties[i];
                    yield return ret;
                }
                this._dirties.Clear();
            }

            private readonly ushort[] _indices = new ushort[IDType.MaxValue];
            private IdTables _idt = null!;

            /// <summary>
            /// Get the index of the block in the atlas, or 0 if the block is not in the atlas.
            /// </summary>
            /// <param name="blk"></param>
            /// <returns></returns>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public int TryGetIndex(BlockTemplate blk)
            {
                ushort v = this._indices[blk.GetId(this._idt)];
                return v;
            }

            public override void Update(IFrameEventArgs args)
            {
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void TryInsert(IDType id)
            {
                if (this._indices[id] != 0)
                {
                    // This block exist in the atlas.
                    return;
                }
                IdTables idt = this._idt;
                var blk = idt.TryGetBlock(id);
                if (blk == null) return;
                // TO DO: this algorithm to evict old block is not good.
                // We should implement a better dispatching algorithm
                // Temporarily this is a FIFO algorithm
                var blk2 = this._blocks[this._blockPointer];
                if (blk2 != null)
                {
                    IDType id2 = blk2.GetId(idt);
                    if (id2 == id)
                    {
                        this._blockPointer++; return;
                    }
                    // evict the old block
                    this._indices[id2] = 0;
                }
                this._indices[id] = this._blockPointer;
                this._blocks[this._blockPointer] = blk;
                this._dirties.Add(blk);
                this._blockPointer++;
                if (this._blockPointer >= BlockAtlasSurface.BLOCK_CAPACITY) this._blockPointer = 1;
            }
        }
    }
}
