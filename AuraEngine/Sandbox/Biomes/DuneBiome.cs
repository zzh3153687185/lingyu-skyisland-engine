using AuraEngine.Sandbox.Blocks;

namespace AuraEngine.Sandbox.Biomes;

public class DuneBiome : IslandBiome
{
    private readonly BlockTemplate _blockBase = new SandstoneBlock();
    public override IDType GenerateGround(IdTables tables, int u, int v)
    {
        return this._blockBase.GetId(tables);
    }
}
