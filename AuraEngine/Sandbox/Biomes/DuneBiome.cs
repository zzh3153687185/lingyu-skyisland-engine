using AuraEngine.Sandbox.Blocks;

namespace AuraEngine.Sandbox.Biomes;

public class DuneBiome : IslandBiome
{
    private readonly BlockTemplate _blockBase = new SandstoneBlock();
    public override CellData GenerateTerrain(IdTables tables, vec2i distortedUV, vec2i _)
    {
        return new(){
            Terrain = this._blockBase.GetId(tables),
            Overlay = VoidOverlay.ID
        };
    }
}
