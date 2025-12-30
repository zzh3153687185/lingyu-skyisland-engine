using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Physics;
using AuraEngine.Framework.Render;
using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Blocks;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace AuraEngine.Scenes.Worlds;

[RenderGroupStep(
    Layer = GroupRenderStepLayer.GroundEffect,
    MaximumBlockCapacity = 16384,
    Priority = 0f,
    MaxConcurrentGroupCount = 100
    )]
public class GroupStepTerrainErosion : IRenderGroupStep
{
    private const int FAR_PLANE_LOC = 32768;
    private class ErosionVertexGroup
    {
        private static MatrixTransformShader _effectVp3t = null!;
        private readonly DynamicVertexBuffer _dynamicVertexBuffer;
        private readonly IndexBuffer _indexBuffer;
        private readonly StaticAtlas _atlas;
        private readonly int _objectCount;

        private readonly int[] _gridDx = [1, 1, 0, -1, -1, -1, 0, 1];
        private readonly int[] _gridDy = [0, 1, 1, 1, 0, -1, -1, -1];

        public ErosionVertexGroup(IIdTable idt, IDType[,] extendedAreas, recti drawAreaLocal)
        {
            _effectVp3t ??= MatrixTransformShader.NewVP3T();
            _effectVp3t.Discard = true;
            _effectVp3t.DiscardThreshold = 0.85f;
            this._atlas = new();
            List<ushort> indices = new(32);
            List<Vp3t> vertices = new(32);
            HashSet<IDType> usedId = [];
            for (int x = -1; x <= BlockChunk.GROUP_SIZE; x++)
            {
                for (int y = -1; y <= BlockChunk.GROUP_SIZE; y++)
                {
                    IDType blkId = extendedAreas[x + 1, y + 1];
                    if (blkId == VoidTerrain.ID) continue;
                    var template = idt.TryGetBlock(blkId);
                    if (template?.Texture is not null)
                        this._atlas.Add(template.Texture);
                    var sprite = template?.Sprite;
                    if (sprite is null) continue;
                    if (usedId.Contains(blkId)) continue;
                    usedId.Add(blkId);
                    foreach (var texture in sprite)
                        this._atlas.Add(texture);
                }
            }
            if (this._atlas.TextureCount == 0)
            {
                this._indexBuffer = null!; this._dynamicVertexBuffer = null!;
                this._objectCount = 0;
                return;
            }
            this._atlas.Add(Textures.BlackUnit);
            this._atlas.Build();
            bool[] neighbors = new bool[8];
            bool[] corners = new bool[4];
            bool[] extendedCorners = new bool[4];
            vec2[] quadrants = [vec2.Quadrant1, vec2.Quadrant2, vec2.Quadrant3, vec2.Quadrant4];
            vec2i offset = drawAreaLocal.TopLeft;
            vec2 texelOffset = new vec2(0.01f, 0.01f) / this._atlas.AtlasTexture.Size;
            ushort baseIndex = 0;
            for (int x = 0; x < BlockChunk.GROUP_SIZE; x++)
            {
                for (int y = 0; y < BlockChunk.GROUP_SIZE; y++)
                {
                    IDType blkId = extendedAreas[x + 1, y + 1];
                    if (blkId == VoidTerrain.ID) continue;
                    var template = idt.TryGetBlock(blkId);
                    var sprite = template?.Sprite;
                    if (sprite is null) continue;
                    bool exist = false;
                    for (int k = 0; k < 8; k++)
                    {
                        IDType blk2 = extendedAreas[x + 1 + this._gridDx[k], y + 1 + this._gridDy[k]];
                        neighbors[k] = blk2 != blkId;
                        exist |= neighbors[k];
                    }
                    if (!exist) continue;
                    for (int k = 0; k < 4; k++) extendedCorners[k] = false;
                    for (int k = 1; k < 8; k += 2)
                    {
                        int k1 = (k + 7) & 7, k2 = (k + 1) & 7;
                        corners[k >> 1] = neighbors[k] & neighbors[k1] & neighbors[k2];
                    }
                    for (int k = 0; k < 8; k += 2)
                    {
                        int c = k >> 1;
                        if (!neighbors[k]) continue;
                        if (corners[c] || corners[(c + 3) & 3]) continue;
                        var texture = sprite[k];
                        rect src = this._atlas.GetUV(texture);
                        vertices.Add(new(new vec3(offset + new vec2i(x, y), (-_gridDx[k] - _gridDy[k]) * -8), src[0] + texelOffset * quadrants[0]));
                        vertices.Add(new(new vec3(offset + new vec2i(x + 1, y), (_gridDx[k] - _gridDy[k]) * -8), src[1] + texelOffset * quadrants[1]));
                        vertices.Add(new(new vec3(offset + new vec2i(x + 1, y + 1), (_gridDx[k] + _gridDy[k]) * -8), src[2] + texelOffset * quadrants[2]));
                        vertices.Add(new(new vec3(offset + new vec2i(x, y + 1), (-_gridDx[k] + _gridDy[k]) * -8), src[3] + texelOffset * quadrants[3]));
                        indices.Add((ushort)(baseIndex + 0));
                        indices.Add((ushort)(baseIndex + 1));
                        indices.Add((ushort)(baseIndex + 2));
                        indices.Add((ushort)(baseIndex + 0));
                        indices.Add((ushort)(baseIndex + 2));
                        indices.Add((ushort)(baseIndex + 3));
                        baseIndex += 4;
                    }
                    for (int k = 1; k < 8; k += 2)
                    {
                        int c = k >> 1;
                        if (!corners[c]) continue;
                        var texture = sprite[k];
                        rect src = this._atlas.GetUV(texture);
                        vertices.Add(new(new vec3(offset + new vec2i(x, y), (-_gridDx[k] - _gridDy[k]) * -8), src[0] + texelOffset * quadrants[0]));
                        vertices.Add(new(new vec3(offset + new vec2i(x + 1, y), (_gridDx[k] - _gridDy[k]) * -8), src[1] + texelOffset * quadrants[1]));
                        vertices.Add(new(new vec3(offset + new vec2i(x + 1, y + 1), (_gridDx[k] + _gridDy[k]) * -8), src[2] + texelOffset * quadrants[2]));
                        vertices.Add(new(new vec3(offset + new vec2i(x, y + 1), (-_gridDx[k] + _gridDy[k]) * -8), src[3] + texelOffset * quadrants[3]));
                        indices.Add((ushort)(baseIndex + 0));
                        indices.Add((ushort)(baseIndex + 1));
                        indices.Add((ushort)(baseIndex + 2));
                        indices.Add((ushort)(baseIndex + 0));
                        indices.Add((ushort)(baseIndex + 2));
                        indices.Add((ushort)(baseIndex + 3));
                        baseIndex += 4;
                    }
                    for (int k = 1; k < 8; k += 2)
                    {
                        if (!neighbors[k]) continue;
                        if (neighbors[(k + 7) & 7] || neighbors[(k + 1) & 7]) continue;
                        var (texCorner, srcRect) = sprite.GetAt((BlockTextureSemantic)(9 + (k >> 1)));
                        if (texCorner is null || (texCorner == sprite.NeutralTile && srcRect == sprite.NeutralSourceRect)) continue;
                        rect part = new(_gridDx[k] * 0.25f + 0.25f, _gridDy[k] * 0.25f + 0.25f, 0.5f, 0.5f);
                        rect src = this._atlas.GetUV(texCorner, srcRect.Lerp(part));
                        extendedCorners[k >> 1] = true;
                        vertices.Add(new(new vec3(offset + part.TopLeft + new vec2(x, y), (-_gridDx[k] - _gridDy[k]) * -2 + 4), src[0] + texelOffset * quadrants[0]));
                        vertices.Add(new(new vec3(offset + part.TopLeft + new vec2(x + 0.5f, y), (_gridDx[k] - _gridDy[k]) * -2 + 4), src[1] + texelOffset * quadrants[1]));
                        vertices.Add(new(new vec3(offset + part.TopLeft + new vec2(x + 0.5f, y + 0.5f), (_gridDx[k] + _gridDy[k]) * -2 + 4), src[2] + texelOffset * quadrants[2]));
                        vertices.Add(new(new vec3(offset + part.TopLeft + new vec2(x, y + 0.5f), (-_gridDx[k] + _gridDy[k]) * -2 + 4), src[3] + texelOffset * quadrants[3]));
                        indices.Add((ushort)(baseIndex + 0));
                        indices.Add((ushort)(baseIndex + 1));
                        indices.Add((ushort)(baseIndex + 2));
                        indices.Add((ushort)(baseIndex + 0));
                        indices.Add((ushort)(baseIndex + 2));
                        indices.Add((ushort)(baseIndex + 3));
                        baseIndex += 4;
                    }
                    for (int k = 0; k < 8; k ++)
                    {
                        int srcK;
                        float dep1 = 1.0f, dep2 = 1.0f;
                        if ((k & 1) == 0)
                        {
                            if (!neighbors[k]) continue;
                            srcK = k;
                        }
                        else
                        { 
                            srcK = (k + 7) & 7;
                            if (!neighbors[srcK])
                            {
                                srcK = (k + 1) & 7;
                                if (!neighbors[srcK]){
                                    if (extendedCorners[k >> 1])
                                    {
                                        srcK = k;
                                    }
                                    else continue;
                                }
                            }
                            dep1 = 9.0f; dep2 = 5.0f;
                        }
                        IDType blk2 = extendedAreas[x + 1 + this._gridDx[srcK], y + 1 + this._gridDy[srcK]];
                        var template2 = idt.TryGetBlock(blk2);
                        var texture2 = template2?.Texture;
                        rect src;
                        if (texture2 is null)
                        {
                            texture2 = Textures.BlackUnit;
                            src = this._atlas.GetUV(texture2);
                        }
                        else
                        {
                            src = this._atlas.GetUV(texture2, template2!.SourceRect);
                        }
                        int k1 = (k + 7) & 7, k2 = (k + 1) & 7;
                        vec2 p1 = new(this._gridDx[k1] * 0.5f + 0.5f, this._gridDy[k1] * 0.5f + 0.5f);
                        vec2 p2 = new(this._gridDx[k2] * 0.5f + 0.5f, this._gridDy[k2] * 0.5f + 0.5f);
                        vec2 p3 = vec2.One * 0.5f;
                        if ((k & 1) == 1)
                            p3 = new(this._gridDx[k] * 0.5f + 0.5f, this._gridDy[k] * 0.5f + 0.5f);
                        vertices.Add(new(new vec3(offset + new vec2(x, y) + p1, dep1), src.Lerp(p1)));
                        vertices.Add(new(new vec3(offset + new vec2(x, y) + p2, dep1), src.Lerp(p2)));
                        vertices.Add(new(new vec3(offset + new vec2(x, y) + p3, dep2), src.Lerp(p3)));
                        indices.Add((ushort)(baseIndex + 0));
                        indices.Add((ushort)(baseIndex + 1));
                        indices.Add((ushort)(baseIndex + 2));
                        baseIndex += 3;
                    } 
                }
            }
            this._dynamicVertexBuffer = new(
                GameStates.Global.Device,
                Vp3t.VertexDeclaration,
                Math.Max(vertices.Count, 1),
                BufferUsage.WriteOnly
            );
            if (vertices.Count > 0)
            {
                this._dynamicVertexBuffer.SetData(vertices.ToArray());
            }
            this._indexBuffer = new(
                GameStates.Global.Device,
                IndexElementSize.SixteenBits,
                Math.Max(indices.Count, 1),
                BufferUsage.WriteOnly
            );
            if (indices.Count > 0)
            {
                this._indexBuffer.SetData(indices.ToArray());
            }
            this._objectCount = indices.Count / 3;
        }

        public void ApplyAndDraw(Matrix world, Matrix view, vec2i renderTargetSize, SamplerState state)
        {
            if (this._objectCount == 0) return;
            int width = renderTargetSize.X, height = renderTargetSize.Y;
            var device = GameStates.Global.Device;
            device.SetVertexBuffer(this._dynamicVertexBuffer);
            device.BlendState = BlendState.AlphaBlend;
            device.Indices = this._indexBuffer;
            _effectVp3t.Projection = Matrix.CreateOrthographicOffCenter(
                0, width,     // left, right
                height, 0,    // bottom, top 
                0, FAR_PLANE_LOC     // near, far
            );
            _effectVp3t.View = view;
            _effectVp3t.World = world;
            device.SamplerStates[0] = state;

            _effectVp3t.ApplyParameters();
            _effectVp3t.ApplyEffect();
            device.Textures[0] = this._atlas.AtlasTexture;
            device.DrawIndexedPrimitives(
                PrimitiveType.TriangleList,
                0,                          // baseVertex
                0,                          // startIndex
                this._objectCount           // primitiveCount 
            );
        }

        public void Dispose()
        {
            this._dynamicVertexBuffer?.Dispose();
            this._indexBuffer?.Dispose();
            this._atlas?.Dispose();
        }
    }

    private ErosionVertexGroup? Generate(IWorldSceneData data, IReadonlyBlockChunk[] chunks, recti drawAreaLocal)
    {
        var surf = data.SurfaceManager.BlockAtlas;
        if (surf.RenderTarget is null) return null;
        var atlaSurf = data.SurfaceManager.BlockAtlas.RenderTarget;
        if (atlaSurf is null) return null;
        vec2 halfTexelSize = new vec2(0.05f, 0.05f) / atlaSurf.Size;
        var chks = data.SyncInteractManager.ChunkBuffer;
        var idt = data.SyncInteractManager.IdTable;
        var atlas = data.BlockDrawer.BlockAtlasManager;

        IDType[,] extendedAreas = new IDType[BlockChunk.GROUP_SIZE + 2, BlockChunk.GROUP_SIZE + 2];
        int ax = drawAreaLocal.Left, ay = drawAreaLocal.Top;
        for (int x = 0; x < BlockChunk.GROUP_SIZE; x++)
        {
            for (int y = 0; y < BlockChunk.GROUP_SIZE; y++)
            {
                extendedAreas[x + 1, y + 1] = chunks[4][x + ax, y + ay].Terrain;
            }
        }
        for (int x = -1; x < BlockChunk.GROUP_SIZE; x++)
        {
            int cx = x + ax, cy = -1 + ay;
            int cid = 4;
            if (cx < 0)
            {
                cx += BlockChunk.CHUNK_SIZE;
                cid -= 1;
            }
            if (cy < 0)
            {
                cy += BlockChunk.CHUNK_SIZE;
                cid -= 3;
            }
            extendedAreas[x + 1, 0] = chunks[cid][cx, cy].Terrain;
        }
        for (int y = -1; y < BlockChunk.GROUP_SIZE; y++)
        {
            int cx = ax + BlockChunk.GROUP_SIZE, cy = y + ay;
            int cid = 4;
            if (cx >= BlockChunk.CHUNK_SIZE)
            {
                cx -= BlockChunk.CHUNK_SIZE;
                cid += 1;
            }
            if (cy < 0)
            {
                cy += BlockChunk.CHUNK_SIZE;
                cid -= 3;
            }
            extendedAreas[BlockChunk.GROUP_SIZE + 1, y + 1] = chunks[cid][cx, cy].Terrain;
        }
        for (int x = 0; x <= BlockChunk.GROUP_SIZE; x++)
        {
            int cx = x + ax, cy = BlockChunk.GROUP_SIZE + ay;
            int cid = 4;
            if (cx >= BlockChunk.CHUNK_SIZE)
            {
                cx -= BlockChunk.CHUNK_SIZE;
                cid += 1;
            }
            if (cy >= BlockChunk.CHUNK_SIZE)
            {
                cy -= BlockChunk.CHUNK_SIZE;
                cid += 3;
            }
            extendedAreas[x + 1, BlockChunk.GROUP_SIZE + 1] = chunks[cid][cx, cy].Terrain;
        }
        for (int y = 0; y <= BlockChunk.GROUP_SIZE; y++)
        {
            int cx = -1 + ax, cy = y + ay;
            int cid = 4;
            if (cx < 0)
            {
                cx += BlockChunk.CHUNK_SIZE;
                cid -= 1;
            }
            if (cy >= BlockChunk.CHUNK_SIZE)
            {
                cy -= BlockChunk.CHUNK_SIZE;
                cid += 3;
            }
            extendedAreas[0, y + 1] = chunks[cid][cx, cy].Terrain;
        }

        for (int i = 0; i <= BlockChunk.GROUP_SIZE + 1; i++)
            for (int j = 0; j <= BlockChunk.GROUP_SIZE + 1; j++)
            {
                IDType blkId = extendedAreas[i, j];
                var blk = idt.TryGetBlock(blkId);
                if (blk is null) return null;
            }

        ErosionVertexGroup ans = new(idt, extendedAreas, drawAreaLocal);
        return ans;
    }

    private ErosionVertexGroup? _glResources = null!;

    public bool Disposed { get; private set; } = false;

    public void Dispose()
    {
        if (this.Disposed) return;
        GC.SuppressFinalize(this);
        this._glResources?.Dispose();
        this.Disposed = true;
    }

    private static readonly SamplerState _scaledSampler = new()
    {
        AddressU = TextureAddressMode.Clamp,
        AddressV = TextureAddressMode.Clamp,
        AddressW = TextureAddressMode.Clamp,
        Filter = TextureFilter.MinPointMagLinearMipPoint
    };

    public void Draw()
    {
        if (this._glResources is null || this._data is null) return;
        float camScale = this._data.Camera.Scale;
        var worldSurf = this._data.SurfaceManager.World;

        var size = worldSurf.Size;
        var chk = this._chunks![4];
        vec2 offset = chk.ChunkCoord * BlockChunk.CHUNK_SIZE;
        Matrix worldTransform = Matrix.CreateTranslation(new vec3(offset, FAR_PLANE_LOC * GroupRenderStepLayer.GroundEffect.Depth));
        this._glResources.ApplyAndDraw(
            worldTransform,
            worldSurf.ViewTransform, new(size.Width, size.Height),
            SamplerState.PointClamp  
        );
    }

    private IWorldSceneData? _data;
    private IReadonlyBlockChunk[]? _chunks;
    private recti _drawAreaLocal;
    public void Initialize(IWorldSceneData data, IReadonlyBlockChunk[] chunk3x3Grid, vec2i groupLocalCoord)
    {
        IReadonlyBlockChunk[] chunks = chunk3x3Grid;
        this._data = data;
        this._chunks = chunks;
        this._glResources = this.Generate(
            data, chunks,
            this._drawAreaLocal = IRenderGroupStep.ToDrawArea(groupLocalCoord)
        );
    }

    public void Update(IRenderGroupArgs args)
    {
        if (this._glResources != null)
        {
            if (this._dirty)
            {
                var newResources = this.Generate(this._data!, this._chunks!, this._drawAreaLocal);
                if (this._glResources != newResources) this._glResources?.Dispose();
                this._glResources = newResources;
                this._dirty = false;
            }
            return;
        }
        if (this._data is null || this._chunks is null) return;
        this._glResources = this.Generate(this._data, this._chunks, this._drawAreaLocal);
    }

    private bool _dirty = false;

    public void BlockChange(vec2i loc, BlockTemplate newBlock)
    {
        if (!newBlock.Config.IsTerrain) return;
        this._dirty = true;
    }

    public void AcceptMomentum(MomentumDistribution momentum)
    {
        return;
    }
}
