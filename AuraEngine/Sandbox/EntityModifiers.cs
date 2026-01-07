using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox;

public class EntityModifierCollection : IEquatable<EntityModifierCollection>
{
    public EntityModifierCollection() { }
    public EntityModifierCollection(IEnumerable<AttributeModifier> modifiers)
    {
        this.Modifiers.AddRange(modifiers);
    }

    [JsonPropertyName("M")]
    public List<AttributeModifier> Modifiers { get; set; } = [];

    public long GetValue(AttributeModifierValues source, long originalValue)
    {
        return originalValue;
    }

    public static bool operator ==(EntityModifierCollection? l, EntityModifierCollection? r)
    {
        if (l is null) return r is null;
        return l.Equals(r);
    }

    public static bool operator!=(EntityModifierCollection? l, EntityModifierCollection? r)
    {
        if (l is null) return r is not null;
        return !l.Equals(r);
    }

    public override bool Equals(object? obj)
    {
        if (obj is not EntityModifierCollection other) return false;
        return this.Equals(other);
    }

    public bool Equals(EntityModifierCollection? other)
    {
        if (other is null) return false;
        return this.Modifiers == other.Modifiers;
    }

    public override int GetHashCode()
    {
        long result = 0;
        foreach (var modifier in Modifiers)
        {
            result = result * 131 + modifier.GetHashCode();
        }
        return (int)result;
    }
}
