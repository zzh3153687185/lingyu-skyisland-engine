using AuraEngine.Demo.Dawn.Simulation;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime.State;

internal static class DawnStateConfiguration
{
    internal static IEnumerable<Dictionary<string, string>> Rows(DawnCatalog catalog, string filename)
    {
        if (catalog.SourceDirectory is null) throw new InvalidDataException("Dawn state requires a CSV-backed catalog source directory.");
        return DawnCatalog.ReadTable(Path.Combine(catalog.SourceDirectory, filename));
    }
    internal static double Number(string value) => double.Parse(value, CultureInfo.InvariantCulture);
    internal static long Integer(string value) => long.Parse(value, CultureInfo.InvariantCulture);
    internal static bool Boolean(string value) => bool.Parse(value);

    internal static Dictionary<string, DawnResourceNodeState> ResourceBaseline(DawnCatalog catalog, bool westTerraces)
    {
        var result = new Dictionary<string, DawnResourceNodeState>(StringComparer.Ordinal);
        foreach (var row in Rows(catalog, "resource_nodes.csv"))
        {
            if (row["map_edition"] == "west_terraces" && !westTerraces) continue;
            if (row["map_edition"] is not ("base" or "west_terraces"))
                throw new InvalidDataException("Unknown resource map edition: " + row["map_edition"]);
            var node = new DawnResourceNodeState
            {
                Id = row["id"], ItemId = row["item_id"], RegionId = row["region_id"],
                X = Number(row["x"]), Y = Number(row["y"]), MaxAmount = Integer(row["max_amount"]),
                Remaining = Integer(row["max_amount"]), YieldPerGather = checked((int)Integer(row["yield_per_gather"])),
                RespawnDelaySeconds = Number(row["respawn_delay_seconds"])
            };
            result.Add(node.Id, node);
        }
        return result;
    }

    internal static Dictionary<string, double> EnemyMaxHP(DawnCatalog catalog) => Rows(catalog, "enemies.csv").ToDictionary(r => r["id"], r => Number(r["hp"]), StringComparer.Ordinal);

    internal static Dictionary<string, DawnEnemyState> EnemyBaseline(DawnCatalog catalog)
    {
        var hp = EnemyMaxHP(catalog);
        var result = new Dictionary<string, DawnEnemyState>(StringComparer.Ordinal);
        var points = new[] { (-3.0, 13.0), (3.0, 16.0), (10.0, 15.0) };
        for (int i = 0; i < points.Length; i++)
        {
            string id = "dawn.enemy.mossling." + (i + 1).ToString("00", CultureInfo.InvariantCulture);
            result.Add(id, new() { Id = id, TypeId = "dawn.enemy.mossling", RegionId = "dawn.orefield", X = points[i].Item1, Y = points[i].Item2, SpawnX = points[i].Item1, SpawnY = points[i].Item2, HP = hp["dawn.enemy.mossling"] });
        }
        result.Add("dawn.enemy.guardian", new() { Id = "dawn.enemy.guardian", TypeId = "dawn.enemy.guardian", RegionId = "dawn.ridge", X = 67, Y = 0, SpawnX = 67, SpawnY = 0, HP = hp["dawn.enemy.guardian"] });
        return result;
    }
}
