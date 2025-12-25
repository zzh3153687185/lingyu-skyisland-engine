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

    public override CellData GenerateTerrain(IdTables tables, vec2i distortedUV, vec2i worldUV)
    {
        float dx = distortedUV.X - this.IslandLocalUV.X;
        float dy = distortedUV.Y - this.IslandLocalUV.Y;
        float len = dx * dx + dy * dy;
        IDType terrain;
        if (len < this._radius * this._radius)
            terrain = this._water.GetId(tables);
        else if (len > (this._radius + 3) * (this._radius + 3))
            terrain = this._grass.GetId(tables);
        else
            terrain = this._sand.GetId(tables);

        return new()
        {
            Terrain = terrain,
            Overlay = VoidOverlay.ID
        };
    }

    private int _radius;

    public override void Initialize()
    {
        this._radius = MathUtil.GetRandom(this.Seed, 14, 24);
        base.Initialize();
    }
}