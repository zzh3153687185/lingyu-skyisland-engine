using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Initialize;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using OpenTK.Graphics.OpenGL4; 
using System;

namespace AuraEngine.Scenes;

[StartScene]
public class WaterBenchmarkScene : Scene<WaterBenchmarkScene.WaterSceneData>
{
    private class WaterBlock : IDisposable
    {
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

        public const int TILE_COUNT = 4;
        private const float WORLD_HEIGHT = 0.2f;
        private vec2i _blockCoord;
        public bool[,] IsWater;
        public vec2i BlockCoord => _blockCoord;

        public WaterBlock(int textureSize, vec2i topLeftCoord, bool[,] isWater)
        {
            IsWater = isWater;
            if (isWater.GetLength(0) != TILE_COUNT || isWater.GetLength(1) != TILE_COUNT)
                throw new ArgumentException(
                    $"isWater size must be {TILE_COUNT}x{TILE_COUNT}.", nameof(isWater));
            this._blockCoord = topLeftCoord;
            var device = GameStates.Global.Device;
            int tileLength = TILE_COUNT * textureSize;
            this._tileLength = tileLength;
            this.RenderResult = new RenderTarget2D(
                graphicsDevice: device,
                width: tileLength,
                height: tileLength,
                mipMap: false,
                preferredFormat: SurfaceFormat.Color,
                preferredDepthFormat: DepthFormat.None,
                preferredMultiSampleCount: 4,
                usage: RenderTargetUsage.DiscardContents
            );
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
            init["u_coordTopLeft"].SetValue(topLeftCoord);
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
        public RenderTarget2D RenderResult { get; private set; }

        private static readonly string[] _dirUniforms = [
            "u_hasRight",
            "u_hasBottom",
            "u_hasLeft",
            "u_hasTop"
        ];
        public void Simulate(float timeElapsed, Texture2D?[] rblt)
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
            simulator["u_dt"].SetValue(timeElapsed);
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
            this.RenderResult.Dispose();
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
            interact["u_coordTopLeft"].SetValue(this._blockCoord);
            interact["u_hitPosition"].SetValue(worldPos);
            interact["u_hitStrength"].SetValue(intensity);
            interact["u_hitRadius"].SetValue(radius);
            interact.End(this._tileLength / interact.LocalSizeX, this._tileLength / interact.LocalSizeY, 1);
        }
    }

    private readonly WaterBlock[,] _blocks = new WaterBlock[4, 3];

    public class WaterSceneData : SceneData<SurfaceManager, ComponentManager<WaterSceneData>>
    {
        public MaterialWaterShader WaterShader { get; private set; }

        public WaterSceneData()
        {
            this.WaterShader = this.ShaderManager.Create<MaterialWaterShader>();
        }
    }

    public WaterBenchmarkScene() : base()
    {
        LoadLightContent();
        LoadHeavyContent();
        this.Data = new WaterSceneData();

        for (int x = 0; x < this._blocks.GetLength(0); x++)
            for (int y = 0; y < this._blocks.GetLength(1); y++)
            {
                if (RandIn(1, 1, 1, 0) == 0) continue;
                bool[,] _tiles = new bool[WaterBlock.TILE_COUNT, WaterBlock.TILE_COUNT];
                for (int i = 0; i < WaterBlock.TILE_COUNT; i++)
                    for (int j = 0; j < WaterBlock.TILE_COUNT; j++)
                        _tiles[i, j] = RandIn(1, 1, 1, 1, 1, 0) == 1;
                this._blocks[x, y] = new(
                    32, new(x * WaterBlock.TILE_COUNT, y * WaterBlock.TILE_COUNT), _tiles);
            }
    }

    public override void Update(GameTime args)
    {
        base.Update(args);
        var window = GameStates.Global.Window;
        int w = window.ClientBounds.Width, h = window.ClientBounds.Height;
        vec2 u = new(15, 15 * h / w);
        vec2 mouse = MouseSystem.RawPosition / new vec2(w, h);
        mouse *= u;
        if (MouseSystem.IsLeftClick())
        {
            vec2i idx = (mouse / new vec2(WaterBlock.TILE_COUNT, WaterBlock.TILE_COUNT)).ToPoint();

            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    vec2i p = idx + new vec2i(dx, dy);
                    int ww = this._blocks.GetLength(0), hh = this._blocks.GetLength(1);
                    if (!new recti(vec2i.Zero, new vec2i(ww - 1, hh - 1)).Contains(p))
                        continue;

                    if (_blocks[p.X, p.Y] == null) continue;
                    _blocks[p.X, p.Y].Interact(mouse, 0.5f, 0.2f);
                }
        }
    }
    private RenderTarget2D? _result;
    private readonly vec2i[] _offsets = [
        new(1, 0),
        new(0, 1),
        new(-1, 0),
        new(0, -1)
    ];

    public override RenderTarget2D Draw(GameTime args)
    {
        int[] _indices = new int[6 * 4 * 4];
        for (int k = 0; k < _indices.Length / 6; k++)
        {
            int offset = k * 4;
            _indices[k * 6 + 0] = offset + 0;
            _indices[k * 6 + 1] = offset + 1;
            _indices[k * 6 + 2] = offset + 2;
            _indices[k * 6 + 3] = offset + 0;
            _indices[k * 6 + 4] = offset + 2;
            _indices[k * 6 + 5] = offset + 3;
        }
        Vp2t[] _vertices = new Vp2t[4 * 4 * 4];

        int ww = this._blocks.GetLength(0), hh = this._blocks.GetLength(1);
        if (GameStates.KeyInput.Hold(Keys.Space) ||
            GameStates.KeyInput.OnPress(Keys.Tab))
        {
            for (int x = 0; x < ww; x++)
                for (int y = 0; y < hh; y++)
                {
                    vec2i g = new vec2i(x, y);
                    Texture2D?[] rblt = new Texture2D?[4];
                    for (int k = 0; k < 4; k++)
                    {
                        vec2i p = g + this._offsets[k];
                        if (!new recti(vec2i.Zero, new vec2i(ww - 1, hh - 1)).Contains(p))
                            continue;
                        if (this._blocks[p.X, p.Y] != null)
                            rblt[k] = this._blocks[p.X, p.Y].WaterParticle;
                    }
                    this._blocks[x, y]?.Simulate(
                        MathF.Min(0.0025f, (float)args.ElapsedGameTime.TotalSeconds * 0.5f), rblt);
                }
            for (int x = 0; x < ww; x++)
                for (int y = 0; y < hh; y++)
                    this._blocks[x, y]?.Swap();
        }
        var shader = this.Data.WaterShader;
        var window = GameStates.Global.Window;
        var device = GameStates.Global.Device;
        int w = window.ClientBounds.Width, h = window.ClientBounds.Height;
        shader.WorldViewProjection = Matrix.CreateOrthographicOffCenter(
            0, 15f,
            15f * h / w, 0,
            -1, 1);
        rect area = BlockTextureUV.Default;
        area = new rect(area.TopLeft + vec2.One * 0.5f, area.Size - vec2.One);
        shader.TileCount = vec2.One * WaterBlock.TILE_COUNT;
        shader.AtlasOffset = area.TopLeft / Textures.BlockWater.Size;
        shader.TileUVSize = (area.BottomRight - area.TopLeft) / Textures.BlockWater.Size;

        this._result = RenderProduction.GetBuffer(w, h);
        this._result.UseRenderTarget();
        DrawingUtil.Clear(col.Transparent);
        Vp2t[] _template = new Vp2t[4];
        for (int x = 0; x < ww; x++)
            for (int y = 0; y < hh; y++)
            {
                if (this._blocks[x, y] == null) continue;
                var tar = this._blocks[x, y];
                shader.WaterInfo = tar.WaterParticle;
                shader.ApplyParameters();
                shader.ApplyEffect();
                device.Textures[0] = Textures.BlockWater;
                shader.ApplyTextures(1);

                _template[0] = new Vp2t(tar.BlockCoord + vec2.Zero, area[0] / Textures.BlockWater.Size);
                _template[1] = new Vp2t(tar.BlockCoord + vec2.UnitX, area[1] / Textures.BlockWater.Size);
                _template[2] = new Vp2t(tar.BlockCoord + vec2.One, area[2] / Textures.BlockWater.Size);
                _template[3] = new Vp2t(tar.BlockCoord + vec2.UnitY, area[3] / Textures.BlockWater.Size);
                for (int i = 0; i < 4; i++)
                    for (int j = 0; j < 4; j++)
                        if (tar.IsWater[i, j])
                            for (int k = 0; k < 4; k++)
                                _vertices[k + j * 4 + i * 4 * 4] = new(_template[k].Position + new Vector2(i, j), _template[k].TexCoord);
                        else
                            for (int k = 0; k < 4; k++)
                                _vertices[k + j * 4 + i * 4 * 4] = new(Vector2.Zero   , _template[k].TexCoord);

                device.DrawUserIndexedPrimitives(
                    Microsoft.Xna.Framework.Graphics.PrimitiveType.TriangleList,
                    _vertices,
                    0,
                    _vertices.Length,
                    _indices,
                    0,
                    _indices.Length / 3
                );
            }

        RenderProduction.ReleaseBuffer(this._result);
        return this._result;
    }
}
