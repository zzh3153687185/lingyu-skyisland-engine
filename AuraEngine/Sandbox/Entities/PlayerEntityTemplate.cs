using AuraEngine.Framework;
using AuraEngine.Sandbox.Slots;
using System;
using System.Collections.Generic;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace AuraEngine.Sandbox.Entities;

public abstract class InitiativeEntityTemplate : EntityTemplate
{
    public override void Behave(IWorldEntity self, World world)
    { 
        var data = self.Data as InitiativeEntityData
            ?? throw new InvalidImplementationException("InitiativeEntity template updated an entity which is not InitiativeEntity instance.");
        data.EffectCollection.TickUpdate(self);
    }
}

public class PlayerEntityTemplate : InitiativeEntityTemplate
{
    private class PlayerEntityData : InitiativeEntityData, IPlayerEntityData
    {
        public int ContainerId { get; set; } 
        
        public PlayerEntityData(World world)
        {
            ContainerId = world.GeneratingBuffers.Container.Create<PlayerBackpack>(); 
        }
    }

    object _dataLock;

    public override EntityData CreateEntityData(World world)
    {
        world.WorldTable.Register(this);
        return new PlayerEntityData(world);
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

    public class PlayerBackpack : ItemContainer
    {
        public const int ITEM_SLOTS = 40;
        public const int EQUIP_SLOTS = 4;

        private EquipmentSlotReader _equipReader;

        public PlayerBackpack() : base(ITEM_SLOTS + EQUIP_SLOTS)
        {
            for(int i = 0; i < this.Slots.Length; i++)
            {
                this.Slots[i] = new SolidItemSlot(i < ITEM_SLOTS ? 0 : 1, i, 256);
            }
            _equipReader = new(this);
        }
    } 
}
