namespace AuraEngine.Sandbox;

public abstract class AuraEffectTemplate : ISandboxTemplate
{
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
    public abstract void Tick(IWorldEntity entity);
    public abstract void Begin(IWorldEntity entity);
    public abstract void End(IWorldEntity entity);

    public AuraEffect CreateEffect(World world, long durationTicks)
    {
        return new AuraEffect()
        {
            TemplateId = GetId(world.WorldTables),
            RemainingTicks = durationTicks
        };
    }
}
