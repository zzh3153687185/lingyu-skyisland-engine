using System;
using System.Runtime.CompilerServices;

namespace AuraEngine.Sandbox;

public readonly struct BlockConfig
{
    public uint Width { get; init; }
    public uint Height { get; init; }
    public bool IsTerrain { get; init; }
    public bool IsFluid { get; init; }
    public bool IsMachine { get; init; }
    public uint BreakLevel { get; init; }
    public uint Hardness { get; init; }
    public float WorldOffsetRange { get; init; }  

    public BlockConfig()
    {
        this.IsTerrain = false;
        this.IsFluid = false;
        this.BreakLevel = int.MaxValue;
        this.Width = 1; this.Height = 1;
        this.Hardness = 1;
        this.WorldOffsetRange = 0.0f;
    }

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
