using AuraEngine.Sandbox.Entities;
using System;

namespace AuraEngine.Sandbox;

public class InitiativeEntityData : EntityData, IInitiativeEntityData
{
    public required EntityEffectCollection EffectCollection { get; set; } 
    public long HP { get; set; }
    public long BaseMaxHP { get; set; }
    
    public virtual long MaxHP => BaseMaxHP;
}