using System;
using System.Collections.Generic;
using System.Text;

namespace AuraEngine.Sandbox;

public class SolidItemContainer : ItemContainer
{ 
    public SolidItemContainer(World world, string name, int slotCount, long slotCapacity) : base(world, name, slotCount)
    {
        for (int i = 0; i < slotCount; i++)
        {
            Slots[i] = new SolidItemSlot(0, i, slotCapacity);
        }
    }
}
