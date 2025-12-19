using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Render;
using AuraEngine.Sandbox;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenTK.Graphics.OpenGL4;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection.Metadata.Ecma335;
using static AuraEngine.AssetLoading.SharedAssets;

namespace AuraEngine.Scenes.Worlds;

public class GroupStepFluidSimulateManager : GroupRenderStepManager
{
    public const int TILE_COUNT = 4;
    public interface IWaterSmallGroup
    {
        vec2i BlockWorldCoord { get; }
        float Gravity { get; set; }
        bool Disposed { get; }
        Texture2D WaterParticle { get; }

        void Dispose();
        void Interact(vec2 worldPos, float intensity, float radius);
    }
    private class WaterSmallGroup : IDisposable, IWaterSmallGroup
    {
        public float SurviveTime { get; set; }
        private Texture2D _particleFront, _particleBack;

        private static readonly Lazy<ComputeShader> _initializer = new(() =>
        {
            return new(Shaders.MatWaterGenerate);
        });
        private static readonly Lazy<ComputeShader> _simulator = new(() =>
        {
            return new(Shaders.MatWaterSimulate);
        });
        private static readonly Lazy<ComputeShader> _interactor = new(() =>
        {
            return new(Shaders.MatWaterInteract);
        });

        private const float WORLD_HEIGHT = 0.2f;
        private vec2i _blockWorldCoord; 
        public vec2i BlockWorldCoord => this._blockWorldCoord;

        public WaterSmallGroup(int waterSizeInAtlas, vec2i topLeftWorldCoord, bool[,] isWater)
        {  
            if (isWater.GetLength(0) != TILE_COUNT || isWater.GetLength(1) != TILE_COUNT)
                throw new ArgumentException(
                    $"isWater size must be {TILE_COUNT}x{TILE_COUNT}.", nameof(isWater));
            this._blockWorldCoord = topLeftWorldCoord;
            var device = GameStates.Global.Device;
            int tileLength = TILE_COUNT * waterSizeInAtlas;
            this._tileLength = tileLength;
            this.TexelSize = 1.0f / tileLength;
            this._particleFront = new(device, tileLength, tileLength, false, SurfaceFormat.Vector4);
            this._particleBack = new(device, tileLength, tileLength, false, SurfaceFormat.Vector4);
            var init = _initializer.Value;
            int[] waterData = new int[TILE_COUNT * TILE_COUNT];
            for (int i = 0; i < waterData.Length; i++)
                waterData[i] = isWater[i % TILE_COUNT, i / TILE_COUNT] ? 1 : 0;
            ShaderStorageBuffer<int> waterMask = new(TILE_COUNT * TILE_COUNT);
            waterMask.SetData(waterData);
            GL.MemoryBarrier(MemoryBarrierFlags.AllBarrierBits);
            init.Begin();
            init["u_coordTopLeft"].SetValue(topLeftWorldCoord);
            init["u_tileCount"].SetValue(TILE_COUNT);
            init.BindToLayout(this._particleFront, 0);
            init.BindToLayout(waterMask, 1);
            init.End(tileLength / init.LocalSizeX, tileLength / init.LocalSizeY, 1);
            waterMask.Dispose();
        }

        private readonly int _tileLength;
        public float Gravity { get; set; } = 0.981f;
        public float TexelSize { get; set; }
        public Texture2D WaterParticle {
            get
            {
                this.SurviveTime = 0.0f;
                return _particleFront;
            }
        }

        private static readonly string[] _dirUniforms = [
            "u_hasRight",
            "u_hasBottom",
            "u_hasLeft",
            "u_hasTop"
        ];
        public void Simulate(float timeElapsedFr, Texture2D?[] rblt)
        {
            if (rblt.Length != 4)
                throw new ArgumentException("rblt length must be 4.", nameof(rblt));

            var simulator = _simulator.Value;
            simulator.Begin();
            simulator.BindToLayout(this._particleFront, 0, TextureAccess.ReadOnly);
            simulator.BindToLayout(this._particleBack, 1, TextureAccess.WriteOnly);

            for (int i = 2, j = 0; i < 6; i++, j++)
            {
                if (rblt[j] != null)
                    simulator.BindToLayout(rblt[j]!, i, TextureAccess.ReadOnly);
                simulator[_dirUniforms[j]].SetValue(rblt[j] != null);
            }
            simulator["u_dt"].SetValue(MathF.Min(timeElapsedFr, 1.25f) * 0.002f);
            simulator["u_gravity"].SetValue(this.Gravity);
            simulator["u_dx"].SetValue(this.TexelSize);
            simulator["u_worldHeight"].SetValue(WORLD_HEIGHT);
            simulator.End(this._tileLength / simulator.LocalSizeX, this._tileLength / simulator.LocalSizeY, 1);
        }

        public void Swap()
        {
            (this._particleFront, this._particleBack) = (this._particleBack, this._particleFront);
        }

        public bool Disposed { get; private set; }

        public void Dispose()
        {
            this.Disposed = true;
            this._particleFront.Dispose();
            this._particleBack.Dispose();
        }

        public void Interact(vec2 worldPos, float intensity, float radius)
        {
            var interact = _interactor.Value;
            interact.Begin();

            //uniform int u_tileCount;
            //uniform ivec2 u_coordTopLeft;
            //uniform vec2 u_hitPosition;
            //uniform float u_hitStrength;
            //uniform float u_hitRadius;

            interact.BindToLayout(this._particleFront, 0, TextureAccess.ReadWrite);
            interact["u_tileCount"].SetValue(TILE_COUNT);
            interact["u_coordTopLeft"].SetValue(this._blockWorldCoord);
            interact["u_hitPosition"].SetValue(worldPos);
            interact["u_hitStrength"].SetValue(intensity);
            interact["u_hitRadius"].SetValue(radius);
            interact.End(this._tileLength / interact.LocalSizeX, this._tileLength / interact.LocalSizeY, 1);
        }
    }

    private readonly List<vec2i> _toEvict = [];
    private readonly Dictionary<vec2i, WaterSmallGroup> _availableGroups = [];
    private readonly vec2i[] _dirs = [
        new vec2i(1, 0),
        new vec2i(0, 1),
        new vec2i(-1, 0),
        new vec2i(0, -1)
    ];

    private readonly int _availableCapacity = 64;
    private readonly Texture2D?[] _tmpRBLT = new Texture2D?[4];

    public IWaterSmallGroup FetchBlock(int waterSizeInAtlas, vec2i topLeftWorldCoord, bool[,] isWater)
    {
        vec2i tileCoord = topLeftWorldCoord / TILE_COUNT;
        if (this._availableGroups.TryGetValue(tileCoord, out var availableGroup))
            return availableGroup;
        WaterSmallGroup group = new(waterSizeInAtlas, topLeftWorldCoord, isWater);
        this._availableGroups[tileCoord] = group;
        return group;
    }

    public override void Update(IFrameEventArgs args)
    {
        base.Update(args);
        if (this._availableGroups.Count == 0) return;
        float timeThreshold = 30f * this._availableCapacity / this._availableGroups.Count;
        this._toEvict.Clear();
        foreach (var kvp in this._availableGroups)
        {
            kvp.Value.SurviveTime += args.TimeElapsed;
            if (kvp.Value.SurviveTime >= timeThreshold)
            {
                this._toEvict.Add(kvp.Key);
            }
        }
        foreach (var loc in this._toEvict)
        {
            this._availableGroups[loc].Dispose();
            this._availableGroups.Remove(loc);
        }
        foreach (var kvp in this._availableGroups)
        {
            // simlate all groups
            vec2i loc = kvp.Key;
            WaterSmallGroup tar = kvp.Value;
            for (int i = 0; i < 4; i++)
            {
                if (this._availableGroups.TryGetValue(loc + this._dirs[i], out var ret))
                    this._tmpRBLT[i] = ret.WaterParticle;
                else
                    this._tmpRBLT[i] = null;
            }
            tar.Simulate(args.TimeElapsed, this._tmpRBLT);
        }
        foreach (var kvp in this._availableGroups)
        {
            kvp.Value.Swap();
        }
    }
}

[RenderGroupStep(
    Layer = GroupDrawStepLayer.GroundEffect,
    MaximumBlockCapacity = 1024,
    Priority = 0f,
    ManagerType = typeof(GroupStepFluidSimulateManager)
)]
public class GroupStepFluidSimulate : IRenderGroupStep
{
    public bool Disposed { get; private set; }

    public void Dispose()
    {
        if (this.Disposed) return;
        this.Disposed = true;
    }

    Vp2t[] _vertices = new Vp2t[4];
    int[] _indices = new int[4];
    public void Draw()
    {
        if (this._worldSceneData == null || _chunk == null || _waterShader == null || _smallGroups.Count == 0) return;
        int smallGroupCount = _smallGroups.Count;
        int g = GroupStepFluidSimulateManager.TILE_COUNT;
        var atlasMng = _worldSceneData.BlockDrawer.BlockAtlasManager;
        var idt = _worldSceneData.SyncInteractManager.IdTable;
        var surfWorld = _worldSceneData.SurfaceManager.World;
        var surfAtlas = _worldSceneData.SurfaceManager.BlockAtlas;
        int vertexCountEachGroup = g * g * 4; 
        if(_vertices.Length != vertexCountEachGroup)
        {
            _vertices = new Vp2t[vertexCountEachGroup];
        }
        int indiceCountEachGroup = g * g * 6; 
        if (_indices.Length != indiceCountEachGroup)
        {
            _indices = new int[indiceCountEachGroup];
        }

        _waterShader.AtlasOffset = vec2.Zero;
        int width = surfWorld.RenderTarget!.Width, height = surfWorld.RenderTarget.Height;
        _waterShader.WorldViewProjection = surfWorld.Transform * Matrix.CreateOrthographicOffCenter(
            0, width,     // left, right
            height, 0,    // bottom, top 
            0, 1          // near, far
        );
        _waterShader.TileCount = new(g, g);
        _waterShader.TileUVSize = surfAtlas.BlockTextureSize.ToVector2() / surfAtlas.RenderTarget!.Size;
        vec2 halfTexelOffset = new vec2(0.5f, 0.5f) / surfAtlas.RenderTarget!.Size;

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
                    IDType id = _chunk[loc].Terrain;
                    BlockTemplate? blk = idt.TryGetBlock(id);
                    if (blk == null || !blk.Config.IsFluid) continue;
                    IDType atlasLoc = atlasMng.TryGetIndex(id);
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

            var device = GameStates.Global.Device;
            _waterShader.WaterInfo = smallGroup.WaterParticle;
            _waterShader.ApplyParameters();
            _waterShader.ApplyEffect();
            device.Textures[0] = surfAtlas.RenderTarget;
            _waterShader.ApplyTextures(1);

            device.DrawUserIndexedPrimitives(
                Microsoft.Xna.Framework.Graphics.PrimitiveType.TriangleList,
                _vertices,
                0,
                vertexOffset,
                _indices,
                0,
                indiceOffset / 3
            );
        }

    }

    private bool _initializedResources = false;
    private IWorldSceneData? _worldSceneData;
    private recti _drawArea;
    private BlockChunk? _chunk;

    public void Initialize(IWorldSceneData sceneData, BlockChunk chunk, vec2i groupLocalCoord)
    {
        this._worldSceneData = sceneData;
        recti drawArea = IRenderGroupStep.ToDrawArea(groupLocalCoord);
        this._drawArea = drawArea;
        this._chunk = chunk;
        this._waterShader = sceneData.ShaderManager.Create<MaterialWaterShader>();
    }

    private MaterialWaterShader? _waterShader;

    private readonly Dictionary<vec2i, GroupStepFluidSimulateManager.IWaterSmallGroup> _smallGroups = [];
     
    public void Update(IRenderGroupArgs args)
    {
        if (this._worldSceneData == null || this._chunk == null) return;
        var idt = this._worldSceneData.SyncInteractManager.IdTable;
        int g = GroupStepFluidSimulateManager.TILE_COUNT;
        object mng = this._worldSceneData!.BlockDrawer.GetStepManager<GroupStepFluidSimulate>();
        if (mng is not GroupStepFluidSimulateManager fluidMng) return;
        vec2i atlas = this._worldSceneData.SurfaceManager.BlockAtlas.BlockTextureSize;

        recti intersection = this._drawArea.GetIntersection(args.VisibleArea);
        if(intersection.Width < 0 || intersection.Height < 0) return;

        for (int x = intersection.Left / g; x <= intersection.Right / g; x++)
            for (int y = intersection.Top / g; y <= intersection.Bottom / g; y++)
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
                        vec2i loc = new vec2i(x, y) * g + new vec2i(dx, dy);
                        var blk = idt.TryGetBlock(this._chunk[loc].Terrain);
                        if (blk == null) continue;
                        this._isWater[dx, dy] = flag |= blk.Config.IsFluid;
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
}
