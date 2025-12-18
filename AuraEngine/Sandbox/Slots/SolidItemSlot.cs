using System;

namespace AuraEngine.Sandbox.Slots;

public class SolidItemSlot(int port, int id, long capacity) : ItemSlot<SolidItemSlot.SolidSlotData>(port, id)
{
    public class SolidSlotData
    {
        public bool FixedType { get; set; } = false;
    }
    public bool FixedType
    {
        get => this.SlotData.FixedType; set
        {
            this.SlotData.FixedType = value;
            if (!value && this.Stored.Count == 0)
            {
                this.Stored = ItemRegistery.None;
            }
        }
    } 

    public long Capacity { get; } = capacity;

    public override bool CanMerge(ItemRegistery item)
    {
        return 
            item.ItemId == this.Stored.ItemId && 
            this.Stored.Count < Capacity &&
            item.Tag == this.Stored.Tag;
    }

    public override ItemRegistery TryInsert(ItemRegistery item)
    {
        if (this.Stored.ItemId == item.ItemId && this.Stored.Tag.Equals(item.Tag))
        {
            long moveCount = Math.Min(Capacity - this.Stored.Count, item.Count);
            if (moveCount == 0) return item;
            this.Stored = new(this.Stored.ItemId, this.Stored.Count + moveCount, this.Stored.Tag);
            return new(item.ItemId, item.Count - moveCount, item.Tag);
        }
        else if(this.Stored == ItemRegistery.None)
        {
            long moveCount = Math.Min(Capacity, item.Count);
            this.Stored = new(item.ItemId, moveCount, item.Tag);
            return new(item.ItemId, item.Count - moveCount, item.Tag);
        }
        else 
        {
            return item;
        }
    }

    public override ItemRegistery TrySwap(ItemRegistery item)
    {
        if (item.Count > this.Capacity) return item;
        ItemRegistery ret = this.Stored;
        this.Stored = item;
        return ret;
    }

    public override ItemRegistery Fetch(long count)
    {
        ItemRegistery ret;
        if (this.Stored.Count <= count)
        {
            ret = this.Stored;
            if (FixedType)
                this.Stored = new(this.Stored.ItemId, 0, this.Stored.Tag);
            else this.Stored = ItemRegistery.None;
            return ret;
        }
        ret = new(this.Stored.ItemId, count, this.Stored.Tag);
        this.Stored = new ItemRegistery(this.Stored.ItemId, this.Stored.Count - count, this.Stored.Tag);
        return ret;
    }
}
