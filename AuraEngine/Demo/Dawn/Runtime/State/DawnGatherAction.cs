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
        DawnActionResult result = simulation.Inventory.TryExchange(new Dictionary<string, long>(),
            new Dictionary<string, long> { { node.ItemId, amount } });
        if (!result.Success && result.Code == "stack_limit_reached" && amount > 1)
        {
            for (int partial = amount - 1; partial >= 1; partial--)
            {
                DawnActionResult partialResult = simulation.Inventory.TryExchange(new Dictionary<string, long>(),
                    new Dictionary<string, long> { { node.ItemId, partial } });
                if (partialResult.Success)
                {
                    amount = partial;
                    result = partialResult;
                    break;
                }
            }
        }
        if (!result.Success)
        {
            if (result.Code is "inventory_full" or "stack_limit_reached") autoTarget = null;
            return (result, amount);
        }
        node.Remaining -= amount;
        simulation.RecordGather(node.ItemId, amount);
        return (result, amount);
    }
}
