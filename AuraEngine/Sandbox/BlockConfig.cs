using System;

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

    public BlockConfig()
    {
        this.IsTerrain = false;
        this.IsFluid = false;
        this.BreakLevel = int.MaxValue;
        this.Width = 1; this.Height = 1;
        this.Hardness = 1;
    }
}
