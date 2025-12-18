using AuraEngine.Sandbox.Slots;

namespace AuraEngine.Sandbox;

public readonly struct ItemConfig
{
    public ItemState State { get; init; }
    public EquipmentType EquipmentType { get; init; }
    public bool HasDeleteAction { get; init; } 
}