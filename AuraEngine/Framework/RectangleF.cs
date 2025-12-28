using Microsoft.Xna.Framework;
using System;
using System.Runtime.CompilerServices;

namespace AuraEngine.Framework
{
    public struct RectangleF(float X, float Y, float Width, float Height)  
    {
        public override string ToString()
        {
            return $"[rectf] ({this.X:F1}, {this.Y:F1}) ~ ({this.Right:F1}, {this.Bottom:F1})";
        }

        public static readonly RectangleF Infinity = new(-99999f, -99999f, float.MaxValue, float.MaxValue);

        public float Width { get; set; } = Width;
        public float Height { get; set; } = Height;
        public float X { get; set; } = X;
        public float Y { get; set; } = Y;

        /// <summary>
        /// Get the 4 vertexs of this rectangle.
        /// </summary>
        /// <returns>[0]: top left, [1]: top right, [2]: bottom right, [3]: bottom left</returns>
        public vec2[] GetVertexs()
        {
            return [new(this.Left, this.Top), new(this.Right, this.Top), new(this.Right, this.Bottom), new(this.Left, this.Bottom)];
        }

        /// <summary>
        /// Get the i-th vertex of this rectangle. Automatically module 4 for index.
        /// </summary>
        /// <param name="index"></param>
        /// <returns>[0]: top left, [1]: top right, [2]: bottom right, [3]: bottom left</returns>
        public vec2 this[int index]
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

        public void Offset(vec2 vect) { this.X += vect.X; this.Y += vect.Y; }

        public readonly vec2 GetCentre()
        {
            return new vec2(this.X + this.Width / 2, this.Y + this.Height / 2);
        }

        public void SetCentre(vec2 Centre)
        {
            vec2 delta = Centre - this.GetCentre();
            this.Offset(delta);
        }
        public void SetCentre(float X, float Y)
        {
            vec2 delta = new vec2(X, Y) - this.GetCentre();
            this.Offset(delta);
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

        public vec2 BottomLeft
        {
            readonly get
            {
                return new vec2(this.X, this.Y + this.Size.Y);
            }
            set
            {
                this.X = value.X; this.Y = value.Y - this.Size.Y;
            }
        }
        public vec2 BottomRight
        {
            readonly get
            {
                return new vec2(this.X + this.Size.X, this.Y + this.Size.Y);
            }
            set
            {
                this.X = value.X - this.Size.X; this.Y = value.Y - this.Size.Y;
            }
        }
        public vec2 TopLeft
        {
            readonly get
            {
                return new vec2(this.X, this.Y);
            }
            set
            {
                this.X = value.X; this.Y = value.Y;
            }
        }
        public vec2 TopRight
        {
            readonly get
            {
                return new vec2(this.X + this.Size.X, this.Y);
            }
            set
            {
                this.X = value.X - this.Size.X; this.Y = value.Y;
            }
        } 
        public vec2 Size
        {
            readonly get
            {
                return new vec2(this.Width, this.Height);
            }
            set
            {
                this.Width = value.X;
                this.Height = value.Y;
            }
        }
        public vec2 Centre
        {
            readonly get => this.GetCentre();
            set => this.SetCentre(value);
        }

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
            left.Offset(right);
            return left;
        }
        public static RectangleF operator -(RectangleF left, vec2 right)
        {
            left.Offset(-right);
            return left;
        }
        public static RectangleF operator +(vec2 left, RectangleF right)
        {
            right.Offset(left);
            return right;
        }
         
        public static RectangleF operator *(RectangleF left, float right)
        {
            vec2 vect = left.GetCentre();
            return new RectangleF(vect.X - left.Width * right / 2, vect.Y - left.Height * right / 2, left.Width * right, left.Height * right);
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
    }
}