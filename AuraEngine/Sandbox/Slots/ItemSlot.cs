using System;
using System.Runtime.Serialization;

namespace AuraEngine.Sandbox.Slots;

public abstract class ItemSlot<TSlotData>(int port, int id) : IItemSlot where TSlotData : class, new()
{
    /// <summary>
    /// The index in the array of its container.
    /// </summary>
    public int Id { get; } = id;

    public int Port { get; } = port;

    public ItemRegistery Stored { get; set; }
    private TSlotData _slotData = new();
    public TSlotData SlotData { 
        get => _slotData;  
    }
    object IItemSlot.SlotData { get => SlotData; set => _slotData = (TSlotData)value; }

    public abstract bool CanMerge(ItemRegistery item);

    public abstract ItemRegistery TryInsert(ItemRegistery item);

    public abstract ItemRegistery TrySwap(ItemRegistery item);

    public abstract ItemRegistery Fetch(long count);
}
