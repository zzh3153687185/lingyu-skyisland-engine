using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox;

public class ItemPropertyTag : IEquatable<ItemPropertyTag>, IEqualityOperators<ItemPropertyTag, ItemPropertyTag, bool>
{
    [JsonPropertyName("S")]
    public ItemState State { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<EntityAttributeModifier>? Modifiers { get; init; } = null;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ItemRegistery>? Contains { get; init; } = null;

    public bool Equals(ItemPropertyTag? other)
    {
        if (ReferenceEquals(this, other)) return true;
        if (other == null) return false;
        if (this.State != other.State) return false;
        if (!ListEquals(this.Modifiers, other.Modifiers)) return false;
        if (!ListEquals(this.Contains, other.Contains)) return false;
        return true;
    }

    private static bool ListEquals<T>(IReadOnlyList<T>? modifiers1, IReadOnlyList<T>? modifiers2) where T : IEquatable<T>
    {
        int cnt0 = modifiers1 != null ? modifiers1.Count : 0;
        int cnt1 = modifiers2 != null ? modifiers2.Count : 0;
        if (cnt0 != cnt1) return false;
        if (cnt0 == 0) return true;
        for (int i = 0; i < cnt0; i++)
            if (!modifiers1![i].Equals(modifiers2![i])) return false;
        return true;
    }

    public override bool Equals(object? obj)
    {
        return this.Equals(obj as ItemPropertyTag);
    }

    private const long MOD = 998244353;

    public override int GetHashCode()
    {
        long ret;
        unchecked
        {
            ret = (int)this.State;
            if (this.Modifiers != null) foreach (EntityAttributeModifier modifier in this.Modifiers)
            {
                ret = (ret * 113 + modifier.GetHashCode()) % MOD;
            }
            if (this.Contains != null) foreach (ItemRegistery item in this.Contains)
            {
                ret = (ret * 113 + item.GetHashCode()) % MOD;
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
