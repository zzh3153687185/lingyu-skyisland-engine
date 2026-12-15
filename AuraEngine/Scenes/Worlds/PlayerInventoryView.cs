using AuraEngine.Framework;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Entities;
using AuraEngine.Sandbox.Slots;
using System;
using System.Threading.Tasks;

namespace AuraEngine.Scenes.Worlds;

public class PlayerInventoryView(IWorldEntity<IPlayerEntityData> entity) : ContainerView(PlayerEntityTemplate.PlayerInventory.REAL_SLOT_COUNT)
{
    IWorldEntity<IPlayerEntityData> _entity = entity;
    Task<PlayerEntityTemplate.PlayerInventory>? _inventory;
    public override void Initialize(ISceneData data)
    {
        base.Initialize(data);
    }

    private const float INVENTORY_ACCESS_CYCLE = 5.0f * 62.5f;
    float _inventoryAccessTimer = 0.0f;

    public override void Update(IFrameEventArgs args)
    {
        base.Update(args);
        if (this._inventory is null)
        {
            _inventoryAccessTimer -= args.TimeElapsed;
            if (_inventoryAccessTimer <= 0)
            {
                _inventoryAccessTimer += INVENTORY_ACCESS_CYCLE;
                var cbuf = this.SceneData.SyncInteractManager.ContainerBuffer;
                _inventory = cbuf.AccessAsync<PlayerEntityTemplate.PlayerInventory>(this._entity.Data.InventoryId);
            }
        }
        if (this._inventory is null || !_inventory.IsCompleted) return;
        int realSlotCount = PlayerEntityTemplate.PlayerInventory.REAL_SLOT_COUNT;
        var slots = this._inventory.Result.Slots;
        this.SetSlots(slots[..realSlotCount]);
        this.ExtraSlot = slots[realSlotCount];
        this._inventory = null;
    }

    public int GetClickedSlotIndex()
    {
        if (!MouseSystem.IsLeftClick())
            return -1;
        return this.GetHoveredSlotIndex();
    }

    public IItemSlot? ExtraSlot { get; private set; }
}
