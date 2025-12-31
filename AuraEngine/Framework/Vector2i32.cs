using System;
using System.Collections.Generic;
using System.Text;
using System.Runtime.CompilerServices;
using System.Diagnostics;
using Microsoft.Xna.Framework;

namespace AuraEngine.Framework;

/// <summary>
/// Describes a 2D-vector using 32-bit signed integers.
/// </summary>
[DebuggerDisplay("{DebugDisplayString,nq}")]
public readonly struct Vector2i32 : IEquatable<Vector2i32>
{
    private static readonly Vector2i32 _zeroVector = new(0, 0);
    private static readonly Vector2i32 _unitVector = new(1, 1);
    private static readonly Vector2i32 _unitXVector = new(1, 0);
    private static readonly Vector2i32 _unitYVector = new(0, 1);

    /// <summary>
    /// The x coordinate of this Vector2i.
    /// </summary>
    public readonly int X;

    /// <summary>
    /// The y coordinate of this Vector2i.
    /// </summary>
    public readonly int Y;

    /// <summary>
    /// Returns a Vector2i with components 0, 0.
    /// </summary>
    public static Vector2i32 Zero => _zeroVector;

    /// <summary>
    /// Returns a Vector2i with components 1, 1.
    /// </summary>
    public static Vector2i32 One => _unitVector;

    /// <summary>
    /// Returns a Vector2i with components 1, 0.
    /// </summary>
    public static Vector2i32 UnitX => _unitXVector;

    /// <summary>
    /// Returns a Vector2i with components 0, 1.
    /// </summary>
    public static Vector2i32 UnitY => _unitYVector;

    internal string DebugDisplayString => $"{X} {Y}";

    /// <summary>
    /// Constructs a 2D vector with X and Y from two values.
    /// </summary>
    /// <param name="x">The x coordinate in 2D space.</param>
    /// <param name="y">The y coordinate in 2D space.</param>
    public Vector2i32(int x, int y)
    {
        X = x;
        Y = y;
    }

    /// <summary>
    /// Constructs a 2D vector with X and Y set to the same value.
    /// </summary>
    /// <param name="value">The x and y coordinates in 2D space.</param>
    public Vector2i32(int value)
    {
        X = value;
        Y = value;
    }

    /// <summary>
    /// Creates a Vector2i from a Vector2f using explicit conversion.
    /// </summary>
    /// <param name="vector">The Vector2f to convert.</param>
    public Vector2i32(Vector2f vector)
    {
        X = (int)vector.X;
        Y = (int)vector.Y;
    }

    /// <summary>
    /// Creates a Vector2i from a Vector2d using explicit conversion.
    /// </summary>
    /// <param name="vector">The Vector2d to convert.</param>
    public Vector2i32(Vector2d vector)
    {
        X = (int)vector.X;
        Y = (int)vector.Y;
    }

    /// <summary>
    /// Implicit conversion from Vector2i to Vector2f.
    /// </summary>
    /// <param name="value">The Vector2i to convert.</param>
    public static implicit operator Vector2f(Vector2i32 value)
    {
        return new Vector2f(value.X, value.Y);
    }

    /// <summary>
    /// Implicit conversion from Monogame point
    /// </summary>
    /// <param name="value">The point to convert.</param>
    public static implicit operator Vector2i32(Microsoft.Xna.Framework.Point value)
    {
        return new Vector2i32(value.X, value.Y);
    }

    public static explicit operator Vector2i32(Vector2f source)
    {
        return new Vector2i32(source);
    }

    /// <summary>
    /// Implicit conversion from Vector2i to Vector2d.
    /// </summary>
    /// <param name="value">The Vector2i to convert.</param>
    public static implicit operator Vector2d(Vector2i32 value)
    {
        return new Vector2d(value.X, value.Y);
    }

    /// <summary>
    /// Inverts values in the specified Vector2i.
    /// </summary>
    /// <param name="value">Source Vector2i.</param>
    /// <returns>Result of the inversion.</returns>
    public static Vector2i32 operator -(Vector2i32 value)
    {
        return new Vector2i32(-value.X, -value.Y);
    }

    /// <summary>
    /// Adds two vectors.
    /// </summary>
    /// <param name="left">First source vector.</param>
    /// <param name="right">Second source vector.</param>
    /// <returns>Sum of the vectors.</returns>
    public static Vector2i32 operator +(Vector2i32 left, Vector2i32 right)
    {
        return new Vector2i32(left.X + right.X, left.Y + right.Y);
    }

    public static Vector2i32 operator &(Vector2i32 value, int mask)
    {
        return new Vector2i32(value.X & mask, value.Y & mask);
    }

    public static Vector2i32 operator &(int mask, Vector2i32 value)
    {
        return new Vector2i32(value.X & mask, value.Y & mask);
    }

    public static Vector2i32 operator >>(Vector2i32 value, int bitCount)
    {
        return new Vector2i32(value.X >> bitCount, value.Y >> bitCount);
    }

    public static Vector2i32 operator <<(Vector2i32 value, int bitCount)
    {
        return new Vector2i32(value.X << bitCount, value.Y << bitCount);
    }

    /// <summary>
    /// Subtracts a vector from another vector.
    /// </summary>
    /// <param name="left">First source vector.</param>
    /// <param name="right">Second source vector to subtract from the first.</param>
    /// <returns>Result of the vector subtraction.</returns>
    public static Vector2i32 operator -(Vector2i32 left, Vector2i32 right)
    {
        return new Vector2i32(left.X - right.X, left.Y - right.Y);
    }

    /// <summary>
    /// Multiplies the components of two vectors by each other.
    /// </summary>
    /// <param name="left">First source vector.</param>
    /// <param name="right">Second source vector.</param>
    /// <returns>Result of the vector multiplication.</returns>
    public static Vector2i32 operator *(Vector2i32 left, Vector2i32 right)
    {
        return new Vector2i32(left.X * right.X, left.Y * right.Y);
    }

    /// <summary>
    /// Multiplies the components of vector by a scalar.
    /// </summary>
    /// <param name="value">Source vector.</param>
    /// <param name="scaleFactor">Scalar value.</param>
    /// <returns>Result of the vector multiplication with a scalar.</returns>
    public static Vector2i32 operator *(Vector2i32 value, int scaleFactor)
    {
        return new Vector2i32(value.X * scaleFactor, value.Y * scaleFactor);
    }

    /// <summary>
    /// Multiplies the components of vector by a scalar.
    /// </summary>
    /// <param name="scaleFactor">Scalar value.</param>
    /// <param name="value">Source vector.</param>
    /// <returns>Result of the vector multiplication with a scalar.</returns>
    public static Vector2i32 operator *(int scaleFactor, Vector2i32 value)
    {
        return new Vector2i32(value.X * scaleFactor, value.Y * scaleFactor);
    }

    /// <summary>
    /// Multiplies the components of vector by a scalar.
    /// </summary>
    /// <param name="scaleFactor">Scalar value.</param>
    /// <param name="value">Source vector.</param>
    /// <returns>Result of the vector multiplication with a scalar.</returns>
    public static Vector2f operator *(float scaleFactor, Vector2i32 value)
    {
        return new Vector2f(value.X * scaleFactor, value.Y * scaleFactor);
    }

    /// <summary>
    /// Multiplies the components of vector by a scalar.
    /// </summary>
    /// <param name="scaleFactor">Scalar value.</param>
    /// <param name="value">Source vector.</param>
    /// <returns>Result of the vector multiplication with a scalar.</returns>
    public static Vector2f operator *(Vector2i32 value, float scaleFactor)
    {
        return new Vector2f(value.X * scaleFactor, value.Y * scaleFactor);
    }

    /// <summary>
    /// Divides the components of a vector by the components of another vector.
    /// </summary>
    /// <param name="left">First source vector.</param>
    /// <param name="right">Divisor vector.</param>
    /// <returns>The result of dividing the vectors.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector2i32 operator /(Vector2i32 left, Vector2i32 right)
    {
        return new Vector2i32(left.X / right.X, left.Y / right.Y);
    }

    /// <summary>
    /// Divides the components of a vector by a scalar.
    /// </summary>
    /// <param name="value">Source vector.</param>
    /// <param name="divider">Divisor scalar.</param>
    /// <returns>The result of dividing a vector by a scalar.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector2i32 operator /(Vector2i32 value, int divider)
    {
        return new Vector2i32(value.X / divider, value.Y / divider);
    }

    /// <summary>
    /// Compares whether two Vector2i instances are equal.
    /// </summary>
    /// <param name="left">First vector to compare.</param>
    /// <param name="right">Second vector to compare.</param>
    /// <returns>true if the instances are equal; false otherwise.</returns>
    public static bool operator ==(Vector2i32 left, Vector2i32 right)
    {
        return left.Equals(right);
    }

    /// <summary>
    /// Compares whether two Vector2i instances are not equal.
    /// </summary>
    /// <param name="left">First vector to compare.</param>
    /// <param name="right">Second vector to compare.</param>
    /// <returns>true if the instances are not equal; false otherwise.</returns>
    public static bool operator !=(Vector2i32 left, Vector2i32 right)
    {
        return !left.Equals(right);
    }

    /// <summary>
    /// Performs vector addition.
    /// </summary>
    /// <param name="left">First vector to add.</param>
    /// <param name="right">Second vector to add.</param>
    /// <returns>The result of the vector addition.</returns>
    public static Vector2i32 Add(Vector2i32 left, Vector2i32 right)
    {
        return left + right;
    }

    /// <summary>
    /// Performs vector addition, storing the result in the specified output parameter.
    /// </summary>
    /// <param name="left">First vector to add.</param>
    /// <param name="right">Second vector to add.</param>
    /// <param name="result">The result of the vector addition.</param>
    public static void Add(ref Vector2i32 left, ref Vector2i32 right, out Vector2i32 result)
    {
        result = left + right;
    }

    /// <summary>
    /// Returns the distance between two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The distance between two vectors.</returns>
    public static double Distance(Vector2i32 left, Vector2i32 right)
    {
        int dx = left.X - right.X;
        int dy = left.Y - right.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>
    /// Returns the distance between two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <param name="result">The distance between two vectors as an output parameter.</param>
    public static void Distance(ref Vector2i32 left, ref Vector2i32 right, out double result)
    {
        int dx = left.X - right.X;
        int dy = left.Y - right.Y;
        result = Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>
    /// Returns the squared distance between two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The squared distance between two vectors.</returns>
    public static int DistanceSquared(Vector2i32 left, Vector2i32 right)
    {
        int dx = left.X - right.X;
        int dy = left.Y - right.Y;
        return dx * dx + dy * dy;
    }

    /// <summary>
    /// Returns the squared distance between two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <param name="result">The squared distance between two vectors as an output parameter.</param>
    public static void DistanceSquared(ref Vector2i32 left, ref Vector2i32 right, out int result)
    {
        int dx = left.X - right.X;
        int dy = left.Y - right.Y;
        result = dx * dx + dy * dy;
    }

    /// <summary>
    /// Returns a dot product of two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The dot product of two vectors.</returns>
    public static int Dot(Vector2i32 left, Vector2i32 right)
    {
        return left.X * right.X + left.Y * right.Y;
    }

    /// <summary>
    /// Returns a dot product of two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <param name="result">The dot product of two vectors as an output parameter.</param>
    public static void Dot(ref Vector2i32 left, ref Vector2i32 right, out int result)
    {
        result = left.X * right.X + left.Y * right.Y;
    }

    /// <summary>
    /// Compares whether current instance is equal to specified object.
    /// </summary>
    /// <param name="obj">The object to compare.</param>
    /// <returns>true if the instances are equal; false otherwise.</returns>
    public override bool Equals(object? obj)
    {
        return obj is Vector2i32 other && Equals(other);
    }

    /// <summary>
    /// Compares whether current instance is equal to specified Vector2i.
    /// </summary>
    /// <param name="other">The Vector2i to compare.</param>
    /// <returns>true if the instances are equal; false otherwise.</returns>
    public bool Equals(Vector2i32 other)
    {
        return X == other.X && Y == other.Y;
    }

    /// <summary>
    /// Gets the hash code of this Vector2i.
    /// </summary>
    /// <returns>Hash code of this Vector2i.</returns>
    public override int GetHashCode()
    {
        return HashCode.Combine(X, Y);
    }

    /// <summary>
    /// Returns the length of this vector.
    /// </summary>
    /// <returns>The length of this vector.</returns>
    public double Length()
    {
        return Math.Sqrt(X * X + Y * Y);
    }

    /// <summary>
    /// Returns the squared length of this vector.
    /// </summary>
    /// <returns>The squared length of this vector.</returns>
    public long LengthSquared()
    {
        return X * X + Y * Y;
    }

    /// <summary>
    /// Creates a new vector that contains linear interpolation of the specified vectors.
    /// </summary>
    /// <param name="start">The first vector.</param>
    /// <param name="end">The second vector.</param>
    /// <param name="amount">Weighting value (between 0.0 and 1.0).</param>
    /// <returns>The result of linear interpolation of the specified vectors.</returns>
    public static Vector2i32 Lerp(Vector2i32 start, Vector2i32 end, double amount)
    {
        return new Vector2i32(
            (int)(start.X + (end.X - start.X) * amount),
            (int)(start.Y + (end.Y - start.Y) * amount)
        );
    }

    /// <summary>
    /// Creates a new vector that contains linear interpolation of the specified vectors.
    /// </summary>
    /// <param name="start">The first vector.</param>
    /// <param name="end">The second vector.</param>
    /// <param name="amount">Weighting value (between 0.0 and 1.0).</param>
    /// <param name="result">The result of linear interpolation as an output parameter.</param>
    public static void Lerp(ref Vector2i32 start, ref Vector2i32 end, double amount, out Vector2i32 result)
    {
        result = new Vector2i32(
            (int)(start.X + (end.X - start.X) * amount),
            (int)(start.Y + (end.Y - start.Y) * amount)
        );
    }

    /// <summary>
    /// Creates a new vector that contains a maximal values from the two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The vector with maximal values from the two vectors.</returns>
    public static Vector2i32 Max(Vector2i32 left, Vector2i32 right)
    {
        return new Vector2i32(
            Math.Max(left.X, right.X),
            Math.Max(left.Y, right.Y)
        );
    }

    /// <summary>
    /// Creates a new vector that contains a maximal values from the two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <param name="result">The vector with maximal values as an output parameter.</param>
    public static void Max(ref Vector2i32 left, ref Vector2i32 right, out Vector2i32 result)
    {
        result = new Vector2i32(
            Math.Max(left.X, right.X),
            Math.Max(left.Y, right.Y)
        );
    }

    /// <summary>
    /// Creates a new vector that contains a minimal values from the two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The vector with minimal values from the two vectors.</returns>
    public static Vector2i32 Min(Vector2i32 left, Vector2i32 right)
    {
        return new Vector2i32(
            Math.Min(left.X, right.X),
            Math.Min(left.Y, right.Y)
        );
    }

    /// <summary>
    /// Creates a new vector that contains a minimal values from the two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <param name="result">The vector with minimal values as an output parameter.</param>
    public static void Min(ref Vector2i32 left, ref Vector2i32 right, out Vector2i32 result)
    {
        result = new Vector2i32(
            Math.Min(left.X, right.X),
            Math.Min(left.Y, right.Y)
        );
    }

    /// <summary>
    /// Returns a string representation of this Vector2i.
    /// </summary>
    /// <returns>A string representation of this Vector2i.</returns>
    public override string ToString()
    {
        return $"{{X:{X} Y:{Y}}}";
    }

    /// <summary>
    /// Deconstruction method for Vector2i.
    /// </summary>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    public void Deconstruct(out int x, out int y)
    {
        x = X;
        y = Y;
    }

    /// <summary>
    /// Creates a new Vector2i from a tuple.
    /// </summary>
    /// <param name="tuple">A tuple containing the x and y coordinates.</param>
    /// <returns>A new Vector2i.</returns>
    public static Vector2i32 FromTuple((int x, int y) tuple)
    {
        return new Vector2i32(tuple.x, tuple.y);
    }

    /// <summary>
    /// Converts this Vector2i to a tuple.
    /// </summary>
    /// <returns>A tuple containing the x and y coordinates.</returns>
    public (int x, int y) ToTuple()
    {
        return (X, Y);
    }

    /// <summary>
    /// Converts this Vector2i to a value tuple.
    /// </summary>
    /// <returns>A tuple containing the x and y coordinates.</returns>
    public ValueTuple<int, int> ToValueTuple()
    {
        return (X, Y);
    }
}