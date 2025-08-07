using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework;
using System; 

namespace AuraEngine.Framework.Render
{
    public partial class AuraSpriteBatch
    {
        private abstract class SpriteBatchItem(Texture2D tex, float key, IShader? spriteShader) : IComparable<SpriteBatchItem>
        {
            public IShader? SpriteShader { get; set; } = spriteShader;

            public float SortKey { get; init; } = key;
            public Texture2D Texture { get; init; } = tex;

            public int[] Indices { get; set; } = null!;
            public VertexPositionColorTexture[] Vertexs { get; set; } = null!;
            public int PrimitiveCount { get; set; }

            public int CompareTo(SpriteBatchItem? other)
            {
                if(other == null) return 1;  
                return SortKey.CompareTo(other.SortKey);
            }
        }

        private class VertexItem : SpriteBatchItem
        {
            public VertexItem(Texture2D tex, float key, VertexPositionColorTexture[] vertexs, IShader? shader) : base(tex, key, shader)
            {
                this.Vertexs = vertexs;
                int count = vertexs.Length - 2;
                Indices = new int[count * 3];

                for (int i = 0; i < count; i++)
                {
                    int i1 = i * 3, i2 = i * 3 + 1, i3 = i * 3 + 2;
                    Indices[i1] = 0;
                    Indices[i2] = i + 1;
                    Indices[i3] = i + 2;
                }
                PrimitiveCount = count;
            }
            public VertexItem(Texture2D tex, float key, int[] indices, VertexPositionColorTexture[] vertexs, IShader? shader) : base(tex, key, shader)
            {
                this.Vertexs = vertexs;
                int count = vertexs.Length - 2;
                Indices = indices;
                PrimitiveCount = count;
            }
        }

        private class RectangleItem : SpriteBatchItem
        {
            public static readonly int[] _indices = [0, 1, 2, 1, 3, 2];
            public RectangleItem(
                VertexPositionColorTexture topLeft,
                VertexPositionColorTexture topRight,
                VertexPositionColorTexture bottomLeft,
                VertexPositionColorTexture bottomRight,
                Texture2D tex, float key, IShader? shader) : base(tex, key, shader)
            {
                this.Indices = _indices;
                this.Vertexs = [topLeft, topRight, bottomLeft, bottomRight];
                this.PrimitiveCount = 2;
            }
            public RectangleItem(float x, float y, float dx, float dy, float w, float h, float sin, float cos, Color color, Vector2 texCoordTL, Vector2 texCoordBR, float depth,
                Texture2D tex, float key, IShader? shader
                ) : base(tex, key, shader)
            {
                VertexPositionColorTexture vertexTL, vertexTR, vertexBL, vertexBR;
                vertexTL.Position.X = x + dx * cos - dy * sin;
                vertexTL.Position.Y = y + dx * sin + dy * cos;
                vertexTL.Position.Z = depth;
                vertexTL.Color = color;
                vertexTL.TextureCoordinate.X = texCoordTL.X;
                vertexTL.TextureCoordinate.Y = texCoordTL.Y;
                vertexTR.Position.X = x + (dx + w) * cos - dy * sin;
                vertexTR.Position.Y = y + (dx + w) * sin + dy * cos;
                vertexTR.Position.Z = depth;
                vertexTR.Color = color;
                vertexTR.TextureCoordinate.X = texCoordBR.X;
                vertexTR.TextureCoordinate.Y = texCoordTL.Y;
                vertexBL.Position.X = x + dx * cos - (dy + h) * sin;
                vertexBL.Position.Y = y + dx * sin + (dy + h) * cos;
                vertexBL.Position.Z = depth;
                vertexBL.Color = color;
                vertexBL.TextureCoordinate.X = texCoordTL.X;
                vertexBL.TextureCoordinate.Y = texCoordBR.Y;
                vertexBR.Position.X = x + (dx + w) * cos - (dy + h) * sin;
                vertexBR.Position.Y = y + (dx + w) * sin + (dy + h) * cos;
                vertexBR.Position.Z = depth;
                vertexBR.Color = color;
                vertexBR.TextureCoordinate.X = texCoordBR.X;
                vertexBR.TextureCoordinate.Y = texCoordBR.Y;
                this.Indices = _indices;
                this.Vertexs = [vertexTL, vertexTR, vertexBL, vertexBR];
                this.PrimitiveCount = 2;
            }
            public RectangleItem(float x, float y, float w, float h, Color color, Vector2 texCoordTL, Vector2 texCoordBR, float depth,
                       Texture2D tex, float key, IShader? shader
                ) : base(tex, key, shader)
            {
                VertexPositionColorTexture vertexTL, vertexTR, vertexBL, vertexBR;
                vertexTL.Position.X = x;
                vertexTL.Position.Y = y;
                vertexTL.Position.Z = depth;
                vertexTL.Color = color;
                vertexTL.TextureCoordinate.X = texCoordTL.X;
                vertexTL.TextureCoordinate.Y = texCoordTL.Y;
                vertexTR.Position.X = x + w;
                vertexTR.Position.Y = y;
                vertexTR.Position.Z = depth;
                vertexTR.Color = color;
                vertexTR.TextureCoordinate.X = texCoordBR.X;
                vertexTR.TextureCoordinate.Y = texCoordTL.Y;
                vertexBL.Position.X = x;
                vertexBL.Position.Y = y + h;
                vertexBL.Position.Z = depth;
                vertexBL.Color = color;
                vertexBL.TextureCoordinate.X = texCoordTL.X;
                vertexBL.TextureCoordinate.Y = texCoordBR.Y;
                vertexBR.Position.X = x + w;
                vertexBR.Position.Y = y + h;
                vertexBR.Position.Z = depth;
                vertexBR.Color = color;
                vertexBR.TextureCoordinate.X = texCoordBR.X;
                vertexBR.TextureCoordinate.Y = texCoordBR.Y;
                this.Indices = _indices;
                this.Vertexs = [vertexTL, vertexTR, vertexBL, vertexBR];
                this.PrimitiveCount = 2;
            }
        }
    }
}
