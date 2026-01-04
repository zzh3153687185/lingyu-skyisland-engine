namespace AuraEngine.Sandbox.Entities;

public interface IPlayerEntityData : IInitiativeEntityData, IInventoryEntityData, IDigAnimator
{ 
    int EquipmentId { get; }

    void SetHandSlot(IContainerBuffer containerBuffer, int slotId);
}
