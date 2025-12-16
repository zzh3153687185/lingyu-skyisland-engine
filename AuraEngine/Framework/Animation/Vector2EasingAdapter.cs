using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace AuraEngine.Framework.Animation;

public readonly struct Vector2EasingAdapter : 
    IAdditionOperators<Vector2EasingAdapter, Vector2EasingAdapter, Vector2EasingAdapter>,
    ISubtractionOperators<Vector2EasingAdapter, Vector2EasingAdapter, Vector2EasingAdapter>,
    IMultiplyOperators<Vector2EasingAdapter, float, Vector2EasingAdapter>,
    IEqualityOperators<Vector2EasingAdapter, Vector2EasingAdapter, bool>,
    IEquatable<Vector2EasingAdapter>
{
    public readonly float X, Y;
    public Vector2EasingAdapter(float x, float y)
    {
        this.X = x;
        this.Y = y;
    }

    public static Vector2EasingAdapter operator +(Vector2EasingAdapter left, Vector2EasingAdapter right)
    {
        return new Vector2EasingAdapter(left.X + right.X, left.Y + right.Y);
    }

    public static Vector2EasingAdapter operator -(Vector2EasingAdapter left, Vector2EasingAdapter right)
    {
        return new Vector2EasingAdapter(left.X - right.X, left.Y - right.Y);
    }

    public static Vector2EasingAdapter operator *(Vector2EasingAdapter left, float right)
    {
        return new Vector2EasingAdapter(left.X * right, left.Y * right);
    }

    public static bool operator ==(vec2e left, vec2e right)
    {
        return left.X == right.X && left.Y == right.Y;
    }

    public static bool operator !=(vec2e left, vec2e right)
    {
        return left.X != right.X || left.Y != right.Y;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator vec2(Vector2EasingAdapter v)
    {
        return new vec2(v.X, v.Y);
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator Vector2EasingAdapter(vec2 v)
    {
        return new Vector2EasingAdapter(v.X, v.Y);
    }

    public override int GetHashCode()
    {
        return (int)(this.X * 131 + this.Y * 1523);
    }

    public bool Equals(vec2e v)
    {
        return this.X == v.X && this.Y == v.Y;
    }

    public override bool Equals(object? obj)
    {
        if (obj is not vec2e e) return false;
        return this.Equals(e);
    }
}
