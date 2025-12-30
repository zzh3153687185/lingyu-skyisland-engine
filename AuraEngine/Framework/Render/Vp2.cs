using Microsoft.Xna.Framework.Graphics;
using System.Runtime.InteropServices;

namespace AuraEngine.Framework.Render;

[StructLayout(LayoutKind.Sequential)]
public readonly struct Vp2(vec2 position) : IVertexType
{
    VertexDeclaration IVertexType.VertexDeclaration => _vertexDeclaration;
    public static VertexDeclaration VertexDeclaration => _vertexDeclaration;

    private static VertexDeclaration _vertexDeclaration = new
    (
        new VertexElement(0, VertexElementFormat.Vector2, VertexElementUsage.Position, 0)
    );
    public readonly vec2 Position = position;
}
