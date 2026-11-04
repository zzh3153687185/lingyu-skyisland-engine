using AuraEngine.Framework;
using System;

namespace AuraEngine.Sandbox;

[WorldTemplate]
public abstract class EntityTemplate : ISandboxTemplate
{
    public Type EntityDataType { get; protected set; } = typeof(EntityData);
    public virtual bool Persistent => true;

    public string NamespaceIdentifier
    {
        get => field ??= this.GetType().SandboxName!;
        protected set => field = value;
    }

    IDType _id = IDType.MaxValue;
    public ushort GetId(IdTables table)
    {
        if (_id != IDType.MaxValue) return _id;
        return _id = table.Register(this);
    } 

    public abstract void Behave(IWorldEntity self, World world);

    public abstract EntityData CreateEntityData(World world);
    public abstract void UIUpdate(IWorldEntity self, IUIUpdateArgs args);
    public virtual void UIPreDraw(IWorldEntity self, IFrameEventArgs args) { }

    public abstract void Delete(IWorldEntity self);
    public virtual void Dispose(IWorldEntity self) { }
}
