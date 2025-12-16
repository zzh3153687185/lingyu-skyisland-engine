using Microsoft.Xna.Framework;
using System; 

namespace AuraEngine.Framework
{
    public struct RectangleI(int X, int Y, int Width, int Height)  
    {
        public override string ToString()
        {
            return $"[recti] ({this.X}, {this.Y}) ~ ({this.Right}, {this.Bottom})";
        }

        public static readonly RectangleI Infinity = new(int.MinValue >> 2, int.MinValue >> 2, int.MaxValue >> 1, int.MaxValue >> 1);

        public int Width { get; set; } = Width;
        public int Height { get; set; } = Height;
        public int X { get; set; } = X;
        public int Y { get; set; } = Y;

        /// <summary>
        /// Get the 4 vertexs of this rectangle.
        /// </summary>
        /// <returns>[0]: top left, [1]: top right, [2]: bottom right, [3]: bottom left</returns>
        public vec2i[] GetVertexs()
        {
            return [new(this.Left, this.Top), new(this.Right, this.Top), new(this.Right, this.Bottom), new(this.Left, this.Bottom)];
        }

        public RectangleI(vec2i pos, vec2i size) : this(pos.X, pos.Y, size.X, size.Y) { }
        public RectangleI(Rectangle rec) : this(rec.X, rec.Y, rec.Width, rec.Height) { }

        public void Offset(vec2i vect) { this.X += vect.X; this.Y += vect.Y; }

        public readonly vec2i GetCentre()
        {
            return new vec2i(this.X + this.Width / 2, this.Y + this.Height / 2);
        }

        public void SetCentre(vec2i Centre)
        {
            vec2i delta = Centre - this.GetCentre();
            this.Offset(delta);
        }
        public void SetCentre(int X, int Y)
        {
            vec2i delta = new vec2i(X, Y) - this.GetCentre();
            this.Offset(delta);
        }

        public readonly bool Intersects(RectangleI ano)
        {
            int xsg1 = this.Right - ano.Left, xsg2 = this.Left - ano.Right;
            int ysg1 = this.Top - ano.Bottom, ysg2 = this.Bottom - ano.Top;
            xsg1 = Math.Sign(xsg1); xsg2 = Math.Sign(xsg2);
            ysg1 = Math.Sign(ysg1); ysg2 = Math.Sign(ysg2);
            return xsg1 * xsg2 <= 0 && ysg1 * ysg2 <= 0;
        }

        public readonly Rectangle ToRectangle()
        {
            return new Rectangle((int)this.X, (int)this.Y, (int)this.Width, (int)this.Height);
        }

        public vec2i BottomLeft
        {
            readonly get
            {
                return new vec2i(this.X, this.Y + this.Size.Y);
            }
            set
            {
                this.X = value.X; this.Y = value.Y - this.Size.Y;
            }
        }
        public vec2i BottomRight
        {
            readonly get
            {
                return new vec2i(this.X + this.Size.X, this.Y + this.Size.Y);
            }
            set
            {
                this.X = value.X - this.Size.X; this.Y = value.Y - this.Size.Y;
            }
        }
        public vec2i TopLeft
        {
            readonly get
            {
                return new vec2i(this.X, this.Y);
            }
            set
            {
                this.X = value.X; this.Y = value.Y;
            }
        }
        public vec2i TopRight
        {
            readonly get
            {
                return new vec2i(this.X + this.Size.X, this.Y);
            }
            set
            {
                this.X = value.X - this.Size.X; this.Y = value.Y;
            }
        } 
        public vec2i Size
        {
            readonly get
            {
                return new vec2i(this.Width, this.Height);
            }
            set
            {
                this.Width = value.X;
                this.Height = value.Y;
            }
        }
        public vec2i Centre
        {
            readonly get => this.GetCentre();
            set => this.SetCentre(value);
        }

        public static implicit operator Rectangle(RectangleI rect) => rect.ToRectangle();
        public static implicit operator RectangleI(Rectangle rect) => new(rect);

        public readonly int Top => this.Y;
        public readonly int Bottom => this.Y + this.Height;
        public readonly int Right => this.X + this.Width;
        public readonly int Left => this.X; 

        public readonly RectangleI Bounds => this;

        public static RectangleI operator +(RectangleI left, vec2i right)
        {
            left.Offset(right);
            return left;
        }
        public static RectangleI operator -(RectangleI left, vec2i right)
        {
            left.Offset(new(-right.X, -right.Y));
            return left;
        }
        public static RectangleI operator +(vec2i left, RectangleI right)
        {
            right.Offset(left);
            return right;
        }
         
        public static RectangleI operator *(RectangleI left, int right)
        {
            vec2i vect = left.GetCentre();
            return new RectangleI(vect.X - left.Width * right / 2, vect.Y - left.Height * right / 2, left.Width * right, left.Height * right);
        }
        public readonly bool Collide(RectangleF rect)
        {
            return this.X < rect.Right && this.Right > rect.Left && this.Top < rect.Bottom && this.Bottom > rect.Top;
        } 
        public readonly bool Contains(vec2i pos)
        {
            return pos.X >= this.X && pos.Y >= this.Y && pos.X <= this.X + this.Width && pos.Y <= this.Y + this.Height;
        }

        internal recti GetIntersection(recti visibleArea)
        {
            int l = Math.Max(this.Left, visibleArea.Left);
            int r = Math.Min(this.Right, visibleArea.Right);
            int t = Math.Max(this.Top, visibleArea.Top);
            int b = Math.Min(this.Bottom, visibleArea.Bottom);
            return new(l, t, r - l, b - t);
        }
    }
}