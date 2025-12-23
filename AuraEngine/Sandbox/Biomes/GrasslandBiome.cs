using AuraEngine.Sandbox.Blocks;
using AuraEngine.Utilities;
using System;

namespace AuraEngine.Sandbox.Biomes;

public class GrasslandBiome : IslandBiome
{
    private readonly BlockTemplate _block = new GrassBlock();
    private readonly BlockTemplate _grass0 = new GrassOverlayA();
    private readonly BlockTemplate _grass1 = new GrassOverlayB();

    public override CellData GenerateTerrain(IdTables tables, vec2i distortedUV, vec2i _)
    {
        SeedType seed = this.Seed ^ (SeedType)distortedUV.X * 131 ^ (SeedType)distortedUV.Y * 1521;
        float intensity = 
            TerrainUtil.PerlinNoise2D(distortedUV * 0.03f) * 0.66f +
            TerrainUtil.PerlinNoise2D(distortedUV * 0.06f + new vec2(12.67f, -9.23f)) * 0.34f;
        return new()
        {
            Terrain = this._block.GetId(tables),
            Overlay = GetRandom(seed ^ 0xABCDEF0987654321UL, 0.0f, 1.0f) < intensity * intensity ? RandIn(seed ^ 0x12345678ABCDEF09UL, 
                _grass0.GetId(tables),
                _grass1.GetId(tables)
            ) : BlockTemplate.AIR_ID
        }; 
    } 
}
