using AuraEngine.Framework;
using AuraEngine.Sandbox.Slots;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Sandbox.Entities;

public class PlayerEntityTemplate : InitiativeEntityTemplate
{
    private class PlayerEntityData : InitiativeEntityData, IPlayerEntityData, IInventoryEntityData
    {
        public int InventoryId { get; set; }
        public int EquipmentId { get; set; }
        public int HandSlotId { get; set; }

        public PlayerEntityData() { }

        public PlayerEntityData(World world)
        {
            this.InventoryId = world.DataBuffers.Container.Create<PlayerInventory>();
            this.EquipmentId = world.DataBuffers.Container.Create<PlayerEquipments>();
        }

        public bool DigAt(vec2i loc)
        {
            return false;
        }

        public float CalcDigIntensity()
        {
            return 1.0f;
        }
    }

    public PlayerEntityTemplate()
    {
        this.EntityDataType = typeof(PlayerEntityData);
    }

    public override EntityData CreateEntityData(World world)
    {
        world.WorldTables.Register(this);
        return new PlayerEntityData(world) { EffectCollection = new()};
    }

    public override void UIUpdate(IWorldEntity self, IFrameEventArgs args)
    {
        var data = self.Data as PlayerEntityData
            ?? throw new InvalidImplementationException("Player template updated an entity which is not player instance.");
    }
    public override void Behave(IWorldEntity self, World world)
    {
        base.Behave(self, world);
        var data = self.Data as PlayerEntityData
            ?? throw new InvalidImplementationException("Player template updated an entity which is not player instance.");
    }

    public override void Delete(IWorldEntity worldEntity)
    {
        throw new NotImplementedException();
    }
    public class PlayerInventory : ItemContainer
    {
        public const int REAL_SLOT_COUNT = 9;
        public const int SLOT_CAPACITY = 256;

        public PlayerInventory() : base(REAL_SLOT_COUNT + 1)
        { 
            for (int i = 0; i < REAL_SLOT_COUNT; i++)
            {
                Slots[i] = new SolidItemSlot(0, i, SLOT_CAPACITY);
            }
            Slots[REAL_SLOT_COUNT] = new SolidItemSlot(1, REAL_SLOT_COUNT, SLOT_CAPACITY);
        }
    }
    public class PlayerEquipments : ItemContainer
    {
        private static readonly SortedDictionary<EquipmentType, int> _slotCounts = new()
        {
            [EquipmentType.Helmet] = 1,
            [EquipmentType.Chestplate] = 1,
            [EquipmentType.Leggings] = 1,
            [EquipmentType.Boots] = 1,
            [EquipmentType.SpatialStorage] = 2
        };

        private readonly EquipmentSlotReader? _equipReader;

        public PlayerEquipments() : base(_slotCounts.Values.Sum())
        {
            this._equipReader = new(this);
        }

        public override void BeforeInitialize(IdTables idt)
        {
            int i = 0;
            foreach (var (type, count) in _slotCounts)
            {
                for (int c = 0; c < count; c++)
                {
                    this.Slots[i] = new EquipmentItemSlot(idt, 0, count, type);
                    i++;
                }
            }
        }
    }
}
