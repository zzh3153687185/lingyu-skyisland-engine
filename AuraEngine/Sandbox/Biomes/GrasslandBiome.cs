using AuraEngine.Sandbox.Blocks;

namespace AuraEngine.Sandbox.Biomes;

public class GrasslandBiome : IslandBiome
{
    private readonly BlockTemplate _block = new GrassBlock();

    public override CellData GenerateTerrain(IdTables tables, int u, int v)
    {
        return new()
        {
            Terrain = this._block.GetId(tables)
        }; 
    }
}
