using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Simulation;

public sealed partial class DawnSimulation
{
    /// <summary>
    /// Queries the current directed, item-compatible graph, independently of saved event flags.
    /// A correctly filtered chest may relay an item; an incompatible recipe or filter breaks it.
    /// Material provenance and actual produced amounts remain separate completion requirements.
    /// </summary>
    public bool HasConnectedChain(string deviceTypeChain)
    {
        if (string.IsNullOrWhiteSpace(deviceTypeChain)) return false;
        string[] types = deviceTypeChain.Split('>', StringSplitOptions.TrimEntries);
        if (types.Length < 2 || types.Any(t => !this._catalog.Devices.ContainsKey(t))) return false;
        bool Continue(DawnDeviceState source, int next)
        {
            if (next == types.Length) return true;
            if (source.RecipeId is null || !this._catalog.Recipes.TryGetValue(source.RecipeId, out var recipe))
            {
                if (source.TypeId != "dawn.device.chest" || source.ChestOutputFilter is null) return false;
            }
            string item = source.TypeId == "dawn.device.chest" ? source.ChestOutputFilter! : this._catalog.Recipes[source.RecipeId!].Output;
            foreach (var candidate in this.ReachableTargets(source, item, types[next]))
                if (Continue(candidate, next + 1)) return true;
            return false;
        }
        return this.State.Devices.Values.Where(d => d.TypeId == types[0]).Any(d => Continue(d, 1));
    }

    private IEnumerable<DawnDeviceState> ReachableTargets(DawnDeviceState source, string itemId, string targetType)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal) { source.Id };
        var pending = new Queue<DawnDeviceState>();
        pending.Enqueue(source);
        while (pending.Count > 0)
        {
            var current = pending.Dequeue();
            if (!this.SourceCompatible(current, itemId)) continue;
            foreach (var link in this.State.Links.Values.Where(l => l.SourceId == current.Id && l.ItemId == itemId).OrderBy(l => l.Id, StringComparer.Ordinal))
            {
                if (!this.State.Devices.TryGetValue(link.TargetId, out var target) || target.AreaId != source.AreaId || !this.TargetCompatible(target, itemId) || !seen.Add(target.Id)) continue;
                if (target.TypeId == targetType) yield return target;
                else if (target.TypeId == "dawn.device.chest" && target.ChestOutputFilter == itemId) pending.Enqueue(target);
            }
        }
    }

    internal void RefreshConnectedChainHistory()
    {
        var conditions = this._catalog.Quests.Values.SelectMany(q => q.Conditions)
            .Concat(this._catalog.Technologies.Values.SelectMany(t => t.Visibility));
        foreach (string chain in conditions.Where(c => c.EventKind == "connected_chain").Select(c => c.Target).Distinct(StringComparer.Ordinal))
            if (this.HasConnectedChain(chain)) this.State.EventCounts[EventKey("connected_chain", chain)] = 1;
    }
}
