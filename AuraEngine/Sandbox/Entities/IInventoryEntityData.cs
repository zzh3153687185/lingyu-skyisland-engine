namespace AuraEngine.Sandbox.Entities;

public interface IInventoryEntityData : IEntityData
{
    IDType HandSlotItemId { get; }
    int InventoryId { get; }
}