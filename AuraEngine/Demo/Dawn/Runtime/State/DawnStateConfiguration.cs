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

    internal static Dictionary<string, DawnResourceNodeState> ResourceBaseline(DawnCatalog catalog)
    {
        var result = new Dictionary<string, DawnResourceNodeState>(StringComparer.Ordinal);
        foreach (var row in Rows(catalog, "resource_nodes.csv"))
        {
            var node = new DawnResourceNodeState
            {
                Id = row["id"], ItemId = row["item_id"], RegionId = row["region_id"],
                X = Number(row["x"]), Y = Number(row["y"]), MaxAmount = Integer(row["max_amount"]),
                Remaining = Integer(row["max_amount"]), YieldPerGather = checked((int)Integer(row["yield_per_gather"])),
                RespawnDelaySeconds = Number(row["respawn_delay_seconds"])
            };
            result.Add(node.Id, node);
        }
        var wood = result["dawn.resource.wood.01"];
        foreach (var tree in DawnTrees.Placements.Values)
        {
            result.Add(tree.Id, new DawnResourceNodeState
            {
                Id = tree.Id, ItemId = wood.ItemId, RegionId = DawnMapAnchors.RegionAt(tree.X, tree.Y),
                X = tree.X, Y = tree.Y, MaxAmount = wood.MaxAmount, Remaining = wood.MaxAmount,
                YieldPerGather = wood.YieldPerGather, RespawnDelaySeconds = wood.RespawnDelaySeconds
            });
        }
        return result;
    }

    internal static void UpgradeTreeResources(DawnPlaythroughState state, DawnCatalog catalog)
    {
        if (state.SaveVersion != 1 || state.ResourceNodes is null) return;
        var baseline = ResourceBaseline(catalog);
        foreach (var id in DawnTrees.Placements.Keys)
        {
            if (!state.ResourceNodes.TryAdd(id, baseline[id]))
                throw new InvalidDataException("Legacy resource snapshot contains a tree from a newer save version.");
        }
        state.SaveVersion = DawnPlaythroughState.CurrentSaveVersion;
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
