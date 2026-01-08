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
using System.Drawing;

namespace AuraEngine.Scenes.Worlds;

[RenderGroupStep(
    Layer = GroupRenderStepLayer.Preprocess,
    MaximumBlockCapacity = int.MaxValue,
    ManagerType = typeof(GroupStepLightMapGenerateManager),
    Priority = 0f,
    MaxConcurrentGroupCount = 100
    )]
public class GroupStepLightMapGenerate : IRenderGroupStep
{
    private const int FAR_PLANE_LOC = 32768;
    private const int BLOCK_COUNT_MAXIMUM = BlockChunk.GROUP_SIZE * BlockChunk.GROUP_SIZE;
    private class LightGroup
    {  
        public void ApplyAndDraw(Matrix world, Matrix view, WorldScene.IBlockAtlasSurface atlasSurf, WorldScene.IWorldSurface worldSurf, SamplerState state)
        { 
        }

        public void Dispose()
        { 
        }

        internal void Update()
        { 
        }
    } 

    private LightGroup? Generate(IWorldSceneData data, IReadonlyBlockChunk chk, recti drawAreaLocal)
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
         
        int[] indices = new int[len * 6];
        int idxV = 0, idxI = 0;
        int dx = s * BlockChunk.CHUNK_SIZE, dy = t * BlockChunk.CHUNK_SIZE;
        for (int x = drawAreaLocal.Left; x <= drawAreaLocal.Right; x++)
        {
            for (int y = drawAreaLocal.Top; y <= drawAreaLocal.Bottom; y++)
            {
                //IDType blkId = chk[x & (BlockChunk.CHUNK_SIZE - 1), y & (BlockChunk.CHUNK_SIZE - 1)].Overlay;
                //if (blkId == VoidOverlay.ID) continue;
                //var blk = idt.GetBlock(blkId); 
                //int blkTexId = atlas.TryGetIndex(blkId);
                //if (blkTexId == 0) blkTexId = atlas.Insert(blkId);
                //rect blkTexUV = surf.Read(blkTexId);
                //var config = blk.RenderConfig;
                //vec3 offset = vec3.Zero;
                //if(config.WorldOffsetRange > 0.0f)
                //{
                //    vec2i loc = new(x + dx, y + dy);
                //    offset = new vec3(config.GetOffset(loc), 0.0f);
                //}
                //float shadowOffset = config.ShadowOffset;

                //int z = -y;
                //idxV += 4;
                //idxI += 6;
            }
        }
        if(_glResources != null)
        {
            _glResources.Update();
            return _glResources;
        }
        LightGroup ans = new( );
        return ans;
    }

    private LightGroup? _glResources = null!; 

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
        GroupWorldArea = _drawAreaLocal + chunk.ChunkCoord * BlockChunk.CHUNK_SIZE;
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
            return;
        }
        if (this._data is null || this._chunk is null) return;
        this._glResources = this.Generate(this._data, this._chunk, this._drawAreaLocal);
    } 

    private bool _dirty = false;

    public void BlockChange(vec2i loc, BlockTemplate newBlock)
    {
        if (newBlock.Config.IsTerrain) return;
        _dirty = true;
    }

    public void AcceptMomentum(MomentumDistribution momentum)
    { 
        return;
    }

    private static BlendState _blend = new()
    {
        ColorSourceBlend = Blend.One,
        AlphaSourceBlend = Blend.One,
        ColorDestinationBlend = Blend.InverseSourceAlpha,
        AlphaDestinationBlend = Blend.InverseSourceAlpha,
        ColorBlendFunction = BlendFunction.Max
    }; 

    private static LightmapShader? _lightmapShader;

    public void DrawEntity(ReadOnlySpan<IWorldEntity> entities)
    {
        if (this._data is null) return;
        _lightmapShader ??= new LightmapShader();
        var device = GameStates.Global.Device;
        device.BlendState = _blend;
        var worldSurf = this._data.SurfaceManager.World;
        var size = worldSurf.Size;

        _lightmapShader.World = Matrix.Identity;
        _lightmapShader.View = worldSurf.ViewTransform;
        _lightmapShader.Projection = Matrix.CreateOrthographicOffCenter(
            0, size.Width,     // left, right
            size.Height, 0,    // bottom, top 
            0, FAR_PLANE_LOC     // near, far
        );

        foreach (var obj in entities)
        {
            if (obj.Data is not IInventoryEntityData dat) continue;
            var hand = dat.HandSlotItemId;
            var item = this._data.SyncInteractManager.IdTable.GetItem(hand);
            if (!item.ItemConfig.IsLightSource)
            {
                continue;
            }
            var loc = dat.Location;
            float range = 4.5f;
            rect area = new(loc - range * vec2.One, range * 2 * vec2.One);
            _lightmapShader.IntensityIn = 0.52f;
            _lightmapShader.IntensityOut = 0.0f;
            _lightmapShader.LightColor = new vec3(1.0f, 1.0f, 1.0f);
            _lightmapShader.ApplyParameters();
            _lightmapShader.ApplyEffect();
            device.DrawUserIndexedPrimitives<Vp2t>(
                PrimitiveType.TriangleList,
                [
                    new(area[0], vec2.Zero),
                    new(area[1], vec2.UnitX),
                    new(area[2], vec2.One),
                    new(area[3], vec2.UnitY)
                ],
                0, 4,
                [0, 1, 2, 0, 2, 3],
                0, 2
            );
        }
    }
}
