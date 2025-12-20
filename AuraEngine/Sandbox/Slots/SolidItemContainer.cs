using System;
using System.Collections.Generic;
using System.Text;

namespace AuraEngine.Sandbox.Slots;

public class SolidItemContainer : ItemContainer
{ 
    public SolidItemContainer(int slotCount, long slotCapacity) : base(slotCount)
    {
        for (int i = 0; i < slotCount; i++)
        {
            Slots[i] = new SolidItemSlot(0, i, slotCapacity);
        }
    }
}
