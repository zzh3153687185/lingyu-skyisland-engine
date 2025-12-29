using AuraEngine.Utilities;

namespace AuraEngine.Sandbox.Slots;

public class EquipmentItemSlot(IdTables idt, int port, int id, EquipmentType type) : ItemSlot<object>(port, id), IEquipmentSlot
{
    IdTables _idt = idt;

    public EquipmentType EquipmentType { get; private init; } = type;

    public event SlotEventHandler<ISlotEventArgs>? EquipmentChanged;
    private record class SlotEventArgs(ItemRegistery OldRegistery, ItemRegistery NewRegistery) : ISlotEventArgs;

    public override bool CanMerge(ItemRegistery item)
    {
        return false;
    }

    public override ItemRegistery Fetch(long count)
    {
        if (count == 0) return ItemRegistery.None;
        var ret = this.Stored;
        this.Stored = ItemRegistery.None;
        return ret;
    }

    public override ItemRegistery TryInsert(ItemRegistery item)
    {
        if (this.Stored != ItemRegistery.None) return item;
        ItemTemplate? template = _idt.TryGetItem(item.ItemId);
        if (template is null || !this.EquipmentType.QExistFlag32(template.ItemConfig.EquipmentType)) return item;
        EquipmentChanged?.Invoke(this, new SlotEventArgs(this.Stored, item));
        this.Stored = item;
        return ItemRegistery.None;
    }

    public override ItemRegistery TrySwap(ItemRegistery item)
    {
        ItemTemplate? template = _idt.TryGetItem(item.ItemId);
        if (template is null || !this.EquipmentType.QExistFlag32(template.ItemConfig.EquipmentType)) return item;
        EquipmentChanged?.Invoke(this, new SlotEventArgs(this.Stored, item));
        ItemRegistery ret = this.Stored;
        this.Stored = item;
        return ret;
    }
}
