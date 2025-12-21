using Microsoft.Xna.Framework.Graphics;
using System.Runtime.InteropServices;

namespace AuraEngine.Framework.Render;

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly struct Vp3ct(vec3 position, col color, vec2 texCoord) : IVertexType
{
    VertexDeclaration IVertexType.VertexDeclaration => _vertexDeclaration;
    public static VertexDeclaration VertexDeclaration => _vertexDeclaration;

    private static VertexDeclaration _vertexDeclaration = new
    (
        new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
        new VertexElement(12, VertexElementFormat.Color, VertexElementUsage.Color, 0),
        new VertexElement(16, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0)
    );
    public readonly vec3 Position = position;
    public readonly col Color = color;
    public readonly vec2 TexCoord = texCoord;
}
