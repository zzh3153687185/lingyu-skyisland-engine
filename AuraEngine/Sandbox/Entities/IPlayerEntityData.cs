namespace AuraEngine.Sandbox.Entities;

public interface IPlayerEntityData : IInitiativeEntityData, IDigAnimator
{
    int InventoryId { get; }
    int EquipmentId { get; }
}
