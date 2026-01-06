using System.Runtime.CompilerServices;

namespace AuraEngine.Sandbox;

public readonly struct BlockRenderConfig
{
    public BlockRenderConfig()
    {
    }

    public float WorldOffsetRange { get; init; }
    public float ShadowOffset { get; init; }
    public float FluidErodableProportion { get; init; }
    public float Mass { get; init; } = 0.5f;
    public int SpriteSetIndex { get; init; } = -1;
    public BlockSpriteAlign Align { get; init; } = BlockSpriteAlign.Bottom;
    public ZMode ZMode { get; init; } = ZMode.Vertical;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public vec2 GetOffset(vec2i worldCoord)
    {
        SeedType hash = ((SeedType)worldCoord.X * 137ul + (SeedType)worldCoord.Y * 17ul) ^ 0x13579ABCDEF02468ul;
        return Polar(
            GetRandom(hash, 0.0f, 360f),
            GetRandom(hash ^ 0xFEDCBA9087654321ul, 0.0f, this.WorldOffsetRange)
        );
    }
}
