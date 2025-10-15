using AuraEngine.Sandbox.Blocks;

namespace AuraEngine.Sandbox.Islands;

public class GrasslandBiome : IslandBiome
{
    private readonly BlockTemplate _block = new GrassBlock();
    public override IDType GenerateGround(IdTables tables, int u, int v)
    {
        return this._block.GetId(tables);
    }
}
public class DuneBiome : IslandBiome
{
    private readonly BlockTemplate _block = new DuneBlock();
    public override IDType GenerateGround(IdTables tables, int u, int v)
    {
        return this._block.GetId(tables);
    }
}
public class LakeBiome : IslandBiome
{
    private readonly BlockTemplate _block = new LakeBlock();
    public override IDType GenerateGround(IdTables tables, int u, int v)
    {
        return this._block.GetId(tables);
    }
}