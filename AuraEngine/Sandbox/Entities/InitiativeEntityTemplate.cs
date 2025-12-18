using AuraEngine.Framework;

namespace AuraEngine.Sandbox.Entities;

public abstract class InitiativeEntityTemplate : EntityTemplate
{
    public override void Behave(IWorldEntity self, World world)
    {
        var data = self.Data as InitiativeEntityData
            ?? throw new InvalidImplementationException("InitiativeEntity template updated an entity which is not InitiativeEntity instance.");
        data.EffectCollection.TickUpdate(self);
    }
}
