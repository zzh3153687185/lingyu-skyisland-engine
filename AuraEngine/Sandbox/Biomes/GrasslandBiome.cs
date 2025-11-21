using AuraEngine.Sandbox.Blocks;

namespace AuraEngine.Sandbox.Biomes;

public class GrasslandBiome : IslandBiome
{
    private readonly BlockTemplate _block = new GrassBlock();

    public override IDType GenerateGround(IdTables tables, int u, int v)
    {
        return this._block.GetId(tables);
    }
}
