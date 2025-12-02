using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class WorldTerrainDrawer
    {
        private class VisibleChunkManager(WorldTerrainDrawer fa) : GameObject<IWorldSceneData>
        {
            private readonly WorldTerrainDrawer _fa = fa;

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
                private static BasicEffect _effect = null!;
                private readonly DynamicVertexBuffer _dynamicVertexBuffer;
                private readonly IndexBuffer _indexBuffer;
                private readonly bool _isAir;

                public VertexGroup(VertexPT[] vertices, int[] indices, bool isAir)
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
                    _effect ??= new(device);
                    this._isAir = isAir;
                }
                public void ApplyAndDraw(Matrix view, int width, int height, Texture2D texture, SamplerState state)
                {
                    if (this._isAir) return;
                    var device = GameStates.Global.Device;
                    device.SetVertexBuffer(this._dynamicVertexBuffer);
                    device.Indices = this._indexBuffer;
                    _effect.Projection = Matrix.CreateOrthographicOffCenter(
                        0, width,     // left, right
                        height, 0,    // bottom, top 
                        0, 1          // near, far
                    );
                    _effect.View = view;
                    _effect.TextureEnabled = true;
                    _effect.VertexColorEnabled = false;
                    _effect.World = Matrix.Identity;
                    _effect.Texture = texture;
                    device.SamplerStates[0] = state;
                    foreach (EffectPass pass in _effect.CurrentTechnique.Passes)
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
                    _effect.Dispose();
                    this._dynamicVertexBuffer.Dispose();
                    this._indexBuffer.Dispose();
                }
            }

            // slow method. need optimize
            private VertexGroup? Generate(int s, int t, recti viewport)
            {
                var surf = this.SceneData.SurfaceManager.Block;
                if (surf.RenderTarget == null) return null;
                var chks = this.SceneData.SyncInteractManager.ChunkBuffer;
                var idt = this.SceneData.SyncInteractManager.BlockTable;
                BlockChunk? chk = chks.GetChunkAt(new(s, t));
                if (chk == null) return null;

                var spb = GameStates.Global.SpriteBatch;
                var device = GameStates.Global.Device;
                int len = (viewport.Width + 1) * (viewport.Height + 1) * 4;

                bool airDrawBlock = true;

                VertexPT[] vertices = new VertexPT[len * 4];
                int[] indices = new int[len * 6];
                int idxV = 0, idxI = 0;
                int dx = s * BlockChunk.CHUNK_SIZE, dy = t * BlockChunk.CHUNK_SIZE;
                for (int x = viewport.Left; x <= viewport.Right; x++)
                {
                    for (int y = viewport.Top; y <= viewport.Bottom; y++)
                    {
                        IDType blkId = chk[x & (BlockChunk.CHUNK_SIZE - 1), y & (BlockChunk.CHUNK_SIZE - 1)];
                        if (blkId == BlockTemplate.AIR_ID) continue;
                        var blk = idt.TryGetBlock(blkId);
                        if (blk == null) return null;
                        airDrawBlock = false;
                        int blkTexId = this._fa._blockAtlasManager.TryGetIndex(blk);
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
                VertexGroup ans = new(vertices, indices, airDrawBlock);
                return ans;
            }

            private class ChunkRenderBlock(WorldTerrainDrawer rt, VertexGroup group) : IBlockChunkDrawer
            {
                private readonly VertexGroup _group = group;
                public bool Disposed { get; private set; }

                private static readonly SamplerState _scaledSampler = new()
                {
                    AddressU = TextureAddressMode.Clamp,
                    AddressV = TextureAddressMode.Clamp,
                    AddressW = TextureAddressMode.Clamp,
                    Filter = TextureFilter.MinPointMagLinearMipPoint
                };

                public void Dispose()
                {
                    this._group.Dispose();
                    this.Disposed = true;
                }

                public void Draw()
                {
                    var src = rt.SceneData.SurfaceManager.Block;
                    if (src.RenderTarget == null) return;
                    var surf = rt.SceneData.SurfaceManager.World;

                    var state = SamplerState.PointClamp;
                    if (rt.SceneData.Camera.Scale <= 32f) state = _scaledSampler;
                    this._group.ApplyAndDraw(surf.Transform, surf.Size.Width, surf.Size.Height, src.RenderTarget, state);
                }

                public void OnBlockUpdate(int s, int t, BlockTemplate newBlock)
                {
                    throw new NotImplementedException();
                }
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static ulong RenderBlockId(ulong s, ulong t, ulong locS, ulong locT)
            {
                int renderBlockSize = (1 << BlockChunk.CHUNK_SIZE_BIT) >> BlockChunk.RENDER_SPLIT_SIZE_BIT;
                return
                    (locT) |
                    (locS << renderBlockSize) |
                    (((s << 28) | t) << (renderBlockSize * 2));
            }

            private readonly Dictionary<ulong, int> _retryCache = [];
            private float _time = 0.0f;

            public override void Update(IFrameEventArgs args)
            {
                this._time += args.TimeElapsed;
                if (this._time < 1f) return;
                this._time -= 1f;

                recti viewport = this._fa.VisibleArea();

                int left = viewport.Left, right = viewport.Right, top = viewport.Top, bottom = viewport.Bottom;

                int sleft = left >> BlockChunk.CHUNK_SIZE_BIT, sright = right >> BlockChunk.CHUNK_SIZE_BIT,
                    ttop = top >> BlockChunk.CHUNK_SIZE_BIT, tbottom = bottom >> BlockChunk.CHUNK_SIZE_BIT;

                var chks = this.SceneData.SyncInteractManager.ChunkBuffer;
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
                                ulong id = RenderBlockId((ulong)s, (ulong)t, (ulong)locS, (ulong)locT);
                                if (this._retryCache.TryGetValue(id, out int g) && (g & -g) != g)
                                {
                                    if (g >= (1 << 5))
                                        g = (1 << 4) + 1;
                                    this._retryCache[id] = g + 1;
                                    continue;
                                }
                                recti blockArea = new recti(
                                    locS * renderBlockSize, locT * renderBlockSize,
                                    renderBlockSize - 1, renderBlockSize - 1
                                );
                                // it is expensive operation even when it failed.
                                var vg = this.Generate(s, t, blockArea);
                                if (vg == null)
                                {
                                    if (this._retryCache.TryGetValue(id, out int g2)) { this._retryCache[id] = g2 + 1; }
                                    else this._retryCache[id] = 9;
                                    continue;
                                }
                                ChunkRenderBlock block = new(this._fa, vg);
                                chk.AttachDrawer(locS, locT, block);
                            }
                    }
            }
        }
    }
}
