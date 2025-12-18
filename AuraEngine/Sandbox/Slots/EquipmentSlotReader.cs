using System;

namespace AuraEngine.Sandbox.Slots;

public class EquipmentSlotReader
{
    IEquipmentSlot[][] _slots;

    public EquipmentSlotReader(ItemContainer container)
    {
        var slots = container.Slots;
        int typeMaximum = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];
            if (slot is not IEquipmentSlot eslot) continue;
            typeMaximum = Math.Max((int)eslot.EquipmentType, typeMaximum);
        }
        _slots = new IEquipmentSlot[typeMaximum + 1][];
        int[] counts = new int[typeMaximum + 1];
        for (int i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];
            if (slot is not IEquipmentSlot eslot) continue;
            counts[(int)eslot.EquipmentType]++;
        }
        for (int i = 0; i < counts.Length; i++)
            _slots[i] = new IEquipmentSlot[counts[i]];
        for (int i = 0; i < counts.Length; i++)
            counts[i] = 0;

        for (int i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];
            if (slot is not IEquipmentSlot eslot) continue;
            int t = (int)eslot.EquipmentType;
            _slots[t][counts[t]] = eslot;
            counts[t]++;
        }
    }

    public IEquipmentSlot[] GetSlots(EquipmentSlotType type)
    {
        return _slots[(int)type];
    }
}
