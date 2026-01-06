namespace AuraEngine.Sandbox;

public readonly struct StaticItemRegistery
{
    public string ItemNamespaceIdentifier { get; init; }

    public long Count { get; init; }

    public ItemPropertyTag Tag { get; init; } = ItemPropertyTag.None;

    public StaticItemRegistery(IIdTables table, ItemRegistery items)
    {
        var template = table.GetItem(items.ItemId);
        this.ItemNamespaceIdentifier = template.NamespaceIdentifier;
        this.Count = items.Count;
        this.Tag = items.Tag;
    }

    public StaticItemRegistery(string namespaceIdentifier, long count, ItemPropertyTag? tag = null)
    {
        this.ItemNamespaceIdentifier = namespaceIdentifier;
        this.Count = count;
        this.Tag = tag ?? ItemPropertyTag.None;
    }

    public StaticItemRegistery(ItemTemplate item, long count, ItemPropertyTag? tag = null)
    {
        this.ItemNamespaceIdentifier = item.NamespaceIdentifier;
        this.Count = count;
        this.Tag = tag ?? ItemPropertyTag.None;
    } 
}
