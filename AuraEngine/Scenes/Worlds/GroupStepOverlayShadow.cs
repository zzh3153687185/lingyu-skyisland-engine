using AuraEngine.Framework;
using AuraEngine.Framework.Physics;
using AuraEngine.Framework.Render;
using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Blocks;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace AuraEngine.Scenes.Worlds;

[RenderGroupStep(
    Layer = GroupRenderStepLayer.Preprocess,
    MaximumBlockCapacity = 16384,
    ManagerType = typeof(GroupStepOverlayShadowManager),
    Priority = 0f,
    MaxConcurrentGroupCount = 100
    )]
public class GroupStepOverlayShadow : IRenderGroupStep
{
    private const int FAR_PLANE_LOC = 32768;
    private const int BLOCK_COUNT_MAXIMUM = BlockChunk.GROUP_SIZE * BlockChunk.GROUP_SIZE;
    private class OverlayShadowGroup
    {
        private static OverlayShadowShader _effectOverlayShadow = null!;
        private DynamicVertexBuffer _dynamicVertexBuffer;
        private IndexBuffer _indexBuffer;
        private int _objectCount;
        private int _capacity; 　

        public OverlayShadowGroup(Vp4t3[] vertices, int[] indices, int objectCount)
        {
            _objectCount = objectCount;
            var device = GameStates.Global.Device;
            　
            _capacity = Math.Min(objectCount * 2, BLOCK_COUNT_MAXIMUM);

            this._dynamicVertexBuffer = new(
                device, Vp4t3.VertexDeclaration, _capacity * 4, BufferUsage.WriteOnly
            );
            this._indexBuffer = new(
                device, IndexElementSize.ThirtyTwoBits, _capacity * 6, BufferUsage.WriteOnly
            );
            　
            if (objectCount > 0)
            {
                this._dynamicVertexBuffer.SetData(vertices, 0, objectCount * 4);
                this._indexBuffer.SetData(indices, 0, objectCount * 6);
            }

            _effectOverlayShadow ??= new OverlayShadowShader();
        } 

        public void SetDrawingParameter(IWorldSceneData data)
        {
            var lightDir = data.SyncInteractManager.TimeInteracter.ParallelLightDirection();
            var lightCol = data.SyncInteractManager.TimeInteracter.ParallelShadowColor();
            _effectOverlayShadow.LightDirection = lightDir;
            _effectOverlayShadow.ShadowColor = lightCol.XYZ;
            _effectOverlayShadow.Intensity = lightCol.W;
        }

        public void Update(Vp4t3[] vertices, int[] indices, int objectCount)
        { 
            _objectCount = objectCount;

            if (objectCount == 0)
                return; 

            if (objectCount > _capacity)
            { 
                int newCapacity = Math.Min(objectCount * 2, BLOCK_COUNT_MAXIMUM);

                this._dynamicVertexBuffer.Dispose();
                this._indexBuffer.Dispose();

                var device = GameStates.Global.Device;
                this._dynamicVertexBuffer = new DynamicVertexBuffer(
                    device, Vp4t3.VertexDeclaration, newCapacity * 4, BufferUsage.WriteOnly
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
        }

        private static BlendState _alphaBlendPremultiplied = new()
        {
            AlphaSourceBlend = Blend.One,
            ColorSourceBlend = Blend.SourceAlpha,
            AlphaDestinationBlend = Blend.InverseSourceAlpha,
            ColorDestinationBlend = Blend.InverseSourceAlpha
        };

        public void ApplyAndDraw(Matrix world, Matrix view, WorldScene.IBlockAtlasSurface atlasSurf, WorldScene.IWorldSurface worldSurf, SamplerState state)
        {
            if (this._objectCount == 0) return;

            Texture2D? texture = atlasSurf.RenderTarget;
            if (texture is null) return;
            
            vec2i renderTargetSize = new(worldSurf.Size.Width, worldSurf.Size.Height);
            vec2i atlasSize = new(atlasSurf.Size.Width, atlasSurf.Size.Height);
            int width = renderTargetSize.X, height = renderTargetSize.Y;
            var device = GameStates.Global.Device;
            device.BlendState = _alphaBlendPremultiplied;
            var oldDepthState = device.DepthStencilState;
            device.DepthStencilState = DepthStencilState.None;

            device.SetVertexBuffer(this._dynamicVertexBuffer);
            device.Indices = this._indexBuffer; 

            _effectOverlayShadow.Projection = Matrix.CreateOrthographicOffCenter(
                0, width,     // left, right
                height, 0,    // bottom, top 
                0, FAR_PLANE_LOC     // near, far
            );
            _effectOverlayShadow.AtlasOffset = vec2.Zero;
            _effectOverlayShadow.AtlasTexel = vec2.One / atlasSize;
            _effectOverlayShadow.TileUVSize = atlasSurf.BlockTextureSize * 1.0f / atlasSize;
            _effectOverlayShadow.View = view;
            _effectOverlayShadow.World = world;
            device.SamplerStates[0] = state;

            _effectOverlayShadow.ApplyParameters();
            _effectOverlayShadow.ApplyEffect();
            device.Textures[0] = texture;
            device.DrawIndexedPrimitives(
                PrimitiveType.TriangleList,
                0,                          // baseVertex
                0,                          // startIndex
                this._objectCount * 2       // primitiveCount 
            );

            device.DepthStencilState = oldDepthState;
        }

        public void Dispose()
        {
            this._dynamicVertexBuffer.Dispose();
            this._indexBuffer.Dispose();
        }
    } 

    private OverlayShadowGroup? Generate(IWorldSceneData data, IReadonlyBlockChunk chk, recti drawAreaLocal)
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

        int len = (drawAreaLocal.Width + 1) * (drawAreaLocal.Height + 1) * 4;

        Vp4t3[] vertices = new Vp4t3[len * 4];
        int[] indices = new int[len * 6];
        int idxV = 0, idxI = 0;
        int dx = s * BlockChunk.CHUNK_SIZE, dy = t * BlockChunk.CHUNK_SIZE;
        for (int x = drawAreaLocal.Left; x <= drawAreaLocal.Right; x++)
        {
            for (int y = drawAreaLocal.Top; y <= drawAreaLocal.Bottom; y++)
            {
                IDType blkId = chk[x & (BlockChunk.CHUNK_SIZE - 1), y & (BlockChunk.CHUNK_SIZE - 1)].Overlay;
                if (blkId == VoidOverlay.ID) continue;
                var blk = idt.TryGetBlock(blkId);
                if (blk is null) return null;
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
                float shadowOffset = config.ShadowOffset;

                int z = -y;
                vertices[idxV + 0] = new(
                    new vec4(new vec3(x, y, z) + offset, y + 1.0f + shadowOffset + offset.Y), 
                    new(blkTexUV.TopLeft + halfTexelSize * vec2.Quadrant1, shadowOffset + 1.0f)
                );
                vertices[idxV + 1] = new(
                    new vec4(new vec3(x + 1, y, z) + offset, y + 1.0f + shadowOffset + offset.Y), 
                    new(blkTexUV.TopRight + halfTexelSize * vec2.Quadrant2, shadowOffset + 1.0f)
                );
                vertices[idxV + 2] = new(
                    new vec4(new vec3(x + 1, y + 1, z) + offset, y + 1.0f + shadowOffset + offset.Y), 
                    new(blkTexUV.BottomRight + halfTexelSize * vec2.Quadrant3, shadowOffset)
                );
                vertices[idxV + 3] = new(
                    new vec4(new vec3(x, y + 1, z) + offset, y + 1.0f + shadowOffset + offset.Y), 
                    new(blkTexUV.BottomLeft + halfTexelSize * vec2.Quadrant4, shadowOffset)
                );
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
        OverlayShadowGroup ans = new(vertices, indices, idxV / 4);
        return ans;
    }

    private OverlayShadowGroup? _glResources = null!;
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

    public void Draw()
    {
        if (this._glResources is null || this._data is null) return;
        var atlas = this._data.SurfaceManager.BlockAtlas;
        var atlasTex = atlas.RenderTarget;
        if (atlasTex is null) return;

        _glResources.SetDrawingParameter(this._data);

        float camScale = this._data.Camera.Scale;
        float camY = this._data.Camera.Centre.Y;
        var worldSurf = this._data.SurfaceManager.World;

        var size = worldSurf.Size;
        var chk = this._chunk!;
        vec2 offset = chk.ChunkCoord * BlockChunk.CHUNK_SIZE;
        Matrix worldTransform = Matrix.CreateTranslation(new vec3(offset, camY - offset.Y) + vec3.UnitZ * (FAR_PLANE_LOC * GroupRenderStepLayer.SolidShadow.Depth));
        this._glResources.ApplyAndDraw(
            worldTransform,
            worldSurf.ViewTransform, atlas, worldSurf,
            camScale > 32f ? SamplerState.PointClamp : _scaledSampler
        );
    }

    private IWorldSceneData? _data;
    private IReadonlyBlockChunk? _chunk;
    private recti _drawAreaLocal;
    public void Initialize(IWorldSceneData data, IReadonlyBlockChunk[] chunk3x3Grid, vec2i groupLocalCoord)
    {
        IReadonlyBlockChunk chunk = chunk3x3Grid[4];
        this._data = data;
        this._chunk = chunk;
        this._glResources = this.Generate(
            data, chunk,
            this._drawAreaLocal = IRenderGroupStep.ToDrawArea(groupLocalCoord)
        );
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
