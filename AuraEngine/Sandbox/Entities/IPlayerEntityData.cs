namespace AuraEngine.Sandbox.Entities;

public interface IPlayerEntityData : IInitiativeEntityData, IInventoryEntityData, IDigAnimator
{ 
    int EquipmentId { get; }
    int MoveDirection { get; set; }
    float MoveFrame { get; set; }
    PlayerEntityTemplate.PlayerStatus Status { get; set; }

    void SetHandSlot(IContainerBuffer containerBuffer, int slotId);
}
