using AuraEngine.Sandbox.Slots;
using System;

namespace AuraEngine.Sandbox;

[WorldTemplate]
public abstract class ItemTemplate(ItemPropertyTag defaultTag) : ISandboxTemplate
{
    public ItemPropertyTag DefaultTag { get; private init; } = defaultTag;

    public string NamespaceIdentifier
    {
        get => field ??= this.GetType().SandboxName;
        protected set => field = value;
    }
    public ItemConfig ItemConfig { get; internal set; }

    IDType _id = IDType.MaxValue;
    public ushort GetId(IdTables table)
    {
        if(_id != IDType.MaxValue) return _id;
        return _id = table.Register(this);
    }

    public virtual void Delete(ItemContainer itemContainer, IDeleteEventArgs args)
    { 
    }
}
