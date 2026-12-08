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
    // Exclusive bounds shared by the survey, rim and ground renderer for all map editions.
    internal const int WestLimit = -74;
    internal const int EastLimit = 166;
    internal const int NorthLimit = -25;
    internal const int SouthLimit = 68;

    // Two overlapping shelves open a second route west of the old quarry. Their
    // east edge stays on the home island, across open sky from the flight route.
    internal static bool OnWestTerraces(double x, double y)
        => Ellipse(x,y,-36,15,37,16) || Ellipse(x,y,-31,41,31,26) || Ellipse(x,y,-4,44,24,16);
    internal static bool OnQuarryBench(double x, double y) => Ellipse(x,y,-7,24,31,18);

    internal static bool HasSouthQuarry => DawnModule.Pending?.SouthQuarry ?? true;
    internal static bool HasWestTerraces => DawnModule.Pending?.WestTerraces ?? true;
    public static bool IsGround(double x,double y) => IsGround(x,y,HasSouthQuarry,HasWestTerraces);
    internal static bool IsGround(double x, double y,bool southQuarry,bool westTerraces=false)
        => Ellipse(x,y,0,0,35,25) || (southQuarry && OnQuarryBench(x,y)) || (westTerraces && OnWestTerraces(x,y)) || Ellipse(x,y,67,0,12,10) || Ellipse(x,y,150,0,16,12);

    public static string Region(double x, double y)
        => DawnMapAnchors.RegionAt(x,y);

    public static string Area(double x) => x > 120 ? "xuanhuang.main" : x > 48 ? "dawn.ridge" : "dawn.main";
    // Positive inside the ore bed. Use one field for placement, the survey map and ground tint.
    internal static double CopperDepth(double x, double y,bool southQuarry,bool westTerraces=false)
    {
        static double Seam(double x, double y, double cx, double cy, double rx, double ry)
        {
            double dx=(x-cx)/rx, dy=(y-cy)/ry;
            return (1-Math.Sqrt(dx*dx+dy*dy))*Math.Min(rx,ry);
        }
        double spring=Math.Min(Math.Min(x-11,15-x),Math.Min(y+5,-1-y));
        double originalSouth=Math.Min(Math.Min(x+7,13-x),Math.Min(y-11,19-y));
        if (!southQuarry) return Math.Max(spring,originalSouth);
        double bench = Math.Max(Math.Max(spring,originalSouth),
            Math.Max(Seam(x,y,1,21,12,7),Seam(x,y,-12,27,10,5)));
        if (!westTerraces || x > -10 || y < 29) return bench;
        // A broad strike veers south-west. A narrow foot cut and a distal
        // pocket can be worked independently; the space between is buildable.
        double strikeY = y + (x + 36) * .27;
        return Math.Max(bench, Math.Max(Seam(x,strikeY,-36,42,19,6),
            Math.Max(Seam(x,y,-48,49,9,5),Seam(x,y,-24,55,8,4))));
    }
    public static bool CopperDeposit(int x, int y) => CopperDepth(x+.5,y+.5,HasSouthQuarry,HasWestTerraces)>0;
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
        public bool WestTerraces { get; set; }
        public IDType TemplateId { get; set; }
        public SeedType Seed { get; set; }
        public IReadOnlyList<IslandBiome> Biomes => Array.Empty<IslandBiome>();
    }
    public override IIslandData CreateIslandData(World world, SeedType rng)
        => new DawnIslandData { SouthQuarry = DawnMap.HasSouthQuarry, WestTerraces = DawnMap.HasWestTerraces, Seed = rng, TemplateId = GetId(world.WorldTables) };
    public override CellData[] Generate(IdTables tables, IIslandData data, int s, int t)
    {
        var map = new CellData[BlockChunk.CHUNK_SIZE * BlockChunk.CHUNK_SIZE];
        IDType grass = new GrassBlock().GetId(tables);
        for (int dy=0; dy<BlockChunk.CHUNK_SIZE; dy++)
            for (int dx=0; dx<BlockChunk.CHUNK_SIZE; dx++)
            {
                int x = s*BlockChunk.CHUNK_SIZE+dx, y = t*BlockChunk.CHUNK_SIZE+dy;
                map[dx | (dy<<BlockChunk.CHUNK_SIZE_BIT)] = DawnMap.IsGround(x+.5,y+.5,((DawnIslandData)data).SouthQuarry,((DawnIslandData)data).WestTerraces)
                    ? new CellData { Terrain=grass, Overlay=VoidOverlay.ID } : CellData.Void;
            }
        return map;
    }
}
