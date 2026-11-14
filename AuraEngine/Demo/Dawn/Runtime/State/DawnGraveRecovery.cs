using AuraEngine.Demo.Dawn.Simulation;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime.State;

/// <summary>Moves the materials that fit using the existing per-item transaction order.</summary>
public static class DawnGraveRecovery
{
    public static void Recover(DawnPlaythroughState state, IDawnInventory inventory)
    {
        var grave = state.Grave ?? throw new InvalidOperationException("No grave to recover.");
        foreach (var item in grave.Items.OrderBy(x => x.Key).ToList())
        {
            long moved = 0;
            for (long i = 0; i < item.Value; i++)
            {
                if (!inventory.TryExchange(new Dictionary<string,long>(), new Dictionary<string,long> { { item.Key, 1 } }).Success) break;
                moved++;
            }
            grave.Items[item.Key] -= moved;
            if (grave.Items[item.Key] == 0) grave.Items.Remove(item.Key);
        }
        if (grave.Items.Count == 0) state.Grave = null;
    }
}
