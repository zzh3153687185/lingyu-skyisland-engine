using AuraEngine.Demo.Dawn.Runtime.State;
using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Blocks;
using AuraEngine.Sandbox.Biomes;
using System;
using System.Collections.Generic;

namespace AuraEngine.Demo.Dawn.Runtime;

/// <summary>Versioned candidate map. Coordinates are world tiles, never screen pixels.</summary>
public static class DawnMap
{
    private static bool Ellipse(double x, double y, double cx, double cy, double rx, double ry)
        => Math.Pow((x-cx)/rx, 2) + Math.Pow((y-cy)/ry, 2) < 1;

    // The southern bench extends the production district without moving the tutorial route.
    internal const int SouthLimit = 42;
    internal static bool OnQuarryBench(double x, double y) => Ellipse(x,y,-7,24,31,18);

    internal static bool HasSouthQuarry => DawnModule.Pending?.SouthQuarry ?? true;
    public static bool IsGround(double x,double y) => IsGround(x,y,HasSouthQuarry);
    internal static bool IsGround(double x, double y,bool southQuarry)
        => Ellipse(x,y,0,0,35,25) || (southQuarry && OnQuarryBench(x,y)) || Ellipse(x,y,67,0,12,10) || Ellipse(x,y,150,0,16,12);

    public static string Region(double x, double y)
        => DawnMapAnchors.RegionAt(x,y);

    public static string Area(double x) => x > 120 ? "xuanhuang.main" : x > 48 ? "dawn.ridge" : "dawn.main";
    // Positive inside the ore bed. Use one field for placement, the survey map and ground tint.
    internal static double CopperDepth(double x, double y,bool southQuarry)
    {
        static double Seam(double x, double y, double cx, double cy, double rx, double ry)
        {
            double dx=(x-cx)/rx, dy=(y-cy)/ry;
            return (1-Math.Sqrt(dx*dx+dy*dy))*Math.Min(rx,ry);
        }
        double spring=Math.Min(Math.Min(x-11,15-x),Math.Min(y+5,-1-y));
        double originalSouth=Math.Min(Math.Min(x+7,13-x),Math.Min(y-11,19-y));
        if (!southQuarry) return Math.Max(spring,originalSouth);
        return Math.Max(Math.Max(spring,originalSouth),
            Math.Max(Seam(x,y,1,21,12,7),Seam(x,y,-12,27,10,5)));
    }
    public static bool CopperDeposit(int x, int y) => CopperDepth(x+.5,y+.5,HasSouthQuarry)>0;
    public static bool Walkable(double x, double y, bool sealOpen)
    {
        if (!IsGround(x,y)) return false;
        if (!sealOpen && x < -23 && y < -8) return false;
        // Two visible guardian arena boulders are solid, with room to circle them.
        if (Ellipse(x,y,65,-3,1.2,1.0) || Ellipse(x,y,70,3,1.2,1.0)) return false;
        return true;
    }
}

public sealed class DawnIsland() : IslandTemplate(typeof(DawnIslandData), 0)
{
    public override bool RandomlySelectable => false;
    public sealed class DawnIslandData : IIslandData
    {
        public bool SouthQuarry { get; set; }
        public IDType TemplateId { get; set; }
        public SeedType Seed { get; set; }
        public IReadOnlyList<IslandBiome> Biomes => Array.Empty<IslandBiome>();
    }
    public override IIslandData CreateIslandData(World world, SeedType rng)
        => new DawnIslandData { SouthQuarry = DawnMap.HasSouthQuarry, Seed = rng, TemplateId = GetId(world.WorldTables) };
    public override CellData[] Generate(IdTables tables, IIslandData data, int s, int t)
    {
        var map = new CellData[BlockChunk.CHUNK_SIZE * BlockChunk.CHUNK_SIZE];
        IDType grass = new GrassBlock().GetId(tables);
        for (int dy=0; dy<BlockChunk.CHUNK_SIZE; dy++)
            for (int dx=0; dx<BlockChunk.CHUNK_SIZE; dx++)
            {
                int x = s*BlockChunk.CHUNK_SIZE+dx, y = t*BlockChunk.CHUNK_SIZE+dy;
                map[dx | (dy<<BlockChunk.CHUNK_SIZE_BIT)] = DawnMap.IsGround(x+.5,y+.5,((DawnIslandData)data).SouthQuarry)
                    ? new CellData { Terrain=grass, Overlay=VoidOverlay.ID } : CellData.Void;
            }
        return map;
    }
}
