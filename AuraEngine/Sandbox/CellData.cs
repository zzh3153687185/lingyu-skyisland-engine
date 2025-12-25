using AuraEngine.Sandbox.Blocks;
using System.Runtime.InteropServices;


namespace AuraEngine.Sandbox;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct CellData 
{
    public static readonly CellData Void = new() { Metadata = 0, Overlay = VoidOverlay.ID, Terrain = VoidTerrain.ID };
    public required IDType Terrain { get; set; }
    public required IDType Overlay { get; set; }
    public int Metadata { get; set; }

    public readonly override string ToString()
    {
        if (Overlay == 0 && Terrain == 0) return "....";
        if (Overlay == 0) return $"#{Terrain}..";
        if (Terrain == 0) return $"..^{Overlay}";
        return $"#{Terrain}^{Overlay}";
    }
}
