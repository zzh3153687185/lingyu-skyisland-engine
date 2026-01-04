using AuraEngine.Sandbox.Blocks;
using System.Runtime.InteropServices;

namespace AuraEngine.Sandbox;

[StructLayout(LayoutKind.Explicit, Pack = 1)]
public struct CellData 
{
    public static readonly CellData Void = new() { Metadata = 0, Overlay = VoidOverlay.ID, Terrain = VoidTerrain.ID };

    [FieldOffset(0)]
    public required IDType Terrain;

    [FieldOffset(2)]
    public required IDType Overlay;

    [FieldOffset(4)]
    public long Metadata;

    [FieldOffset(4)]
    public byte InternalX;
    [FieldOffset(5)]
    public byte InternalY;

    [FieldOffset(4)]
    public CellLinkStatus LinkStatus;

    [FieldOffset(6)]
    public IDType MachineId;

    public readonly override string ToString()
    {
        if (Overlay == 0 && Terrain == 0) return "....";
        if (Overlay == 0) return $"#{Terrain}..";
        if (Terrain == 0) return $"..^{Overlay}";
        return $"#{Terrain}^{Overlay}";
    }
}
