using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.AssetLoading;

public abstract class BlockSpriteFormatResolver(BlockSpriteFormat format)
{
    public BlockSpriteFormat Format => format;
    public abstract bool IsTexturesMatch(Texture2D[] textures);
    public abstract (int[] semanticMap, rect[] sourceRects) GenerateMap(Texture2D[] textures);
}