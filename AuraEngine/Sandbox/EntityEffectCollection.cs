using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox;

public class EntityEffectCollection
{
    public List<AuraEffect> Effects { get; set; }



    public void TickUpdate(IWorldEntity entity)
    {

    } 
}