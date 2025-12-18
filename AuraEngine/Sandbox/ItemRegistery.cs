using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox;

public readonly struct ItemRegistery : 
    IEquatable<ItemRegistery>,
    IEqualityOperators<ItemRegistery, ItemRegistery, bool>
{
    private static readonly ItemPropertyTag Empty = new();
    public static readonly ItemRegistery None = new();

    public ItemRegistery() { this.Tag = Empty; }
    public ItemRegistery(IDType id, long count, ItemPropertyTag tag)
    {
        this.ItemId = id;
        this.Count = count;
        this.Tag = tag;
    }

    [JsonPropertyName("Id")]
    public IDType ItemId { get; init; }

    [JsonPropertyName("C")]
    public long Count { get; init; }

    [JsonPropertyName("T")]
    public ItemPropertyTag Tag { get; init; }

    public bool Equals(ItemRegistery other)
    {
        return this.ItemId == other.ItemId && this.Count == other.Count && this.Tag == other.Tag;
    }

    public override bool Equals(object? obj)
    {
        return obj is ItemRegistery ir && this.Equals(ir);
    }

    public override int GetHashCode()
    {
        long ret = this.ItemId + 1523 * (this.Count + 131 * this.Tag.GetHashCode());
        return (int)ret;
    }

    /// <summary>
    /// Combines two ItemRegistery instances by adding their counts.
    /// </summary>
    /// <remarks>Both operands should represent the same item (matching ItemId and Tag) for the result to be
    /// meaningful. No validation is performed to enforce this.</remarks>
    /// <param name="l">The first ItemRegistery instance to combine. Must have the same ItemId and Tag as <paramref name="r"/>.</param>
    /// <param name="r">The second ItemRegistery instance to combine. Must have the same ItemId and Tag as <paramref name="l"/>.</param>
    /// <returns>A new ItemRegistery instance with the same ItemId and Tag as the operands, and a Count equal to the sum of their
    /// counts.</returns>
    public static ItemRegistery operator +(ItemRegistery l, ItemRegistery r)
    {
        return new(l.ItemId, l.Count + r.Count, l.Tag);
    }

    public static ItemRegistery operator +(ItemRegistery l, long count)
    {
        return new(l.ItemId, l.Count + count, l.Tag);
    } 

    public static ItemRegistery operator -(ItemRegistery l, long count)
    {
        return new(l.ItemId, l.Count - count, l.Tag);
    } 

    public static bool operator ==(ItemRegistery left, ItemRegistery right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(ItemRegistery left, ItemRegistery right)
    {
        return !left.Equals(right);
    }

    public override string ToString()
    {
        return JsonSerializer.Serialize(this);
    } 
}
