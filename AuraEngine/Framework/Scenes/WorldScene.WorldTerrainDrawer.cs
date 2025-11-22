using AuraEngine.AssetLoading;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Blocks;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace AuraEngine.Framework.Scenes;

public partial class WorldScene
{
    private partial class WorldTerrainDrawer : GameEntity<WorldSceneData>
    {
        private class BlockBufferDrawer(BlockBufferManager ins) : GameEntity<IWorldSceneData>
        {
            private readonly BlockBufferManager _blockBufferManager = ins;

            public override void Draw(IFrameEventArgs args)
            {
                var surf = (BlockTextureBuffer)this.Surface;
                foreach (BlockTemplate template in this._blockBufferManager.FetchDirty())
                {
                    if (template.Texture == null) continue;
                    surf.Write(template.Texture, template.SourceRect, this._blockBufferManager.GetIndex(template));
                }
            }

            public override void Update(IFrameEventArgs args)
            {
            }
        }
        private class BlockBufferManager(WorldTerrainDrawer fa) : GameObject<WorldSceneData>
        {
            private readonly WorldTerrainDrawer _fa = fa;

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                this._idt = this._fa.SceneData.World.WorldTable;
                SharedAssets.AfterReload += this.SharedAssets_AfterReload;
            }

            private void SharedAssets_AfterReload()
            {
                for (int i = 0; i < this._blocks.Length; i++)
                    if (this._blocks[i] != null) this._dirties.Add(this._blocks[i]!);
            }

            public override void InstanceDestroy(IFrameEventArgs args)
            {
                if (this.IsDestroyed) return;
                base.InstanceDestroy(args);
                SharedAssets.AfterReload -= this.SharedAssets_AfterReload;
            }

            private readonly BlockTemplate?[] _blocks = new BlockTemplate?[BlockTextureBuffer.BLOCK_CAPACITY];
            private ushort _blockPointer = 1;
            private readonly List<BlockTemplate> _dirties = new(32);

            public IEnumerable<BlockTemplate> FetchDirty()
            {
                for (int i = 0; i < this._dirties.Count; i++)
                {
                    BlockTemplate ret = this._dirties[i];
                    yield return ret;
                }
                //         this._dirties.Clear();
            }

            private readonly ushort[] _indices = new ushort[IDType.MaxValue];
            private IdTables _idt = null!;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public int GetIndex(BlockTemplate blk)
            {
                ushort v = this._indices[blk.GetId(this._idt)];
                return v;
            }

            public override void Update(IFrameEventArgs args)
            {
                int left, right, top, bottom;
                recti viewport = this._fa.VisibleArea();
                left = viewport.Left; right = viewport.Right; top = viewport.Top; bottom = viewport.Bottom;
                var chks = this.SceneData.World.GeneratingBuffers.Chunk;
                var idt = this.SceneData.World.WorldTable;
                BlockChunk? chk = null;
                vec2i chkLoc = new(int.MaxValue);

                for (int x = left; x <= right; x++)
                {
                    for (int y = top; y <= bottom; y++)
                    {
                        int s = x >> BlockChunk.CHUNK_SIZE_BIT, t = y >> BlockChunk.CHUNK_SIZE_BIT;
                        if (chk == null || chk.ChunkCoord != new vec2i(s, t))
                        {
                            chk = chks.GetChunkAt(new(s, t));
                            chkLoc = new(s, t);
                        }
                        if (chk == null) continue;

                        var id = chk[x & (BlockChunk.CHUNK_SIZE - 1), y & (BlockChunk.CHUNK_SIZE - 1)];
                        var blk = idt.GetBlock(id);

                        if (blk.Texture == null)
                            continue;

                        this.TryInsert(idt, id, blk);
                    }
                }
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private void TryInsert(IdTables idt, IDType id, BlockTemplate blk)
            {
                if (this._indices[id] != 0) return;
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
                    this._indices[id2] = 0;
                }
                this._indices[id] = this._blockPointer;
                this._blocks[this._blockPointer] = blk;
                this._dirties.Add(blk);
                this._blockPointer++;
                if (this._blockPointer >= BlockTextureBuffer.BLOCK_CAPACITY) this._blockPointer = 1;
            }
        }

        private BlockBufferManager _blockBufferManager = null!;
        private BlockBufferDrawer _blockBufferDrawer = null!;
        private VisibleChunkManager _visibleChunkManager = null!;
        private VisibleChunkDrawer _visibleChunkDrawer = null!;

        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);

            this._blockBufferManager = new BlockBufferManager(this);
            this.AddInstance(this._blockBufferManager);

            this._visibleChunkManager = new VisibleChunkManager(this);
            this.AddInstance(this._visibleChunkManager);

            this._blockBufferDrawer = new(this._blockBufferManager) { Surface = this.SceneData.SurfaceManager.Block };
            this.AddInstance(this._blockBufferDrawer);

            this._visibleChunkDrawer = new(this) { Surface = this.SceneData.SurfaceManager.World };
            this.AddInstance(this._visibleChunkDrawer);
        }

        recti _visCache;
        bool _visDirty = true;
        private recti VisibleArea()
        {
            if (!_visDirty) return _visCache;
            var cam = this.SceneData.Camera;
            vec2 camLoc = cam.Centre;
            vec2[] vertexs = new vec2[4];
            vec2[] dirs = [new(-1, -1), new(1, -1), new(1, 1), new(1, -1)];
            vec2 reach = this.Surface.XY(0.5f, 0.5f);
            Matrix invTransform = Matrix.Invert(this.SceneData.Camera.ViewTransform);
            int top = int.MaxValue, bottom = int.MinValue, left = int.MaxValue, right = int.MinValue;
            for (int i = 0; i < 4; i++)
            {
                vertexs[i] = (dirs[i] * reach * invTransform).Translation.XY;
                top = Math.Min(top, (int)vertexs[i].Y - 1);
                bottom = Math.Max(bottom, (int)vertexs[i].Y + 2);
                left = Math.Min(left, (int)vertexs[i].X - 1);
                right = Math.Max(right, (int)vertexs[i].X + 2);
            }
            _visDirty = false;
            return _visCache = new(left, top, right - left, bottom - top);
        } 

        private void OldDraw(IFrameEventArgs args)
        {
            int left, right, top, bottom;
            recti viewport = this.VisibleArea();
            left = viewport.Left; right = viewport.Right; top = viewport.Top; bottom = viewport.Bottom;
            var idt = this.SceneData.World.WorldTable;
            var spb = GameStates.Global.SpriteBatch;
            var chks = this.SceneData.World.GeneratingBuffers.Chunk;
            BlockChunk? chk = null;
            vec2i chkLoc = new(int.MaxValue);
            float eps = 1e-4f;
            for (int x = left; x <= right; x++)
            {
                for (int y = top; y <= bottom; y++)
                {
                    int s = x >> BlockChunk.CHUNK_SIZE_BIT, t = y >> BlockChunk.CHUNK_SIZE_BIT;
                    if (chk == null || chk.ChunkCoord != new vec2i(s, t))
                    {
                        chk = chks.GetChunkAt(new(s, t));
                        chkLoc = new(s, t);
                    }
                    if (chk == null) continue;

                    var blk = idt.GetBlock(chk[x & (BlockChunk.CHUNK_SIZE - 1), y & (BlockChunk.CHUNK_SIZE - 1)]);

                    // this is slow because different block use different texture now. 
                    // sprite batch won't optimize this situation.
                    // TO DO: use vertex buffer to optimize terrain rendering.
                    if (blk.Texture == null)
                        continue;

                    var area = new rect(x - eps, y - eps, 1f + 2 * eps, 1f + 2 * eps);
                    spb.Draw(
                        blk.Texture, area, blk.SourceRect,
                        col.White, 0.0f, vec2.Zero, vec2.One,
                        SpriteEffects.None, 0.01f
                    );
                    if (this._drawBlockInfo)
                    {
                        vec2[] ver = area.GetVertexs();
                        // spb.Draw(Textures.PixUnit, area, null, col.Silver * ((s + t & 1) * 0.25f + 0.25f), 0.0f, vec2.Zero, vec2.One, SpriteEffects.None, 0.0f);
                        for (int i = 0; i < 4; i++)
                        {
                            DrawingUtil.DrawLine(ver[i], ver[(i + 1) & 3], 0.05f, col.White, 0.15f, Textures.PixUnit);
                        }
                    }
                }
            }
            left >>= BlockChunk.CHUNK_SIZE_BIT; right >>= BlockChunk.CHUNK_SIZE_BIT;
            top >>= BlockChunk.CHUNK_SIZE_BIT; bottom >>= BlockChunk.CHUNK_SIZE_BIT;
            if (this._drawChunkInfo)
                for (int s = left; s <= right; s++)
                {
                    for (int t = top; t <= bottom; t++)
                    {
                        rect area = new rect(s << BlockChunk.CHUNK_SIZE_BIT, t << BlockChunk.CHUNK_SIZE_BIT, BlockChunk.CHUNK_SIZE, BlockChunk.CHUNK_SIZE);
                        vec2[] ver = area.GetVertexs();
                        // spb.Draw(Textures.PixUnit, area, null, col.Silver * ((s + t & 1) * 0.25f + 0.25f), 0.0f, vec2.Zero, vec2.One, SpriteEffects.None, 0.0f);
                        for (int i = 0; i < 4; i++)
                        {
                            DrawingUtil.DrawLine(ver[i], ver[(i + 1) & 3], 0.1f, col.Red, 0.5f, Textures.PixUnit);
                        }
                        var centre = area.Centre;
                        string text = $"({s}, {t})";
                        spb.DrawString(Fonts.Unifont, text, centre, col.Gold, 0.0f, Fonts.Unifont.MeasureString(text) * 0.5f, 0.25f, SpriteEffects.None, 0.1f, null);
                    }
                }
        }
        public override void Draw(IFrameEventArgs args)
        {
            _visDirty = true;
            if (_useOldDraw)
            {
                OldDraw(args);
                return;
            }
            int left, right, top, bottom;
            recti viewport = this.VisibleArea(); 
            left = viewport.Left; right = viewport.Right; top = viewport.Top; bottom = viewport.Bottom;

            int sleft = left >> BlockChunk.CHUNK_SIZE_BIT, sright = right >> BlockChunk.CHUNK_SIZE_BIT,
                ttop = top >> BlockChunk.CHUNK_SIZE_BIT, tbottom = bottom >> BlockChunk.CHUNK_SIZE_BIT;
             
            if (this._drawBlockInfo) 
                for (int x = left; x <= right; x++)
                {
                    for (int y = top; y <= bottom; y++)
                    {
                        {
                            var area = new rect(x, y, 1f, 1f);
                            vec2[] ver = area.GetVertexs();
                            // spb.Draw(Textures.PixUnit, area, null, col.Silver * ((s + t & 1) * 0.25f + 0.25f), 0.0f, vec2.Zero, vec2.One, SpriteEffects.None, 0.0f);
                            for (int i = 0; i < 4; i++)
                            {
                                DrawingUtil.DrawLine(ver[i], ver[(i + 1) & 3], 0.05f, col.White, 0.15f, Textures.PixUnit);
                            }
                        }
                    }
                }
            var spb = GameStates.Global.SpriteBatch; 
            if (this._drawChunkInfo)
                for (int s = sleft; s <= sright; s++)
                {
                    for (int t = ttop; t <= tbottom; t++)
                    {
                        rect area = new rect(s << BlockChunk.CHUNK_SIZE_BIT, t << BlockChunk.CHUNK_SIZE_BIT, BlockChunk.CHUNK_SIZE, BlockChunk.CHUNK_SIZE);
                        vec2[] ver = area.GetVertexs();
                        // spb.Draw(Textures.PixUnit, area, null, col.Silver * ((s + t & 1) * 0.25f + 0.25f), 0.0f, vec2.Zero, vec2.One, SpriteEffects.None, 0.0f);
                        for (int i = 0; i < 4; i++)
                        {
                            DrawingUtil.DrawLine(ver[i], ver[(i + 1) & 3], 0.1f, col.Red, 0.5f, Textures.PixUnit);
                        }
                        var centre = area.Centre;
                        string text = $"({s}, {t})";
                        spb.DrawString(Fonts.Unifont, text, centre, col.Gold, 0.0f, Fonts.Unifont.MeasureString(text) * 0.5f, 0.25f, SpriteEffects.None, 0.1f, null);
                    }
                }
        }

        private bool _useOldDraw = false;
        private bool _drawBlockInfo = false;
        private bool _drawChunkInfo = false;

        public override void Update(IFrameEventArgs args)
        {
            _visDirty = true;
            if (GameStates.KeyInput.OnPress(Keys.B) && GameStates.KeyInput.Hold(Keys.LeftControl))
            {
                this._drawChunkInfo ^= true;
            }
            if (GameStates.KeyInput.OnPress(Keys.L) && GameStates.KeyInput.Hold(Keys.LeftControl))
            {
                this._drawBlockInfo ^= true;
            }
            if (GameStates.KeyInput.OnPress(Keys.Tab))
                this._useOldDraw ^= true;
        }
    }
}
