using AuraEngine.Framework;
using AuraEngine.Framework.Render;
using AuraEngine.Sandbox;
using Microsoft.Xna.Framework.Graphics;
using OpenTK.Graphics.OpenGL4;
using System;
using System.Collections.Generic;

namespace AuraEngine.Scenes.Worlds;

public class GroupStepFluidSimulateManager : GroupRenderStepManager
{
    public const int TILE_COUNT = 4;
    public interface IWaterSmallGroup
    {
        vec2i BlockWorldCoord { get; }
        float Gravity { get; set; } 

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
        public bool[,] IsWater;
        public vec2i BlockWorldCoord => this._blockWorldCoord;

        public WaterSmallGroup(int waterSizeInAtlas, vec2i topLeftWorldCoord, bool[,] isWater)
        {
            this.IsWater = isWater;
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
        public Texture2D WaterParticle => this._particleFront; 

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

        public void Dispose()
        { 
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
        if (_availableGroups.TryGetValue(tileCoord, out var availableGroup))
            return availableGroup;
        WaterSmallGroup group = new(waterSizeInAtlas, topLeftWorldCoord, isWater);
        _availableGroups[tileCoord] = group;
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

    public void Draw()
    {
        if (_worldSceneData == null) return;
        
    }

    IWorldSceneData? _worldSceneData;
    recti _drawArea;
    BlockChunk? _chunk;

    public void Initialize(IWorldSceneData sceneData, BlockChunk chunk, vec2i groupLocalCoord)
    { 
        _worldSceneData = sceneData;
        recti drawArea = IRenderGroupStep.ToDrawArea(groupLocalCoord);
        this._drawArea = drawArea;
        this._chunk = chunk;
    }

    public void Update(IFrameEventArgs args)
    {
        throw new NotImplementedException();
    }

    public void BlockChange(vec2i loc, BlockTemplate newBlock)
    {
        throw new NotImplementedException();
    }
}
