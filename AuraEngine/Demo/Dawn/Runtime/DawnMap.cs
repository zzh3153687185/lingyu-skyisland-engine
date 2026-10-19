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

    public static bool IsGround(double x, double y)
        => Ellipse(x,y,0,0,35,25) || Ellipse(x,y,67,0,12,10) || Ellipse(x,y,150,0,16,12);

    public static string Region(double x, double y)
        => DawnMapAnchors.RegionAt(x,y);

    public static string Area(double x) => x > 120 ? "xuanhuang.main" : x > 48 ? "dawn.ridge" : "dawn.main";
    public static bool CopperDeposit(int x, int y) => (x >= 11 && x <= 14 && y >= -5 && y <= -2) || (y >= 11 && y <= 18 && x >= -7 && x <= 12);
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
        public IDType TemplateId { get; set; }
        public SeedType Seed { get; set; }
        public IReadOnlyList<IslandBiome> Biomes => Array.Empty<IslandBiome>();
    }
    public override IIslandData CreateIslandData(World world, SeedType rng)
        => new DawnIslandData { Seed = rng, TemplateId = GetId(world.WorldTables) };
    public override CellData[] Generate(IdTables tables, IIslandData data, int s, int t)
    {
        var map = new CellData[BlockChunk.CHUNK_SIZE * BlockChunk.CHUNK_SIZE];
        IDType grass = new GrassBlock().GetId(tables);
        for (int dy=0; dy<BlockChunk.CHUNK_SIZE; dy++)
            for (int dx=0; dx<BlockChunk.CHUNK_SIZE; dx++)
            {
                int x = s*BlockChunk.CHUNK_SIZE+dx, y = t*BlockChunk.CHUNK_SIZE+dy;
                map[dx | (dy<<BlockChunk.CHUNK_SIZE_BIT)] = DawnMap.IsGround(x+.5,y+.5)
                    ? new CellData { Terrain=grass, Overlay=VoidOverlay.ID } : CellData.Void;
            }
        return map;
    }
}
