using System.Numerics;
using System.Runtime.CompilerServices;

namespace AuraEngine.Framework.Animation;

public readonly struct Vector3EasingAdapter : 
    IAdditionOperators<Vector3EasingAdapter, Vector3EasingAdapter, Vector3EasingAdapter>,
    ISubtractionOperators<Vector3EasingAdapter, Vector3EasingAdapter, Vector3EasingAdapter>,
    IMultiplyOperators<Vector3EasingAdapter, float, Vector3EasingAdapter>,
    IEqualityOperators<Vector3EasingAdapter, Vector3EasingAdapter, bool>
{
    public readonly float X, Y, Z;
    public Vector3EasingAdapter(float x, float y, float z)
    {
        this.X = x;
        this.Y = y;
        this.Z = z;
    }

    public static Vector3EasingAdapter operator +(Vector3EasingAdapter left, Vector3EasingAdapter right)
    {
        return new Vector3EasingAdapter(left.X + right.X, left.Y + right.Y, left.Z + right.Z);
    }

    public static Vector3EasingAdapter operator -(Vector3EasingAdapter left, Vector3EasingAdapter right)
    {
        return new Vector3EasingAdapter(left.X - right.X, left.Y - right.Y, left.Z - right.Z);
    }

    public static Vector3EasingAdapter operator *(Vector3EasingAdapter left, float right)
    {
        return new Vector3EasingAdapter(left.X * right, left.Y * right, left.Z * right);
    }

    public static bool operator ==(vec3e left, vec3e right)
    {
        return left.X == right.X && left.Y == right.Y && left.Z == right.Z;
    }

    public static bool operator !=(vec3e left, vec3e right)
    {
        return left.X != right.X || left.Y != right.Y || left.Z != right.Z;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator vec3(vec3e v)
    {
        return new vec3(v.X, v.Y, v.Z);
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator vec3e(vec3 v)
    {
        return new vec3e(v.X, v.Y, v.Z);
    }

    public override bool Equals(object? obj)
    {
        return obj is vec3e v && v == this;
    }

    public override int GetHashCode()
    {
        return (int)(X * 131 + Y * 11 + Z);
    }
}
