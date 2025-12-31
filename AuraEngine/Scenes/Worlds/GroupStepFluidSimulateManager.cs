using AuraEngine.Framework;
using AuraEngine.Framework.Render;
using Microsoft.Xna.Framework.Graphics;
using OpenTK.Graphics.OpenGL4;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Security;

namespace AuraEngine.Scenes.Worlds;

public class GroupStepFluidSimulateManager : GroupRenderStepManager
{
    public const int TILE_COUNT = 8;
    public interface IWaterSmallGroup
    {
        vec2i BlockWorldCoord { get; }
        float Gravity { get; set; }
        bool Disposed { get; }

        [MemberNotNullWhen(true, nameof(WaterParticle))]
        bool HasFluid { get; }
        Texture2D? WaterParticle { get; }

        void Dispose();
        void HeartBeat();
        void Interact(vec2 worldPos, float intensity, float radius);
    }
    private class WaterSmallGroup : IDisposable, IWaterSmallGroup
    {
        public float SurviveTime { get; set; }
        private Texture2D? _particleFront, _particleBack;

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
        private readonly vec2i _blockWorldCoord;

        private readonly bool _hasFluid = false;

        [MemberNotNullWhen(true, nameof(_particleFront), nameof(_particleBack))]
        public bool HasFluid => this._hasFluid;
        public vec2i BlockWorldCoord => this._blockWorldCoord;

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        private readonly struct WaterData
        {
            public int IsFluid { get; init; }
            public float ErodeProportion { get; init; }
        }

        public WaterSmallGroup(IWorldSceneData sceneData, vec2i topLeftWorldCoord, IDType[,] extendSrc)
        {
            if (extendSrc.GetLength(0) != TILE_COUNT + 2 || extendSrc.GetLength(1) != TILE_COUNT + 2)
                throw new ArgumentException(
                    $"extend tile size must be {TILE_COUNT + 2}x{TILE_COUNT + 2}.", nameof(extendSrc));

            var idt = sceneData.SyncInteractManager.IdTable;
            vec2i waterSizeInAtlas = sceneData.SurfaceManager.BlockAtlas.BlockTextureSize;
            this._blockWorldCoord = topLeftWorldCoord;
            var device = GameStates.Global.Device;
            vec2i tileLength = TILE_COUNT * waterSizeInAtlas;
            this._tileLength = tileLength;
            this.TexelSize = vec2.One * 0.5f / waterSizeInAtlas;
            var init = _initializer.Value;
            WaterData[] fluidData = new WaterData[(TILE_COUNT + 2) * (TILE_COUNT + 2)];
            for (int i = 0; i < fluidData.Length; i++)
            {
                var template = idt.GetBlock(extendSrc[i % (TILE_COUNT + 2), i / (TILE_COUNT + 2)]);
                var config = template.Config;
                var renderConfig = template.RenderConfig;
                fluidData[i] = new()
                {
                    IsFluid = config.IsFluid ? 1 : 0,
                    ErodeProportion = renderConfig.FluidErodableProportion
                };
                this._hasFluid |= config.IsFluid;
            }
            if (!this._hasFluid)
            {
                return;
            }
            this._particleFront = new(device, tileLength.X, tileLength.Y, false, SurfaceFormat.Vector4);
            this._particleBack = new(device, tileLength.X, tileLength.Y, false, SurfaceFormat.Vector4);
            ShaderStorageBuffer<WaterData> waterMask = new((TILE_COUNT + 2) * (TILE_COUNT + 2));
            waterMask.SetData(fluidData);
            GL.MemoryBarrier(MemoryBarrierFlags.AllBarrierBits);
            init.Begin();
            init["u_coordTopLeft"].SetValue(topLeftWorldCoord);
            init["u_tileCount"].SetValue(TILE_COUNT);
            init.BindToLayout(this._particleFront, 0);
            init.BindToLayout(waterMask, 1);
            init.End(tileLength.X / init.LocalSizeX, tileLength.Y / init.LocalSizeY, 1);
            waterMask.Dispose();
        }

        private readonly vec2i _tileLength;

        public float Gravity { get; set; } = 0.981f;
        public vec2 TexelSize { get; set; }
        public Texture2D? WaterParticle => this._particleFront;

        public void HeartBeat()
        {
            this.SurviveTime = 0.0f;
        }

        private static readonly string[] _dirUniforms = [
            "u_hasRight",
            "u_hasBottom",
            "u_hasLeft",
            "u_hasTop"
        ];
        public void Simulate(float timeElapsedFr, Texture2D?[] rblt)
        {
            if (!this.HasFluid) return;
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
            simulator["u_dt"].SetValue(MathF.Min(timeElapsedFr * 4.0f, 2.5f) * 0.003f);
            simulator["u_gravity"].SetValue(this.Gravity);
            simulator["u_dx"].SetValue(MathF.Min(this.TexelSize.X, this.TexelSize.Y));
            simulator["u_worldHeight"].SetValue(WORLD_HEIGHT);
            simulator.End(this._tileLength.X / simulator.LocalSizeX, this._tileLength.Y / simulator.LocalSizeY, 1);
        }

        public void Swap()
        {
            (this._particleFront, this._particleBack) = (this._particleBack, this._particleFront);
        }

        public bool Disposed { get; private set; }

        public void Dispose()
        {
            this.Disposed = true;
            if (!this.HasFluid) return;
            this._particleFront.Dispose();
            this._particleBack.Dispose();
        }

        public void Interact(vec2 worldPos, float intensity, float radius)
        {
            if (!this.HasFluid) return;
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
            interact["u_hitStrength"].SetValue(intensity * 0.25f);
            interact["u_hitRadius"].SetValue(radius);
            interact.End(this._tileLength.X / interact.LocalSizeX, this._tileLength.Y / interact.LocalSizeY, 1);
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

    public IWaterSmallGroup? TryGetSmallGroup(vec2i topLeftWorldCoord)
    {
        vec2i tileCoord = topLeftWorldCoord / TILE_COUNT;
        if (this._availableGroups.TryGetValue(tileCoord, out var availableGroup))
            return availableGroup;
        return null;
    }

    private readonly int _availableCapacity = 64;
    private readonly Texture2D?[] _tmpRBLT = new Texture2D?[4];

    public IWaterSmallGroup FetchBlock(IWorldSceneData sceneData, vec2i topLeftWorldCoord, IDType[,] srcExtend)
    {
        vec2i tileCoord = topLeftWorldCoord / TILE_COUNT;
        if (this._availableGroups.TryGetValue(tileCoord, out var availableGroup))
            return availableGroup;
        WaterSmallGroup group = new(sceneData, topLeftWorldCoord, srcExtend);
        if (group.HasFluid)
            this._availableGroups[tileCoord] = group;
        return group;
    }

    public override void Update(IFrameEventArgs args)
    {
        base.Update(args);
        if (this._availableGroups.Count == 0) return;
        float timeThreshold = 30f * this._availableCapacity / this._availableGroups.Count;
        if (this._availableGroups.Count < this._availableCapacity) timeThreshold *= 4;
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
