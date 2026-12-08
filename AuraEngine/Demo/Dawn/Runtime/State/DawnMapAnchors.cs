using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;

namespace AuraEngine.Demo.Dawn.Runtime.State;

public sealed record DawnAnchor(string RegionId, double X, double Y);

/// <summary>Versioned coordinate data shared by checkpoints and the actual WorldScene map.</summary>
public static class DawnMapAnchors
{
    public static IReadOnlyDictionary<string, DawnAnchor> All { get; } = new ReadOnlyDictionary<string, DawnAnchor>(new Dictionary<string, DawnAnchor>(StringComparer.Ordinal)
    {
        ["cave.wake"] = new("dawn.cave", -18, -12),
        ["cave.side_door"] = new("dawn.cave", -23, -12),
        ["home.workshop"] = new("dawn.homestead", 0, 0),
        ["home.production"] = new("dawn.spring", 10, -2),
        ["home.takeoff"] = new("dawn.homestead", 27, 0),
        ["ridge.landing"] = new("dawn.ridge", 60, 0),
        ["relic.entrance"] = new("dawn.relic", 18, -18),
        ["xuanhuang.gate"] = new("xuanhuang.arrival", 150, 0),
        ["home.collector"] = new("dawn.spring", 8, -6),
        ["home.miner"] = new("dawn.spring", 12, -4),
        ["home.furnace"] = new("dawn.spring", 15, -4),
        ["home.press"] = new("dawn.spring", 18, -4),
        ["home.assembler"] = new("dawn.spring", 19, 0)
    });

    public static DawnAnchor Get(string id) => All.TryGetValue(id, out var anchor) ? anchor : throw new InvalidDataException($"Unknown Dawn map anchor: {id}");

    public static bool IsOnLand(string regionId, double x, double y)
        => IsOnLand(regionId,x,y,true,true);
    public static bool IsOnLand(string regionId, double x, double y,bool southQuarry,bool westTerraces=false)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y)) return false;
        if (regionId == "dawn.ridge") return Ellipse(x, y, 67, 0, 12, 10);
        if (regionId == "xuanhuang.arrival") return Ellipse(x, y, 150, 0, 16, 12);
        return regionId is "dawn.cave" or "dawn.cave.seal" or "dawn.homestead" or "dawn.orefield" or "dawn.spring" or "dawn.relic"
            && (Ellipse(x, y, 0, 0, 35, 25) || (southQuarry && DawnMap.OnQuarryBench(x,y)) || (westTerraces && DawnMap.OnWestTerraces(x,y)));
    }

    public static string RegionAt(double x, double y)
    {
        if (Ellipse(x, y, 150, 0, 16, 12)) return "xuanhuang.arrival";
        if (Ellipse(x, y, 67, 0, 12, 10)) return "dawn.ridge";
        if (x < -23 && y < -8) return "dawn.cave.seal";
        if ((x - 11) * (x - 11) + (y + 3) * (y + 3) < 144) return "dawn.spring";
        if (x < -13 && y < -5) return "dawn.cave";
        if (y > 8) return "dawn.orefield";
        if (x > 10 && y < -12) return "dawn.relic";
        return "dawn.homestead";
    }

    // Include the path immediately around the workshop's 5 by 4 tile footprint.
    // Terrain regions describe power supply and can overlap a narrative landmark.
    internal static bool AtWorkshop(double x, double y)
    {
        var anchor = Get("home.workshop");
        return Math.Abs(x - anchor.X) <= 4 && Math.Abs(y - anchor.Y) <= 3;
    }

    internal static string PlaceLabel(double x, double y, bool terraces)
    {
        string region = RegionAt(x, y);
        if (!terraces) return "Region_" + region;
        if (AtWorkshop(x, y)) return "Region_dawn.homestead";
        if (x < -20 && y >= 0 && DawnMap.OnWestTerraces(x, y))
            return y >= 29 ? "MapTerraceMine" : "MapWestTrail";
        return region == "dawn.homestead" ? "Title" : "Region_" + region;
    }

    private static bool Ellipse(double x, double y, double cx, double cy, double rx, double ry) => (x - cx) * (x - cx) / (rx * rx) + (y - cy) * (y - cy) / (ry * ry) <= 1;
}
