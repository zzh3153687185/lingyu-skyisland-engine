using AuraEngine.Sandbox.Blocks;
using AuraEngine.Utilities;
using System;

namespace AuraEngine.Sandbox.Biomes;

public class GrasslandBiome : IslandBiome
{
    private readonly BlockTemplate _block = new GrassBlock();
    private readonly BlockTemplate _grass0 = new GrassOverlayA();
    private readonly BlockTemplate _grass1 = new GrassOverlayB();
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

    public override CellData GenerateTerrain(IdTables tables, vec2i distortedUV, vec2i _)
    {
        SeedType seed = this.Seed ^ (SeedType)distortedUV.X * 131 ^ (SeedType)distortedUV.Y * 1521;
        float intensity =
            TerrainUtil.PerlinNoise2D(distortedUV * 0.03f) * 0.66f +
            TerrainUtil.PerlinNoise2D(distortedUV * 0.06f + new vec2(12.67f, -9.23f)) * 0.34f;
        float flowerIntensity =
            TerrainUtil.PerlinNoise2D(distortedUV * 0.1f + new vec2(-7.89f, 4.56f)) * 0.65f +
            TerrainUtil.PerlinNoise2D(distortedUV * 0.2f + new vec2(3.21f, 8.34f)) * 0.35f;

        IDType overlay;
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
        else
        {
            // generate grass
            overlay = RandIn(seed ^ 0x12345678ABCDEF09UL,
                this._grass0.GetId(tables),
                this._grass1.GetId(tables)
            );
        }
        return new()
        {
            Terrain = this._block.GetId(tables),
            Overlay = overlay
        };
    }
}
