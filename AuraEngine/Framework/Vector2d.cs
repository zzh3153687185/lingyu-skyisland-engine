using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace AuraEngine.Framework;

/// <summary>
/// Describes a 2D-vector using double precision floating-point numbers.
/// </summary>
[DebuggerDisplay("{DebugDisplayString,nq}")]
public readonly struct Vector2d : IEquatable<Vector2d>, 
    IEqualityOperators<Vector2d, Vector2d, bool>,
    IAdditionOperators<Vector2d, Vector2d, Vector2d>,
    ISubtractionOperators<Vector2d, Vector2d, Vector2d>,
    IMultiplyOperators<Vector2d, Vector2d, Vector2d>,
    IMultiplyOperators<Vector2d, double, Vector2d>
{
    private static readonly Vector2d _zeroVector = new(0.0, 0.0);
    private static readonly Vector2d _unitVector = new(1.0, 1.0);
    private static readonly Vector2d _unitXVector = new(1.0, 0.0);
    private static readonly Vector2d _unitYVector = new(0.0, 1.0);

    /// <summary>
    /// The x coordinate of this Vector2d.
    /// </summary>
    public readonly double X;

    /// <summary>
    /// The y coordinate of this Vector2d.
    /// </summary>
    public readonly double Y;

    /// <summary>
    /// Returns a Vector2d with components 0, 0.
    /// </summary>
    public static Vector2d Zero => _zeroVector;

    /// <summary>
    /// Returns a Vector2d with components 1, 1.
    /// </summary>
    public static Vector2d One => _unitVector;

    /// <summary>
    /// Returns a Vector2d with components 1, 0.
    /// </summary>
    public static Vector2d UnitX => _unitXVector;

    /// <summary>
    /// Returns a Vector2d with components 0, 1.
    /// </summary>
    public static Vector2d UnitY => _unitYVector;

    internal string DebugDisplayString => $"{X} {Y}";

    /// <summary>
    /// Constructs a 2D vector with X and Y from two values.
    /// </summary>
    /// <param name="x">The x coordinate in 2D space.</param>
    /// <param name="y">The y coordinate in 2D space.</param>
    public Vector2d(double x, double y)
    {
        X = x;
        Y = y;
    }

    /// <summary>
    /// Constructs a 2D vector with X and Y set to the same value.
    /// </summary>
    /// <param name="value">The x and y coordinates in 2D space.</param>
    public Vector2d(double value)
    {
        X = value;
        Y = value;
    } 

    /// <summary>
    /// Inverts values in the specified Vector2d.
    /// </summary>
    /// <param name="value">Source Vector2d.</param>
    /// <returns>Result of the inversion.</returns>
    public static Vector2d operator -(Vector2d value)
    {
        return new Vector2d(-value.X, -value.Y);
    }

    /// <summary>
    /// Adds two vectors.
    /// </summary>
    /// <param name="left">First source vector.</param>
    /// <param name="right">Second source vector.</param>
    /// <returns>Sum of the vectors.</returns>
    public static Vector2d operator +(Vector2d left, Vector2d right)
    {
        return new Vector2d(left.X + right.X, left.Y + right.Y);
    }

    /// <summary>
    /// Subtracts a vector from another vector.
    /// </summary>
    /// <param name="left">First source vector.</param>
    /// <param name="right">Second source vector to subtract from the first.</param>
    /// <returns>Result of the vector subtraction.</returns>
    public static Vector2d operator -(Vector2d left, Vector2d right)
    {
        return new Vector2d(left.X - right.X, left.Y - right.Y);
    }

    /// <summary>
    /// Multiplies the components of two vectors by each other.
    /// </summary>
    /// <param name="left">First source vector.</param>
    /// <param name="right">Second source vector.</param>
    /// <returns>Result of the vector multiplication.</returns>
    public static Vector2d operator *(Vector2d left, Vector2d right)
    {
        return new Vector2d(left.X * right.X, left.Y * right.Y);
    }

    /// <summary>
    /// Multiplies the components of vector by a scalar.
    /// </summary>
    /// <param name="value">Source vector.</param>
    /// <param name="scaleFactor">Scalar value.</param>
    /// <returns>Result of the vector multiplication with a scalar.</returns>
    public static Vector2d operator *(Vector2d value, double scaleFactor)
    {
        return new Vector2d(value.X * scaleFactor, value.Y * scaleFactor);
    }

    /// <summary>
    /// Multiplies the components of vector by a scalar.
    /// </summary>
    /// <param name="scaleFactor">Scalar value.</param>
    /// <param name="value">Source vector.</param>
    /// <returns>Result of the vector multiplication with a scalar.</returns>
    public static Vector2d operator *(double scaleFactor, Vector2d value)
    {
        return new Vector2d(value.X * scaleFactor, value.Y * scaleFactor);
    }

    /// <summary>
    /// Divides the components of a vector by the components of another vector.
    /// </summary>
    /// <param name="left">First source vector.</param>
    /// <param name="right">Divisor vector.</param>
    /// <returns>The result of dividing the vectors.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector2d operator /(Vector2d left, Vector2d right)
    {
        return new Vector2d(left.X / right.X, left.Y / right.Y);
    }

    /// <summary>
    /// Divides the components of a vector by a scalar.
    /// </summary>
    /// <param name="value">Source vector.</param>
    /// <param name="divider">Divisor scalar.</param>
    /// <returns>The result of dividing a vector by a scalar.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector2d operator /(Vector2d value, double divider)
    {
        double factor = 1.0 / divider;
        return new Vector2d(value.X * factor, value.Y * factor);
    }

    /// <summary>
    /// Compares whether two Vector2d instances are equal.
    /// </summary>
    /// <param name="left">First vector to compare.</param>
    /// <param name="right">Second vector to compare.</param>
    /// <returns>true if the instances are equal; false otherwise.</returns>
    public static bool operator ==(Vector2d left, Vector2d right)
    {
        return left.Equals(right);
    }

    /// <summary>
    /// Compares whether two Vector2d instances are not equal.
    /// </summary>
    /// <param name="left">First vector to compare.</param>
    /// <param name="right">Second vector to compare.</param>
    /// <returns>true if the instances are not equal; false otherwise.</returns>
    public static bool operator !=(Vector2d left, Vector2d right)
    {
        return !left.Equals(right);
    }

    /// <summary>
    /// Performs vector addition.
    /// </summary>
    /// <param name="left">First vector to add.</param>
    /// <param name="right">Second vector to add.</param>
    /// <returns>The result of the vector addition.</returns>
    public static Vector2d Add(Vector2d left, Vector2d right)
    {
        return left + right;
    }

    /// <summary>
    /// Performs vector addition, storing the result in the specified output parameter.
    /// </summary>
    /// <param name="left">First vector to add.</param>
    /// <param name="right">Second vector to add.</param>
    /// <param name="result">The result of the vector addition.</param>
    public static void Add(ref Vector2d left, ref Vector2d right, out Vector2d result)
    {
        result = left + right;
    }

    /// <summary>
    /// Returns the distance between two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The distance between two vectors.</returns>
    public static double Distance(Vector2d left, Vector2d right)
    {
        double dx = left.X - right.X;
        double dy = left.Y - right.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>
    /// Returns the distance between two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <param name="result">The distance between two vectors as an output parameter.</param>
    public static void Distance(ref Vector2d left, ref Vector2d right, out double result)
    {
        double dx = left.X - right.X;
        double dy = left.Y - right.Y;
        result = Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>
    /// Returns the squared distance between two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The squared distance between two vectors.</returns>
    public static double DistanceSquared(Vector2d left, Vector2d right)
    {
        double dx = left.X - right.X;
        double dy = left.Y - right.Y;
        return dx * dx + dy * dy;
    }

    /// <summary>
    /// Returns the squared distance between two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <param name="result">The squared distance between two vectors as an output parameter.</param>
    public static void DistanceSquared(ref Vector2d left, ref Vector2d right, out double result)
    {
        double dx = left.X - right.X;
        double dy = left.Y - right.Y;
        result = dx * dx + dy * dy;
    }

    /// <summary>
    /// Returns a dot product of two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The dot product of two vectors.</returns>
    public static double Dot(Vector2d left, Vector2d right)
    {
        return left.X * right.X + left.Y * right.Y;
    }

    /// <summary>
    /// Returns a dot product of two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <param name="result">The dot product of two vectors as an output parameter.</param>
    public static void Dot(ref Vector2d left, ref Vector2d right, out double result)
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
        return obj is Vector2d other && Equals(other);
    }

    /// <summary>
    /// Compares whether current instance is equal to specified Vector2d.
    /// </summary>
    /// <param name="other">The Vector2d to compare.</param>
    /// <returns>true if the instances are equal; false otherwise.</returns>
    public bool Equals(Vector2d other)
    {
        return X == other.X && Y == other.Y;
    }

    /// <summary>
    /// Gets the hash code of this Vector2d.
    /// </summary>
    /// <returns>Hash code of this Vector2d.</returns>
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
    public double LengthSquared()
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
    public static Vector2d Lerp(Vector2d start, Vector2d end, double amount)
    {
        return new Vector2d(
            start.X + (end.X - start.X) * amount,
            start.Y + (end.Y - start.Y) * amount
        );
    }

    /// <summary>
    /// Creates a new vector that contains linear interpolation of the specified vectors.
    /// </summary>
    /// <param name="start">The first vector.</param>
    /// <param name="end">The second vector.</param>
    /// <param name="amount">Weighting value (between 0.0 and 1.0).</param>
    /// <param name="result">The result of linear interpolation as an output parameter.</param>
    public static void Lerp(ref Vector2d start, ref Vector2d end, double amount, out Vector2d result)
    {
        result = new Vector2d(
            start.X + (end.X - start.X) * amount,
            start.Y + (end.Y - start.Y) * amount
        );
    }

    /// <summary>
    /// Creates a new vector that contains a maximal values from the two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The vector with maximal values from the two vectors.</returns>
    public static Vector2d Max(Vector2d left, Vector2d right)
    {
        return new Vector2d(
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
    public static void Max(ref Vector2d left, ref Vector2d right, out Vector2d result)
    {
        result = new Vector2d(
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
    public static Vector2d Min(Vector2d left, Vector2d right)
    {
        return new Vector2d(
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
    public static void Min(ref Vector2d left, ref Vector2d right, out Vector2d result)
    {
        result = new Vector2d(
            Math.Min(left.X, right.X),
            Math.Min(left.Y, right.Y)
        );
    }

    /// <summary>
    /// Creates a new vector that contains a normalized values from another vector.
    /// </summary>
    /// <param name="value">Source vector.</param>
    /// <returns>Unit vector.</returns>
    public static Vector2d Normalize(Vector2d value)
    {
        double length = value.Length();
        if (length > 0)
        {
            return value / length;
        }
        return Zero;
    }

    /// <summary>
    /// Creates a new vector that contains a normalized values from another vector.
    /// </summary>
    /// <param name="value">Source vector.</param>
    /// <param name="result">Unit vector as an output parameter.</param>
    public static void Normalize(ref Vector2d value, out Vector2d result)
    {
        double length = value.Length();
        if (length > 0)
        {
            result = value / length;
        }
        else
        {
            result = Zero;
        }
    }

    /// <summary>
    /// Creates a new vector that contains reflect vector of the given vector and normal.
    /// </summary>
    /// <param name="vector">Source vector.</param>
    /// <param name="normal">Reflection normal.</param>
    /// <returns>Reflected vector.</returns>
    public static Vector2d Reflect(Vector2d vector, Vector2d normal)
    {
        double dot = Dot(vector, normal);
        return vector - (2.0 * dot) * normal;
    }

    /// <summary>
    /// Creates a new vector that contains reflect vector of the given vector and normal.
    /// </summary>
    /// <param name="vector">Source vector.</param>
    /// <param name="normal">Reflection normal.</param>
    /// <param name="result">Reflected vector as an output parameter.</param>
    public static void Reflect(ref Vector2d vector, ref Vector2d normal, out Vector2d result)
    {
        double dot = Dot(vector, normal);
        result = vector - (2.0 * dot) * normal;
    }

    /// <summary>
    /// Returns a string representation of this Vector2d.
    /// </summary>
    /// <returns>A string representation of this Vector2d.</returns>
    public override string ToString()
    {
        return $"{{X:{X} Y:{Y}}}";
    }

    /// <summary>
    /// Rotates a vector by the specified number of radians.
    /// </summary>
    /// <param name="value">The vector to be rotated.</param>
    /// <param name="radians">The amount to rotate the vector.</param>
    /// <returns>A rotated copy of value.</returns>
    public static Vector2d Rotate(Vector2d value, double radians)
    {
        double cos = Math.Cos(radians);
        double sin = Math.Sin(radians);
        return new Vector2d(
            value.X * cos - value.Y * sin,
            value.X * sin + value.Y * cos
        );
    }

    /// <summary>
    /// Rotates a vector around another vector representing a location.
    /// </summary>
    /// <param name="value">The vector to be rotated.</param>
    /// <param name="origin">The origin location to be rotated around.</param>
    /// <param name="radians">The amount to rotate by in radians.</param>
    /// <returns>The rotated vector.</returns>
    public static Vector2d RotateAround(Vector2d value, Vector2d origin, double radians)
    {
        return Rotate(value - origin, radians) + origin;
    }

    /// <summary>
    /// Deconstruction method for Vector2d.
    /// </summary>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    public void Deconstruct(out double x, out double y)
    {
        x = X;
        y = Y;
    }
}
