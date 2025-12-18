using AuraEngine.Sandbox.Entities;
using System;

namespace AuraEngine.Sandbox;

public class InitiativeEntityData : EntityData, IInitiativeEntityData
{
    public EntityEffectCollection EffectCollection { get; set; } = new();
    public long HP { get; set; }
    public long BaseMaxHP { get; set; }
    
    public virtual long MaxHP => BaseMaxHP;

    public virtual void AcceptEffect(AuraEffect auraEffect)
    {
        this.EffectCollection.Effects.Add(auraEffect); 
    }
}