using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Blocks;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace AuraEngine.Framework.Scenes;

public partial class WorldScene
{
    private partial class WorldTerrainDrawer
    {
        private class VisibleChunkManager(WorldTerrainDrawer fa) : GameObject<WorldSceneData>
        {
            WorldTerrainDrawer _fa = fa;
             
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
                public void ApplyAndDraw(Matrix view, int width, int height, Texture2D texture, SamplerState state)
                {
                    var device = GameStates.Global.Device;
                    device.SetVertexBuffer(this._dynamicVertexBuffer);
                    device.Indices = this._indexBuffer;
                    this._effect.Projection = Matrix.CreateOrthographicOffCenter(
                        0, width,     // left, right
                        height, 0,    // bottom, top 
                        0, 1          // near, far
                    );
                    this._effect.View = view;
                    this._effect.TextureEnabled = true;
                    this._effect.VertexColorEnabled = false;
                    this._effect.World = Matrix.Identity;
                    this._effect.Texture = texture;
                    device.SamplerStates[0] = state;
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
            private VertexGroup? Generate(int s, int t, recti viewport)
            {
                var surf = this.SceneData.SurfaceManager.Block;
                if (surf.RenderTarget == null) return null;
                var idt = this.SceneData.World.WorldTable;
                var spb = GameStates.Global.SpriteBatch;
                var chks = this.SceneData.World.GeneratingBuffers.Chunk;
                BlockChunk? chk = chks.GetChunkAt(new(s, t));
                if (chk == null) return null;
                 
                var device = GameStates.Global.Device;
                int len = (viewport.Width + 1) * (viewport.Height + 1);

                int idxR = 0;
                int[] surfIds = new int[len];
                len = 0;

                var airId = new AirBlock().GetId(idt);

                for (int x = viewport.Left; x <= viewport.Right; x++)
                {
                    for (int y = viewport.Top; y <= viewport.Bottom; y++)
                    {
                        var blk = idt.GetBlock(chk[x & (BlockChunk.CHUNK_SIZE - 1), y & (BlockChunk.CHUNK_SIZE - 1)]);
                        if (blk.GetId(idt) == airId) continue;
                        int blkTexId = this._fa._blockBufferManager.GetIndex(blk);
                        if (blkTexId == 0) 
                            return null;
                        surfIds[idxR] = blkTexId; len++; idxR++;
                    }
                }

                if (len == 0) 
                    return null;

                idxR = 0;

                VertexPT[] vertices = new VertexPT[len * 4];
                int[] indices = new int[len * 6];
                int idxV = 0, idxI = 0;
                int dx = s * BlockChunk.CHUNK_SIZE, dy = t * BlockChunk.CHUNK_SIZE;
                for (int x = viewport.Left; x <= viewport.Right; x++)
                {
                    for (int y = viewport.Top; y <= viewport.Bottom; y++)
                    {
                        var blk = idt.GetBlock(chk[x & (BlockChunk.CHUNK_SIZE - 1), y & (BlockChunk.CHUNK_SIZE - 1)]);
                        if (blk.GetId(idt) == airId) continue;
                        int blkTexId = surfIds[idxR];
                        rect blkTexUV = surf.Read(blkTexId);
                        if (x + dx + 1 >= BlockChunk.CHUNK_SIZE * 2)
                            ;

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
                        idxR += 1;
                    }
                } 
                VertexGroup ans = new(vertices, indices); 
                return ans;
            }

            private class ChunkRenderBlock(WorldTerrainDrawer rt, VertexGroup group) : IBlockChunkDrawer
            {
                VertexGroup _group = group;
                public bool Disposed { get; private set; }

                public void Dispose()
                {
                    _group.Dispose();
                    Disposed = true;
                }

                public void Draw()
                {
                    var src = rt.SceneData.SurfaceManager.Block;
                    if (src.RenderTarget == null) return;
                    var surf = rt.SceneData.SurfaceManager.World;

                    var state = SamplerState.PointClamp;
                    if (rt.SceneData.Camera.Scale <= 32f) state = new()
                    {
                        AddressU = TextureAddressMode.Clamp,
                        AddressV = TextureAddressMode.Clamp,
                        AddressW = TextureAddressMode.Clamp,
                        Filter = TextureFilter.MinPointMagLinearMipPoint
                    };
                    _group.ApplyAndDraw(surf.Transform, surf.Size.Width, surf.Size.Height, src.RenderTarget, state);
                }

                public void OnBlockUpdate(int s, int t, ushort newBlock)
                {
                    throw new NotImplementedException();
                }
            }

            public override void Update(IFrameEventArgs args)
            {
                recti viewport = _fa.VisibleArea();

                int left = viewport.Left, right = viewport.Right, top = viewport.Top, bottom = viewport.Bottom;

                int sleft = left >> BlockChunk.CHUNK_SIZE_BIT, sright = right >> BlockChunk.CHUNK_SIZE_BIT,
                    ttop = top >> BlockChunk.CHUNK_SIZE_BIT, tbottom = bottom >> BlockChunk.CHUNK_SIZE_BIT;

                var chks = SceneData.World.GeneratingBuffers.Chunk;
                int renderBlockSize = BlockChunk.CHUNK_SIZE / BlockChunk.RENDER_SPLIT_SIZE;

                for (int s = sleft; s <= sright; s++)
                    for (int t = ttop; t <= tbottom; t++)
                    {
                        var chk = chks.GetChunkAt(new(s, t));
                        if (chk == null) continue;

                        for (int locS = 0; locS < BlockChunk.RENDER_SPLIT_SIZE; locS++)
                            for (int locT = 0; locT < BlockChunk.RENDER_SPLIT_SIZE; locT++)
                            {
                                if (chk.ExistDrawer(locS, locT)) continue;
                                recti blockArea = new recti(
                                    locS * renderBlockSize, locT * renderBlockSize,
                                    renderBlockSize - 1, renderBlockSize - 1
                                );
                                var vg = this.Generate(s, t, blockArea);
                                if (vg == null) continue;
                                ChunkRenderBlock block = new(this._fa, vg);
                                chk.AttachDrawer(locS, locT, block);
                            }
                    }
            }
        }
    }
}
