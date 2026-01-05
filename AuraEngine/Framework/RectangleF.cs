using Microsoft.Xna.Framework;
using System;
using System.Runtime.CompilerServices;

namespace AuraEngine.Framework
{
    public readonly struct RectangleF(float X, float Y, float Width, float Height)
    {
        public override string ToString()
        {
            return $"[rectf] ({this.X:F1}, {this.Y:F1}) ~ ({this.Right:F1}, {this.Bottom:F1})";
        }

        public static readonly RectangleF Infinity = new(-99999f, -99999f, float.MaxValue, float.MaxValue);

        public readonly float Width { get; } = Width;
        public readonly float Height { get; } = Height;
        public readonly float X { get; } = X;
        public readonly float Y { get; } = Y;

        /// <summary>
        /// Get the 4 vertexs of this rectangle.
        /// </summary>
        /// <returns>[0]: top left, [1]: top right, [2]: bottom right, [3]: bottom left</returns>
        public readonly vec2[] GetVertexs()
        {
            return [new(this.Left, this.Top), new(this.Right, this.Top), new(this.Right, this.Bottom), new(this.Left, this.Bottom)];
        }

        /// <summary>
        /// Get the i-th vertex of this rectangle. Automatically module 4 for index.
        /// </summary>
        /// <param name="index"></param>
        /// <returns>[0]: top left, [1]: top right, [2]: bottom right, [3]: bottom left</returns>
        public readonly vec2 this[int index]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                index ^= (index >> 1) & 1;
                return new vec2(
                    (index & 0b1) == 0 ? this.Left : this.Right,
                    (index & 0b10) == 0 ? this.Top : this.Bottom
                );
            }
        }

        public RectangleF(vec2 pos, vec2 size) : this(pos.X, pos.Y, size.X, size.Y) { }
        public RectangleF(Rectangle rec) : this(rec.X, rec.Y, rec.Width, rec.Height) { }

        public readonly vec2 GetCentre()
        {
            return new vec2(this.X + this.Width / 2, this.Y + this.Height / 2);
        }

        public readonly bool Intersects(RectangleF collideRectAno)
        {
            vec2 C1 = this.GetCentre(), C2 = collideRectAno.GetCentre();
            float X_Max = this.Width / 2 + collideRectAno.Width / 2;
            float Y_Max = this.Height / 2 + collideRectAno.Height / 2;
            return Math.Abs((C1 - C2).X) <= X_Max && Math.Abs((C1 - C2).Y) <= Y_Max;
        }

        public readonly Rectangle ToRectangle()
        {
            return new Rectangle((int)this.X, (int)this.Y, (int)this.Width, (int)this.Height);
        }

        public readonly vec2 BottomLeft => new(this.X, this.Y + this.Size.Y);

        public readonly vec2 BottomRight => new(this.X + this.Size.X, this.Y + this.Size.Y);

        public readonly vec2 TopLeft => new(this.X, this.Y);

        public readonly vec2 TopRight => new(this.X + this.Size.X, this.Y);

        public readonly vec2 Size => new(this.Width, this.Height);

        public readonly vec2 Centre => this.GetCentre();

        public static implicit operator Rectangle(RectangleF rect) => rect.ToRectangle();
        public static implicit operator RectangleF(Rectangle rect) => new(rect);

        public readonly float Top => this.Y;
        public readonly float Bottom => this.Y + this.Height;
        public readonly float Right => this.X + this.Width;
        public readonly float Left => this.X;

        public readonly RectangleF Bounds => this;

        public readonly vec2 LeftCentre => new(this.X, this.Y + this.Height / 2f);
        public readonly vec2 BottomCentre => new(this.X + this.Width / 2f, this.Y + this.Height);
        public readonly vec2 TopCentre => new(this.X + this.Width / 2f, this.Y);
        public readonly vec2 RightCentre => new(this.X + this.Width, this.Y + this.Height / 2f);

        public static RectangleF operator +(RectangleF left, vec2 right)
        {
            return new(left.TopLeft + right, left.Size);
        }
        public static RectangleF operator -(RectangleF left, vec2 right)
        {
            return new(left.TopLeft - right, left.Size);
        }
        public static RectangleF operator +(vec2 left, RectangleF right)
        {
            return new(right.TopLeft + left, right.Size);
        }

        public readonly bool Collide(RectangleF rect)
        {
            return this.X < rect.Right && this.Right > rect.Left && this.Top < rect.Bottom && this.Bottom > rect.Top;
        }
        public readonly bool Contains(vec2 pos)
        {
            return pos.X >= this.X && pos.Y >= this.Y && pos.X <= this.X + this.Width && pos.Y <= this.Y + this.Height;
        }

        public readonly vec2 Lerp(vec2 p)
        {
            return new vec2(this.X + p.X * this.Width, this.Y + p.Y * this.Height);
        }

        public readonly rect Lerp(rect p)
        {
            return new rect(
                this.X + p.X * this.Width, this.Y + p.Y * this.Height,
                this.Width * p.Width, this.Height * p.Height
            );
        }

        public readonly bool Equals(RectangleF rect)
        {
            float dx = this.X - rect.X, dy = this.Y - rect.Y, dw = this.Width - rect.Width, dh = this.Height - rect.Height;
            float eps = 1e-6f;
            return MathF.Abs(dx) < eps && MathF.Abs(dy) < eps && MathF.Abs(dw) < eps && MathF.Abs(dh) < eps;
        }

        public static bool operator ==(RectangleF left, RectangleF right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(RectangleF left, RectangleF right)
        {
            return !left.Equals(right);
        }

        public override readonly bool Equals(object? obj)
        {
            if (obj is RectangleF rect)
            {
                return this.Equals(rect);
            }
            return false;
        }

        public override readonly int GetHashCode()
        {
            return this.X.GetHashCode() ^ this.Y.GetHashCode() ^ this.Width.GetHashCode() ^ this.Height.GetHashCode();
        }

        public void Rotate(vec2 anchor, float rotationDeg, vec2[] destArray)
        {
            if (destArray.Length != 4)
            {
                throw new ArgumentException("destArray length must be 4.", nameof(destArray));
            }
            if (rotationDeg == 0.0f)
            {
                destArray[0] = this.TopLeft;
                destArray[1] = this.TopRight;
                destArray[2] = this.BottomRight;
                destArray[3] = this.BottomLeft;
                return;
            }
            for (int i = 0; i < 4; i++)
            {
                vec2 point = this[i];
                vec2 dir = point - anchor;
                vec2 rotatedDir = vec2.Rotate(dir, rotationDeg * MathF.PI / 180f);
                destArray[i] = anchor + rotatedDir;
            }
        }

        public void RotateAndScale(vec2 anchor, float rotationDeg, vec2 scale, vec2[] destArray)
        {
            if (destArray.Length != 4)
            {
                throw new ArgumentException("destArray length must be 4.", nameof(destArray));
            }
            if (rotationDeg == 0.0f)
            {
                destArray[0] = this.TopLeft;
                destArray[1] = this.TopRight;
                destArray[2] = this.BottomRight;
                destArray[3] = this.BottomLeft;
                return;
            }
            for (int i = 0; i < 4; i++)
            {
                vec2 point = this[i];
                vec2 dir = point - anchor;
                dir *= scale;
                vec2 rotatedDir = vec2.Rotate(dir, rotationDeg * MathF.PI / 180f);
                destArray[i] = anchor + rotatedDir;
            }
        }
    }
}