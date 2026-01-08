using AuraEngine.Sandbox.Blocks;
using AuraEngine.Utilities;
using System;

namespace AuraEngine.Sandbox.Biomes;

public class LakeBiome : IslandBiome
{
    public LakeBiome()
    {
        this.GeneratePreference = BiomeGeneratePreference.Inland;
    }

    private readonly BlockTemplate _sand = new SandBlock();
    private readonly BlockTemplate _grass = new GrassBlock();
    private readonly BlockTemplate _water = new LakeBlock(); 
    private readonly BlockTemplate _grass0 = new GrassOverlayA();
    private readonly BlockTemplate _grass1 = new GrassOverlayB();
    private readonly BlockTemplate _gravel1 = new GravelOverlayA();
    private readonly BlockTemplate _gravel2 = new GravelOverlayB();
    private readonly BlockTemplate _oakTree = new OakTreeOverlay();

    private IDType[] _flowers = [];

    public override void Prepare(IdTables tables, ReadOnlySpan<CellData> map)
    {
        this._flowers = [
            new BasicFlowerRed().GetId(tables),
            new BasicFlowerBlue().GetId(tables),
            new BasicFlowerPink().GetId(tables),
            new BasicFlowerYellow().GetId(tables)
        ];
    }

    public override CellData GenerateTerrain(IdTables tables, vec2i distortedUV, vec2i worldUV)
    {
        float dx = distortedUV.X - this.IslandLocalUV.X;
        float dy = distortedUV.Y - this.IslandLocalUV.Y;
        float len = dx * dx + dy * dy;
        IDType terrain, overlay = VoidOverlay.ID;
        if (len < this._radius * this._radius)
            terrain = this._water.GetId(tables);
        else if (len > (this._radius + 3) * (this._radius + 3))
        {
            terrain = this._grass.GetId(tables);

            SeedType seed = this.Seed ^ (SeedType)distortedUV.X * 131 ^ (SeedType)distortedUV.Y * 1521;

            float intensity =
                TerrainUtil.PerlinNoise2D(distortedUV * 0.03f) * 0.66f +
                TerrainUtil.PerlinNoise2D(distortedUV * 0.06f + new vec2(12.67f, -9.23f)) * 0.34f;
            float flowerIntensity =
                TerrainUtil.PerlinNoise2D(distortedUV * 0.1f + new vec2(-7.89f, 4.56f)) * 0.65f +
                TerrainUtil.PerlinNoise2D(distortedUV * 0.2f + new vec2(3.21f, 8.34f)) * 0.35f;
             
            float g = GetRandom(seed ^ 0x7654321ABCDEF098UL, 0.0f, 1.0f);

            if (GetRandom(seed ^ 0xABCDEF0987654321UL, 0.0f, 1.0f) > intensity * intensity)
            {
                // no overlay.
                overlay = VoidOverlay.ID;
            }
            else if (flowerIntensity > 0.667f)
            {
                // generate flower
                overlay = RandIn(seed ^ 0x2345601789FEDCBAUL, this._flowers);
            }
            else if (g <= 0.0125f)
            {
                overlay = RandIn(seed ^ 0x2345601789FEDCBAUL,
                    _gravel1.GetId(tables), _gravel2.GetId(tables)
                );
            }
            else if (g >= 0.9875f)
            {
                overlay = _oakTree.GetId(tables);
            }
            else
            {
                overlay = RandIn(seed ^ 0x12345678ABCDEF09UL,
                    this._grass0.GetId(tables),
                    this._grass1.GetId(tables)
                );
            }
        }
        else
            terrain = this._sand.GetId(tables);

        return new()
        {
            Terrain = terrain,
            Overlay = overlay
        };
    }

    private int _radius;

    public override void Initialize()
    {
        this._radius = MathUtil.GetRandom(this.Seed, 14, 24);
        base.Initialize();
    }
}