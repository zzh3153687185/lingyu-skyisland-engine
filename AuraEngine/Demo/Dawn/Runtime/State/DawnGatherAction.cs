using AuraEngine.Demo.Dawn.Simulation;
using System;
using System.Collections.Generic;

namespace AuraEngine.Demo.Dawn.Runtime.State;

/// <summary>Shared single-gather transaction and automatic-intent handling.</summary>
internal static class DawnGatherAction
{
    internal static bool MissingTool(DawnResourceNodeState node, bool hasTool, ref string? autoTarget)
    {
        if (node.ItemId != "dawn.copper_ore" || hasTool) return false;
        autoTarget = null;
        return true;
    }

    internal static (DawnActionResult Result, int Amount) Attempt(
        DawnSimulation simulation, DawnResourceNodeState node, ref string? autoTarget)
    {
        int amount = (int)Math.Min(node.YieldPerGather, node.Remaining);
        var result = simulation.Inventory.TryExchange(new Dictionary<string,long>(),
            new Dictionary<string,long> { { node.ItemId, amount } });
        if (!result.Success)
        {
            if (result.Code == "inventory_full") autoTarget = null;
            return (result, amount);
        }
        node.Remaining -= amount;
        simulation.RecordGather(node.ItemId, amount);
        return (result, amount);
    }
}
