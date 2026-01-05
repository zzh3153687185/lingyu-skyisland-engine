using Microsoft.Xna.Framework;
using System;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace AuraEngine.Framework;

/// <summary>
/// Describes a 2D-vector using single precision floating-point numbers.
/// </summary>
[
    DebuggerDisplay("{DebugDisplayString,nq}"), 
    JsonConverter(typeof(Vector2JsonConverter))
]
public readonly struct Vector2f : IEquatable<Vector2f>,
    IEqualityOperators<Vector2f, Vector2f, bool>,
    IAdditionOperators<Vector2f, Vector2f, Vector2f>,
    ISubtractionOperators<Vector2f, Vector2f, Vector2f>,
    IMultiplyOperators<Vector2f, Vector2f, Vector2f>,
    IMultiplyOperators<Vector2f, float, Vector2f>
{
    private static readonly Vector2f _zeroVector = new(0.0f, 0.0f);
    private static readonly Vector2f _unitVector = new(1.0f, 1.0f);
    private static readonly Vector2f _unitXVector = new(1.0f, 0.0f);
    private static readonly Vector2f _unitYVector = new(0.0f, 1.0f);

    /// <summary>
    /// The x coordinate of this Vector2f.
    /// </summary>
    public readonly float X;

    /// <summary>
    /// The y coordinate of this Vector2f.
    /// </summary>
    public readonly float Y;

    /// <summary>
    /// Returns a Vector2f with components 0, 0.
    /// </summary>
    public static Vector2f Zero => _zeroVector;

    /// <summary>
    /// Returns a Vector2f with components 1, 1.
    /// </summary>
    public static Vector2f One => _unitVector;

    /// <summary>
    /// Returns a Vector2f with components 1, 0.
    /// </summary>
    public static Vector2f UnitX => _unitXVector;

    /// <summary>
    /// Returns a Vector2f with components 0, 1.
    /// </summary>
    public static Vector2f UnitY => _unitYVector;

    internal string DebugDisplayString => $"{this.X} {this.Y}";

    /// <summary>
    /// Constructs a 2D vector with X and Y from two values.
    /// </summary>
    /// <param name="x">The x coordinate in 2D space.</param>
    /// <param name="y">The y coordinate in 2D space.</param>
    public Vector2f(float x, float y)
    {
        this.X = x;
        this.Y = y;
    }

    /// <summary>
    /// Constructs a 2D vector with X and Y set to the same value.
    /// </summary>
    /// <param name="value">The x and y coordinates in 2D space.</param>
    public Vector2f(float value)
    {
        this.X = value;
        this.Y = value;
    }

    /// <summary>
    /// Creates a Vector2f from a Vector2d using explicit conversion.
    /// </summary>
    /// <param name="vector">The Vector2d to convert.</param>
    public Vector2f(Vector2d vector)
    {
        this.X = (float)vector.X;
        this.Y = (float)vector.Y;
    }

    /// <summary>
    /// Implicit conversion from Vector2f to Vector2d.
    /// </summary>
    /// <param name="value">The Vector2f to convert.</param>
    public static implicit operator Vector2d(Vector2f value)
    {
        return new Vector2d(value.X, value.Y);
    }

    /// <summary>
    /// Implicit conversion from monogame Vector2f.
    /// </summary>
    /// <param name="value">The Vector2f to convert.</param>
    public static implicit operator Vector2f(Microsoft.Xna.Framework.Vector2 value)
    {
        return new Vector2f(value.X, value.Y);
    }

    /// <summary>
    /// Implicit conversion to monogame Vector2f.
    /// </summary>
    /// <param name="value">The Vector2f to convert.</param>
    public static implicit operator Microsoft.Xna.Framework.Vector2(Vector2f value)
    {
        return new Microsoft.Xna.Framework.Vector2(value.X, value.Y);
    }

    /// <summary>
    /// Inverts values in the specified Vector2f.
    /// </summary>
    /// <param name="value">Source Vector2f.</param>
    /// <returns>Result of the inversion.</returns>
    public static Vector2f operator -(Vector2f value)
    {
        return new Vector2f(-value.X, -value.Y);
    }

    /// <summary>
    /// Adds two vectors.
    /// </summary>
    /// <param name="left">First source vector.</param>
    /// <param name="right">Second source vector.</param>
    /// <returns>Sum of the vectors.</returns>
    public static Vector2f operator +(Vector2f left, Vector2f right)
    {
        return new Vector2f(left.X + right.X, left.Y + right.Y);
    }

    /// <summary>
    /// Subtracts a vector from another vector.
    /// </summary>
    /// <param name="left">First source vector.</param>
    /// <param name="right">Second source vector to subtract from the first.</param>
    /// <returns>Result of the vector subtraction.</returns>
    public static Vector2f operator -(Vector2f left, Vector2f right)
    {
        return new Vector2f(left.X - right.X, left.Y - right.Y);
    }

    /// <summary>
    /// Multiplies the components of two vectors by each other.
    /// </summary>
    /// <param name="left">First source vector.</param>
    /// <param name="right">Second source vector.</param>
    /// <returns>Result of the vector multiplication.</returns>
    public static Vector2f operator *(Vector2f left, Vector2f right)
    {
        return new Vector2f(left.X * right.X, left.Y * right.Y);
    }

    /// <summary>
    /// Multiplies the components of vector by a scalar.
    /// </summary>
    /// <param name="value">Source vector.</param>
    /// <param name="scaleFactor">Scalar value.</param>
    /// <returns>Result of the vector multiplication with a scalar.</returns>
    public static Vector2f operator *(Vector2f value, float scaleFactor)
    {
        return new Vector2f(value.X * scaleFactor, value.Y * scaleFactor);
    }

    /// <summary>
    /// Multiplies the components of vector by a scalar.
    /// </summary>
    /// <param name="scaleFactor">Scalar value.</param>
    /// <param name="value">Source vector.</param>
    /// <returns>Result of the vector multiplication with a scalar.</returns>
    public static Vector2f operator *(float scaleFactor, Vector2f value)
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
    public static Vector2f operator /(Vector2f left, Vector2f right)
    {
        return new Vector2f(left.X / right.X, left.Y / right.Y);
    }

    /// <summary>
    /// Divides the components of a vector by a scalar.
    /// </summary>
    /// <param name="value">Source vector.</param>
    /// <param name="divider">Divisor scalar.</param>
    /// <returns>The result of dividing a vector by a scalar.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector2f operator /(Vector2f value, float divider)
    {
        float factor = 1.0f / divider;
        return new Vector2f(value.X * factor, value.Y * factor);
    }

    /// <summary>
    /// Compares whether two Vector2f instances are equal.
    /// </summary>
    /// <param name="left">First vector to compare.</param>
    /// <param name="right">Second vector to compare.</param>
    /// <returns>true if the instances are equal; false otherwise.</returns>
    public static bool operator ==(Vector2f left, Vector2f right)
    {
        return left.Equals(right);
    }

    /// <summary>
    /// Compares whether two Vector2f instances are not equal.
    /// </summary>
    /// <param name="left">First vector to compare.</param>
    /// <param name="right">Second vector to compare.</param>
    /// <returns>true if the instances are not equal; false otherwise.</returns>
    public static bool operator !=(Vector2f left, Vector2f right)
    {
        return !left.Equals(right);
    }

    /// <summary>
    /// Performs vector addition.
    /// </summary>
    /// <param name="left">First vector to add.</param>
    /// <param name="right">Second vector to add.</param>
    /// <returns>The result of the vector addition.</returns>
    public static Vector2f Add(Vector2f left, Vector2f right)
    {
        return left + right;
    }

    /// <summary>
    /// Performs vector addition, storing the result in the specified output parameter.
    /// </summary>
    /// <param name="left">First vector to add.</param>
    /// <param name="right">Second vector to add.</param>
    /// <param name="result">The result of the vector addition.</param>
    public static void Add(ref Vector2f left, ref Vector2f right, out Vector2f result)
    {
        result = left + right;
    }

    /// <summary>
    /// Returns the distance between two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The distance between two vectors.</returns>
    public static float Distance(Vector2f left, Vector2f right)
    {
        float dx = left.X - right.X;
        float dy = left.Y - right.Y;
        return (float)Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>
    /// Returns the distance between two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <param name="result">The distance between two vectors as an output parameter.</param>
    public static void Distance(ref Vector2f left, ref Vector2f right, out float result)
    {
        float dx = left.X - right.X;
        float dy = left.Y - right.Y;
        result = (float)Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>
    /// Returns the squared distance between two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The squared distance between two vectors.</returns>
    public static float DistanceSquared(Vector2f left, Vector2f right)
    {
        float dx = left.X - right.X;
        float dy = left.Y - right.Y;
        return dx * dx + dy * dy;
    }

    /// <summary>
    /// Returns the squared distance between two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <param name="result">The squared distance between two vectors as an output parameter.</param>
    public static void DistanceSquared(ref Vector2f left, ref Vector2f right, out float result)
    {
        float dx = left.X - right.X;
        float dy = left.Y - right.Y;
        result = dx * dx + dy * dy;
    }

    /// <summary>
    /// Returns a dot product of two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The dot product of two vectors.</returns>
    public static float Dot(Vector2f left, Vector2f right)
    {
        return left.X * right.X + left.Y * right.Y;
    }

    /// <summary>
    /// Returns a dot product of two vectors.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <param name="result">The dot product of two vectors as an output parameter.</param>
    public static void Dot(ref Vector2f left, ref Vector2f right, out float result)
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
        return obj is Vector2f other && this.Equals(other);
    }

    /// <summary>
    /// Compares whether current instance is equal to specified Vector2f.
    /// </summary>
    /// <param name="other">The Vector2f to compare.</param>
    /// <returns>true if the instances are equal; false otherwise.</returns>
    public bool Equals(Vector2f other)
    {
        return this.X == other.X && this.Y == other.Y;
    }

    /// <summary>
    /// Gets the hash code of this Vector2f.
    /// </summary>
    /// <returns>Hash code of this Vector2f.</returns>
    public override int GetHashCode()
    {
        return HashCode.Combine(this.X, this.Y);
    }

    /// <summary>
    /// Returns the length of this vector.
    /// </summary>
    /// <returns>The length of this vector.</returns>
    public float Length()
    {
        return (float)Math.Sqrt(this.X * this.X + this.Y * this.Y);
    }

    /// <summary>
    /// Returns the squared length of this vector.
    /// </summary>
    /// <returns>The squared length of this vector.</returns>
    public float LengthSquared()
    {
        return this.X * this.X + this.Y * this.Y;
    }

    /// <summary>
    /// Creates a new vector that contains linear interpolation of the specified vectors.
    /// </summary>
    /// <param name="start">The first vector.</param>
    /// <param name="end">The second vector.</param>
    /// <param name="amount">Weighting value (between 0.0 and 1.0).</param>
    /// <returns>The result of linear interpolation of the specified vectors.</returns>
    public static Vector2f Lerp(Vector2f start, Vector2f end, float amount)
    {
        return new Vector2f(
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
    public static void Lerp(ref Vector2f start, ref Vector2f end, float amount, out Vector2f result)
    {
        result = new Vector2f(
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
    public static Vector2f Max(Vector2f left, Vector2f right)
    {
        return new Vector2f(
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
    public static void Max(ref Vector2f left, ref Vector2f right, out Vector2f result)
    {
        result = new Vector2f(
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
    public static Vector2f Min(Vector2f left, Vector2f right)
    {
        return new Vector2f(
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
    public static void Min(ref Vector2f left, ref Vector2f right, out Vector2f result)
    {
        result = new Vector2f(
            Math.Min(left.X, right.X),
            Math.Min(left.Y, right.Y)
        );
    }

    /// <summary>
    /// Creates a new vector that contains a normalized values from another vector.
    /// </summary>
    /// <param name="value">Source vector.</param>
    /// <returns>Unit vector.</returns>
    public static Vector2f Normalize(Vector2f value)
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
    public static void Normalize(ref Vector2f value, out Vector2f result)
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
    public static Vector2f Reflect(Vector2f vector, Vector2f normal)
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
    public static void Reflect(ref Vector2f vector, ref Vector2f normal, out Vector2f result)
    {
        float dot = Dot(vector, normal);
        result = vector - (2.0f * dot) * normal;
    }

    /// <summary>
    /// Returns a string representation of this Vector2f.
    /// </summary>
    /// <returns>A string representation of this Vector2f.</returns>
    public override string ToString()
    {
        return $"{{X:{this.X} Y:{this.Y}}}";
    }

    /// <summary>
    /// Rotates a vector by the specified number of radians.
    /// </summary>
    /// <param name="value">The vector to be rotated.</param>
    /// <param name="radians">The amount to rotate the vector.</param>
    /// <returns>A rotated copy of value.</returns>
    public static Vector2f Rotate(Vector2f value, float radians)
    {
        float cos = (float)Math.Cos(radians);
        float sin = (float)Math.Sin(radians);
        return new Vector2f(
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
    public static Vector2f RotateAround(Vector2f value, Vector2f origin, float radians)
    {
        return Rotate(value - origin, radians) + origin;
    }

    /// <summary>
    /// Deconstruction method for Vector2f.
    /// </summary>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    public void Deconstruct(out float x, out float y)
    {
        x = this.X;
        y = this.Y;
    }

    public static Vector2f Transform(Vector2f position, Matrix matrix)
    {
        return new Vector2f(position.X * matrix.M11 + position.Y * matrix.M21 + matrix.M41, position.X * matrix.M12 + position.Y * matrix.M22 + matrix.M42);
    }

    public static Vector2i32 Floor(Vector2f position)
    {
        return new Vector2i32((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y));
    }

    public static Vector2f operator *(Vector2f left, Matrix matrix)
    {
        return Vector2f.Transform(left, matrix);
    }

    public readonly Vector2f XX => new(this.X, this.X);
    public readonly Vector2f YX => new(this.Y, this.X);
    public readonly Vector2f YY => new(this.Y, this.Y);

    public readonly Vector3f YYY => new(this.Y, this.Y, this.Y);
    public readonly Vector3f XYY => new(this.X, this.Y, this.Y);
    public readonly Vector3f XXY => new(this.X, this.X, this.Y);
    public readonly Vector3f XXX => new(this.X, this.X, this.X);
}
