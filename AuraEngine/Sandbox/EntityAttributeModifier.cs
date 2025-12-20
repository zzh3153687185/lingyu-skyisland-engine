using System;

namespace AuraEngine.Sandbox;

public readonly struct AttributeModifier : IEquatable<AttributeModifier>
{
    public ulong Value { get; init; }
    public AttributeModifierStage Stage { get; init; }
    public AttributeModifierMode Mode { get; init; }
    public AttributeModifierValues Target { get; init; }

    public bool Equals(AttributeModifier other)
    {
        if (Value != other.Value) return false;
        if (Stage != other.Stage) return false;
        if (Mode != other.Mode) return false;
        if (Target != other.Target) return false;
        return true;
    }

    public override bool Equals(object? obj)
    {
        return obj is AttributeModifier t && Equals(t);
    }

    public static bool operator ==(AttributeModifier left, AttributeModifier right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(AttributeModifier left, AttributeModifier right)
    {
        return !(left == right);
    }

    public override int GetHashCode()
    {
        return (int)(Value ^ (Value >> 32) ^ (ulong)Stage * 131 ^ (ulong)Mode * 1523 ^ (ulong)Target * 10007);
    }
}
