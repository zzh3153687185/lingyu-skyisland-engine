using AuraEngine.Sandbox.Blocks;
using AuraEngine.Utilities;

namespace AuraEngine.Sandbox.Biomes;

public class DuneBiome : IslandBiome
{
    private readonly BlockTemplate _blockBase = new SandstoneBlock();
    private readonly BlockTemplate _gravel1 = new GravelOverlayA();
    private readonly BlockTemplate _gravel2 = new GravelOverlayB();
    private readonly BlockTemplate _charcoal = new CharcoalShardOverlay();

    public override CellData GenerateTerrain(IdTables tables, vec2i distortedUV, vec2i _)
    {
        SeedType seed = this.Seed ^ (SeedType)distortedUV.X * 131 ^ (SeedType)distortedUV.Y * 1521;
        float g = GetRandom(seed ^ 0x7654EF0321ABCD98UL, 0.0f, 1.0f);

        float charcoalIntensity =
            TerrainUtil.PerlinNoise2D(distortedUV * 0.112f + new vec2(-4.89f, 1.56f)) * 0.65f +
            TerrainUtil.PerlinNoise2D(distortedUV * 0.203f + new vec2(6.21f, 5.34f)) * 0.35f;

        IDType overlay = VoidOverlay.ID;
        if(charcoalIntensity > 0.68f)
        {
            float h = GetRandom(seed ^ 0x7654EF03D921ABC8UL, 0.0f, 1.0f);
            if(h < 0.7f)
            overlay = _charcoal.GetId(tables);
        }
        else if (g <= 0.15f){ 
            overlay = RandIn(seed ^ 0x289FEDC3456017BAUL,
                _gravel1.GetId(tables), _gravel2.GetId(tables)
            );
        }

        return new(){
            Terrain = this._blockBase.GetId(tables),
            Overlay = overlay
        };
    }
}
