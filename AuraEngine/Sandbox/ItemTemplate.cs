namespace AuraEngine.Sandbox;

public abstract class ItemTemplate(ItemPropertyTag defaultTag) : ISandboxTemplate
{
    public ItemPropertyTag DefaultTag { get; private init; } = defaultTag;

    public string NamespaceIdentifier
    {
        get => field ??= this.GetType().SandboxName;
        protected set => field = value;
    }

    IDType _id = IDType.MaxValue;
    public ushort GetId(IdTables table)
    {
        if(_id != IDType.MaxValue) return _id;
        return _id = table.Register(this);
    }
}
