namespace AuraEngine.Sandbox.Slots;

public class InfinityItemSlot(int port, int id) : ItemSlot<object>(port, id)
{
    public override bool CanMerge(ItemRegistery item)
    {
        return this.Stored.ItemId == item.ItemId && this.Stored.Tag == item.Tag;
    }

    public override ItemRegistery Fetch(long count)
    {
        ItemRegistery ret;
        if (this.Stored.Count < count)
        {
            ret = this.Stored;
            this.Stored = ItemRegistery.None;
            return ret;
        }
        ret = new(this.Stored.ItemId, count, this.Stored.Tag);
        this.Stored -= count;
        return ret;
    }

    public override ItemRegistery TryInsert(ItemRegistery item)
    {
        if (!this.CanMerge(item)) return item;
        this.Stored = this.Stored + item;
        return ItemRegistery.None;
    }

    public override ItemRegistery TrySwap(ItemRegistery item)
    {
        ItemRegistery cur = this.Stored;
        this.Stored = item;
        return cur;
    }
}
