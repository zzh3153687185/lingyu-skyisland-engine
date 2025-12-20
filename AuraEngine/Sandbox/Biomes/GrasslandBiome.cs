using AuraEngine.Sandbox.Blocks;

namespace AuraEngine.Sandbox.Biomes;

public class GrasslandBiome : IslandBiome
{
    private readonly BlockTemplate _block = new GrassBlock();

    public override CellData GenerateTerrain(IdTables tables, vec2i _, vec2i __)
    {
        return new()
        {
            Terrain = this._block.GetId(tables)
        }; 
    }
}
