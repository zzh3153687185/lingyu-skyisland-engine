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
    private class WorldTerrainDrawer : GameEntity<WorldSceneData>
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
        private class BlockBufferManager(WorldTerrainDrawer fa) : GameObject<IWorldSceneData>
        {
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

            private readonly WorldTerrainDrawer _fa = fa;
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
        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);

            this._blockBufferManager = new BlockBufferManager(this);
            this.AddInstance(this._blockBufferManager);

            this._blockBufferDrawer = new(this._blockBufferManager) { Surface = this.SceneData.SurfaceManager.Block };
            this.AddInstance(this._blockBufferDrawer);
        }

        private recti VisibleArea()
        {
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
            return new(left, top, right - left, bottom - top);
        }
        private struct VertexPT
        {
            public Vector3 Position;
            public Vector2 TextureCoordinate;
            public VertexPT(vec3 p, vec2 uv)
            {
                this.Position = p; this.TextureCoordinate = uv;
            }

            public static readonly VertexDeclaration VertexDeclaration = new VertexDeclaration(
                new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
                new VertexElement(12, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0)
            );
        }
        private class VertexGroup
        {
            private readonly BasicEffect _effect;
            private readonly DynamicVertexBuffer _dynamicVertexBuffer;
            private readonly IndexBuffer _indexBuffer;

            public VertexGroup(VertexPT[] vertices, int[] indices)
            {
                var device = GameStates.Global.Device;
                this._dynamicVertexBuffer = new(
                    device, VertexPT.VertexDeclaration, vertices.Length, BufferUsage.WriteOnly
                );
                this._indexBuffer = new(
                    device, IndexElementSize.ThirtyTwoBits, indices.Length, BufferUsage.None
                );
                this._dynamicVertexBuffer.SetData(vertices);
                this._indexBuffer.SetData(indices);
                this._effect = new(device);
            }
            public void ApplyAndDraw(Matrix view, int width, int height, Texture2D texture)
            {
                var device = GameStates.Global.Device;
                device.SetVertexBuffer(this._dynamicVertexBuffer);
                device.Indices = this._indexBuffer;
                this._effect.Projection = Matrix.CreateOrthographicOffCenter(
                    0, width,     // left, right
                    height, 0,    // bottom, top 
                    0, 1                // near, far
                );
                this._effect.View = view;
                this._effect.TextureEnabled = true;
                this._effect.VertexColorEnabled = false;
                this._effect.World = Matrix.Identity;
                this._effect.Texture = texture;
                device.SamplerStates[0] = SamplerState.PointClamp;
                foreach (EffectPass pass in this._effect.CurrentTechnique.Passes)
                {
                    pass.Apply();
                    device.Textures[0] = texture;
                    device.DrawIndexedPrimitives(
                        PrimitiveType.TriangleList,
                        0,                          // baseVertex
                        0,                          // startIndex
                        this._indexBuffer.IndexCount / 3  // primitiveCount
                    );
                }
            }
            public void Dispose()
            {
                this._effect.Dispose();
                this._dynamicVertexBuffer.Dispose();
                this._indexBuffer.Dispose();
            }
        }
        private readonly VertexGroup[] _pool = new VertexGroup[256];
        private int _poolIdx = 0;
        private VertexGroup? Generate(int s, int t, recti viewport)
        {
            var idt = this.SceneData.World.WorldTable;
            var spb = GameStates.Global.SpriteBatch;
            var surf = this.SceneData.SurfaceManager.Block;
            var chks = this.SceneData.World.GeneratingBuffers.Chunk;
            BlockChunk? chk = chks.GetChunkAt(new(s, t));
            if (chk == null) return null;

            if (this._pool[this._poolIdx] != null)
            {
                this._pool[this._poolIdx].Dispose();
            }
            var device = GameStates.Global.Device;
            int len = (viewport.Width + 1) * (viewport.Height + 1) * 4;

            VertexPT[] vertices = new VertexPT[len];
            int[] indices = new int[len / 4 * 6];
            int idxV = 0, idxI = 0;
            int dx = s * BlockChunk.CHUNK_SIZE, dy = t * BlockChunk.CHUNK_SIZE;
            for (int x = viewport.Left; x <= viewport.Right; x++)
            {
                for (int y = viewport.Top; y <= viewport.Bottom; y++)
                {
                    var blk = idt.GetBlock(chk[x & (BlockChunk.CHUNK_SIZE - 1), y & (BlockChunk.CHUNK_SIZE - 1)]); 
                    int blkTexId = this._blockBufferManager.GetIndex(blk);
                    if (blkTexId == 0) continue;
                    rect blkTexUV = surf.Read(blkTexId);

                    vertices[idxV + 0] = new(new(x + dx, y + dy, 0.0f), blkTexUV.TopLeft);
                    vertices[idxV + 1] = new(new(x + dx + 1, y + dy, 0.0f), blkTexUV.TopRight);
                    vertices[idxV + 2] = new(new(x + dx + 1, y + 1 + dy, 0.0f), blkTexUV.BottomRight);
                    vertices[idxV + 3] = new(new(x + dx, y + 1 + dy, 0.0f), blkTexUV.BottomLeft);
                    indices[idxI + 0] = idxV + 0;
                    indices[idxI + 1] = idxV + 1;
                    indices[idxI + 2] = idxV + 2;
                    indices[idxI + 3] = idxV + 0;
                    indices[idxI + 4] = idxV + 2;
                    indices[idxI + 5] = idxV + 3;
                    idxV += 4;
                    idxI += 6;
                }
            }
            var ans = this._pool[this._poolIdx] = new(vertices, indices);
            this._poolIdx++;
            if (this._poolIdx >= this._pool.Length) this._poolIdx = 0;
            return ans;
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
            if (_useOldDraw)
            {
                OldDraw(args);
                return;
            }
            int left, right, top, bottom;
            recti viewport = this.VisibleArea();
            WorldSurface surf = this.SceneData.SurfaceManager.World;
            BlockTextureBuffer source = this.SceneData.SurfaceManager.Block;
            left = viewport.Left; right = viewport.Right; top = viewport.Top; bottom = viewport.Bottom;

            int sleft = left >> BlockChunk.CHUNK_SIZE_BIT, sright = right >> BlockChunk.CHUNK_SIZE_BIT,
                ttop = top >> BlockChunk.CHUNK_SIZE_BIT, tbottom = bottom >> BlockChunk.CHUNK_SIZE_BIT;

            for (int s = sleft; s <= sright; s++)
            {
                for (int t = ttop; t <= tbottom; t++)
                {
                    recti cur = viewport;
                    cur -= new vec2i(s << BlockChunk.CHUNK_SIZE_BIT, t << BlockChunk.CHUNK_SIZE_BIT);
                    int locLeft = cur.Left, locRight = cur.Right, locTop = cur.Top, locBottom = cur.Bottom;
                    if (locLeft < 0) locLeft = 0;
                    if (locTop < 0) locTop = 0;
                    if (locRight >= BlockChunk.CHUNK_SIZE) locRight = BlockChunk.CHUNK_SIZE - 1;
                    if (locBottom >= BlockChunk.CHUNK_SIZE) locBottom = BlockChunk.CHUNK_SIZE - 1;
                    cur = new recti(locLeft, locTop, locRight - locLeft, locBottom - locTop);
                    VertexGroup? tar = this.Generate(s, t, cur);
                    if (tar == null) continue;
                    if (source.RenderTarget == null) continue;
                    tar.ApplyAndDraw(surf.Transform, surf.Size.Width, surf.Size.Height, source.RenderTarget);
                }
            }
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
