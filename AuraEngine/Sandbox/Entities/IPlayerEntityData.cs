namespace AuraEngine.Sandbox.Entities;

public interface IPlayerEntityData : IInitiativeEntityData
{
    int InventoryId { get; }
    int EquipmentId { get; }
}
