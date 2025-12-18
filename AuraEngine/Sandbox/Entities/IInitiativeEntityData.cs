namespace AuraEngine.Sandbox.Entities;

public interface IInitiativeEntityData : IEntityData    
{
    public long HP { get; }
    public long MaxHP { get; }
}