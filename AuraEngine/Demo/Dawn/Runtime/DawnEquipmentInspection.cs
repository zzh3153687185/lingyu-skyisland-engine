using AuraEngine.Demo.Dawn.Simulation;
using System;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime;

/// <summary>Scalar-only projection of the same inventory capture published by Inspect.</summary>
internal sealed record DawnEquipmentInspection(
    int SelectedSlot, string? HeldItemId, string? HeldInstanceId, string? FlightGliderInstanceId)
{
    // The current flight consumer reads the first inventory glider; there is no separate equipped flag.
    public string FlightGliderSelection => "first-inventory-instance";

#if DEBUG
    internal const string BuildConfiguration = "Debug";
#else
    internal const string BuildConfiguration = "Release";
#endif

    internal static DawnEquipmentInspection Project(DawnInventorySnapshot inventory, int selectedSlot)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        var held = selectedSlot >= 0 && selectedSlot < 8 && selectedSlot < inventory.Slots.Count
            ? inventory.Slots[selectedSlot] : null;
        var glider = inventory.Slots.FirstOrDefault(item => item?.ItemId == "dawn.glider");
        return new(selectedSlot, held?.ItemId, held?.InstanceId, glider?.InstanceId);
    }
}
