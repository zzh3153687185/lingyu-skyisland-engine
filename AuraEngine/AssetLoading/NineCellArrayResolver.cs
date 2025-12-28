using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.AssetLoading;

public class NineCellArrayResolver() : BlockSpriteFormatResolver(BlockSpriteFormat.NineCellArray)
{
    public override bool IsTexturesMatch(Texture2D[] textures)
    {
        if (textures.Length != 9) return false;
        vec2i size = textures[8].Bounds.Size;
        return
            (size.X & (-size.X)) == size.X
            &&
            (size.Y & (-size.Y)) == size.Y;
    }
    public override (int[] semanticMap, rect[] sourceRects) GenerateMap(Texture2D[] textures)
    {
        int[] semanticMap = new int[42];
        rect[] sourceRects = new rect[42];
        for (int i = 0; i < semanticMap.Length; i++)
        {
            semanticMap[i] = i < 8 ? i : 8;
            sourceRects[i] = new rect(0, 0, 32, 32);
        }
        return (semanticMap, sourceRects);
    }
}
