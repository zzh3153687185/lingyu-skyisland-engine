using System;

namespace AuraEngine.AssetLoading;

public static class BlockTextureUV
{
    extension(BlockSpriteFormat format)
    {
        public rect SourceRect
        {
            get
            {
                return format switch
                {
                    BlockSpriteFormat.SingleBlock or BlockSpriteFormat.IndependentArray
                        => _singleBlock,

                    BlockSpriteFormat.PixelExtend
                        => _pixelExtend,

                    BlockSpriteFormat.NineCellGrid
                        => _nineCellGrid,

                    BlockSpriteFormat.NineCellArray or BlockSpriteFormat.NineCellArrayExtend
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
