using AuraEngine.Sandbox.Blocks;

namespace AuraEngine.Sandbox.Biomes;

public class DuneBiome : IslandBiome
{
    private readonly BlockTemplate _blockBase = new SandstoneBlock();
    public override CellData GenerateTerrain(IdTables tables, int u, int v)
    {
        return new(){
            Terrain = this._blockBase.GetId(tables)
        };
    }
}
