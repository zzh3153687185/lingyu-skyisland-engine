using AuraEngine.Framework;
using AuraEngine.Framework.Physics;
using AuraEngine.Framework.Render;
using AuraEngine.Sandbox;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace AuraEngine.Scenes.Worlds;

[RenderGroupStep(
    Layer = GroupRenderStepLayer.FluidEffect,
    MaximumBlockCapacity = MAXIMUM_BLOCK_CAPACITY,
    Priority = 0f,
    ManagerType = typeof(GroupStepFluidSimulateManager)
)]
public class GroupStepFluidSimulate : IRenderGroupStep
{
    public recti GroupWorldArea => _drawAreaGlobal;
    private const int MAXIMUM_BLOCK_CAPACITY = 2048;

    public bool Disposed { get; private set; }

    public void Dispose()
    {
        if (this.Disposed) return;
        GC.SuppressFinalize(this);
        this._smallGroups.Foreach(s => s.Value.Dispose());
        this.Disposed = true;
    }

    private Vp2t[] _vertices = new Vp2t[4];
    private Vp2[] _verticesShadow = new Vp2[4];
    private int[] _indices = new int[4];
    public void DrawBlock()
    {
        if (this._worldSceneData is null || this._chunks is null ||
            _waterShader is null || _fluidShadowShader is null ||
            this._smallGroups.Count == 0)
            return;
        #region VARIABLES
        var chk = this._chunks[4];
        vec2i hoffset = this._chunks[4].ChunkCoord * BlockChunk.CHUNK_SIZE;
        int g = GroupStepFluidSimulateManager.TILE_COUNT;
        var atlasMng = this._worldSceneData.BlockDrawer.BlockAtlasManager;
        var idt = this._worldSceneData.SyncInteractManager.IdTable;
        var surfWorld = this._worldSceneData.SurfaceManager.World;
        var shadowMap = surfWorld.ShadowMapTarget;
        var surfAtlas = this._worldSceneData.SurfaceManager.BlockAtlas;
        vec2 halfTexelOffset = new vec2(0.5f, 0.5f) / surfAtlas.RenderTarget!.Size;
        int vertexCountEachGroup = g * g * 4;
        if (this._vertices.Length != vertexCountEachGroup)
        {
            this._vertices = new Vp2t[vertexCountEachGroup];
            this._verticesShadow = new Vp2[vertexCountEachGroup];
        }
        int indiceCountEachGroup = g * g * 6;
        if (this._indices.Length != indiceCountEachGroup)
        {
            this._indices = new int[indiceCountEachGroup];
        }
        #endregion

        #region SET UP WATER SHADER
        _waterShader.AtlasOffset = vec2.Zero;
        int width = surfWorld.RenderTarget!.Width, height = surfWorld.RenderTarget.Height;
        _waterShader.WorldViewProjection =
            Matrix.CreateTranslation(hoffset.X, hoffset.Y, GroupRenderStepLayer.FluidEffect.Depth) *
            surfWorld.ViewTransform *
            Matrix.CreateOrthographicOffCenter(
                0, width,     // left, right
                height, 0,    // bottom, top 
                0, 1         // near, far
            );
        _waterShader.AtlasTexel = vec2.One / surfAtlas.RenderTarget!.Size;
        _waterShader.TileCount = new(g, g);
        _waterShader.TileUVSize = surfAtlas.BlockTextureSize / surfAtlas.RenderTarget!.Size;
        _waterShader.Intensity = this._intensity;
        #endregion

        #region DRAW WATER MATERIAL
        foreach (var smallGroup in this._smallGroups.Values)
        {
            if (smallGroup.Disposed) continue;
            if (!smallGroup.HasFluid) continue;
            smallGroup.HeartBeat();
            int indiceOffset = 0;
            int vertexOffset = 0;
            vec2i loc0 = smallGroup.BlockWorldCoord;
            for (int dx = 0; dx < g; dx++)
                for (int dy = 0; dy < g; dy++)
                {
                    vec2i loc = loc0 + new vec2i(dx, dy) - hoffset;
                    IDType id = chk[loc].Terrain;
                    BlockTemplate blk = idt.GetBlock(id);
                    if (!blk.Config.IsFluid) continue;
                    IDType atlasLoc = atlasMng.TryGetIndex(id);
                    if (atlasLoc == 0) atlasLoc = atlasMng.Insert(id);
                    if (atlasLoc == 0) continue;
                    rect uv = surfAtlas.Read(atlasLoc);
                    this._vertices[vertexOffset + 0] = new(loc + vec2.Zero, uv[0] + vec2.Quadrant1 * halfTexelOffset);
                    this._vertices[vertexOffset + 1] = new(loc + vec2.UnitX, uv[1] + vec2.Quadrant2 * halfTexelOffset);
                    this._vertices[vertexOffset + 2] = new(loc + vec2.One, uv[2] + vec2.Quadrant3 * halfTexelOffset);
                    this._vertices[vertexOffset + 3] = new(loc + vec2.UnitY, uv[3] + vec2.Quadrant4 * halfTexelOffset);
                    this._indices[indiceOffset + 0] = vertexOffset;
                    this._indices[indiceOffset + 1] = vertexOffset + 1;
                    this._indices[indiceOffset + 2] = vertexOffset + 2;
                    this._indices[indiceOffset + 3] = vertexOffset;
                    this._indices[indiceOffset + 4] = vertexOffset + 2;
                    this._indices[indiceOffset + 5] = vertexOffset + 3;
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
                this._vertices,
                0,
                vertexOffset,
                this._indices,
                0,
                indiceOffset / 3
            );
        }
        #endregion

        if (shadowMap is null) return;

        #region SET UP FLUID SHADOW SHADER
        _fluidShadowShader.TileCount = new(g, g);
        _fluidShadowShader.Intensity = this._intensity;
        _fluidShadowShader.DistortIntensity = 8.0f;
        _fluidShadowShader.ShadowMapTexel = vec2.One / shadowMap.Size;
        _fluidShadowShader.WorldViewProjection =
            Matrix.CreateTranslation(hoffset.X, hoffset.Y, GroupRenderStepLayer.FluidShadow.Depth) *
            surfWorld.ViewTransform *
            Matrix.CreateOrthographicOffCenter(
                0, width,     // left, right
                height, 0,    // bottom, top 
                0, 1         // near, far
            );
        #endregion

        #region DRAW FLUID SHADOW
        foreach (var smallGroup in this._smallGroups.Values)
        {
            if (smallGroup.Disposed) continue;
            if (!smallGroup.HasFluid) continue;
            int indiceOffset = 0;
            int vertexOffset = 0;
            vec2i loc0 = smallGroup.BlockWorldCoord;
            for (int dx = 0; dx < g; dx++)
                for (int dy = 0; dy < g; dy++)
                {
                    vec2i loc = loc0 + new vec2i(dx, dy) - hoffset; 
                    IDType id = chk[loc].Terrain;
                    BlockTemplate blk = idt.GetBlock(id);
                    if (!blk.Config.IsFluid) continue;
                    this._verticesShadow[vertexOffset + 0] = new(loc + vec2.Zero);
                    this._verticesShadow[vertexOffset + 1] = new(loc + vec2.UnitX);
                    this._verticesShadow[vertexOffset + 2] = new(loc + vec2.One);
                    this._verticesShadow[vertexOffset + 3] = new(loc + vec2.UnitY);
                    this._indices[indiceOffset + 0] = vertexOffset;
                    this._indices[indiceOffset + 1] = vertexOffset + 1;
                    this._indices[indiceOffset + 2] = vertexOffset + 2;
                    this._indices[indiceOffset + 3] = vertexOffset;
                    this._indices[indiceOffset + 4] = vertexOffset + 2;
                    this._indices[indiceOffset + 5] = vertexOffset + 3;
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
                this._verticesShadow,
                0,
                vertexOffset,
                this._indices,
                0,
                indiceOffset / 3
            );
        }
        #endregion
    }

    private IWorldSceneData? _worldSceneData;
    private recti _drawAreaGlobal;
    private IReadonlyBlockChunk[]? _chunks;

    public void Initialize(IWorldSceneData sceneData, IReadonlyBlockChunk[] chunk3x3Grid, vec2i groupLocalCoord)
    {
        this._chunks = chunk3x3Grid;
        this._worldSceneData = sceneData;
        recti drawArea = IRenderGroupStep.ToDrawArea(groupLocalCoord + this._chunks[4].ChunkCoord * BlockChunk.RENDER_SPLIT_SIZE);
        this._drawAreaGlobal = drawArea;
        _waterShader ??= MaterialWaterShader.NewVP2T();
        _fluidShadowShader ??= new FluidShadowShader();
    }

    private static MaterialWaterShader? _waterShader;
    private static FluidShadowShader? _fluidShadowShader;

    private readonly Dictionary<vec2i, GroupStepFluidSimulateManager.IWaterSmallGroup> _smallGroups = [];
    private float _intensity;

    public static float GenIntensity(rect visibleAreaF)
    {
        float i = SmoothStep(MAXIMUM_BLOCK_CAPACITY, MAXIMUM_BLOCK_CAPACITY * 0.25f, visibleAreaF.Width * visibleAreaF.Height);
        i *= i;
        return i;
    }

    public void Update(IRenderGroupArgs args)
    {
        if (this._worldSceneData is null || this._chunks is null) return;
        var idt = this._worldSceneData.SyncInteractManager.IdTable;
        int g = GroupStepFluidSimulateManager.TILE_COUNT;
        object mng = this._worldSceneData!.BlockDrawer.GetStepManager<GroupStepFluidSimulate>();
        if (mng is not GroupStepFluidSimulateManager fluidMng) return;

        this._intensity = GenIntensity(args.VisibleAreaF);
        recti intersection = this._drawAreaGlobal.GetIntersection(args.VisibleArea);
        if (intersection.Width < 0 || intersection.Height < 0) return;

        for (int x = (int)MathF.Floor(intersection.Left * 1.0f / g); x <= intersection.Right / g; x++)
            for (int y = (int)MathF.Floor(intersection.Top * 1.0f / g); y <= intersection.Bottom / g; y++)
            {
                if (this._smallGroups.TryGetValue(new(x, y), out var v))
                {
                    if (!v.Disposed) continue;
                    this._smallGroups.Remove(new(x, y));
                }
                vec2i loc0 = new vec2i(x, y) * g;
                vec2i hoffset = this._chunks[4].ChunkCoord * BlockChunk.CHUNK_SIZE;
                for (int dx = -1; dx <= g; dx++)
                    for (int dy = -1; dy <= g; dy++)
                    {
                        vec2i loc = loc0 + new vec2i(dx, dy) - hoffset;
                        int hid =
                            loc.X switch { < 0 => 0, >= BlockChunk.CHUNK_SIZE => 2, _ => 1 }
                          + loc.Y switch { < 0 => 0, >= BlockChunk.CHUNK_SIZE => 6, _ => 3 };
                        
                        IDType id = this._chunks[hid][loc.X & (BlockChunk.CHUNK_SIZE - 1), loc.Y & (BlockChunk.CHUNK_SIZE - 1)].Terrain;
                        this._srcExtend[dx + 1, dy + 1] = id;
                    }
                this._smallGroups.Add(new(x, y), fluidMng.FetchBlock(this._worldSceneData, loc0, this._srcExtend));
            }
    }
    private readonly IDType[,] _srcExtend = new IDType[
        GroupStepFluidSimulateManager.TILE_COUNT + 2,
        GroupStepFluidSimulateManager.TILE_COUNT + 2];

    public void BlockChange(vec2i loc, BlockTemplate newBlock)
    {
        if (!newBlock.Config.IsTerrain) return;
        if (!newBlock.Config.IsFluid) return;
        throw new NotImplementedException();
    }

    public void AcceptMomentum(MomentumDistribution momentum)
    {
        if (this._smallGroups.Count == 0) return;
        vec3 centreIntensity = momentum.EstimateSample(
            new rect(momentum.Centre - vec2.One * 0.5f, vec2.One)
        );
        int g = GroupStepFluidSimulateManager.TILE_COUNT;
        vec2i smallGroupId = (vec2i)(momentum.Centre / new vec2(g, g));
        for (int i = -1; i <= 1; i++)
        {
            for (int j = -1; j <= 1; j++)
            {
                vec2i p = smallGroupId + new vec2i(i, j);
                this._smallGroups.TryGetValue(p, out var water);
                if (water is null) continue;
                water.Interact(momentum.Centre, centreIntensity.Length(), momentum.Range);
            }
        }
    }

    public void DrawEntity(ReadOnlySpan<IWorldEntity> entities)
    { 
    }
}
