using OpenTK.Mathematics;
using System;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace AuraEngine.Framework;

/// <summary>
/// Describes a 3D-vector using single precision floating-point numbers.
/// </summary>
[DebuggerDisplay("{DebugDisplayString,nq}")]
public readonly struct Vector3f : IEquatable<Vector3f>,
    IEqualityOperators<Vector3f, Vector3f, bool>,
    IAdditionOperators<Vector3f, Vector3f, Vector3f>,
    ISubtractionOperators<Vector3f, Vector3f, Vector3f>,
    IMultiplyOperators<Vector3f, Vector3f, Vector3f>,
    IMultiplyOperators<Vector3f, float, Vector3f>
{
    private static readonly Vector3f _zeroVector = new(0.0f, 0.0f, 0.0f);
    private static readonly Vector3f _unitVector = new(1.0f, 1.0f, 1.0f);
    private static readonly Vector3f _unitXVector = new(1.0f, 0.0f, 0.0f);
    private static readonly Vector3f _unitYVector = new(0.0f, 1.0f, 0.0f);
    private static readonly Vector3f _unitZVector = new(0.0f, 0.0f, 1.0f);

    /// <summary>
    /// The x coordinate of this Vector3f.
    /// </summary>
    public readonly float X;

    /// <summary>
    /// The y coordinate of this Vector3f.
    /// </summary>
    public readonly float Y;

    /// <summary>
    /// The z coordinate of this Vector3f.
    /// </summary>
    public readonly float Z;

    /// <summary>
    /// Returns a Vector3f with components 0, 0, 0.
    /// </summary>
    public static Vector3f Zero => _zeroVector;

    /// <summary>
    /// Returns a Vector3f with components 1, 1, 1.
    /// </summary>
    public static Vector3f One => _unitVector;

    /// <summary>
    /// Returns a Vector3f with components 1, 0, 0.
    /// </summary>
    public static Vector3f UnitX => _unitXVector;

    /// <summary>
    /// Returns a Vector3f with components 0, 1, 0.
    /// </summary>
    public static Vector3f UnitY => _unitYVector;

    /// <summary>
    /// Returns a Vector3f with components 0, 0, 1.
    /// </summary>
    public static Vector3f UnitZ => _unitZVector;

    internal string DebugDisplayString => $"{X} {Y} {Z}";

    /// <summary>
    /// Constructs a 3D vector with X, Y and Z from three values.
    /// </summary>
    /// <param name="x">The x coordinate in 3D space.</param>
    /// <param name="y">The y coordinate in 3D space.</param>
    /// <param name="z">The z coordinate in 3D space.</param>
    public Vector3f(float x, float y, float z)
    {
        X = x;
        Y = y;
        Z = z;
    }

    /// <summary>
    /// Constructs a 3D vector with X, Y and Z set to the same value.
    /// </summary>
    /// <param name="value">The x, y and z coordinates in 3D space.</param>
    public Vector3f(float value)
    {
        X = value;
        Y = value;
        Z = value;
    }

    /// <summary>
    /// Constructs a 3D vector from a Vector2f and a Z value.
    /// </summary>
    /// <param name="vector">The Vector2f containing x and y coordinates.</param>
    /// <param name="z">The z coordinate.</param>
    public Vector3f(Vector2f vector, float z)
    {
        X = vector.X;
        Y = vector.Y;
        Z = z;
    }

    /// <summary>
    /// Creates a Vector3f from a Vector3d using explicit conversion.
    /// </summary>
    /// <param name="vector">The Vector3d to convert.</param>
    public Vector3f(Vector3d vector)
    {
        X = (float)vector.X;
        Y = (float)vector.Y;
        Z = (float)vector.Z;
    }

    /// <summary>
    /// Implicit conversion from Vector3f to Vector3d.
    /// </summary>
    /// <param name="value">The Vector3f to convert.</param>
    public static implicit operator Vector3d(Vector3f value)
    {
        return new Vector3d(value.X, value.Y, value.Z);
    }

    /// <summary>
    /// Implicit conversion to monogame Vector3
    /// </summary>
    /// <param name="value">The Vector3f to convert.</param>
    public static implicit operator Microsoft.Xna.Framework.Vector3(Vector3f value)
    {
        return new Microsoft.Xna.Framework.Vector3(value.X, value.Y, value.Z);
    }

    /// <summary>
    /// Implicit conversion from monogame Vector3
    /// </summary>
    /// <param name="value">The Vector3f to convert.</param>
    public static implicit operator Vector3f(Microsoft.Xna.Framework.Vector3 value)
    {
        return new Vector3f(value.X, value.Y, value.Z);
    }

    /// <summary>
    /// Inverts values in the specified Vector3f.
    /// </summary>
    /// <param name="value">Source Vector3f.</param>
    /// <returns>Result of the inversion.</returns>
    public static Vector3f operator -(Vector3f value)
    {
        return new Vector3f(-value.X, -value.Y, -value.Z);
    }

    /// <summary>
    /// Adds two vectors.
    /// </summary>
    /// <param name="left">First source vector.</param>
    /// <param name="right">Second source vector.</param>
    /// <returns>Sum of the vectors.</returns>
    public static Vector3f operator +(Vector3f left, Vector3f right)
    {
        return new Vector3f(left.X + right.X, left.Y + right.Y, left.Z + right.Z);
    }

    /// <summary>
    /// Subtracts a vector from another vector.
    /// </summary>
    /// <param name="left">First source vector.</param>
    /// <param name="right">Second source vector to subtract from the first.</param>
    /// <returns>Result of the vector subtraction.</returns>
    public static Vector3f operator -(Vector3f left, Vector3f right)
    {
        return new Vector3f(left.X - right.X, left.Y - right.Y, left.Z - right.Z);
    }

    /// <summary>
    /// Multiplies the components of two vectors by each other.
    /// </summary>
    /// <param name="left">First source vector.</param>
    /// <param name="right">Second source vector.</param>
    /// <returns>Result of the vector multiplication.</returns>
    public static Vector3f operator *(Vector3f left, Vector3f right)
    {
        return new Vector3f(left.X * right.X, left.Y * right.Y, left.Z * right.Z);
    }

    /// <summary>
    /// Multiplies the components of vector by a scalar.
    /// </summary>
    /// <param name="value">Source vector.</param>
    /// <param name="scaleFactor">Scalar value.</param>
    /// <returns>Result of the vector multiplication with a scalar.</returns>
    public static Vector3f operator *(Vector3f value, float scaleFactor)
    {
        return new Vector3f(value.X * scaleFactor, value.Y * scaleFactor, value.Z * scaleFactor);
    }

    /// <summary>
    /// Multiplies the components of vector by a scalar.
    /// </summary>
    /// <param name="scaleFactor">Scalar value.</param>
    /// <param name="value">Source vector.</param>
    /// <returns>Result of the vector multiplication with a scalar.</returns>
    public static Vector3f operator *(float scaleFactor, Vector3f value)
    {
        return new Vector3f(value.X * scaleFactor, value.Y * scaleFactor, value.Z * scaleFactor);
    }

    /// <summary>
    /// Divides the components of a vector by the components of another vector.
    /// </summary>
    /// <param name="left">First source vector.</param>
    /// <param name="right">Divisor vector.</param>
    /// <returns>The result of dividing the vectors.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector3f operator /(Vector3f left, Vector3f right)
    {
        return new Vector3f(left.X / right.X, left.Y / right.Y, left.Z / right.Z);
    }

    /// <summary>
    /// Divides the components of a vector by a scalar.
    /// </summary>
    /// <param name="value">Source vector.</param>
    /// <param name="divider">Divisor scalar.</param>
    /// <returns>The result of dividing a vector by a scalar.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector3f operator /(Vector3f value, float divider)
    {
        float factor = 1.0f / divider;
        return new Vector3f(value.X * factor, value.Y * factor, value.Z * factor);
    }

    /// <summary>
    /// Compares whether two Vector3f instances are equal.
    /// </summary>
    /// <param name="left">First vector to compare.</param>
    /// <param name="right">Second vector to compare.</param>
    /// <returns>true if the instances are equal; false otherwise.</returns>
    public static bool operator ==(Vector3f left, Vector3f right)
    {
        return left.Equals(right);
    }

    /// <summary>
    /// Compares whether two Vector3f instances are not equal.
    /// </summary>
    /// <param name="left">First vector to compare.</param>
    /// <param name="right">Second vector to compare.</param>
    /// <returns>true if the instances are not equal; false otherwise.</returns>
    public static bool operator !=(Vector3f left, Vector3f right)
    {
        return !left.Equals(right);
    }

    /// <summary>
    /// Performs vector addition.
    /// </summary>
    /// <param name="left">First vector to add.</param>
    /// <param name="right">Second vector to add.</param>
    /// <returns>The result of the vector addition.</returns>
    public static Vector3f Add(Vector3f left, Vector3f right)
    {
        return left + right;
    }

    /// <summary>
    /// Performs vector addition, storing the result in the specified output parameter.
    /// </summary>
    /// <param name="left">First vector to add.</param>
    /// <param name="right">Second vector to add.</param>
    /// <param name="result">The result of the vector addition.</param>
    public static void Add(ref Vector3f left, ref Vector3f right, out Vector3f result)
    {
        result = left + right;
    }

    /// <summary>
    /// Returns the distance between two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The distance between two vectors.</returns>
    public static float Distance(Vector3f left, Vector3f right)
    {
        float dx = left.X - right.X;
        float dy = left.Y - right.Y;
        float dz = left.Z - right.Z;
        return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    /// <summary>
    /// Returns the distance between two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <param name="result">The distance between two vectors as an output parameter.</param>
    public static void Distance(ref Vector3f left, ref Vector3f right, out float result)
    {
        float dx = left.X - right.X;
        float dy = left.Y - right.Y;
        float dz = left.Z - right.Z;
        result = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    /// <summary>
    /// Returns the squared distance between two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The squared distance between two vectors.</returns>
    public static float DistanceSquared(Vector3f left, Vector3f right)
    {
        float dx = left.X - right.X;
        float dy = left.Y - right.Y;
        float dz = left.Z - right.Z;
        return dx * dx + dy * dy + dz * dz;
    }

    /// <summary>
    /// Returns the squared distance between two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <param name="result">The squared distance between two vectors as an output parameter.</param>
    public static void DistanceSquared(ref Vector3f left, ref Vector3f right, out float result)
    {
        float dx = left.X - right.X;
        float dy = left.Y - right.Y;
        float dz = left.Z - right.Z;
        result = dx * dx + dy * dy + dz * dz;
    }

    /// <summary>
    /// Returns a dot product of two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The dot product of two vectors.</returns>
    public static float Dot(Vector3f left, Vector3f right)
    {
        return left.X * right.X + left.Y * right.Y + left.Z * right.Z;
    }

    /// <summary>
    /// Returns a dot product of two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <param name="result">The dot product of two vectors as an output parameter.</param>
    public static void Dot(ref Vector3f left, ref Vector3f right, out float result)
    {
        result = left.X * right.X + left.Y * right.Y + left.Z * right.Z;
    }

    /// <summary>
    /// Returns a cross product of two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The cross product of two vectors.</returns>
    public static Vector3f Cross(Vector3f left, Vector3f right)
    {
        return new Vector3f(
            left.Y * right.Z - left.Z * right.Y,
            left.Z * right.X - left.X * right.Z,
            left.X * right.Y - left.Y * right.X
        );
    }

    /// <summary>
    /// Returns a cross product of two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <param name="result">The cross product of two vectors as an output parameter.</param>
    public static void Cross(ref Vector3f left, ref Vector3f right, out Vector3f result)
    {
        result = new Vector3f(
            left.Y * right.Z - left.Z * right.Y,
            left.Z * right.X - left.X * right.Z,
            left.X * right.Y - left.Y * right.X
        );
    }

    /// <summary>
    /// Compares whether current instance is equal to specified object.
    /// </summary>
    /// <param name="obj">The object to compare.</param>
    /// <returns>true if the instances are equal; false otherwise.</returns>
    public override bool Equals(object? obj)
    {
        return obj is Vector3f other && Equals(other);
    }

    /// <summary>
    /// Compares whether current instance is equal to specified Vector3f.
    /// </summary>
    /// <param name="other">The Vector3f to compare.</param>
    /// <returns>true if the instances are equal; false otherwise.</returns>
    public bool Equals(Vector3f other)
    {
        return X == other.X && Y == other.Y && Z == other.Z;
    }

    /// <summary>
    /// Gets the hash code of this Vector3f.
    /// </summary>
    /// <returns>Hash code of this Vector3f.</returns>
    public override int GetHashCode()
    {
        return HashCode.Combine(X, Y, Z);
    }

    /// <summary>
    /// Returns the length of this vector.
    /// </summary>
    /// <returns>The length of this vector.</returns>
    public float Length()
    {
        return (float)Math.Sqrt(X * X + Y * Y + Z * Z);
    }

    /// <summary>
    /// Returns the squared length of this vector.
    /// </summary>
    /// <returns>The squared length of this vector.</returns>
    public float LengthSquared()
    {
        return X * X + Y * Y + Z * Z;
    }

    /// <summary>
    /// Creates a new vector that contains linear interpolation of the specified vectors.
    /// </summary>
    /// <param name="start">The first vector.</param>
    /// <param name="end">The second vector.</param>
    /// <param name="amount">Weighting value (between 0.0 and 1.0).</param>
    /// <returns>The result of linear interpolation of the specified vectors.</returns>
    public static Vector3f Lerp(Vector3f start, Vector3f end, float amount)
    {
        return new Vector3f(
            start.X + (end.X - start.X) * amount,
            start.Y + (end.Y - start.Y) * amount,
            start.Z + (end.Z - start.Z) * amount
        );
    }

    /// <summary>
    /// Creates a new vector that contains linear interpolation of the specified vectors.
    /// </summary>
    /// <param name="start">The first vector.</param>
    /// <param name="end">The second vector.</param>
    /// <param name="amount">Weighting value (between 0.0 and 1.0).</param>
    /// <returns>The result of linear interpolation of the specified vectors.</returns>
    public static Vector3f Lerp(Vector3f start, Vector3f end, Vector3f amount)
    {
        return new Vector3f(
            start.X + (end.X - start.X) * amount.X,
            start.Y + (end.Y - start.Y) * amount.Y,
            start.Z + (end.Z - start.Z) * amount.Z
        );
    }

    /// <summary>
    /// Creates a new vector that contains linear interpolation of the specified vectors.
    /// </summary>
    /// <param name="start">The first vector.</param>
    /// <param name="end">The second vector.</param>
    /// <param name="amount">Weighting value (between 0.0 and 1.0).</param>
    /// <param name="result">The result of linear interpolation as an output parameter.</param>
    public static void Lerp(ref Vector3f start, ref Vector3f end, float amount, out Vector3f result)
    {
        result = new Vector3f(
            start.X + (end.X - start.X) * amount,
            start.Y + (end.Y - start.Y) * amount,
            start.Z + (end.Z - start.Z) * amount
        );
    }

    /// <summary>
    /// Creates a new vector that contains a maximal values from the two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The vector with maximal values from the two vectors.</returns>
    public static Vector3f Max(Vector3f left, Vector3f right)
    {
        return new Vector3f(
            Math.Max(left.X, right.X),
            Math.Max(left.Y, right.Y),
            Math.Max(left.Z, right.Z)
        );
    }

    /// <summary>
    /// Creates a new vector that contains a maximal values from the two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <param name="result">The vector with maximal values as an output parameter.</param>
    public static void Max(ref Vector3f left, ref Vector3f right, out Vector3f result)
    {
        result = new Vector3f(
            Math.Max(left.X, right.X),
            Math.Max(left.Y, right.Y),
            Math.Max(left.Z, right.Z)
        );
    }

    /// <summary>
    /// Creates a new vector that contains a minimal values from the two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The vector with minimal values from the two vectors.</returns>
    public static Vector3f Min(Vector3f left, Vector3f right)
    {
        return new Vector3f(
            Math.Min(left.X, right.X),
            Math.Min(left.Y, right.Y),
            Math.Min(left.Z, right.Z)
        );
    }

    /// <summary>
    /// Creates a new vector that contains a minimal values from the two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <param name="result">The vector with minimal values as an output parameter.</param>
    public static void Min(ref Vector3f left, ref Vector3f right, out Vector3f result)
    {
        result = new Vector3f(
            Math.Min(left.X, right.X),
            Math.Min(left.Y, right.Y),
            Math.Min(left.Z, right.Z)
        );
    }

    /// <summary>
    /// Creates a new vector that contains a normalized values from another vector.
    /// </summary>
    /// <param name="value">Source vector.</param>
    /// <returns>Unit vector.</returns>
    public static Vector3f Normalize(Vector3f value)
    {
        float length = value.Length();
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
    public static void Normalize(ref Vector3f value, out Vector3f result)
    {
        float length = value.Length();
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
    public static Vector3f Reflect(Vector3f vector, Vector3f normal)
    {
        float dot = Dot(vector, normal);
        return vector - (2.0f * dot) * normal;
    }

    /// <summary>
    /// Creates a new vector that contains reflect vector of the given vector and normal.
    /// </summary>
    /// <param name="vector">Source vector.</param>
    /// <param name="normal">Reflection normal.</param>
    /// <param name="result">Reflected vector as an output parameter.</param>
    public static void Reflect(ref Vector3f vector, ref Vector3f normal, out Vector3f result)
    {
        float dot = Dot(vector, normal);
        result = vector - (2.0f * dot) * normal;
    }

    /// <summary>
    /// Returns a string representation of this Vector3f.
    /// </summary>
    /// <returns>A string representation of this Vector3f.</returns>
    public override string ToString()
    {
        return $"{{X:{X} Y:{Y} Z:{Z}}}";
    }

    /// <summary>
    /// Deconstruction method for Vector3f.
    /// </summary>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    /// <param name="z">The z coordinate.</param>
    public void Deconstruct(out float x, out float y, out float z)
    {
        x = X;
        y = Y;
        z = Z;
    }

    public static vec3 Step(vec3 value, vec3 xyz)
    {
        return new vec3(
            value.X < xyz.X ? 1f : 0f,
            value.Y < xyz.Y ? 1f : 0f,
            value.Z < xyz.Z ? 1f : 0f
        );
    }

    public static explicit operator col(Vector3f self)
    {
        return new col(self.X, self.Y, self.Z);
    }

    public readonly Vector2f XY => new(X, Y);
    public readonly Vector2f YZ => new(Y, Z);
    public readonly Vector2f XZ => new(X, Z);

    public readonly Vector2f XX => new(X, X);
    public readonly Vector2f YY => new(Y, Y);
    public readonly Vector2f ZZ => new(Z, Z);
}