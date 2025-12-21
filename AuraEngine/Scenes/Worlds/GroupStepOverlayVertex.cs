using AuraEngine.Framework;
using AuraEngine.Framework.Physics;
using AuraEngine.Framework.Render;
using AuraEngine.Sandbox;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace AuraEngine.Scenes.Worlds;

[RenderGroupStep(
    Layer = GroupDrawStepLayer.Overlay,
    MaximumBlockCapacity = int.MaxValue,
    Priority = 0f,
    MaxConcurrentGroupCount = 100
    )]
public class GroupStepOverlayVertex : IRenderGroupStep
{
    private class OverlayVertexGroup
    {
        private static DefaultTransformShader _effect = null!;
        private readonly DynamicVertexBuffer _dynamicVertexBuffer;
        private readonly IndexBuffer _indexBuffer;
        private readonly bool _isAir;

        public OverlayVertexGroup(Vp2t[] vertices, int[] indices, bool isAir)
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

    private OverlayVertexGroup? Generate(IWorldSceneData data, BlockChunk chk, recti drawArea)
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
                IDType blkId = chk[x & (BlockChunk.CHUNK_SIZE - 1), y & (BlockChunk.CHUNK_SIZE - 1)].Overlay;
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
        OverlayVertexGroup ans = new(vertices, indices, airDrawBlock);
        return ans;
    }

    private OverlayVertexGroup? _glResources = null!;
    private vec3[] _momentums = new vec3
        [(1 << (2 * BlockChunk.CHUNK_SIZE_BIT)) >> (2 * BlockChunk.RENDER_SPLIT_SIZE_BIT)];

    public bool Disposed { get; private set; }

    public void Dispose()
    {
        if (this.Disposed) return;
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
        if (this._glResources == null || this._data == null) return;
        var atlas = this._data.SurfaceManager.BlockAtlas;
        var atlasTex = atlas.RenderTarget;
        if (atlasTex == null) return;
        float camScale = this._data.Camera.Scale;
        var world = this._data.SurfaceManager.World;
        var size = world.Size;
        this._glResources.ApplyAndDraw(
            world.Transform, new(size.Width, size.Height), atlasTex,
            camScale > 32f ? SamplerState.PointClamp : _scaledSampler
        );
    }

    private IWorldSceneData? _data;
    private BlockChunk? _chunk;
    private recti _drawAreaLocal;
    public void Initialize(IWorldSceneData data, BlockChunk chunk, vec2i groupLocalCoord)
    {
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
            UpdateMomentum(args);
            return;
        }
        if (this._data == null || this._chunk == null) return;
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

    public void BlockChange(vec2i loc, BlockTemplate newBlock)
    {
        if (newBlock.Config.IsTerrain) return;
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
