using AuraEngine.Framework;
using AuraEngine.Framework.Physics;
using AuraEngine.Framework.Render;
using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Blocks;
using AuraEngine.Sandbox.Entities;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace AuraEngine.Scenes.Worlds;

[RenderGroupStep(
    Layer = GroupRenderStepLayer.Overlay,
    MaximumBlockCapacity = int.MaxValue,
    Priority = 0f,
    MaxConcurrentGroupCount = 1600
    )]
public class GroupStepOverlayVertex : IRenderGroupStep
{
    private static MatrixTransformShader _effectVP3tBlock = null!;
    private static MatrixTransformShader _effectVP3tEntity = null!;
    private static MatrixTransformShader _effectVP3ctEntity = null!;
    public GroupStepOverlayVertex()
    {
        _effectVP3tBlock ??= MatrixTransformShader.NewVP3T();
        _effectVP3tBlock.Discard = true;
        _effectVP3tEntity ??= MatrixTransformShader.NewVP3T();
        _effectVP3tEntity.Discard = true;
        _effectVP3ctEntity ??= MatrixTransformShader.NewVP3CT();
        _effectVP3ctEntity.Discard = true;
    }

    private const int FAR_PLANE_LOC = 16384;
    private const int BLOCK_COUNT_MAXIMUM = BlockChunk.GROUP_SIZE * BlockChunk.GROUP_SIZE;
    private class OverlayVertexGroup
    {
        private DynamicVertexBuffer _dynamicVertexBuffer;
        private IndexBuffer _indexBuffer;
        private int _objectCount;
        private int _capacity;
        private StaticAtlas? _atlas;

        public OverlayVertexGroup(Vp3t[] vertices, int[] indices, int objectCount, StaticAtlas? atlas = null)
        {
            this._atlas = atlas;
            this._objectCount = objectCount;
            var device = GameStates.Global.Device;

            this._capacity = Math.Min(objectCount * 2, BLOCK_COUNT_MAXIMUM);

            this._dynamicVertexBuffer = new(
                device, Vp3t.VertexDeclaration, this._capacity * 4, BufferUsage.WriteOnly
            );
            this._indexBuffer = new(
                device, IndexElementSize.ThirtyTwoBits, this._capacity * 6, BufferUsage.WriteOnly
            );

            if (objectCount > 0)
            {
                this._dynamicVertexBuffer.SetData(vertices, 0, objectCount * 4);
                this._indexBuffer.SetData(indices, 0, objectCount * 6);
            }
        }
         
        public void Update(Vp3t[] vertices, int[] indices, int objectCount, StaticAtlas? atlas = null)
        {
            this._atlas?.Dispose();
            this._atlas = atlas;
            int oldCount = this._objectCount;

            this._objectCount = objectCount;

            if (objectCount == 0)
                return;
              
            if (objectCount > this._capacity)
            { 
                int newCapacity = Math.Min(objectCount * 2, BLOCK_COUNT_MAXIMUM);

                this._dynamicVertexBuffer.Dispose();
                this._indexBuffer.Dispose();

                var device = GameStates.Global.Device;
                this._dynamicVertexBuffer = new DynamicVertexBuffer(
                    device, Vp3t.VertexDeclaration, newCapacity * 4, BufferUsage.WriteOnly
                );
                this._indexBuffer = new IndexBuffer(
                    device, IndexElementSize.ThirtyTwoBits, newCapacity * 6, BufferUsage.WriteOnly
                );

                this._capacity = newCapacity;
            }

            if (vertices.Length < objectCount * 4)
                throw new ArgumentException("Vertices array not matches the object count");
            if (indices.Length < objectCount * 6)
                throw new ArgumentException("Indices array not matches the object count");

            this._dynamicVertexBuffer.SetData(vertices, 0, objectCount * 4);
            this._indexBuffer.SetData(indices, 0, objectCount * 6);
        }

        public void ApplyAndDraw(Matrix world, Matrix view, vec2i renderTargetSize, Texture2D? texture, SamplerState state)
        {
            if (this._objectCount == 0) return;
            if (this._atlas?.AtlasTexture is Texture2D tex)
                texture = tex;

            int width = renderTargetSize.X, height = renderTargetSize.Y;
            var device = GameStates.Global.Device;
            device.BlendState = BlendState.AlphaBlend;
            device.SetVertexBuffer(this._dynamicVertexBuffer);
            device.Indices = this._indexBuffer;
            _effectVP3tBlock.Projection = Matrix.CreateOrthographicOffCenter(
                0, width,     // left, right
                height, 0,    // bottom, top 
                0, FAR_PLANE_LOC     // near, far
            );
            _effectVP3tBlock.View = view;
            _effectVP3tBlock.World = world;
            device.SamplerStates[0] = state;

            _effectVP3tBlock.ApplyParameters();
            _effectVP3tBlock.ApplyEffect();
            device.Textures[0] = texture;
            device.DrawIndexedPrimitives(
                PrimitiveType.TriangleList,
                0,                          // baseVertex
                0,                          // startIndex
                this._objectCount * 2       // primitiveCount 
            );
        }

        public void Dispose()
        {
            this._dynamicVertexBuffer.Dispose();
            this._indexBuffer.Dispose();
            this._atlas?.Dispose();
        }
    }

    private OverlayVertexGroup[]? Generate(IWorldSceneData data, IReadonlyBlockChunk chk, recti drawArea)
    {
        var surf = data.SurfaceManager.BlockAtlas;
        if (surf.RenderTarget is null) return null;
        var atlaSurf = data.SurfaceManager.BlockAtlas.RenderTarget;
        if (atlaSurf is null) return null;
        vec2 halfTexelSize = new vec2(0.05f, 0.05f) / atlaSurf.Size;
        var chks = data.SyncInteractManager.ChunkBuffer;
        var idt = data.SyncInteractManager.IdTable;
        var atlas = data.BlockDrawer.BlockAtlasManager;
        int s = chk.ChunkCoord.X, t = chk.ChunkCoord.Y;

        int len = (drawArea.Width + 1) * (drawArea.Height + 1) * 4;
        StaticAtlas? atlas2 = null;

        Vp3t[] vertices = ArrayPool<Vp3t>.Shared.Rent(len * 4);
        Vp3t[] verticesLargeObj = ArrayPool<Vp3t>.Shared.Rent(len * 4);
        int[] indices = ArrayPool<int>.Shared.Rent(len * 6);
        int[] indicesLargeObj = ArrayPool<int>.Shared.Rent(len * 6);

        List<vec2i> unsolved = [];

        int idxV = 0, idxI = 0;
        int idxV2 = 0, idxI2 = 0;

        int dx = s * BlockChunk.CHUNK_SIZE, dy = t * BlockChunk.CHUNK_SIZE;
        vec2i bts = surf.BlockTextureSize;
        for (int x = drawArea.Left; x <= drawArea.Right; x++)
        {
            for (int y = drawArea.Top; y <= drawArea.Bottom; y++)
            {
                IDType blkId = chk[x & (BlockChunk.CHUNK_SIZE - 1), y & (BlockChunk.CHUNK_SIZE - 1)].Overlay;
                if (blkId == VoidOverlay.ID) continue;
                var blk = idt.GetBlock(blkId);
                var config = blk.RenderConfig;
                int idx = config.SpriteSetIndex;
                if (blk.Sprite is not null && blk.Sprite[Math.Max(0, idx)].SizeI != bts)
                {
                    atlas2 ??= new();
                    atlas2.Add(blk.Sprite[Math.Max(0, idx)]);
                    unsolved.Add(new(x, y));
                }
                else
                {
                    int blkTexId = atlas.TryGetIndex(blkId);
                    if (blkTexId == 0) blkTexId = atlas.Insert(blkId);
                    rect blkTexUV = surf.Read(blkTexId);
                    vec3 offset = vec3.Zero;
                    if (config.WorldOffsetRange > 0.0f)
                    {
                        vec2i loc = new(x + dx, y + dy);
                        offset = new vec3(config.GetOffset(loc), 0.0f);
                    }

                    float z = -(y + 1 + config.ShadowOffset);

                    if (config.ZMode != ZMode.Vertical)
                        z += 6.0f;

                    vertices[idxV + 0] = new(new vec3(x, y, z) + offset, blkTexUV.TopLeft + halfTexelSize * vec2.Quadrant1);
                    vertices[idxV + 1] = new(new vec3(x + 1, y, z) + offset, blkTexUV.TopRight + halfTexelSize * vec2.Quadrant2);
                    vertices[idxV + 2] = new(new vec3(x + 1, y + 1, z) + offset, blkTexUV.BottomRight + halfTexelSize * vec2.Quadrant3);
                    vertices[idxV + 3] = new(new vec3(x, y + 1, z) + offset, blkTexUV.BottomLeft + halfTexelSize * vec2.Quadrant4);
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
        }

        if(atlas2 is not null)
        {
            atlas2.Build(mipmap: true);
            vec2 halfTexelSize2 = new vec2(0.05f, 0.05f) / atlas2.AtlasTexture.Size;
            foreach (var loc in unsolved)
            { 
                int x = loc.X, y = loc.Y;
                IDType blkId = chk[x & (BlockChunk.CHUNK_SIZE - 1), y & (BlockChunk.CHUNK_SIZE - 1)].Overlay;
                var blk = idt.GetBlock(blkId);
                var config = blk.RenderConfig;
                int idx = config.SpriteSetIndex;
                var tex = blk.Sprite![Math.Max(0, idx)];
                float w = tex.Width / 32f, h = tex.Height / 32f;
                rect src = atlas2.GetUV(tex);

                float z = -(y + 1 + config.ShadowOffset);

                if (config.ZMode != ZMode.Vertical)
                    z += 6.0f;

                vec3 offset = vec3.Zero;
                if (config.WorldOffsetRange > 0.0f)
                { 
                    offset = new vec3(config.GetOffset(new(x + dx, y + dy)), 0.0f);
                }
                float l = x + 0.5f - w * 0.5f, r = x + 0.5f + w * 0.5f, tp = y + 1 - h, b = y + 1;
                verticesLargeObj[idxV2 + 0] = new(new vec3(l, tp, z) + offset, src.TopLeft + halfTexelSize2 * vec2.Quadrant1);
                verticesLargeObj[idxV2 + 1] = new(new vec3(r, tp, z) + offset, src.TopRight + halfTexelSize2 * vec2.Quadrant2);
                verticesLargeObj[idxV2 + 2] = new(new vec3(r, b, z) + offset, src.BottomRight + halfTexelSize2 * vec2.Quadrant3);
                verticesLargeObj[idxV2 + 3] = new(new vec3(l, b, z) + offset, src.BottomLeft + halfTexelSize2 * vec2.Quadrant4);
                indicesLargeObj[idxI2 + 0] = idxV2 + 0;
                indicesLargeObj[idxI2 + 1] = idxV2 + 1;
                indicesLargeObj[idxI2 + 2] = idxV2 + 2;
                indicesLargeObj[idxI2 + 3] = idxV2 + 0;
                indicesLargeObj[idxI2 + 4] = idxV2 + 2;
                indicesLargeObj[idxI2 + 5] = idxV2 + 3;
                idxV2 += 4;
                idxI2 += 6;
            }
        }

        try
        {
            if (this._glResources != null)
            {
                this._glResources[0].Update(vertices, indices, idxV / 4);
                this._glResources[1].Update(verticesLargeObj, indicesLargeObj, idxV2 / 4, atlas2);
                return this._glResources;
            }
            OverlayVertexGroup ans1 = new(vertices, indices, idxV / 4);
            OverlayVertexGroup ans2 = new(verticesLargeObj, indicesLargeObj, idxV2 / 4, atlas2);
            return [ans1, ans2];
        }
        finally
        {
            // return arrays
            ArrayPool<Vp3t>.Shared.Return(vertices);
            ArrayPool<Vp3t>.Shared.Return(verticesLargeObj);
            ArrayPool<int>.Shared.Return(indices);
            ArrayPool<int>.Shared.Return(indicesLargeObj);
        }
    }

    private OverlayVertexGroup[]? _glResources = null!;
    private readonly vec3[] _momentums = new vec3
        [(1 << (2 * BlockChunk.CHUNK_SIZE_BIT)) >> (2 * BlockChunk.RENDER_SPLIT_SIZE_BIT)];

    public bool Disposed { get; private set; } = false;

    public void Dispose()
    {
        if (this.Disposed) return;
        GC.SuppressFinalize(this);
        this._glResources?[0].Dispose();
        this._glResources?[1].Dispose();
        this.Disposed = true;
    }

    private static readonly SamplerState _scaledSampler = new()
    {
        AddressU = TextureAddressMode.Clamp,
        AddressV = TextureAddressMode.Clamp,
        AddressW = TextureAddressMode.Clamp,
        Filter = TextureFilter.MinPointMagLinearMipPoint
    };

    public void DrawBlock()
    {
        if (this._glResources is null || this._data is null) return;
        var atlas = this._data.SurfaceManager.BlockAtlas;
        var atlasTex = atlas.RenderTarget;
        if (atlasTex is null) return;
        float camScale = this._data.Camera.Scale;
        float camY = this._data.Camera.Centre.Y;
        var worldSurf = this._data.SurfaceManager.World;

        var size = worldSurf.Size;
        var chk = this._chunk!;
        vec2 offset = chk.ChunkCoord * BlockChunk.CHUNK_SIZE;
        Matrix worldTransform = Matrix.CreateTranslation(new vec3(offset, camY - offset.Y) + vec3.UnitZ * (FAR_PLANE_LOC * GroupRenderStepLayer.Overlay.Depth));
        for(int i = 0; i < 2; i++)
            this._glResources[i].ApplyAndDraw(
                worldTransform,
                worldSurf.ViewTransform, new(size.Width, size.Height), atlasTex,
                camScale > 32f ? SamplerState.PointClamp : _scaledSampler
            );
    }
    private readonly vec2[] _entityVertexArray = new vec2[4];
    public void DrawEntity(ReadOnlySpan<IWorldEntity> entities)
    {
        if (entities.Length == 0) return;
        if (this._data is null) return;

        var worldSurf = this._data.SurfaceManager.World;
        var size = worldSurf.Size;
        var chk = this._chunk!;
        vec2 offset = chk.ChunkCoord * BlockChunk.CHUNK_SIZE;
        float camY = this._data.Camera.Centre.Y;

        Matrix worldTransform = Matrix.CreateTranslation(
            new vec3(vec2.Zero, camY)
            + vec3.UnitZ * (FAR_PLANE_LOC * GroupRenderStepLayer.Overlay.Depth)
        );

        _effectVP3tEntity.Projection = Matrix.CreateOrthographicOffCenter(
            0, size.Width,     // left, right
            size.Height, 0,    // bottom, top 
            0, FAR_PLANE_LOC     // near, far
        );
        _effectVP3tEntity.View = worldSurf.ViewTransform;
        _effectVP3tEntity.World = worldTransform;
        _effectVP3tEntity.ApplyParameters();
        var device = GameStates.Global.Device;
        foreach (IWorldEntity entity in entities)
        {
            if (entity.Data.UIData.ZMode == ZMode.Vertical)
                this.DrawVerticle(chk, device, entity);
            else if(entity.Data.UIData.ZMode == ZMode.Horizontal)
            {
                // TO DO: implement horizontal overlay drawing
                throw new NotImplementedException();
            }
            else 
                this.DrawNoZ(chk, device, entity);
        }
        bool firstEntity = true;
        foreach (IWorldEntity entity in entities)
        {
            if (entity.Data is not IPlayerEntityData) continue;
            if (firstEntity)
            {
                firstEntity = false;
                _effectVP3ctEntity.Projection = Matrix.CreateOrthographicOffCenter(
                    0, size.Width,     // left, right
                    size.Height, 0,    // bottom, top 
                    0, FAR_PLANE_LOC     // near, far
                );
                _effectVP3ctEntity.View = worldSurf.ViewTransform;
                _effectVP3ctEntity.World = worldTransform;
                _effectVP3ctEntity.ApplyParameters();
            }
            this.DrawLowZTint(chk, device, entity); 
        }
    }

    private void DrawVerticle(IReadonlyBlockChunk chk, GraphicsDevice device, IWorldEntity entity)
    {
        var dat = entity.Data.UIData;
        var tex = dat.UITexture;
        if (tex is null) return;

        float zFightingOffset = -0.25f;
        vec2 srcLoc1 = entity.Data.Location - dat.UISize * dat.UVAnchor;
        vec2 srcLoc2 = entity.Data.Location + vec2.UnitY * dat.ZOffset;
        vec2i localCoord = vec2.Floor(srcLoc2 - BlockChunk.CHUNK_SIZE * chk.ChunkCoord - vec2.UnitY * 0.1f);
        vec2i worldCoord = localCoord + BlockChunk.CHUNK_SIZE * chk.ChunkCoord;
        IDType overlayId = chk[localCoord].Overlay;
        if (overlayId != VoidOverlay.ID)
        {
            var overlayBlock = this._data!.SyncInteractManager.IdTable.GetBlock(overlayId);
            var config = overlayBlock.RenderConfig;
            float overlayRealY =
                1.0f + config.ShadowOffset +
                worldCoord.Y;
            if (config.WorldOffsetRange > 0.0f)
            {
                overlayRealY += config.GetOffset(worldCoord).Y;
            }
            float entityRealY = srcLoc2.Y;
            if (entityRealY <= overlayRealY)
            {
                zFightingOffset = 0.25f;
            }
        }
        rect src = dat.UICoordSourceXY;
        vec2 sz = src.Size / tex.Size;
        vec2 origin = src.TopLeft / tex.Size;
        rect loc = new(srcLoc1, dat.UISize);
        loc.RotateAndScale(
            entity.Data.Location,
            entity.Data.RotationDeg, entity.Data.Scale,
            this._entityVertexArray
         );
        float z = -(entity.Data.Location.Y + dat.ZOffset) + zFightingOffset;

        _effectVP3tEntity.ApplyEffect();
        device.Textures[0] = tex;
        device.DrawUserIndexedPrimitives<Vp3t>(
            PrimitiveType.TriangleList,
            [
                new(new(this._entityVertexArray[0], z), origin + vec2.Zero * sz),
                    new(new(this._entityVertexArray[1], z), origin + vec2.UnitX * sz),
                    new(new(this._entityVertexArray[2], z), origin + vec2.One * sz),
                    new(new(this._entityVertexArray[3], z), origin + vec2.UnitY * sz),
            ], 0, 4,
            [0, 1, 2, 0, 2, 3], 0, 2
        );
    }

    private void DrawLowZTint(IReadonlyBlockChunk chk, GraphicsDevice device, IWorldEntity entity)
    { 
        var dat = entity.Data.UIData;
        var tex = dat.UITexture;
        if (tex is null) return;

        vec2 srcLoc1 = entity.Data.Location - dat.UISize * dat.UVAnchor;
        vec2 srcLoc2 = entity.Data.Location + vec2.UnitY * dat.ZOffset;
        vec2i localCoord = vec2.Floor(srcLoc2 - BlockChunk.CHUNK_SIZE * chk.ChunkCoord - vec2.UnitY * 0.1f);
        vec2i worldCoord = localCoord + BlockChunk.CHUNK_SIZE * chk.ChunkCoord;
        IDType overlayId = chk[localCoord].Overlay;
        float intensity = 0.25f;
        if (overlayId != VoidOverlay.ID)
        {
            var overlayBlock = this._data!.SyncInteractManager.IdTable.GetBlock(overlayId);
            var config = overlayBlock.RenderConfig;
            float overlayRealY =
                1.0f + config.ShadowOffset +
                worldCoord.Y;
            if (config.WorldOffsetRange > 0.0f)
            {
                overlayRealY += config.GetOffset(worldCoord).Y;
            }
            float entityRealY = srcLoc2.Y;
            if (entityRealY <= overlayRealY)
            {
                intensity = MathF.Max(0.2f, 0.7f - (overlayRealY - entityRealY) * 3f);
            }
        }
        rect src = dat.UICoordSourceXY;
        vec2 sz = src.Size / tex.Size;
        vec2 origin = src.TopLeft / tex.Size;
        rect loc = new(srcLoc1, dat.UISize);
        loc.RotateAndScale(
            entity.Data.Location,
            entity.Data.RotationDeg, entity.Data.Scale,
            this._entityVertexArray
        );
        float z = -(entity.Data.Location.Y + dat.ZOffset) - 15.0f;

        _effectVP3ctEntity.ApplyEffect();
        device.Textures[0] = tex;
        col c = col.White * intensity;
        device.DrawUserIndexedPrimitives<Vp3ct>(
            PrimitiveType.TriangleList,
            [
                new(new(this._entityVertexArray[0], z), c, origin + vec2.Zero * sz),
                new(new(this._entityVertexArray[1], z), c, origin + vec2.UnitX * sz),
                new(new(this._entityVertexArray[2], z), c, origin + vec2.One * sz),
                new(new(this._entityVertexArray[3], z), c, origin + vec2.UnitY * sz),
            ], 0, 4,
            [0, 1, 2, 0, 2, 3], 0, 2
        );
    }

    private void DrawNoZ(IReadonlyBlockChunk chk, GraphicsDevice device, IWorldEntity entity)
    {
        var dat = entity.Data.UIData;
        var tex = dat.UITexture;
        if (tex is null) return;

        float zFightingOffset = -10.0f;
        vec2 srcLoc1 = entity.Data.Location - dat.UISize * dat.UVAnchor; 
        rect src = dat.UICoordSourceXY;
        vec2 sz = src.Size / tex.Size;
        vec2 origin = src.TopLeft / tex.Size;
        rect loc = new(srcLoc1, dat.UISize);
        loc.RotateAndScale(
            entity.Data.Location,
            entity.Data.RotationDeg, entity.Data.Scale,
            this._entityVertexArray
         );
        float z = -(entity.Data.Location.Y + dat.ZOffset) + zFightingOffset;

        _effectVP3tEntity.ApplyEffect();
        device.Textures[0] = tex;
        device.DrawUserIndexedPrimitives<Vp3t>(
            PrimitiveType.TriangleList,
            [
                new(new(this._entityVertexArray[0], z), origin + vec2.Zero * sz),
                    new(new(this._entityVertexArray[1], z), origin + vec2.UnitX * sz),
                    new(new(this._entityVertexArray[2], z), origin + vec2.One * sz),
                    new(new(this._entityVertexArray[3], z), origin + vec2.UnitY * sz),
            ], 0, 4,
            [0, 1, 2, 0, 2, 3], 0, 2
        );
    }

    private IWorldSceneData? _data;
    private IReadonlyBlockChunk? _chunk;
    private recti _drawAreaLocal;
    public recti GroupWorldArea { get; private set; }
    public void Initialize(IWorldSceneData data, IReadonlyBlockChunk[] chunk3x3Grid, vec2i groupLocalCoord)
    {
        IReadonlyBlockChunk chunk = chunk3x3Grid[4];
        this._data = data;
        this._chunk = chunk;
        this._glResources = this.Generate(
            data, chunk,
            this._drawAreaLocal = IRenderGroupStep.ToDrawArea(groupLocalCoord)
        );
        this.GroupWorldArea = this._drawAreaLocal + BlockChunk.CHUNK_SIZE * chunk.ChunkCoord;
    }

    public void Update(IRenderGroupArgs args)
    {
        if (this._glResources != null)
        {
            if (this._dirty)
            {
                var newResources = this.Generate(this._data!, this._chunk!, this._drawAreaLocal);
                if (this._glResources != newResources) this._glResources?.Foreach(x => x.Dispose());
                this._glResources = newResources;
                this._dirty = false;
            }
            this.UpdateMomentum(args);
            return;
        }
        if (this._data is null || this._chunk is null) return;
        this._glResources = this.Generate(this._data, this._chunk, this._drawAreaLocal);
    }

    private float _momentumStep = 0.0f;

    private void UpdateMomentum(IRenderGroupArgs args)
    {
        this._momentumStep += args.TimeElapsed;
        if (args.VisibleArea.Width * args.VisibleArea.Height >= 1024)
        {
            return;
        }
        if (this._momentumStep >= 200.0f)
        {
            this._momentumStep = 0.0f;
            Array.Clear(this._momentums);
            return;
        }
        // TO DO: implement momentum animation
    }

    private bool _dirty = false;

    public void BlockChange(vec2i loc, BlockTemplate newBlock)
    {
        if (newBlock.Config.IsTerrain) return;
        this._dirty = true;
    }

    public void AcceptMomentum(MomentumDistribution momentum)
    {
        int r = (int)MathF.Ceiling(momentum.Range);
        int cx = (int)momentum.Centre.X, cy = (int)momentum.Centre.Y;
        int groupSize = BlockChunk.GROUP_SIZE;

        for (int y = -r; y <= r; y++)
        {
            int ry = cy + y - this._drawAreaLocal.Top;
            if (ry < 0 || ry >= groupSize) continue;
            for (int x = -r; x <= r; x++)
            {
                int rx = cx + x - this._drawAreaLocal.Left;
                if (rx < 0 || rx >= groupSize) continue;
                this._momentums[rx | (ry << BlockChunk.GROUP_SIZE_BIT)] +=
                    momentum.EstimateSample(new rect(new vec2(cx + x, cy + y), vec2.One));
            }
        }
        return;
    }
}
