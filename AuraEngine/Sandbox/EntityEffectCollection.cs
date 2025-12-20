using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox;

public class EntityEffectCollection
{
    [JsonInclude]
    private List<AuraEffect> _effects { get; set; } = [];

    private Queue<AuraEffect> _dirties = [];

    public void AddEffect(AuraEffect effect)
    {
        _dirties.Enqueue(effect);
    }
      
    public void TickUpdate(IWorldEntity entity)
    {

    } 
}