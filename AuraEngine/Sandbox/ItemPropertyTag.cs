using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox;

public class ItemPropertyTag : IEquatable<ItemPropertyTag>, IEqualityOperators<ItemPropertyTag, ItemPropertyTag, bool>
{
    public static ItemPropertyTag None { get; } = new();

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EntityModifierCollection? Modifiers { get; init; } = null;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ContainerId { get; init; } = null;

    public bool Equals(ItemPropertyTag? other)
    {
        if (ReferenceEquals(this, other)) return true;
        if (other is null) return false; 
        if (this.Modifiers != other.Modifiers) return false;
        if (ContainerId != other.ContainerId) return false;
        return true;
    }

    public override bool Equals(object? obj)
    {
        return this.Equals(obj as ItemPropertyTag);
    }

    private const long MOD = 998244353;

    public override int GetHashCode()
    {
        long ret = 0;
        unchecked
        { 
            if (this.Modifiers is not null)  
                ret = (ret * 113 + this.Modifiers.GetHashCode()) % MOD;
            if (this.ContainerId != null)  
            {
                ret = (ret * 113 + ContainerId.Value) % MOD;
            }
        }
        return (int)ret;
    }

    public static bool operator ==(ItemPropertyTag? left, ItemPropertyTag? right)
    {
        if (left is null) return right is null;
        return left.Equals(right);
    }

    public static bool operator !=(ItemPropertyTag? left, ItemPropertyTag? right)
    {
        if (left is null) return right is not null;
        return !left.Equals(right);
    }
}
