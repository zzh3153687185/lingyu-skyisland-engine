using AuraEngine.Framework;
using AuraEngine.Framework.Render;
using AuraEngine.Sandbox;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics; 

namespace AuraEngine.Scenes.Worlds;

[RenderGroupStep(
    Layer = GroupDrawStepLayer.Ground, 
    MaximumBlockCapacity = int.MaxValue, 
    Priority = 0f, 
    MaxConcurrentGroupCount = 100
    )]
public class GroupStepTerrainVertex : IRenderGroupStep
{ 
    private class TerrainVertexGroup
    {
        private static DefaultTransformShader _effect = null!;
        private readonly DynamicVertexBuffer _dynamicVertexBuffer;
        private readonly IndexBuffer _indexBuffer;
        private readonly bool _isAir;

        public TerrainVertexGroup(Vp2t[] vertices, int[] indices, bool isAir)
        {
            var device = GameStates.Global.Device;
            this._dynamicVertexBuffer = new(
                device, Vp2t.VertexDeclaration, vertices.Length, BufferUsage.WriteOnly
            );
            this._indexBuffer = new(
                device, IndexElementSize.ThirtyTwoBits, indices.Length, BufferUsage.None
            );
            this._dynamicVertexBuffer.SetData(vertices);
            this._indexBuffer.SetData(indices);
            _effect ??= DefaultTransformShader.NewVP2T();
            this._isAir = isAir;
        }
        public void ApplyAndDraw(Matrix view, vec2i renderTargetSize, Texture2D texture, SamplerState state)
        {
            if (this._isAir) return;
            int width = renderTargetSize.X, height = renderTargetSize.Y;
            var device = GameStates.Global.Device;
            device.SetVertexBuffer(this._dynamicVertexBuffer);
            device.Indices = this._indexBuffer;
            _effect.Projection = Matrix.CreateOrthographicOffCenter(
                0, width,     // left, right
                height, 0,    // bottom, top 
                0, 1          // near, far
            );
            _effect.View = view;
            _effect.World = Matrix.Identity;
            device.SamplerStates[0] = state;

            _effect.ApplyParameters();
            _effect.ApplyEffect();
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
     
    private TerrainVertexGroup? Generate(IWorldSceneData data, BlockChunk chk, recti drawArea)
    {
        var surf = data.SurfaceManager.BlockAtlas;
        if (surf.RenderTarget == null) return null;
        var atlaSurf = data.SurfaceManager.BlockAtlas.RenderTarget;
        if (atlaSurf == null) return null;
        vec2 halfTexelSize = new vec2(0.05f, 0.05f) / atlaSurf.Size;
        var chks = data.SyncInteractManager.ChunkBuffer;
        var idt = data.SyncInteractManager.IdTable;
        var atlas = data.BlockDrawer.BlockAtlasManager;
        int s = chk.ChunkCoord.X, t = chk.ChunkCoord.Y;

        int len = (drawArea.Width + 1) * (drawArea.Height + 1) * 4;

        bool airDrawBlock = true;

        Vp2t[] vertices = new Vp2t[len * 4];
        int[] indices = new int[len * 6];
        int idxV = 0, idxI = 0;
        int dx = s * BlockChunk.CHUNK_SIZE, dy = t * BlockChunk.CHUNK_SIZE;
        for (int x = drawArea.Left; x <= drawArea.Right; x++)
        {
            for (int y = drawArea.Top; y <= drawArea.Bottom; y++)
            {
                IDType blkId = chk[x & (BlockChunk.CHUNK_SIZE - 1), y & (BlockChunk.CHUNK_SIZE - 1)];
                if (blkId == BlockTemplate.AIR_ID) continue;
                var blk = idt.TryGetBlock(blkId);
                if (blk == null) return null;
                airDrawBlock = false;
                int blkTexId = atlas.TryGetIndex(blkId);
                if (blkTexId == 0) blkTexId = atlas.Insert(blkId);
                rect blkTexUV = surf.Read(blkTexId);

                vertices[idxV + 0] = new(new(x + dx, y + dy), blkTexUV.TopLeft + halfTexelSize * vec2.Quadrant1);
                vertices[idxV + 1] = new(new(x + dx + 1, y + dy), blkTexUV.TopRight + halfTexelSize * vec2.Quadrant2);
                vertices[idxV + 2] = new(new(x + dx + 1, y + 1 + dy), blkTexUV.BottomRight + halfTexelSize * vec2.Quadrant3);
                vertices[idxV + 3] = new(new(x + dx, y + 1 + dy), blkTexUV.BottomLeft + halfTexelSize * vec2.Quadrant4);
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
        TerrainVertexGroup ans = new(vertices, indices, airDrawBlock);
        return ans;
    }

    TerrainVertexGroup? _glResources = null!;
    public bool Disposed { get; private set; }

    public void Dispose()
    {
        if (Disposed) return;
        Disposed = true;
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
        if (_glResources == null || _data == null) return;
        var atlas = _data.SurfaceManager.BlockAtlas;
        var atlasTex = atlas.RenderTarget;
        if (atlasTex == null) return;
        float camScale = _data.Camera.Scale;
        var world = _data.SurfaceManager.World;
        var size = world.Size;
        _glResources.ApplyAndDraw(
            world.Transform, new(size.Width, size.Height), atlasTex,
            camScale > 32f ? SamplerState.PointClamp : _scaledSampler
        );
    }

    IWorldSceneData? _data;
    BlockChunk? _chunk;
    recti _drawArea;
    public void Initialize(IWorldSceneData data, BlockChunk chunk, vec2i groupLocalCoord)
    { 
        _data = data;
        _chunk = chunk; 
        _glResources = Generate(
            data, chunk,
            _drawArea = IRenderGroupStep.ToDrawArea(groupLocalCoord)
        );
    }

    public void Update(IRenderGroupArgs args)
    {
        if (_glResources != null) return;
        if (_data == null || _chunk == null) return;
        _glResources = Generate(_data, _chunk, _drawArea);
    }

    public void BlockChange(vec2i loc, BlockTemplate newBlock)
    {
        throw new System.NotImplementedException();
    }
}
