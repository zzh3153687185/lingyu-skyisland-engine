using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Buffers;
using static OpenTK.Graphics.OpenGL.GL;

namespace AuraEngine.Framework.Render
{
    public partial class AuraSpriteBatch
    {
        private abstract class SpriteBatchItem(Texture2D tex, float key, IShader? spriteShader) : IComparable<SpriteBatchItem>
        {
            public IShader? SpriteShader { get; set; } = spriteShader;
            public SamplerState? SamplerOverride { get; set; }

            public float SortKey { get; init; } = key;
            public Texture2D Texture { get; init; } = tex;

            public int[] Indices { get; set; } = null!;
            public Vp3ct[] Vertexs { get; set; } = null!;
            public int PrimitiveCount { get; set; }

            public int CompareTo(SpriteBatchItem? other)
            {
                if(other is null) return 1;  
                return SortKey.CompareTo(other.SortKey);
            }
        }

        private class VertexItem : SpriteBatchItem
        {
            public VertexItem(Texture2D tex, float key, Vp3ct[] vertexs, IShader? shader) : base(tex, key, shader)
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
            public VertexItem(Texture2D tex, float key, int[] indices, Vp3ct[] vertexs, IShader? shader) : base(tex, key, shader)
            {
                this.Vertexs = vertexs; 
                Indices = indices;
                PrimitiveCount = indices.Length / 3;
            }
        }

        private class RectangleItem : SpriteBatchItem
        {
            public static readonly int[] _indices = [0, 1, 2, 1, 3, 2];
            public RectangleItem(
                Vp3ct topLeft,
                Vp3ct topRight,
                Vp3ct bottomLeft,
                Vp3ct bottomRight,
                Texture2D tex, float key, IShader? shader) : base(tex, key, shader)
            {
                this.Indices = _indices;
                this.Vertexs = [topLeft, topRight, bottomLeft, bottomRight];
                this.PrimitiveCount = 2;
            }
            public RectangleItem(float x, float y, float dx, float dy, float w, float h, float sin, float cos, Color color, vec2 texCoordTL, vec2 texCoordBR, float depth,
                Texture2D tex, float key, IShader? shader
                ) : base(tex, key, shader)
            {
                vec2 texCoordTR = new(texCoordBR.X, texCoordTL.Y);
                vec2 texCoordBL = new(texCoordTL.X, texCoordBR.Y);
                Vp3ct vertexTL, vertexTR, vertexBL, vertexBR;
                vertexTL = new(
                    new(
                        x + dx * cos - dy * sin,
                        y + dx * sin + dy * cos,
                        depth
                    ),
                    color,
                    texCoordTL
                );
                vertexTR = new(
                    new(
                        x + (dx + w) * cos - dy * sin,
                        y + (dx + w) * sin + dy * cos,
                        depth
                    ),
                    color,
                    texCoordTR
                ); 
                vertexBL = new(
                    new(
                        x + dx * cos - (dy + h) * sin,
                        y + dx * sin + (dy + h) * cos,
                        depth
                    ),
                    color,
                    texCoordBL
                );  
                vertexBR = new(
                    new(
                        x + (dx + w) * cos - (dy + h) * sin,
                        y + (dx + w) * sin + (dy + h) * cos,
                        depth
                    ),
                    color,
                    texCoordBR
                ); 
                this.Indices = _indices;
                this.Vertexs = [vertexTL, vertexTR, vertexBL, vertexBR];
                this.PrimitiveCount = 2;
            }
            public RectangleItem(float x, float y, float w, float h, Color color, vec2 texCoordTL, vec2 texCoordBR, float depth,
                       Texture2D tex, float key, IShader? shader
                ) : base(tex, key, shader)
            {
                vec2 texCoordTR = new(texCoordBR.X, texCoordTL.Y);
                vec2 texCoordBL = new(texCoordTL.X, texCoordBR.Y);
                Vp3ct vertexTL, vertexTR, vertexBL, vertexBR;
                vertexTL = new(
                    new(
                        x,
                        y,
                        depth
                    ),
                    color,
                    texCoordTL
                );
                vertexTR = new(
                    new(
                        x + w,
                        y,
                        depth
                    ),
                    color,
                    texCoordTR
                );
                vertexBL = new(
                    new(
                        x,
                        y + h,
                        depth
                    ),
                    color,
                    texCoordBL
                );
                vertexBR = new(
                    new(
                        x + w,
                        y + h,
                        depth
                    ),
                    color,
                    texCoordBR
                ); 
                this.Indices = _indices;
                this.Vertexs = [vertexTL, vertexTR, vertexBL, vertexBR];
                this.PrimitiveCount = 2;
            }
        }
    }
}
