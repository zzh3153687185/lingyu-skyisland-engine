using AuraEngine.Sandbox.Blocks;
using AuraEngine.Utilities;

namespace AuraEngine.Sandbox.Biomes;

public class LakeBiome : IslandBiome
{
    public LakeBiome()
    {
        this.GeneratePreference = BiomeGeneratePreference.Inland;
    }

    private readonly BlockTemplate _sand = new SandBlock();
    private readonly BlockTemplate _grass = new GrassBlock();
    private readonly BlockTemplate _water = new LakeBlock();
    
    public override CellData GenerateTerrain(IdTables tables, int u, int v)
    {
        float dx = u - IslandLocalUV.X;
        float dy = v - IslandLocalUV.Y;
        float len = dx * dx + dy * dy;
        IDType terrain;
        if (dx * dx + dy * dy < _radius * _radius)
            terrain= this._water.GetId(tables);
        else if(dx * dx + dy * dy > (_radius + 3) *(_radius + 3))
            terrain = this._grass.GetId(tables);
        else
            terrain = this._sand.GetId(tables);

        return new()
        {
            Terrain = terrain
        };
    }
    
    private int _radius;
    
    public override void Initialize()
    {
        _radius = MathUtil.GetRandom(14, 24, Seed);
        base.Initialize();
    }
}