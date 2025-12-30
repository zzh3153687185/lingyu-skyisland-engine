using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Physics;
using AuraEngine.Framework.Render;
using AuraEngine.Sandbox;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection.Metadata.Ecma335;
using static AuraEngine.AssetLoading.SharedAssets;

namespace AuraEngine.Scenes.Worlds;

[RenderGroupStep(
    Layer = GroupRenderStepLayer.FluidEffect,
    MaximumBlockCapacity = MAXIMUM_BLOCK_CAPACITY,
    Priority = 0f,
    ManagerType = typeof(GroupStepFluidSimulateManager)
)]
public class GroupStepFluidSimulate : IRenderGroupStep
{
    private const int MAXIMUM_BLOCK_CAPACITY = 2048;

    public bool Disposed { get; private set; }

    public void Dispose()
    {
        if (this.Disposed) return;
        GC.SuppressFinalize(this);
        _smallGroups.Foreach(s => s.Value.Dispose());
        this.Disposed = true;
    }

    Vp2t[] _vertices = new Vp2t[4];
    Vp2[] _verticesShadow = new Vp2[4];
    int[] _indices = new int[4];
    public void Draw()
    {
        if (this._worldSceneData is null || _chunk is null || 
            _waterShader is null || _fluidShadowShader is null || 
            _smallGroups.Count == 0) 
            return;
        #region VARIABLES
        int g = GroupStepFluidSimulateManager.TILE_COUNT;
        var atlasMng = _worldSceneData.BlockDrawer.BlockAtlasManager;
        var idt = _worldSceneData.SyncInteractManager.IdTable;
        var surfWorld = _worldSceneData.SurfaceManager.World;
        var shadowMap = surfWorld.ShadowMapTarget;
        var surfAtlas = _worldSceneData.SurfaceManager.BlockAtlas;
        vec2 halfTexelOffset = new vec2(0.5f, 0.5f) / surfAtlas.RenderTarget!.Size;
        int vertexCountEachGroup = g * g * 4; 
        if(_vertices.Length != vertexCountEachGroup)
        {
            _vertices = new Vp2t[vertexCountEachGroup];
            _verticesShadow = new Vp2[vertexCountEachGroup];
        }
        int indiceCountEachGroup = g * g * 6; 
        if (_indices.Length != indiceCountEachGroup)
        {
            _indices = new int[indiceCountEachGroup];
        }
        #endregion

        #region SET UP WATER SHADER
        _waterShader.AtlasOffset = vec2.Zero;
        int width = surfWorld.RenderTarget!.Width, height = surfWorld.RenderTarget.Height;
        _waterShader.WorldViewProjection =
            Matrix.CreateTranslation(0.0f, 0.0f, GroupRenderStepLayer.FluidEffect.Depth) * 
            surfWorld.ViewTransform * 
            Matrix.CreateOrthographicOffCenter(
                0, width,     // left, right
                height, 0,    // bottom, top 
                0, 1         // near, far
            );
        _waterShader.AtlasTexel = vec2.One / surfAtlas.RenderTarget!.Size;
        _waterShader.TileCount = new(g, g);
        _waterShader.TileUVSize = surfAtlas.BlockTextureSize / surfAtlas.RenderTarget!.Size;
        _waterShader.Intensity = _intensity;
        #endregion

        #region DRAW WATER MATERIAL
        foreach (var smallGroup in _smallGroups.Values)
        {
            if (smallGroup.Disposed) continue;
            smallGroup.HeartBeat();
            int indiceOffset = 0;
            int vertexOffset = 0;
            vec2i loc0 = smallGroup.BlockWorldCoord;
            for (int dx = 0; dx < g; dx++)
                for (int dy = 0; dy < g; dy++)
                {
                    vec2i loc = loc0 + new vec2i(dx, dy);
                    IDType id = _chunk[loc - _chunk.ChunkCoord * BlockChunk.CHUNK_SIZE].Terrain;
                    BlockTemplate? blk = idt.TryGetBlock(id);
                    if (blk is null || !blk.Config.IsFluid) continue;
                    IDType atlasLoc = atlasMng.TryGetIndex(id);
                    if (atlasLoc == 0) atlasLoc = atlasMng.Insert(id);
                    if (atlasLoc == 0) continue;
                    rect uv = surfAtlas.Read(atlasLoc);
                    _vertices[vertexOffset + 0] = new(loc + vec2.Zero, uv[0] + vec2.Quadrant1 * halfTexelOffset);
                    _vertices[vertexOffset + 1] = new(loc + vec2.UnitX, uv[1] + vec2.Quadrant2 * halfTexelOffset);
                    _vertices[vertexOffset + 2] = new(loc + vec2.One, uv[2] + vec2.Quadrant3 * halfTexelOffset);
                    _vertices[vertexOffset + 3] = new(loc + vec2.UnitY, uv[3] + vec2.Quadrant4 * halfTexelOffset);
                    _indices[indiceOffset + 0] = vertexOffset;
                    _indices[indiceOffset + 1] = vertexOffset + 1;
                    _indices[indiceOffset + 2] = vertexOffset + 2;
                    _indices[indiceOffset + 3] = vertexOffset;
                    _indices[indiceOffset + 4] = vertexOffset + 2;
                    _indices[indiceOffset + 5] = vertexOffset + 3;
                    vertexOffset += 4;
                    indiceOffset += 6;
                }

            if (indiceOffset == 0) continue;

            var device = GameStates.Global.Device;
            device.BlendState = BlendState.Opaque;
            _waterShader.WaterInfo = smallGroup.WaterParticle;
            _waterShader.ApplyParameters();
            _waterShader.ApplyEffect();
            device.Textures[0] = surfAtlas.RenderTarget;
            _waterShader.ApplyTextures(1);

            device.DrawUserIndexedPrimitives(
                PrimitiveType.TriangleList,
                _vertices,
                0,
                vertexOffset,
                _indices,
                0,
                indiceOffset / 3
            );
        }
        #endregion

        if (shadowMap is null) return;

        #region SET UP FLUID SHADOW SHADER
        _fluidShadowShader.TileCount = new(g, g);
        _fluidShadowShader.Intensity = _intensity;
        _fluidShadowShader.DistortIntensity = 8.0f;
        _fluidShadowShader.ShadowMapTexel = vec2.One / shadowMap.Size;
        _fluidShadowShader.WorldViewProjection =
            Matrix.CreateTranslation(0.0f, 0.0f, GroupRenderStepLayer.FluidShadow.Depth) *
            surfWorld.ViewTransform *
            Matrix.CreateOrthographicOffCenter(
                0, width,     // left, right
                height, 0,    // bottom, top 
                0, 1         // near, far
            );
        #endregion

        #region DRAW FLUID SHADOW
        foreach (var smallGroup in _smallGroups.Values)
        {
            if (smallGroup.Disposed) continue; 
            int indiceOffset = 0;
            int vertexOffset = 0;
            vec2i loc0 = smallGroup.BlockWorldCoord;
            for (int dx = 0; dx < g; dx++)
                for (int dy = 0; dy < g; dy++)
                {
                    vec2i loc = loc0 + new vec2i(dx, dy);
                    IDType id = _chunk[loc - _chunk.ChunkCoord * BlockChunk.CHUNK_SIZE].Terrain;
                    BlockTemplate? blk = idt.TryGetBlock(id);
                    if (blk is null || !blk.Config.IsFluid) continue;
                    _verticesShadow[vertexOffset + 0] = new(loc + vec2.Zero);
                    _verticesShadow[vertexOffset + 1] = new(loc + vec2.UnitX);
                    _verticesShadow[vertexOffset + 2] = new(loc + vec2.One);
                    _verticesShadow[vertexOffset + 3] = new(loc + vec2.UnitY);
                    _indices[indiceOffset + 0] = vertexOffset;
                    _indices[indiceOffset + 1] = vertexOffset + 1;
                    _indices[indiceOffset + 2] = vertexOffset + 2;
                    _indices[indiceOffset + 3] = vertexOffset;
                    _indices[indiceOffset + 4] = vertexOffset + 2;
                    _indices[indiceOffset + 5] = vertexOffset + 3;
                    vertexOffset += 4;
                    indiceOffset += 6;
                }

            if (indiceOffset == 0) continue;

            var device = GameStates.Global.Device;
            device.BlendState = BlendState.AlphaBlend;
            _fluidShadowShader.FluidInfo = smallGroup.WaterParticle;
            _fluidShadowShader.ApplyParameters();
            _fluidShadowShader.ApplyEffect();
            device.Textures[0] = shadowMap;
            _fluidShadowShader.ApplyTextures(1);

            device.DrawUserIndexedPrimitives(
                PrimitiveType.TriangleList,
                _verticesShadow,
                0,
                vertexOffset,
                _indices,
                0,
                indiceOffset / 3
            );
        }
        #endregion
    }

    private IWorldSceneData? _worldSceneData;
    private recti _drawArea;
    private IReadonlyBlockChunk? _chunk;

    public void Initialize(IWorldSceneData sceneData, IReadonlyBlockChunk[] chunk3x3Grid, vec2i groupLocalCoord)
    {
        IReadonlyBlockChunk chunk = chunk3x3Grid[4];
        this._worldSceneData = sceneData;
        recti drawArea = IRenderGroupStep.ToDrawArea(groupLocalCoord + chunk.ChunkCoord * BlockChunk.RENDER_SPLIT_SIZE);
        this._drawArea = drawArea;
        this._chunk = chunk;
        _waterShader ??= new MaterialWaterShader();
        _fluidShadowShader ??= new FluidShadowShader();
    }

    private static MaterialWaterShader? _waterShader;
    private static FluidShadowShader? _fluidShadowShader;

    private readonly Dictionary<vec2i, GroupStepFluidSimulateManager.IWaterSmallGroup> _smallGroups = [];
    private float _intensity; 

    public void Update(IRenderGroupArgs args)
    {
        if (this._worldSceneData is null || this._chunk is null) return;
        var idt = this._worldSceneData.SyncInteractManager.IdTable;
        int g = GroupStepFluidSimulateManager.TILE_COUNT;
        object mng = this._worldSceneData!.BlockDrawer.GetStepManager<GroupStepFluidSimulate>();
        if (mng is not GroupStepFluidSimulateManager fluidMng) return;

        _intensity = SmoothStep(MAXIMUM_BLOCK_CAPACITY, MAXIMUM_BLOCK_CAPACITY * 0.25f, args.VisibleAreaF.Width * args.VisibleAreaF.Height);
        _intensity *= _intensity;
        vec2i atlas = this._worldSceneData.SurfaceManager.BlockAtlas.BlockTextureSize;
        recti intersection = this._drawArea.GetIntersection(args.VisibleArea);
        if(intersection.Width < 0 || intersection.Height < 0) return;

        for (int x = (int)MathF.Floor(intersection.Left * 1.0f / g); x <= intersection.Right / g; x++)
            for (int y = (int)MathF.Floor(intersection.Top * 1.0f / g); y <= intersection.Bottom / g; y++)
            {
                if (_smallGroups.TryGetValue(new(x, y), out var v))
                {
                    if (!v.Disposed) continue;
                    _smallGroups.Remove(new(x, y));
                }
                bool flag = false;
                for (int dx = 0; dx < g; dx++)
                    for (int dy = 0; dy < g; dy++)
                    {
                        vec2i loc = new vec2i(x, y) * g + new vec2i(dx, dy) - _chunk.ChunkCoord * BlockChunk.CHUNK_SIZE;
                        var blk = idt.TryGetBlock(this._chunk[loc].Terrain);
                        if (blk is null) continue;
                        bool cur = blk.Config.IsFluid;
                        flag |= cur;
                        this._isWater[dx, dy] = cur;
                    }
                if (!flag) continue;
                _smallGroups.Add(new(x, y), fluidMng.FetchBlock(atlas.X, new vec2i(x, y) * g, _isWater));
            }
    }
    private readonly bool[,] _isWater = new bool[GroupStepFluidSimulateManager.TILE_COUNT, GroupStepFluidSimulateManager.TILE_COUNT];
      
    public void BlockChange(vec2i loc, BlockTemplate newBlock)
    {
        if (!newBlock.Config.IsTerrain) return;
        if (!newBlock.Config.IsFluid) return;
        throw new NotImplementedException();
    }

    public void AcceptMomentum(MomentumDistribution momentum)
    {
        if (_smallGroups.Count == 0) return;
        vec3 centreIntensity = momentum.EstimateSample(
            new rect(momentum.Centre - vec2.One * 0.5f, vec2.One)
        );
        int g = GroupStepFluidSimulateManager.TILE_COUNT; 
        vec2i smallGroupId = (vec2i)(momentum.Centre / new vec2(g, g));
        for(int i = -1; i <= 1; i++)
        {
            for(int j = -1; j <= 1; j++)
            {
                vec2i p = smallGroupId + new vec2i(i, j);
                this._smallGroups.TryGetValue(p, out var water);
                if (water is null) continue;
                water.Interact(momentum.Centre, centreIntensity.Length(), momentum.Range);
            }
        }
    }
}
