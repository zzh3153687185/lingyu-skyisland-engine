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
    Layer = GroupRenderStepLayer.Ground,
    MaximumBlockCapacity = int.MaxValue,
    Priority = 0f,
    MaxConcurrentGroupCount = 1600
    )]
public class GroupStepTerrainVertex : IRenderGroupStep
{
    private class TerrainVertexGroup
    {
        private static MatrixTransformShader _effectVp2t = null!;
        private readonly DynamicVertexBuffer _dynamicVertexBuffer;
        private readonly IndexBuffer _indexBuffer; 
        int _blockCount = 0;

        public TerrainVertexGroup(Vp2t[] vertices, int[] indices, int blockCount)
        {
            var device = GameStates.Global.Device;
            this._dynamicVertexBuffer = new(
                device, Vp2t.VertexDeclaration, blockCount * 4, BufferUsage.WriteOnly
            );
            this._indexBuffer = new(
                device, IndexElementSize.ThirtyTwoBits, blockCount * 6, BufferUsage.None
            );
            if (blockCount != 0)
            {
                this._dynamicVertexBuffer.SetData(vertices, 0, blockCount * 4);
                this._indexBuffer.SetData(indices, 0, blockCount * 6);
            }
            _effectVp2t ??= MatrixTransformShader.NewVP2T();
            _effectVp2t.Discard = true;
            this._blockCount = blockCount;
        }
        public void ApplyAndDraw(Matrix world, Matrix view, vec2i renderTargetSize, Texture2D texture, SamplerState state)
        {
            if (this._blockCount == 0) return;
            int width = renderTargetSize.X, height = renderTargetSize.Y;
            var device = GameStates.Global.Device;
            device.BlendState = BlendState.Opaque;
            device.SetVertexBuffer(this._dynamicVertexBuffer);
            device.Indices = this._indexBuffer;
            _effectVp2t.Projection = Matrix.CreateOrthographicOffCenter(
                0, width,     // left, right
                height, 0,    // bottom, top 
                0, 1          // near, far
            );
            _effectVp2t.View = view;
            _effectVp2t.World = world;
            device.SamplerStates[0] = state;

            _effectVp2t.ApplyParameters();
            _effectVp2t.ApplyEffect();
            device.Textures[0] = texture;
            device.DrawIndexedPrimitives(
                PrimitiveType.TriangleList,
                0,                          // baseVertex
                0,                          // startIndex
                this._indexBuffer.IndexCount / 3  // primitiveCount
            );
        }
        public void Dispose()
        {
            this._dynamicVertexBuffer.Dispose();
            this._indexBuffer.Dispose();
        }
    }

    private TerrainVertexGroup? Generate(IWorldSceneData data, IReadonlyBlockChunk chk, recti drawArea)
    {
        var surf = data.SurfaceManager.BlockAtlas;
        if (surf.RenderTarget is null) return null;
        var atlaSurf = data.SurfaceManager.BlockAtlas.RenderTarget;
        if (atlaSurf is null) return null;
        vec2 halfTexelSize = new vec2(0.05f, 0.05f) / atlaSurf.Size; 
        var idt = data.SyncInteractManager.IdTable;
        var atlas = data.BlockDrawer.BlockAtlasManager; 

        int len = (drawArea.Width + 1) * (drawArea.Height + 1) * 4;
         
        Vp2t[] vertices = new Vp2t[len * 4];
        int[] indices = new int[len * 6];
        int idxV = 0, idxI = 0; 
        for (int x = drawArea.Left; x <= drawArea.Right; x++)
        {
            for (int y = drawArea.Top; y <= drawArea.Bottom; y++)
            {
                IDType blkId = chk[x & (BlockChunk.CHUNK_SIZE - 1), y & (BlockChunk.CHUNK_SIZE - 1)].Terrain;
                if (blkId == VoidTerrain.ID) continue;
                var blk = idt.GetBlock(blkId); 
                var config = blk.Config;
                if (config.IsFluid) continue;
                int blkTexId = atlas.TryGetIndex(blkId);
                if (blkTexId == 0) blkTexId = atlas.Insert(blkId);
                rect blkTexUV = surf.Read(blkTexId);

                vertices[idxV + 0] = new(new(x, y), blkTexUV.TopLeft + halfTexelSize * vec2.Quadrant1);
                vertices[idxV + 1] = new(new(x + 1, y), blkTexUV.TopRight + halfTexelSize * vec2.Quadrant2);
                vertices[idxV + 2] = new(new(x + 1, y + 1), blkTexUV.BottomRight + halfTexelSize * vec2.Quadrant3);
                vertices[idxV + 3] = new(new(x, y + 1), blkTexUV.BottomLeft + halfTexelSize * vec2.Quadrant4);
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
        TerrainVertexGroup ans = new(vertices, indices, idxV / 4);
        return ans;
    }

    private TerrainVertexGroup? _glResources = null!;
    public bool Disposed { get; private set; }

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

    public void DrawBlock()
    {
        if (this._glResources is null || this._data is null) return;
        var atlas = this._data.SurfaceManager.BlockAtlas;
        var atlasTex = atlas.RenderTarget;
        if (atlasTex is null) return;
        float camScale = this._data.Camera.Scale;
        var world = this._data.SurfaceManager.World;
        var size = world.Size;
        var chk = this._chunk!;
        this._glResources.ApplyAndDraw(
            Matrix.CreateTranslation(new vec3(chk.ChunkCoord * BlockChunk.CHUNK_SIZE, GroupRenderStepLayer.Ground.Depth)),
            world.ViewTransform, new(size.Width, size.Height), atlasTex,
            camScale > 32f ? SamplerState.PointClamp : _scaledSampler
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
        if (this._glResources != null) return;
        if (this._data is null || this._chunk is null) return;
        this._glResources = this.Generate(this._data, this._chunk, this._drawAreaLocal);
    }

    public void BlockChange(vec2i loc, BlockTemplate newBlock)
    {
        if (!newBlock.Config.IsTerrain) return;
        throw new NotImplementedException();
    }

    public void AcceptMomentum(MomentumDistribution momentum)
    {
        return;
    }

    public void DrawEntity(ReadOnlySpan<IWorldEntity> entities)
    { 
    }
}
