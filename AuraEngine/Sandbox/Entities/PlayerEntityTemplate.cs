using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Input;
using AuraEngine.Sandbox.Slots;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox.Entities;

public class PlayerEntityTemplate : InitiativeEntityTemplate
{
    private enum PlayerStatus
    {
        Idle = 0,
        Walk = 1
    }
    private class PlayerEntityData : InitiativeEntityData, IPlayerEntityData
    {
        [JsonIgnore]
        public vec2 OldLocation { get; set; }
        [JsonIgnore]
        public int MoveDirection { get; set; }
        [JsonIgnore]
        public float MoveFrame { get; set; } = 0;
        [JsonIgnore]
        public PlayerStatus Status { get; set; } = PlayerStatus.Idle;   

        public int InventoryId { get; set; }
        public int EquipmentId { get; set; }
        public IDType HandSlotItemId { get; set; }

        public PlayerEntityData() { }

        public PlayerEntityData(World world)
        {
            this.InventoryId = world.DataBuffers.Container.Create<PlayerInventory>();
            this.EquipmentId = world.DataBuffers.Container.Create<PlayerEquipments>();
        }

        public bool DigAt(vec2i loc)
        {
            return true;
        }

        public float CalcDigIntensity()
        {
            return 1.0f;
        }

        public void SetHandSlot(IContainerBuffer containerBuffer, int slotId)
        {
            this.HandSlotItemId = containerBuffer.Access<PlayerInventory>(this.InventoryId).Slots[slotId].Stored.ItemId;
        }
    }

    public PlayerEntityTemplate()
    {
        this.EntityDataType = typeof(PlayerEntityData);
    }

    public override EntityData CreateEntityData(World world)
    {
        world.WorldTables.Register(this);
        return new PlayerEntityData(world) { EffectCollection = new() };
    }

    public override void UIUpdate(IWorldEntity self, IFrameEventArgs args)
    {
        var data = self.Data as PlayerEntityData
            ?? throw new InvalidImplementationException("Player template updated an entity which is not player instance.");

        vec2 velocity = data.Location - data.OldLocation;
        if (velocity != vec2.Zero)
        {
            int dir = velocity.DirectionDeg switch
            {
                > 45 and < 135 => 1,
                >= 135 and < 225 => 2,
                >= 225 and < 315 => 3,
                _ => 0
            };
            if (data.MoveDirection != dir)
            {
                data.MoveDirection = dir;
                data.MoveFrame = 0;
            }
            else
            {
                data.MoveFrame += args.TimeElapsed * 0.1f;
            }
            data.OldLocation = data.Location;
            data.Status = PlayerStatus.Walk;
        }
        else
        {
            data.Status = PlayerStatus.Idle;
        }

        var uiData = data.UIData;
        uiData.UITexture = Textures.EntityYunZhu[data.MoveDirection];
        if(data.Status is PlayerStatus.Idle)
        {
            uiData.UICoordSource = new RectangleF(0, 0, 32, 64);
        }
        else
        {
            uiData.UICoordSource = new RectangleF(32f * (1.0f + MathF.Floor(data.MoveFrame % 4.0f)), 0f, 32f, 64f);
        }
        uiData.UISize = new(1, 2);
        uiData.UVAnchor = new(0.5f, 1);
        uiData.ZOffset = -0.32f;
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
