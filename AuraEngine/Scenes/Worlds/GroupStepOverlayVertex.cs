using AuraEngine.Framework;
using AuraEngine.Framework.Physics;
using AuraEngine.Framework.Render;
using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Blocks;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using static AuraEngine.AssetLoading.SharedAssets;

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
    public GroupStepOverlayVertex()
    {
        _effectVP3tBlock ??= MatrixTransformShader.NewVP3T();
        _effectVP3tBlock.Discard = true;
        _effectVP3tEntity ??= MatrixTransformShader.NewVP3T();
        _effectVP3tEntity.Discard = true;
    }

    private const int FAR_PLANE_LOC = 8192;
    private const int BLOCK_COUNT_MAXIMUM = BlockChunk.GROUP_SIZE * BlockChunk.GROUP_SIZE;
    private class OverlayVertexGroup
    {
        private DynamicVertexBuffer _dynamicVertexBuffer;
        private IndexBuffer _indexBuffer;
        private int _objectCount;
        private int _capacity; 　

        public OverlayVertexGroup(Vp3t[] vertices, int[] indices, int objectCount)
        {
            _objectCount = objectCount;
            var device = GameStates.Global.Device;
            　
            _capacity = Math.Min(objectCount * 2, BLOCK_COUNT_MAXIMUM);

            this._dynamicVertexBuffer = new(
                device, Vp3t.VertexDeclaration, _capacity * 4, BufferUsage.WriteOnly
            );
            this._indexBuffer = new(
                device, IndexElementSize.ThirtyTwoBits, _capacity * 6, BufferUsage.WriteOnly
            );
            　
            if (objectCount > 0)
            {
                this._dynamicVertexBuffer.SetData(vertices, 0, objectCount * 4);
                this._indexBuffer.SetData(indices, 0, objectCount * 6);
            }
        }

        int[] _zeroTmp = [];
        private int[] GenZeroBuffer(int count)
        {
            if(count > _zeroTmp.Length)
            {
                _zeroTmp = new int[count * 2];
            }
            return _zeroTmp;
        }

        public void Update(Vp3t[] vertices, int[] indices, int objectCount)
        {
            int oldCount = this._objectCount;

            _objectCount = objectCount;

            if (objectCount == 0)
                return;

            bool needWriteZero = oldCount < objectCount;

            if (objectCount > _capacity)
            {
                needWriteZero = false;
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

                _capacity = newCapacity;
            }

            if (vertices.Length < objectCount * 4)
                throw new ArgumentException("Vertices array not matches the object count");
            if (indices.Length < objectCount * 6)
                throw new ArgumentException("Indices array not matches the object count");

            this._dynamicVertexBuffer.SetData(vertices, 0, objectCount * 4);
            this._indexBuffer.SetData(indices, 0, objectCount * 6);
            if (needWriteZero)
            {
                int zeroLength = oldCount - objectCount;
                this._indexBuffer.SetData(objectCount * 6 * sizeof(int), GenZeroBuffer(zeroLength), 0, zeroLength);
            }
        }

        public void ApplyAndDraw(Matrix world, Matrix view, vec2i renderTargetSize, Texture2D texture, SamplerState state)
        {
            if (this._objectCount == 0) return;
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
        }
    }

    private OverlayVertexGroup? Generate(IWorldSceneData data, IReadonlyBlockChunk chk, recti drawArea)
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

        Vp3t[] vertices = new Vp3t[len * 4];
        int[] indices = new int[len * 6];
        int idxV = 0, idxI = 0;
        int dx = s * BlockChunk.CHUNK_SIZE, dy = t * BlockChunk.CHUNK_SIZE;
        for (int x = drawArea.Left; x <= drawArea.Right; x++)
        {
            for (int y = drawArea.Top; y <= drawArea.Bottom; y++)
            {
                IDType blkId = chk[x & (BlockChunk.CHUNK_SIZE - 1), y & (BlockChunk.CHUNK_SIZE - 1)].Overlay;
                if (blkId == VoidOverlay.ID) continue;
                var blk = idt.GetBlock(blkId); 
                int blkTexId = atlas.TryGetIndex(blkId);
                if (blkTexId == 0) blkTexId = atlas.Insert(blkId);
                rect blkTexUV = surf.Read(blkTexId);
                var config = blk.RenderConfig;
                vec3 offset = vec3.Zero;
                if(config.WorldOffsetRange > 0.0f)
                {
                    vec2i loc = new(x + dx, y + dy);
                    offset = new vec3(config.GetOffset(loc), 0.0f);
                }

                float z = -(y + 1 + config.ShadowOffset);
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
        if(_glResources != null)
        {
            _glResources.Update(vertices, indices, idxV / 4);
            return _glResources;
        }
        OverlayVertexGroup ans = new(vertices, indices, idxV / 4);
        return ans;
    }

    private OverlayVertexGroup? _glResources = null!;
    private vec3[] _momentums = new vec3
        [(1 << (2 * BlockChunk.CHUNK_SIZE_BIT)) >> (2 * BlockChunk.RENDER_SPLIT_SIZE_BIT)];

    public bool Disposed { get; private set; } = false;

    public void Dispose()
    {
        if (this.Disposed) return;
        GC.SuppressFinalize(this);
        _glResources?.Dispose();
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
        this._glResources.ApplyAndDraw(
            worldTransform,
            worldSurf.ViewTransform, new(size.Width, size.Height), atlasTex,
            camScale > 32f ? SamplerState.PointClamp : _scaledSampler
        );
    }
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
            new vec3(vec2.Zero, camY - offset.Y) 
            + vec3.UnitZ * (FAR_PLANE_LOC * GroupRenderStepLayer.Overlay.Depth)
            + vec3.UnitZ * FAR_PLANE_LOC / short.MaxValue    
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
        foreach(IWorldEntity entity in entities)
        {
            var dat = entity.Data.UIData;
            var tex = dat.UITexture;
            if (tex is null) continue;
            rect src = dat.UICoordSource;
            vec2 sz = src.Size / tex.Size;
            vec2 origin = src.TopLeft / tex.Size;
            rect loc = new(entity.Data.Location - dat.UISize * dat.UVAnchor, dat.UISize);
            float z = -(entity.Data.Location.Y + dat.ZOffset);

            _effectVP3tEntity.ApplyEffect();
            device.Textures[0] = tex;
            device.DrawUserIndexedPrimitives<Vp3t>(
                PrimitiveType.TriangleList,
                [
                    new(new(loc[0], z), origin + vec2.Zero * sz),
                    new(new(loc[1], z), origin + vec2.UnitX * sz),
                    new(new(loc[2], z), origin + vec2.One * sz),
                    new(new(loc[3], z), origin + vec2.UnitY * sz),
                ], 0, 4,
                [0, 1, 2, 0, 2, 3], 0, 2
            );
        }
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
        this.GroupWorldArea = _drawAreaLocal + BlockChunk.CHUNK_SIZE * chunk.ChunkCoord;
    }

    public void Update(IRenderGroupArgs args)
    {
        if (this._glResources != null)
        {
            if (this._dirty)
            {
                var newResources = this.Generate(this._data!, this._chunk!, this._drawAreaLocal);
                if (_glResources != newResources) _glResources?.Dispose();
                _glResources = newResources;
                _dirty = false;
            }
            UpdateMomentum(args);
            return;
        }
        if (this._data is null || this._chunk is null) return;
        this._glResources = this.Generate(this._data, this._chunk, this._drawAreaLocal);
    }

    float _momentumStep = 0.0f;

    private void UpdateMomentum(IRenderGroupArgs args)
    {
        _momentumStep += args.TimeElapsed;
        if (args.VisibleArea.Width * args.VisibleArea.Height >= 1024)
        {
            return;
        }
        if(_momentumStep >= 200.0f)
        {
            _momentumStep = 0.0f;
            Array.Clear(_momentums);
            return;
        }
        // TO DO: implement momentum animation
    }

    private bool _dirty = false;

    public void BlockChange(vec2i loc, BlockTemplate newBlock)
    {
        if (newBlock.Config.IsTerrain) return;
        _dirty = true;
    }

    public void AcceptMomentum(MomentumDistribution momentum)
    {
        int r = (int)MathF.Ceiling(momentum.Range);
        int cx = (int)momentum.Centre.X, cy = (int)momentum.Centre.Y;
        int groupSize = BlockChunk.GROUP_SIZE;

        for (int y = -r; y <= r; y++)
        {
            int ry = cy + y - _drawAreaLocal.Top;
            if (ry < 0 || ry >= groupSize) continue;
            for (int x = -r; x <= r; x++)
            {
                int rx = cx + x - _drawAreaLocal.Left;
                if (rx < 0 || rx >= groupSize) continue;
                this._momentums[rx | (ry << BlockChunk.GROUP_SIZE_BIT)] += 
                    momentum.EstimateSample(new rect(new vec2(cx + x, cy + y), vec2.One));
            }
        }
        return;
    }
}
