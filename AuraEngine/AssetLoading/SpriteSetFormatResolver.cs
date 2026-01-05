using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.AssetLoading;

public abstract class SpriteSetFormatResolver(SpriteSetFormat format)
{
    public SpriteSetFormat Format => format;
    public abstract bool IsTexturesMatch(Texture2D[] textures);
    public abstract (int[] semanticMap, rect[] sourceRects) GenerateMap(Texture2D[] textures);
}