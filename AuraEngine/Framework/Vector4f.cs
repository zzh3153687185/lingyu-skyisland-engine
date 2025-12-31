using OpenTK.Mathematics;
using System;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace AuraEngine.Framework;

/// <summary>
/// Describes a 4D-vector using single precision floating-point numbers.
/// </summary>
[DebuggerDisplay("{DebugDisplayString,nq}")]
public readonly struct Vector4f : IEquatable<Vector4f>,
    IEqualityOperators<Vector4f, Vector4f, bool>,
    IAdditionOperators<Vector4f, Vector4f, Vector4f>,
    ISubtractionOperators<Vector4f, Vector4f, Vector4f>,
    IMultiplyOperators<Vector4f, Vector4f, Vector4f>,
    IMultiplyOperators<Vector4f, float, Vector4f>
{
    private static readonly Vector4f _zeroVector = new(0.0f, 0.0f, 0.0f, 0.0f);
    private static readonly Vector4f _unitVector = new(1.0f, 1.0f, 1.0f, 1.0f);
    private static readonly Vector4f _unitXVector = new(1.0f, 0.0f, 0.0f, 0.0f);
    private static readonly Vector4f _unitYVector = new(0.0f, 1.0f, 0.0f, 0.0f);
    private static readonly Vector4f _unitZVector = new(0.0f, 0.0f, 1.0f, 0.0f);
    private static readonly Vector4f _unitWVector = new(0.0f, 0.0f, 0.0f, 1.0f);

    /// <summary>
    /// The x coordinate of this Vector4f.
    /// </summary>
    public readonly float X;

    /// <summary>
    /// The y coordinate of this Vector4f.
    /// </summary>
    public readonly float Y;

    /// <summary>
    /// The z coordinate of this Vector4f.
    /// </summary>
    public readonly float Z;

    /// <summary>
    /// The w coordinate of this Vector4f.
    /// </summary>
    public readonly float W;

    /// <summary>
    /// Returns a Vector4f with components 0, 0, 0, 0.
    /// </summary>
    public static Vector4f Zero => _zeroVector;

    /// <summary>
    /// Returns a Vector4f with components 1, 1, 1, 1.
    /// </summary>
    public static Vector4f One => _unitVector;

    /// <summary>
    /// Returns a Vector4f with components 1, 0, 0, 0.
    /// </summary>
    public static Vector4f UnitX => _unitXVector;

    /// <summary>
    /// Returns a Vector4f with components 0, 1, 0, 0.
    /// </summary>
    public static Vector4f UnitY => _unitYVector;

    /// <summary>
    /// Returns a Vector4f with components 0, 0, 1, 0.
    /// </summary>
    public static Vector4f UnitZ => _unitZVector;

    /// <summary>
    /// Returns a Vector4f with components 0, 0, 0, 1.
    /// </summary>
    public static Vector4f UnitW => _unitWVector;

    internal string DebugDisplayString => $"{X} {Y} {Z} {W}";

    /// <summary>
    /// Constructs a 4D vector with X, Y, Z and W from four values.
    /// </summary>
    /// <param name="x">The x coordinate in 4D space.</param>
    /// <param name="y">The y coordinate in 4D space.</param>
    /// <param name="z">The z coordinate in 4D space.</param>
    /// <param name="w">The w coordinate in 4D space.</param>
    public Vector4f(float x, float y, float z, float w)
    {
        X = x;
        Y = y;
        Z = z;
        W = w;
    }

    /// <summary>
    /// Constructs a 4D vector with X, Y, Z and W set to the same value.
    /// </summary>
    /// <param name="value">The x, y, z and w coordinates in 4D space.</param>
    public Vector4f(float value)
    {
        X = value;
        Y = value;
        Z = value;
        W = value;
    }

    /// <summary>
    /// Constructs a 4D vector from a Vector2f and Z, W values.
    /// </summary>
    /// <param name="vector">The Vector2f containing x and y coordinates.</param>
    /// <param name="z">The z coordinate.</param>
    /// <param name="w">The w coordinate.</param>
    public Vector4f(Vector2f vector, float z, float w)
    {
        X = vector.X;
        Y = vector.Y;
        Z = z;
        W = w;
    }

    /// <summary>
    /// Constructs a 4D vector from two Vector2f values
    /// </summary>
    /// <param name="vectorXY">The Vector2f containing x and y coordinates.</param> 
    /// <param name="vectorXY">The Vector2f containing z and w coordinates.</param> 
    public Vector4f(Vector2f vectorXY, Vector2f vectorZW)
    {
        X = vectorXY.X;
        Y = vectorXY.Y; 
        Z = vectorZW.X;
        W = vectorZW.Y;
    }

    /// <summary>
    /// Constructs a 4D vector from a Vector3f and a W value.
    /// </summary>
    /// <param name="vector">The Vector3f containing x, y and z coordinates.</param>
    /// <param name="w">The w coordinate.</param>
    public Vector4f(Vector3f vector, float w)
    {
        X = vector.X;
        Y = vector.Y;
        Z = vector.Z;
        W = w;
    }

    /// <summary>
    /// Creates a Vector4f from a Vector4d using explicit conversion.
    /// </summary>
    /// <param name="vector">The Vector4d to convert.</param>
    public Vector4f(Vector4d vector)
    {
        X = (float)vector.X;
        Y = (float)vector.Y;
        Z = (float)vector.Z;
        W = (float)vector.W;
    }

    /// <summary>
    /// Implicit conversion from Vector4f to Vector4d.
    /// </summary>
    /// <param name="value">The Vector4f to convert.</param>
    public static implicit operator Vector4d(Vector4f value)
    {
        return new Vector4d(value.X, value.Y, value.Z, value.W);
    }

    /// <summary>
    /// Implicit conversion from Vector4f to Vector4d.
    /// </summary>
    /// <param name="value">The Vector4f to convert.</param>
    public static implicit operator Vector4f(col value)
    {
        return new Vector4f(value.R / 255f, value.G / 255f, value.B / 255f, value.A / 255f);
    }

    /// <summary>
    /// Inverts values in the specified Vector4f.
    /// </summary>
    /// <param name="value">Source Vector4f.</param>
    /// <returns>Result of the inversion.</returns>
    public static Vector4f operator -(Vector4f value)
    {
        return new Vector4f(-value.X, -value.Y, -value.Z, -value.W);
    }

    /// <summary>
    /// Adds two vectors.
    /// </summary>
    /// <param name="left">First source vector.</param>
    /// <param name="right">Second source vector.</param>
    /// <returns>Sum of the vectors.</returns>
    public static Vector4f operator +(Vector4f left, Vector4f right)
    {
        return new Vector4f(left.X + right.X, left.Y + right.Y, left.Z + right.Z, left.W + right.W);
    }

    /// <summary>
    /// Subtracts a vector from another vector.
    /// </summary>
    /// <param name="left">First source vector.</param>
    /// <param name="right">Second source vector to subtract from the first.</param>
    /// <returns>Result of the vector subtraction.</returns>
    public static Vector4f operator -(Vector4f left, Vector4f right)
    {
        return new Vector4f(left.X - right.X, left.Y - right.Y, left.Z - right.Z, left.W - right.W);
    }

    /// <summary>
    /// Multiplies the components of two vectors by each other.
    /// </summary>
    /// <param name="left">First source vector.</param>
    /// <param name="right">Second source vector.</param>
    /// <returns>Result of the vector multiplication.</returns>
    public static Vector4f operator *(Vector4f left, Vector4f right)
    {
        return new Vector4f(left.X * right.X, left.Y * right.Y, left.Z * right.Z, left.W * right.W);
    }

    /// <summary>
    /// Multiplies the components of vector by a scalar.
    /// </summary>
    /// <param name="value">Source vector.</param>
    /// <param name="scaleFactor">Scalar value.</param>
    /// <returns>Result of the vector multiplication with a scalar.</returns>
    public static Vector4f operator *(Vector4f value, float scaleFactor)
    {
        return new Vector4f(value.X * scaleFactor, value.Y * scaleFactor, value.Z * scaleFactor, value.W * scaleFactor);
    }

    /// <summary>
    /// Multiplies the components of vector by a scalar.
    /// </summary>
    /// <param name="scaleFactor">Scalar value.</param>
    /// <param name="value">Source vector.</param>
    /// <returns>Result of the vector multiplication with a scalar.</returns>
    public static Vector4f operator *(float scaleFactor, Vector4f value)
    {
        return new Vector4f(value.X * scaleFactor, value.Y * scaleFactor, value.Z * scaleFactor, value.W * scaleFactor);
    }

    /// <summary>
    /// Divides the components of a vector by the components of another vector.
    /// </summary>
    /// <param name="left">First source vector.</param>
    /// <param name="right">Divisor vector.</param>
    /// <returns>The result of dividing the vectors.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4f operator /(Vector4f left, Vector4f right)
    {
        return new Vector4f(left.X / right.X, left.Y / right.Y, left.Z / right.Z, left.W / right.W);
    }

    /// <summary>
    /// Divides the components of a vector by a scalar.
    /// </summary>
    /// <param name="value">Source vector.</param>
    /// <param name="divider">Divisor scalar.</param>
    /// <returns>The result of dividing a vector by a scalar.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4f operator /(Vector4f value, float divider)
    {
        float factor = 1.0f / divider;
        return new Vector4f(value.X * factor, value.Y * factor, value.Z * factor, value.W * factor);
    }

    /// <summary>
    /// Compares whether two Vector4f instances are equal.
    /// </summary>
    /// <param name="left">First vector to compare.</param>
    /// <param name="right">Second vector to compare.</param>
    /// <returns>true if the instances are equal; false otherwise.</returns>
    public static bool operator ==(Vector4f left, Vector4f right)
    {
        return left.Equals(right);
    }

    /// <summary>
    /// Compares whether two Vector4f instances are not equal.
    /// </summary>
    /// <param name="left">First vector to compare.</param>
    /// <param name="right">Second vector to compare.</param>
    /// <returns>true if the instances are not equal; false otherwise.</returns>
    public static bool operator !=(Vector4f left, Vector4f right)
    {
        return !left.Equals(right);
    }

    /// <summary>
    /// Performs vector addition.
    /// </summary>
    /// <param name="left">First vector to add.</param>
    /// <param name="right">Second vector to add.</param>
    /// <returns>The result of the vector addition.</returns>
    public static Vector4f Add(Vector4f left, Vector4f right)
    {
        return left + right;
    }

    /// <summary>
    /// Performs vector addition, storing the result in the specified output parameter.
    /// </summary>
    /// <param name="left">First vector to add.</param>
    /// <param name="right">Second vector to add.</param>
    /// <param name="result">The result of the vector addition.</param>
    public static void Add(ref Vector4f left, ref Vector4f right, out Vector4f result)
    {
        result = left + right;
    }

    /// <summary>
    /// Returns the distance between two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The distance between two vectors.</returns>
    public static float Distance(Vector4f left, Vector4f right)
    {
        float dx = left.X - right.X;
        float dy = left.Y - right.Y;
        float dz = left.Z - right.Z;
        float dw = left.W - right.W;
        return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz + dw * dw);
    }

    /// <summary>
    /// Returns the distance between two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <param name="result">The distance between two vectors as an output parameter.</param>
    public static void Distance(ref Vector4f left, ref Vector4f right, out float result)
    {
        float dx = left.X - right.X;
        float dy = left.Y - right.Y;
        float dz = left.Z - right.Z;
        float dw = left.W - right.W;
        result = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz + dw * dw);
    }

    /// <summary>
    /// Returns the squared distance between two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The squared distance between two vectors.</returns>
    public static float DistanceSquared(Vector4f left, Vector4f right)
    {
        float dx = left.X - right.X;
        float dy = left.Y - right.Y;
        float dz = left.Z - right.Z;
        float dw = left.W - right.W;
        return dx * dx + dy * dy + dz * dz + dw * dw;
    }

    /// <summary>
    /// Returns the squared distance between two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <param name="result">The squared distance between two vectors as an output parameter.</param>
    public static void DistanceSquared(ref Vector4f left, ref Vector4f right, out float result)
    {
        float dx = left.X - right.X;
        float dy = left.Y - right.Y;
        float dz = left.Z - right.Z;
        float dw = left.W - right.W;
        result = dx * dx + dy * dy + dz * dz + dw * dw;
    }

    /// <summary>
    /// Returns a dot product of two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The dot product of two vectors.</returns>
    public static float Dot(Vector4f left, Vector4f right)
    {
        return left.X * right.X + left.Y * right.Y + left.Z * right.Z + left.W * right.W;
    }

    /// <summary>
    /// Returns a dot product of two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <param name="result">The dot product of two vectors as an output parameter.</param>
    public static void Dot(ref Vector4f left, ref Vector4f right, out float result)
    {
        result = left.X * right.X + left.Y * right.Y + left.Z * right.Z + left.W * right.W;
    }

    /// <summary>
    /// Compares whether current instance is equal to specified object.
    /// </summary>
    /// <param name="obj">The object to compare.</param>
    /// <returns>true if the instances are equal; false otherwise.</returns>
    public override bool Equals(object? obj)
    {
        return obj is Vector4f other && Equals(other);
    }

    /// <summary>
    /// Compares whether current instance is equal to specified Vector4f.
    /// </summary>
    /// <param name="other">The Vector4f to compare.</param>
    /// <returns>true if the instances are equal; false otherwise.</returns>
    public bool Equals(Vector4f other)
    {
        return X == other.X && Y == other.Y && Z == other.Z && W == other.W;
    }

    /// <summary>
    /// Gets the hash code of this Vector4f.
    /// </summary>
    /// <returns>Hash code of this Vector4f.</returns>
    public override int GetHashCode()
    {
        return HashCode.Combine(X, Y, Z, W);
    }

    /// <summary>
    /// Returns the length of this vector.
    /// </summary>
    /// <returns>The length of this vector.</returns>
    public float Length()
    {
        return (float)Math.Sqrt(X * X + Y * Y + Z * Z + W * W);
    }

    /// <summary>
    /// Returns the squared length of this vector.
    /// </summary>
    /// <returns>The squared length of this vector.</returns>
    public float LengthSquared()
    {
        return X * X + Y * Y + Z * Z + W * W;
    }

    /// <summary>
    /// Creates a new vector that contains linear interpolation of the specified vectors.
    /// </summary>
    /// <param name="start">The first vector.</param>
    /// <param name="end">The second vector.</param>
    /// <param name="amount">Weighting value (between 0.0 and 1.0).</param>
    /// <returns>The result of linear interpolation of the specified vectors.</returns>
    public static Vector4f Lerp(Vector4f start, Vector4f end, float amount)
    {
        return new Vector4f(
            start.X + (end.X - start.X) * amount,
            start.Y + (end.Y - start.Y) * amount,
            start.Z + (end.Z - start.Z) * amount,
            start.W + (end.W - start.W) * amount
        );
    }

    /// <summary>
    /// Creates a new vector that contains linear interpolation of the specified vectors.
    /// </summary>
    /// <param name="start">The first vector.</param>
    /// <param name="end">The second vector.</param>
    /// <param name="amount">Weighting value (between 0.0 and 1.0).</param>
    /// <param name="result">The result of linear interpolation as an output parameter.</param>
    public static void Lerp(ref Vector4f start, ref Vector4f end, float amount, out Vector4f result)
    {
        result = new Vector4f(
            start.X + (end.X - start.X) * amount,
            start.Y + (end.Y - start.Y) * amount,
            start.Z + (end.Z - start.Z) * amount,
            start.W + (end.W - start.W) * amount
        );
    }

    /// <summary>
    /// Creates a new vector that contains a maximal values from the two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The vector with maximal values from the two vectors.</returns>
    public static Vector4f Max(Vector4f left, Vector4f right)
    {
        return new Vector4f(
            Math.Max(left.X, right.X),
            Math.Max(left.Y, right.Y),
            Math.Max(left.Z, right.Z),
            Math.Max(left.W, right.W)
        );
    }

    /// <summary>
    /// Creates a new vector that contains a maximal values from the two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <param name="result">The vector with maximal values as an output parameter.</param>
    public static void Max(ref Vector4f left, ref Vector4f right, out Vector4f result)
    {
        result = new Vector4f(
            Math.Max(left.X, right.X),
            Math.Max(left.Y, right.Y),
            Math.Max(left.Z, right.Z),
            Math.Max(left.W, right.W)
        );
    }

    /// <summary>
    /// Creates a new vector that contains a minimal values from the two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The vector with minimal values from the two vectors.</returns>
    public static Vector4f Min(Vector4f left, Vector4f right)
    {
        return new Vector4f(
            Math.Min(left.X, right.X),
            Math.Min(left.Y, right.Y),
            Math.Min(left.Z, right.Z),
            Math.Min(left.W, right.W)
        );
    }

    /// <summary>
    /// Creates a new vector that contains a minimal values from the two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <param name="result">The vector with minimal values as an output parameter.</param>
    public static void Min(ref Vector4f left, ref Vector4f right, out Vector4f result)
    {
        result = new Vector4f(
            Math.Min(left.X, right.X),
            Math.Min(left.Y, right.Y),
            Math.Min(left.Z, right.Z),
            Math.Min(left.W, right.W)
        );
    }

    /// <summary>
    /// Creates a new vector that contains a normalized values from another vector.
    /// </summary>
    /// <param name="value">Source vector.</param>
    /// <returns>Unit vector.</returns>
    public static Vector4f Normalize(Vector4f value)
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
    public static void Normalize(ref Vector4f value, out Vector4f result)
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
    public static Vector4f Reflect(Vector4f vector, Vector4f normal)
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
    public static void Reflect(ref Vector4f vector, ref Vector4f normal, out Vector4f result)
    {
        float dot = Dot(vector, normal);
        result = vector - (2.0f * dot) * normal;
    }

    /// <summary>
    /// Returns a string representation of this Vector4f.
    /// </summary>
    /// <returns>A string representation of this Vector4f.</returns>
    public override string ToString()
    {
        return $"{{X:{X} Y:{Y} Z:{Z} W:{W}}}";
    }

    /// <summary>
    /// Deconstruction method for Vector4f.
    /// </summary>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    /// <param name="z">The z coordinate.</param>
    /// <param name="w">The w coordinate.</param>
    public void Deconstruct(out float x, out float y, out float z, out float w)
    {
        x = X;
        y = Y;
        z = Z;
        w = W;
    }

    /// <summary>
    /// Creates a new Vector4f from a Vector2f and Z, W values.
    /// </summary>
    /// <param name="vector">The Vector2f containing x and y coordinates.</param>
    /// <param name="z">The z coordinate.</param>
    /// <param name="w">The w coordinate.</param>
    /// <returns>A new Vector4f.</returns>
    public static Vector4f FromVector2f(Vector2f vector, float z = 0.0f, float w = 0.0f)
    {
        return new Vector4f(vector.X, vector.Y, z, w);
    }

    /// <summary>
    /// Creates a new Vector4f from a Vector3f and a W value.
    /// </summary>
    /// <param name="vector">The Vector3f containing x, y and z coordinates.</param>
    /// <param name="w">The w coordinate.</param>
    /// <returns>A new Vector4f.</returns>
    public static Vector4f FromVector3f(Vector3f vector, float w = 0.0f)
    {
        return new Vector4f(vector.X, vector.Y, vector.Z, w);
    }
     
    public static explicit operator col(Vector4f self)
    {
        return new col(self.X, self.Y, self.Z, self.W);
    }

    /// <summary>
    /// Returns a Vector3f containing the X, Y and Z components of this Vector4f divided by W.
    /// This is useful for converting homogeneous coordinates to 3D coordinates.
    /// </summary>
    /// <returns>A Vector3f containing the normalized X, Y and Z components.</returns>
    /// <exception cref="InvalidOperationException">Thrown when W is zero.</exception>
    public Vector3f HomogeneousDivide()
    {
        if (W == 0.0f)
        {
            throw new InvalidOperationException("Cannot divide by zero. W component is zero.");
        }

        float invW = 1.0f / W;
        return new Vector3f(X * invW, Y * invW, Z * invW);
    }

    /// <summary>
    /// Returns a Vector3f containing the X, Y and Z components of this Vector4f divided by W.
    /// This is useful for converting homogeneous coordinates to 3D coordinates.
    /// </summary>
    /// <param name="result">The normalized Vector3f as an output parameter.</param>
    /// <returns>True if the division was successful; false if W is zero.</returns>
    public bool TryHomogeneousDivide(out Vector3f result)
    {
        if (W == 0.0f)
        {
            result = Vector3f.Zero;
            return false;
        }

        float invW = 1.0f / W;
        result = new Vector3f(X * invW, Y * invW, Z * invW);
        return true;
    }

    public readonly Vector3f XYZ => new(X, Y, Z);
}