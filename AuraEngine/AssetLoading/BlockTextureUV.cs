using System;

namespace AuraEngine.AssetLoading;

public static class BlockTextureUV
{
    extension(SpriteSetFormat format)
    {
        public rect SourceRect
        {
            get
            {
                return format switch
                {
                    SpriteSetFormat.SingleBlock or SpriteSetFormat.IndependentArray
                        => _singleBlock,

                    SpriteSetFormat.PixelExtend
                        => _pixelExtend,

                    SpriteSetFormat.NineCellGrid
                        => _nineCellGrid,

                    SpriteSetFormat.NineCellArray or SpriteSetFormat.NineCellArrayExtend
                        => _nineCellArray, 
                     
                    _ => throw new NotImplementedException($"SourceRect not implemented for BlockSpriteFormat {format}.")
                };
            }
        }
    }
    private static readonly rect _pixelExtend = new(4, 4, 32, 32);
    private static readonly rect _nineCellGrid = new(32, 32, 32, 32);
    private static readonly rect _nineCellArray = new(0, 0, 32, 32);
    private static readonly rect _singleBlock = new(0, 0, 32, 32);
}
