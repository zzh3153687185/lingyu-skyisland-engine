using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.AssetLoading;

public class NineCellGridResolver() : BlockSpriteFormatResolver(BlockSpriteFormat.NineCellGrid)
{ 
    public override bool IsTexturesMatch(Texture2D[] textures)
    {
        if (textures.Length != 1) return false;
        vec2i size = textures[0].Bounds.Size;
        return
            size.X % 96 == 0
            &&
            size.Y % 96 == 0;
    }

    public readonly int[] GridDx = [1, 1, 0, -1, -1, -1, 0, 1];
    public readonly int[] GridDy = [0, 1, 1, 1, 0, -1, -1, -1];

    public override (int[] semanticMap, rect[] sourceRects) GenerateMap(Texture2D[] textures)
    {
        int[] semanticMap = new int[42];
        rect[] sourceRects = new rect[42];

        for (int i = 0; i < 8; i++)
        {
            semanticMap[i] = 0;
            sourceRects[i] = new rect((GridDx[i] + 1) * 32, (GridDy[i] + 1) * 32, 32, 32);
        }
        for(int i = 8; i < 42; i++)
        {
            semanticMap[i] = 0;
            sourceRects[i] = new rect(32, 32, 32, 32);
        }
        return (semanticMap, sourceRects);
    }
}
