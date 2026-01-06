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
using System.Diagnostics.CodeAnalysis;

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
        private static MaterialWaterShader _matWaterVp3t = null!;
        private DynamicVertexBuffer _dynamicVertexBuffer;
        private IndexBuffer _indexBuffer;
        private DynamicVertexBuffer? _dynamicVertexBufferFluid;
        private IndexBuffer? _indexBufferFluid;
        private readonly StaticAtlas _atlas;
        private readonly WorldScene.IBlockAtlasSurface _fluidAtlas;
        private int _objectCount;
        private int _fluidObjectCount;

        private readonly int[] _gridDx = [1, 1, 0, -1, -1, -1, 0, 1];
        private readonly int[] _gridDy = [0, 1, 1, 1, 0, -1, -1, -1];

        public ErosionVertexGroup(IWorldSceneData sceneData, IIdTables idt, IDType[,] extendedAreas, vec2i chunkCoord, recti drawAreaLocal)
        {
            InitializeEffects();
            this._atlas = new();
            this._fluidAtlas = sceneData.SurfaceManager.BlockAtlas;
            var atlasMng = sceneData.BlockDrawer.BlockAtlasManager;
            List<ushort> indices = new(32);
            List<Vp3t> vertices = new(32);
            List<ushort> indicesFluid = new(16);
            List<Vp3t> verticesFluid = new(16);
            List<vec2i> projectLocFluid = new(16);
            HashSet<IDType> usedId = [];
            for (int x = -1; x <= BlockChunk.GROUP_SIZE; x++)
            {
                for (int y = -1; y <= BlockChunk.GROUP_SIZE; y++)
                {
                    IDType blkId = extendedAreas[x + 1, y + 1];
                    if (blkId == VoidTerrain.ID) continue;
                    var template = idt.GetBlock(blkId);
                    var sprite = template.Sprite;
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
            this._atlas.Build(mipmap: true);
            bool[] neighbors = new bool[8];
            bool[] corners = new bool[4];
            bool[] extendedCorners = new bool[4];
            vec2[] quadrants = [vec2.Quadrant1, vec2.Quadrant2, vec2.Quadrant3, vec2.Quadrant4];
            vec2i offset = drawAreaLocal.TopLeft;
            vec2 texelOffset = new vec2(0.01f, 0.01f) / this._atlas.AtlasTexture.Size;
            ushort baseIndex = 0;
            ushort baseIndexFluid = 0;
            for (int x = 0; x < BlockChunk.GROUP_SIZE; x++)
            {
                for (int y = 0; y < BlockChunk.GROUP_SIZE; y++)
                {
                    IDType blkId = extendedAreas[x + 1, y + 1];
                    if (blkId == VoidTerrain.ID) continue;
                    var template = idt.GetBlock(blkId);
                    var sprite = template.Sprite;
                    if (sprite is null) continue;
                    if (
                        sprite.Format != SpriteSetFormat.NineCellGrid &&
                        sprite.Format != SpriteSetFormat.NineCellArray &&
                        sprite.Format != SpriteSetFormat.NineCellArrayExtend)
                        continue;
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
                        vertices.Add(new(new vec3(offset + new vec2i(x, y), (-this._gridDx[k] - this._gridDy[k]) * -8), src[0] + texelOffset * quadrants[0]));
                        vertices.Add(new(new vec3(offset + new vec2i(x + 1, y), (this._gridDx[k] - this._gridDy[k]) * -8), src[1] + texelOffset * quadrants[1]));
                        vertices.Add(new(new vec3(offset + new vec2i(x + 1, y + 1), (this._gridDx[k] + this._gridDy[k]) * -8), src[2] + texelOffset * quadrants[2]));
                        vertices.Add(new(new vec3(offset + new vec2i(x, y + 1), (-this._gridDx[k] + this._gridDy[k]) * -8), src[3] + texelOffset * quadrants[3]));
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
                        vertices.Add(new(new vec3(offset + new vec2i(x, y), (-this._gridDx[k] - this._gridDy[k]) * -8), src[0] + texelOffset * quadrants[0]));
                        vertices.Add(new(new vec3(offset + new vec2i(x + 1, y), (this._gridDx[k] - this._gridDy[k]) * -8), src[1] + texelOffset * quadrants[1]));
                        vertices.Add(new(new vec3(offset + new vec2i(x + 1, y + 1), (this._gridDx[k] + this._gridDy[k]) * -8), src[2] + texelOffset * quadrants[2]));
                        vertices.Add(new(new vec3(offset + new vec2i(x, y + 1), (-this._gridDx[k] + this._gridDy[k]) * -8), src[3] + texelOffset * quadrants[3]));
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
                        rect part = new(this._gridDx[k] * 0.25f + 0.25f, this._gridDy[k] * 0.25f + 0.25f, 0.5f, 0.5f);
                        rect src = this._atlas.GetUV(texCorner, srcRect.Lerp(part));
                        extendedCorners[k >> 1] = true;
                        vertices.Add(new(new vec3(offset + part.TopLeft + new vec2(x, y), -8), src[0] + texelOffset * quadrants[0]));
                        vertices.Add(new(new vec3(offset + part.TopLeft + new vec2(x + 0.5f, y), -8), src[1] + texelOffset * quadrants[1]));
                        vertices.Add(new(new vec3(offset + part.TopLeft + new vec2(x + 0.5f, y + 0.5f), -8), src[2] + texelOffset * quadrants[2]));
                        vertices.Add(new(new vec3(offset + part.TopLeft + new vec2(x, y + 0.5f), -8), src[3] + texelOffset * quadrants[3]));
                        indices.Add((ushort)(baseIndex + 0));
                        indices.Add((ushort)(baseIndex + 1));
                        indices.Add((ushort)(baseIndex + 2));
                        indices.Add((ushort)(baseIndex + 0));
                        indices.Add((ushort)(baseIndex + 2));
                        indices.Add((ushort)(baseIndex + 3));
                        baseIndex += 4;
                    }
                    for (int k = 0; k < 8; k++)
                    {
                        int srcK;
                        float dep1 = 0.5f, dep2 = 0.5f;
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
                                if (!neighbors[srcK])
                                {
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
                        var template2 = idt.GetBlock(blk2);
                        var config2 = template2.Config;

                        int k1 = (k + 7) & 7, k2 = (k + 1) & 7;
                        vec2 p1 = new(this._gridDx[k1] * 0.5f + 0.5f, this._gridDy[k1] * 0.5f + 0.5f);
                        vec2 p2 = new(this._gridDx[k2] * 0.5f + 0.5f, this._gridDy[k2] * 0.5f + 0.5f);
                        vec2 p3 = vec2.One * 0.5f;
                        if ((k & 1) == 1)
                            p3 = new(this._gridDx[k] * 0.5f + 0.5f, this._gridDy[k] * 0.5f + 0.5f);
                        if (config2.IsFluid)
                        {
                            IDType atlasId = atlasMng.TryGetIndex(blk2);
                            if (atlasId == 0) atlasId = atlasMng.Insert(blk2);
                            rect src = this._fluidAtlas.Read(atlasId);

                            verticesFluid.Add(new(new vec3(offset + new vec2(x, y) + p1, dep1), src.Lerp(p1)));
                            verticesFluid.Add(new(new vec3(offset + new vec2(x, y) + p2, dep1), src.Lerp(p2)));
                            verticesFluid.Add(new(new vec3(offset + new vec2(x, y) + p3, dep2), src.Lerp(p3)));
                            projectLocFluid.Add(offset + (chunkCoord << BlockChunk.CHUNK_SIZE_BIT) + new vec2i(x, y));
                            indicesFluid.Add((ushort)(baseIndexFluid + 0));
                            indicesFluid.Add((ushort)(baseIndexFluid + 1));
                            indicesFluid.Add((ushort)(baseIndexFluid + 2));
                            baseIndexFluid += 3;
                        }
                        else
                        { 
                            rect src;
                            if (template2.Sprite is null)
                            {
                                var texture2 = Textures.BlackUnit;
                                src = this._atlas.GetUV(texture2);
                            }
                            else
                            {
                                src = this._atlas.GetUV(template2.Sprite.NeutralTile, template2.Sprite.NeutralSourceRect);
                            }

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
            }
            this.GenSolidErosion(indices, vertices);
            this.GenFluidErosion(indicesFluid, projectLocFluid, verticesFluid);
        }

        private static void InitializeEffects()
        {
            _effectVp3t ??= MatrixTransformShader.NewVP3T();
            _effectVp3t.Discard = true;
            _effectVp3t.DiscardThreshold = 0.85f;

            _matWaterVp3t ??= MaterialWaterShader.NewVP3T();
        }

        [MemberNotNull(nameof(_dynamicVertexBuffer), nameof(_indexBuffer))]
        private void GenSolidErosion(List<ushort> indices, List<Vp3t> vertices)
        {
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

        private vec2i[] _projectLoc = null!;

        private void GenFluidErosion(List<ushort> indices, List<vec2i> projectLocFluid, List<Vp3t> vertices)
        {
            if (vertices.Count > 0)
            {
                this._dynamicVertexBufferFluid = new(
                    GameStates.Global.Device,
                    Vp3t.VertexDeclaration,
                    Math.Max(vertices.Count, 1),
                    BufferUsage.WriteOnly
                );
                this._dynamicVertexBufferFluid.SetData(vertices.ToArray());
            }
            if (projectLocFluid.Count > 0)
            {
                this._projectLoc = [.. projectLocFluid];
            }
            if (indices.Count > 0)
            {
                this._indexBufferFluid = new(
                    GameStates.Global.Device,
                    IndexElementSize.SixteenBits,
                    Math.Max(indices.Count, 1),
                    BufferUsage.WriteOnly
                );
                this._indexBufferFluid.SetData(indices.ToArray());
            }
            this._fluidObjectCount = indices.Count / 3;
        }

        public void ApplyAndDraw(IWorldSceneData data, float fluidIntensity, Matrix world, Matrix view, vec2i renderTargetSize, SamplerState state)
        {
            if (this._objectCount == 0) return;

            #region VARIABLES
            int width = renderTargetSize.X, height = renderTargetSize.Y;
            var device = GameStates.Global.Device;
            var surfAtlas = data.SurfaceManager.BlockAtlas;
            Matrix projection = Matrix.CreateOrthographicOffCenter(
                0, width,           // left, right
                height, 0,          // bottom, top 
                0, FAR_PLANE_LOC    // near, far
            );
            #endregion

            #region SET UP DRAWING PARAMETERS
            device.BlendState = BlendState.AlphaBlend;
            _effectVp3t.Projection = projection;
            _effectVp3t.View = view;
            _effectVp3t.World = world;
            device.SamplerStates[0] = state;

            _effectVp3t.ApplyParameters();
            _effectVp3t.ApplyEffect();
            #endregion

            #region DRAW SOLID EROSION
            device.SetVertexBuffer(this._dynamicVertexBuffer);
            device.Indices = this._indexBuffer;
            device.Textures[0] = this._atlas.AtlasTexture;
            device.DrawIndexedPrimitives(
                PrimitiveType.TriangleList,
                0,                          // baseVertex
                0,                          // startIndex
                this._objectCount           // primitiveCount 
            );
            #endregion

            if (this._fluidObjectCount == 0) return;

            if (fluidIntensity < 0.01f)
            {
                #region DRAW FLUID EROSION
                device.SetVertexBuffer(this._dynamicVertexBufferFluid);
                device.Indices = this._indexBufferFluid;
                device.Textures[0] = this._fluidAtlas.RenderTarget;
                device.DrawIndexedPrimitives(
                    PrimitiveType.TriangleList,
                    0,                          // baseVertex
                    0,                          // startIndex
                    this._fluidObjectCount      // primitiveCount 
                );
                #endregion
            }
            else
            {
                #region SET UP FLUID EFFECT PARAMETERS
                if (surfAtlas.RenderTarget is null) return;
                _matWaterVp3t.WorldViewProjection = world * view * projection;
                _matWaterVp3t.TileCount = new vec2(GroupStepFluidSimulateManager.TILE_COUNT, GroupStepFluidSimulateManager.TILE_COUNT);
                _matWaterVp3t.AtlasTexel = vec2.One / surfAtlas.RenderTarget.Size;
                _matWaterVp3t.AtlasOffset = vec2.Zero;
                _matWaterVp3t.TileUVSize = surfAtlas.BlockTextureSize / surfAtlas.RenderTarget!.Size;
                _matWaterVp3t.Intensity = fluidIntensity;
                device.BlendState = BlendState.Opaque;
                #endregion
                #region DRAW EFFECTED FLUID EFFECT
                vec2i lastp = new(int.MaxValue, int.MaxValue);
                int lastI = 0;
                var fluidMng = (GroupStepFluidSimulateManager)data.BlockDrawer.GetStepManager<GroupStepFluidSimulate>();
                for (int i = 0; i <= this._fluidObjectCount; i++)
                {
                    int g = GroupStepFluidSimulateManager.TILE_COUNT;
                    vec2i curp = i < this._fluidObjectCount ? this._projectLoc[i] : new vec2i(int.MaxValue, int.MaxValue);
                    curp = vec2.Floor(curp * 1.0f / g) * g;
                    if (curp != lastp)
                    {
                        var smallGroup = fluidMng.TryGetSmallGroup(lastp);
                        if (i != lastI && smallGroup is not null && smallGroup.HasFluid)
                        {
                            _matWaterVp3t.WaterInfo = smallGroup.WaterParticle;

                            _matWaterVp3t.ApplyParameters();
                            _matWaterVp3t.ApplyEffect();
                            device.Textures[0] = surfAtlas.RenderTarget;
                            _matWaterVp3t.ApplyTextures(1);

                            device.SetVertexBuffer(this._dynamicVertexBufferFluid);
                            device.Indices = this._indexBufferFluid;

                            device.DrawIndexedPrimitives(
                                PrimitiveType.TriangleList,
                                0,
                                lastI * 3,
                                (i - lastI) * 3
                            );
                        }
                        lastI = i;
                        lastp = curp;
                    }
                }
                #endregion
            }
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

        ErosionVertexGroup ans = new(data, idt, extendedAreas, chunks[4].ChunkCoord, drawAreaLocal);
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

    public void DrawBlock()
    {
        if (this._glResources is null || this._data is null) return;
        float camScale = this._data.Camera.Scale;
        var worldSurf = this._data.SurfaceManager.World;

        var size = worldSurf.Size;
        var chk = this._chunks![4];
        vec2 offset = chk.ChunkCoord * BlockChunk.CHUNK_SIZE;
        Matrix worldTransform = Matrix.CreateTranslation(new vec3(offset, FAR_PLANE_LOC * GroupRenderStepLayer.GroundEffect.Depth));
        this._glResources.ApplyAndDraw(
            this._data,
            this._fluidIntensity,
            worldTransform,
            worldSurf.ViewTransform, new(size.Width, size.Height),
            SamplerState.PointClamp
        );
    }

    private IWorldSceneData? _data;
    private IReadonlyBlockChunk[]? _chunks;
    private recti _drawAreaLocal;
    public recti GroupWorldArea { get; private set; }
    public void Initialize(IWorldSceneData data, IReadonlyBlockChunk[] chunk3x3Grid, vec2i groupLocalCoord)
    {
        IReadonlyBlockChunk[] chunks = chunk3x3Grid;
        this._data = data;
        this._chunks = chunks;
        this._glResources = this.Generate(
            data, chunks,
            this._drawAreaLocal = IRenderGroupStep.ToDrawArea(groupLocalCoord)
        );
        GroupWorldArea = this._drawAreaLocal + BlockChunk.CHUNK_SIZE * chunks[4].ChunkCoord;
    }

    private float _fluidIntensity = 0.0f;

    public void Update(IRenderGroupArgs args)
    {
        this._fluidIntensity = GroupStepFluidSimulate.GenIntensity(args.VisibleAreaF);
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

    public void DrawEntity(ReadOnlySpan<IWorldEntity> entities)
    { 
    }
}
